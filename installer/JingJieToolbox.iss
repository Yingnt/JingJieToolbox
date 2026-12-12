; 净界工具箱 - Inno Setup 安装脚本
#define MyAppName "净界工具箱"
#define MyAppVersion "1.0.1"
#define MyAppPublisher "JingJie"
#define MyAppExeName "JingJieToolbox.exe"

[Setup]
AppId={{7B3D0A8F-52D1-4F2C-9A77-5E6B0C3D9A11}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\JingJieToolbox
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=JingJieToolbox-Setup-{#MyAppVersion}
SetupIconFile=..\src\JingJie.App\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=yes
RestartApplications=no
MinVersion=10.0
AppMutex=Local\JingJieToolbox.SingleInstance

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务："; Flags: unchecked
Name: "startup"; Description: "开机自动启动（后台防护）"; GroupDescription: "附加任务："; Flags: unchecked

[Files]
Source: "..\dist\portable-publish\JingJieToolbox.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\src\JingJie.App\Assets\app.ico"; DestDir: "{app}\Assets"; Flags: ignoreversion
Source: "..\src\JingJie.App\Assets\logo.png"; DestDir: "{app}\Assets"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion isreadme
Source: "..\使用说明.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "启动 {#MyAppName}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#MyAppExeName}"; Parameters: "--background"; Tasks: startup; Flags: nowait

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "JingJieToolbox"; ValueData: """{app}\{#MyAppExeName}"" --background"; Flags: uninsdeletevalue; Tasks: startup

[UninstallRun]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--cleanup"; Flags: runhidden waituntilterminated; RunOnceId: "JingJieCleanup"

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\JingJieToolbox"

[Code]
function InitializeSetup(): Boolean;
begin
  Result := True;
end;
