; Zapret × VPN - Inno Setup 6 installer script

#define MyAppName "Zapret × VPN"
#define MyAppVersion "2.1.0"
#define MyAppPublisher "ZapretHappTray"
#define MyAppExeName "ZapretHappTray.exe"
#define MyAppTaskName "ZapretHappTray"

[Setup]
AppId={{718DE344-C713-4A68-A71C-83CF7810B427}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
VersionInfoVersion={#MyAppVersion}.0
VersionInfoDescription={#MyAppName} Setup
VersionInfoProductName={#MyAppName}
DefaultDirName={autopf}\ZapretHappTray
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\release
OutputBaseFilename=ZapretHappTray-Setup-{#MyAppVersion}
SetupIconFile=..\src\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern dynamic
MinVersion=10.0
SetupLogging=yes
CloseApplications=no

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\dist\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

Source: "..\dist\AppSwitch.exe"; DestDir: "{app}"; Flags: ignoreversion restartreplace
Source: "..\dist\VpnBridge21.exe"; DestDir: "{app}"; Flags: ignoreversion restartreplace
Source: "..\bridge\native.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\extension\*"; DestDir: "{app}\extension"; Flags: ignoreversion

[Registry]
Root: HKLM; Subkey: "SOFTWARE\Google\Chrome\NativeMessagingHosts\org.zapret.vpnswitch"; ValueType: string; ValueData: "{app}\native.json"; Flags: uninsdeletekey
Root: HKLM; Subkey: "SOFTWARE\Microsoft\Edge\NativeMessagingHosts\org.zapret.vpnswitch"; ValueType: string; ValueData: "{app}\native.json"; Flags: uninsdeletekey
Root: HKLM; Subkey: "SOFTWARE\Chromium\NativeMessagingHosts\org.zapret.vpnswitch"; ValueType: string; ValueData: "{app}\native.json"; Flags: uninsdeletekey

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[InstallDelete]
Type: files; Name: "{autodesktop}\Zapret × Happ.lnk"
Type: files; Name: "{autoprograms}\Zapret × Happ.lnk"

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssInstall then
  begin
    { Let Windows handle an in-use browser helper on restart. }
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM {#MyAppExeName} /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM {#MyAppExeName} /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN ZapretHappTray-ApplyMode /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN {#MyAppTaskName} /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;
