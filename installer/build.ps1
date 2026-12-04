# Bygger installern: publicerar ToolBox som fristående program och kompilerar installer\ToolBox.iss med Inno Setup.
# Kör från projektets rot:  powershell -File installer\build.ps1
param([string]$SigningMetadata)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

# Byggtemp ska inte hamna på C:. Gäller bara den här processen, Windows globala TEMP ändras inte.
if (Test-Path 'H:\temp') {
    $env:TEMP = $env:TMP = 'H:\temp\ToolBox-build'
    New-Item -ItemType Directory -Force $env:TEMP | Out-Null
}

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 hittades inte. Installera det med: winget install JRSoftware.InnoSetup' }

# Samma version används för appen, MCP-servern och installern.
$version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Ogiltig version i Directory.Build.props." }
Write-Host "Version $version"

if ($SigningMetadata) {
    $metadata = (Resolve-Path -LiteralPath $SigningMetadata).Path
    $client = (Resolve-Path -LiteralPath "$env:USERPROFILE/artifact-signing/client/bin/x64/Azure.CodeSigning.Dlib.dll").Path
    $tool = Get-ChildItem "${env:ProgramFiles(x86)}/Windows Kits/10/bin/10.*/x64/signtool.exe" |
        Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
    if (!$tool) { throw 'SignTool för Windows x64 saknas.' }
}

function Sign-ReleaseFile([string]$File) {
    & $tool.FullName sign /fd SHA256 /td SHA256 /tr http://timestamp.acs.microsoft.com /dlib $client /dmdf $metadata $File
    if ($LASTEXITCODE) { throw "Signeringen av $File misslyckades." }
    & "$PSScriptRoot/verify-signature.ps1" -File $File
}

Write-Host 'Kör tester...'
dotnet test ToolBox.sln -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Testerna misslyckades, ingen installer byggd.' }

Write-Host 'Publicerar programmet (fristående, så att .NET inte behöver finnas på datorn)...'
dotnet publish src\ToolBox\ToolBox.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none -o build\publish --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Publiceringen misslyckades.' }

dotnet publish src\ToolBox.Mcp\ToolBox.Mcp.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none -o build\mcp --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'MCP-bygget misslyckades.' }

if ($SigningMetadata) {
    Sign-ReleaseFile 'build/publish/ToolBox.exe'
    Sign-ReleaseFile 'build/mcp/ToolBox.Mcp.exe'
}

python tests\Mcp\protocol.py build\mcp\ToolBox.Mcp.exe
if ($LASTEXITCODE -ne 0) { throw 'MCP-protokolltesterna misslyckades.' }

Write-Host 'Bygger installern...'
& $iscc /Q "/DAppVersion=$version" installer\ToolBox.iss
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup misslyckades.' }

if ($SigningMetadata) { Sign-ReleaseFile "installer-out/ToolBox-Setup-$version.exe" }

Get-Item "installer-out\ToolBox-Setup-$version.exe" | ForEach-Object { '{0}  ({1:N1} MB)' -f $_.FullName, ($_.Length / 1MB) }
