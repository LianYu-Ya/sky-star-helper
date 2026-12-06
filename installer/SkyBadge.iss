; 光遇徽章助手安装脚本。先运行 installer\build.ps1 生成 stage，再编译本脚本。

#define AppName "光遇徽章助手"
#define AppVersion "1.1.2"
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
OutputBaseFilename=sky-star-helper-Setup-1.1.2
SetupIconFile=..\src\SkyBadge\Assets\app.ico
UninstallDisplayIcon={app}\SkyBadge.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
ShowLanguageDialog=auto

[Languages]
Name: "chinesesimp"; MessagesFile: "ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
chinesesimp.LaunchApp=启动 {#AppName}
chinesesimp.CreateDesktopIcon=创建桌面快捷方式
chinesesimp.AdditionalIcons=附加图标：
english.LaunchApp=Launch {#AppName}
english.CreateDesktopIcon=Create a desktop shortcut
english.AdditionalIcons=Additional icons:

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#Stage}\*"; DestDir: "{app}"; Excludes: "badges.txt,config.json"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Stage}\badges.txt"; DestDir: "{app}"; Flags: onlyifdoesntexist
Source: "{#Stage}\config.json"; DestDir: "{app}"; Flags: onlyifdoesntexist

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\SkyBadge.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\SkyBadge.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\SkyBadge.exe"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
