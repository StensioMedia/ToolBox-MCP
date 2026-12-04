; Inno Setup-skript för ToolBox. Bygg med installer\build.ps1 (publicerar programmet och kompilerar den här filen).

#define AppName "ToolBox"
; build.ps1 hämtar versionen från Directory.Build.props.
#ifndef AppVersion
  #error AppVersion saknas. Bygg med installer\build.ps1.
#endif
#define AppPublisher "Stensio Media"
#define AppExe "ToolBox.exe"
#define AppRunKey "Software\Microsoft\Windows\CurrentVersion\Run"

[Setup]
; Fast GUID så att nya versioner uppdaterar den gamla i stället för att installeras bredvid
AppId={{6F1B2C3A-7E4D-4B8A-9C5E-2D0F1A3B4C5D}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL=https://github.com/StensioMedia/ToolBox-MCP
AppSupportURL=https://github.com/StensioMedia/ToolBox-MCP/issues
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Installeras för den som kör installern, utan administratörsrättigheter. Dialogen låter en välja för alla användare.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\installer-out
OutputBaseFilename=ToolBox-Setup-{#AppVersion}
SetupIconFile=..\src\ToolBox\Assets\ToolBox.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Stänger programmet om det körs, så att filerna kan bytas ut
AppMutex=Local\ToolBox.Single
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "swedish"; MessagesFile: "compiler:Languages\Swedish.isl"

[CustomMessages]
english.StartToolBox=Start ToolBox now
swedish.StartToolBox=Starta ToolBox nu

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\build\publish\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\mcp\ToolBox.Mcp.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "..\src\ToolBox\Fonts\OFL.txt"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:StartToolBox}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Stäng programmet innan filerna tas bort
Filename: "{sys}\taskkill.exe"; Parameters: "/im {#AppExe} /f"; Flags: runhidden; RunOnceId: "StopToolBox"

[Code]
// Dina script och inställningar ligger kvar i %AppData%\ToolBox när du avinstallerar.
// Autostart-raden tas bort, så att Windows inte försöker starta ett program som inte finns.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKCU, '{#AppRunKey}', '{#AppName}');
end;
