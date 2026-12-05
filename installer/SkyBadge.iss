; 光遇徽章助手安装脚本。先运行 installer\build.ps1 生成 stage，再编译本脚本。

#define AppName "光遇徽章助手"
#define AppVersion "1.0.0"
#define AppPublisher "光遇徽章助手"
#define Stage "..\installer\stage"

[Setup]
AppId={{8B5E2A1C-6F44-4D1A-9C3E-7A0B6E2D91F4}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=..\installer\output
OutputBaseFilename=SkyBadge-Setup-1.0.0
SetupIconFile=..\src\SkyBadge\Assets\app.ico
UninstallDisplayIcon={app}\SkyBadge.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
en.LaunchApp=Launch {#AppName}
en.CreateDesktopIcon=Create a desktop shortcut

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "Additional icons:"; Flags: unchecked

[Files]
Source: "{#Stage}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\SkyBadge.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\SkyBadge.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\SkyBadge.exe"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
