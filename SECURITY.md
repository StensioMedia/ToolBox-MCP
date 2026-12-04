# Security policy

## Reporting a vulnerability

Submit a [private vulnerability report](https://github.com/StensioMedia/ToolBox-MCP/security/advisories/new) to the maintainers. Include the affected ToolBox and Windows versions, the expected security boundary, observed behavior and the smallest harmless example that demonstrates it. Remove personal paths, access tokens and other secrets from attachments.

## Catalog and process permissions

The Windows desktop panel treats entries in `%APPDATA%\ToolBox\scripts.json` as the user's launch configuration. A person or process with write access to this file can change paths, arguments and which entries request elevation. Review catalog changes before launching unfamiliar entries. Windows mediates administrator consent through its usual UAC dialog.

The local MCP server exposes the read-only `search_catalog` tool over stdio. Its responses contain display metadata. Script arguments, full paths and process launching stay in the desktop app.

## Release integrity

From 1.2.1 the Windows installer and installed ToolBox executables carry timestamped Authenticode signatures from Stensiö Media Enterprise AB. The release workflow checks those signatures and tests the installed MCP server. See the [README](README.md) for the verification commands.
