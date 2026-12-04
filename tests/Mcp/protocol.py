"""Run against the built server: python tests/protocol.py path/to/ToolBox.Mcp.dll"""
import json
import os
from pathlib import Path
import queue
import subprocess
import sys
import tempfile
import threading
import unittest

SERVER = str(Path(sys.argv.pop(1)).resolve())


class ProtocolTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.catalog = Path(temp.name) / "scripts.json"
        command = ["dotnet", SERVER] if SERVER.endswith(".dll") else [SERVER]
        self.proc = subprocess.Popen(
            [*command, "--config", str(self.catalog)], stdin=subprocess.PIPE,
            stdout=subprocess.PIPE, text=True, encoding="utf-8")
        self.addCleanup(self.close_server)
        self.lines = queue.Queue()
        def receive():
            for line in self.proc.stdout:
                self.lines.put(line)
        self.reader = threading.Thread(target=receive, daemon=True)
        self.reader.start()
        self.seq = 0
        reply = self.request("initialize", {"protocolVersion": "2025-11-25",
            "capabilities": {}, "clientInfo": {"name": "integration-test", "version": "1"}})
        self.assertIn("tools", reply["result"]["capabilities"])
        self.send({"method": "notifications/initialized"})

    def close_server(self):
        self.proc.stdin.close()
        try:
            self.assertEqual(self.proc.wait(timeout=10), 0)
        finally:
            if self.proc.poll() is None:
                self.proc.kill()
                self.proc.wait()
            self.proc.stdout.close()

    def send(self, message):
        self.proc.stdin.write(json.dumps({"jsonrpc": "2.0", **message}) + "\n")
        self.proc.stdin.flush()

    def request(self, method, params):
        self.seq += 1
        self.send({"id": self.seq, "method": method, "params": params})
        response = json.loads(self.lines.get(timeout=15))
        self.assertEqual(response["id"], self.seq)
        return response

    def search(self, **args):
        return self.request("tools/call", {"name": "search_catalog", "arguments": args})["result"]

    def page(self, **args):
        result = self.search(**args)
        self.assertFalse(result.get("isError"), result)
        return json.loads(result["content"][0]["text"])

    def test_only_read_only_catalog_tool_is_exposed(self):
        tools = self.request("tools/list", {})["result"]["tools"]
        self.assertEqual([tool["name"] for tool in tools], ["search_catalog"])
        self.assertTrue(tools[0]["annotations"]["readOnlyHint"])
        self.assertFalse(self.catalog.exists())

    def test_legacy_json_paging_and_private_fields(self):
        self.catalog.write_text('''{"scripts":[ /* legacy */ null,
            {"Name":"Åska","Category":"Drift","Kind":0,"Favorite":true,"Arguments":"secret","Path":"private"},
            {"Name":"Beta","Category":"Drift","Kind":"python","RunAsAdmin":true,"Path":"beta"},
            {"Name":"Gamma","Category":null,"Path":"gamma"},],}''', encoding="utf-8-sig")
        first = self.page(query="DRIFT", limit=1)
        self.assertEqual(first["entries"], [{"name": "Åska", "category": "Drift", "kind": "PowerShell", "favorite": True}])
        self.assertEqual(first["nextOffset"], 1)
        second = self.page(query="drift", offset=1, limit=1)
        self.assertEqual(second["entries"][0]["kind"], "Python")
        self.assertIsNone(second.get("nextOffset"))
        self.assertEqual(len(self.page(favoritesOnly=True)["entries"]), 1)
        self.assertEqual(self.page(query="Gamma")["entries"][0]["category"], "Allmänt")
        self.assertTrue(self.search(limit=101)["isError"])
        self.assertTrue(self.search(offset=-1)["isError"])

    def test_reloads_same_size_replacement_and_recovers_after_errors(self):
        self.assertTrue(self.search()["isError"])
        self.assertFalse(self.catalog.exists())
        self.catalog.write_text('{"Scripts":[{"Name":"One","Path":"x"}]}')
        self.assertEqual(self.page()["entries"][0]["name"], "One")
        original = self.catalog.stat()
        changed = self.catalog.with_suffix(".tmp")
        changed.write_text('{"Scripts":[{"Name":"Two","Path":"x"}]}')
        os.utime(changed, ns=(original.st_atime_ns, original.st_mtime_ns))
        changed.replace(self.catalog)
        self.assertEqual(self.page()["entries"][0]["name"], "Two")
        self.catalog.write_text("{")
        self.assertTrue(self.search()["isError"])
        self.catalog.write_text("{}")
        self.assertEqual(self.page()["entries"], [])

    def test_parallel_requests_keep_response_ids(self):
        self.catalog.write_text('{"Scripts":[{"Name":"A","Path":"x"}]}')
        ids = list(range(100, 140))
        for i in ids:
            self.send({"id": i, "method": "tools/call", "params": {"name": "search_catalog", "arguments": {}}})
        responses = [json.loads(self.lines.get(timeout=15)) for _ in ids]
        self.assertEqual(sorted(msg["id"] for msg in responses), ids)
        self.assertTrue(all(not msg["result"].get("isError") for msg in responses))


if __name__ == "__main__":
    unittest.main()

