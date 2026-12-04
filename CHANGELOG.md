# Changelog

## 1.3.0 – (ej släppt)

- The taskbar button has its own window thread. It can switch to a standalone window when Explorer stops responding and return when Explorer recovers. Embedding can be turned off in Settings.
- Batch launches preserve quoted literal percent expressions, including when started with explicit administrator consent.
- URL entries accept HTTP, HTTPS and mailto. The editor and launcher validate the same schemes.
- Cards distinguish successful completion from a launch for which Windows provides no exit code.
- The panel, settings, dialogs and tray menu support English and Swedish. The language can follow Windows or be chosen explicitly.
- Panel placement, animation, list state and overlay navigation have dedicated classes. The test suite also checks native taskbar recovery and the two resource sets.
- Added Dependabot, a bug form and draft WinGet manifests. The [Windows test protocol](docs/testing.md) covers the release candidate on a real desktop, including UAC, Explorer restart, language selection and a 24-hour run.

## 1.2.1

The Windows installer, panel and MCP server gained timestamped Authenticode signatures. The release workflow checks the installed binaries, exercises the MCP server and attests the verification result.

## 1.2.0

Added a local, read-only MCP catalog server with the `search_catalog` tool. The desktop panel and server share the catalog parser. The Windows installer includes both programs.

## 1.0.0–1.1.x

The desktop series provided the Windows panel for finding and launching scripts, programs, links and folders. Version 1.1.0 documented literal batch arguments. Earlier desktop releases predate the public repository's tagged history.
