# ToolBox

[På svenska](README.sv.md)

ToolBox is a Windows panel for finding and opening your scripts, folders, links and applications. Press `Ctrl+Alt+T`, use the taskbar button or click the notification area icon to open it. The panel and the bundled MCP server share the catalog at `%APPDATA%\ToolBox\scripts.json`.

See the [1.3.0 changelog](CHANGELOG.md) for the taskbar recovery option, batch argument handling, URL validation and launch-status changes.

## Installation

Download the Windows x64 installer from [Releases](https://github.com/StensioMedia/ToolBox-MCP/releases). It includes .NET, the desktop app and the MCP server. Start ToolBox once to create the sample catalog.

URL entries support HTTP, HTTPS and mailto links. Entering a host name such as `example.org` in the address field creates an HTTPS link.

In Settings, choose Automatic, Svenska or English under Language. Automatic follows the Windows display language and uses English for languages other than Swedish. Existing catalogs without a language preference use Automatic after upgrading and keep their saved entry names and categories.

## Connect an MCP client

Choose local stdio transport in your client and set the command to the installed `ToolBox.Mcp.exe`. For clients that use `mcpServers`, replace the example path below with your installation path.

```json
{
  "mcpServers": {
    "toolbox": {
      "command": "C:\\Users\\YOUR_NAME\\AppData\\Local\\Programs\\ToolBox\\ToolBox.Mcp.exe",
      "args": []
    }
  }
}
```

Try asking “Which of my favorites are related to backups?” The `search_catalog` tool searches item names and categories. Results contain the name, category, type and favorite status. Use the Windows panel to launch programs and edit the catalog.

The tool accepts `query`, `favoritesOnly`, `offset` and `limit`. The default limit is 25 and the allowed range is 1–100. Pass `nextOffset` as `offset` to request the next page. The server reads catalog changes on the next search, accepts files up to 16 MiB and works when the panel is closed. Use `--config FILE` to select a different catalog.

## Build and test

Use Windows x64 with the .NET 8 SDK and Python 3.10 or later. Building the installer also requires Inno Setup 6.

```powershell
dotnet test ToolBox.sln -c Release
python tests/Mcp/protocol.py src/ToolBox.Mcp/bin/Release/net8.0/ToolBox.Mcp.dll
./installer/build.ps1
```

`ToolBox.Core` defines the catalog format and search behavior. The WPF app handles file writes, windows and process launches. The console server uses the official MCP SDK over stdio. Architecture tests check the dependencies between these components and which fields the server exposes. Protocol tests start the server as a separate process.

## Verify a release

Starting with version 1.2.1, the installer, `ToolBox.exe` and `ToolBox.Mcp.exe` carry timestamped Authenticode signatures from **Stensiö Media Enterprise AB**. Open the **Digital Signatures** tab in the file's properties to check the publisher. Before publication, GitHub Actions installs the package on a separate Windows machine, verifies all three signatures and tests the installed MCP server. Sigstore signs the resulting verification statement.

```powershell
Get-AuthenticodeSignature .\ToolBox-Setup-1.2.1.exe
gh attestation verify ToolBox-Setup-1.2.1.exe --repo StensioMedia/ToolBox-MCP --predicate-type https://github.com/StensioMedia/ToolBox-MCP/attestations/authenticode/v1
```

The publisher builds with `./installer/build.ps1 -SigningMetadata FILE` on a machine with the Azure Artifact Signing client, Windows SDK and access to the certificate profile. Upload the installer to a draft release for the version tag, then run `gh workflow run release.yml --ref vVERSION` to verify and publish it.

## License

ToolBox is available under the MIT license. Bricolage Grotesque is distributed under the SIL Open Font License. See `licenses` and `src/ToolBox/Fonts/OFL.txt` for licenses and notices for bundled dependencies.
