# Contributing to ToolBox

Work from the [public repository](https://github.com/StensioMedia/ToolBox-MCP). Open a focused pull request with the relevant issue number, the behavior you changed, the tests you ran and any checks that still need a Windows desktop.

## Build and test

On Windows x64, install the .NET 8 SDK and Python 3.10 or later. Run the same catalog restore, desktop and architecture tests, and stdio tests as CI from the repository root.

~~~powershell
dotnet restore src/ToolBox.Mcp --locked-mode
dotnet test ToolBox.sln -c Release
python tests/Mcp/protocol.py src/ToolBox.Mcp/bin/Release/net8.0/ToolBox.Mcp.dll
~~~

`ToolBox.Core` owns the shared catalog format and search. Desktop code handles persistence, process launching and WPF. Preserve those boundaries and the MCP server's read-only interface. Where behavior changes, add or adjust tests. UI text belongs in both English and Swedish resource files.

Use the bug report form for ordinary defects. For security reports follow [SECURITY.md](SECURITY.md).

## Preparing a release

Record the results of the [Windows release checks](docs/testing.md). The maintainer builds and signs the installer locally, then verifies its signatures and the installed MCP server through the release workflow described in the [README](README.md#verify-a-release). PRs run the test workflow.

## Completing the WinGet manifest

The files under `winget/1.3.0/` describe the Windows x64 Inno installer with per-user scope. The 64 zeros in `InstallerSha256` mark the pending hash. After the maintainer publishes the signed release, confirm the final asset URL, download that exact installer and run the following checks.

~~~powershell
Get-AuthenticodeSignature .\ToolBox-Setup-1.3.0.exe
Get-FileHash .\ToolBox-Setup-1.3.0.exe -Algorithm SHA256
winget validate --manifest .\winget\1.3.0
~~~

Replace the zero placeholder with the verified installer's SHA-256 and validate again before submitting the manifests to the WinGet community repository. A successful schema validation does not check the unpublished installer's contents.
