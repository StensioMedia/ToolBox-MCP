# ToolBox

[English](README.md)

ToolBox är en Windows-panel för att hitta och starta egna skript, mappar, länkar och program. Öppna den med `Ctrl+Alt+T`, knappen vid aktivitetsfältet eller ikonen i meddelandefältet. Panelen och den medföljande MCP-servern använder samma katalog i `%APPDATA%\ToolBox\scripts.json`.

I [ändringsloggen för 1.3.0](CHANGELOG.md) finns mer om aktivitetsfältets återhämtning, argument till bat-filer, validering av webbadresser och körstatus.

## Installation

Hämta Windows x64-installern från [Releases](https://github.com/StensioMedia/ToolBox-MCP/releases). Den innehåller .NET, desktopappen och MCP-servern. Starta ToolBox en gång för att skapa exempelkatalogen.

URL-poster öppnar adresser med `http`, `https` eller `mailto`. Skriv exempelvis `example.org` i fältet Webbadress för att använda HTTPS.

I Inställningar under Språk kan du välja Automatiskt, Svenska eller English. Automatiskt följer Windows visningsspråk och använder engelska för andra språk än svenska. En befintlig katalog utan språkval använder Automatiskt efter uppgradering och behåller posternas namn och kategorier.

## Anslut en MCP-klient

Välj lokal stdio-transport i klienten och ange den installerade `ToolBox.Mcp.exe` som kommando. Följande exempel använder JSON-formatet för klienter med `mcpServers`. Byt ut sökvägen mot din installationsmapp.

```json
{
  "mcpServers": {
    "toolbox": {
      "command": "C:\\Users\\DITT_NAMN\\AppData\\Local\\Programs\\ToolBox\\ToolBox.Mcp.exe",
      "args": []
    }
  }
}
```

Fråga till exempel ”Vilka av mina favoriter handlar om backup?” Verktyget `search_catalog` söker i namn och kategori. Resultatet visar namn, kategori, typ och favoritmarkering. Start av program och redigering av katalogen sker i Windows-panelen.

Sökningen tar `query`, `favoritesOnly`, `offset` och `limit` (1–100, standard 25). Skicka tillbaka `nextOffset` för nästa sida. Servern läser ändringar vid nästa sökning, accepterar kataloger upp till 16 MiB och kan köras när panelen är stängd. Använd `--config FIL` för en separat katalog.

## Bygg och testa

Använd Windows x64 med .NET 8 SDK och Python 3.10 eller senare. För en installer behövs även Inno Setup 6.

```powershell
dotnet test ToolBox.sln -c Release
python tests/Mcp/protocol.py src/ToolBox.Mcp/bin/Release/net8.0/ToolBox.Mcp.dll
./installer/build.ps1
```

`ToolBox.Core` innehåller katalogformatet och sökningen. WPF-appen äger filskrivning, fönster och processkörning. Konsolservern använder det officiella MCP-SDK:t över stdio. Arkitekturtesterna kontrollerar beroendena mellan dessa delar och vilka fält som exponeras. Protokolltesterna startar servern som en separat process.

## Verifiera releasen

Från version 1.2.1 bär installern, ToolBox.exe och ToolBox.Mcp.exe tidsstämplade Authenticode-signaturer från **Stensiö Media Enterprise AB**. Kontrollera fliken **Digitala signaturer** i filens egenskaper. GitHub Actions installerar paketet på en separat Windows-maskin, kontrollerar alla tre signaturerna och provar den installerade MCP-servern före publicering. Verifieringsresultatet är signerat med Sigstore.

```powershell
Get-AuthenticodeSignature .\ToolBox-Setup-1.2.1.exe
gh attestation verify ToolBox-Setup-1.2.1.exe --repo StensioMedia/ToolBox-MCP --predicate-type https://github.com/StensioMedia/ToolBox-MCP/attestations/authenticode/v1
```

Utgivaren bygger med `./installer/build.ps1 -SigningMetadata FIL` på en dator med Azure Artifact Signing-klienten, Windows SDK och behörighet till certifikatprofilen. Ladda upp installern till ett releaseutkast för versionstaggen och kör `gh workflow run release.yml --ref vVERSION` för verifiering och publicering.

## Licens

ToolBox-koden är tillgänglig under MIT. Bricolage Grotesque distribueras under SIL Open Font License. Licenser och meddelanden för de medföljande beroendena finns i `licenses` samt `src/ToolBox/Fonts/OFL.txt`.
