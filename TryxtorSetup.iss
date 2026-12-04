#define MyAppName "Tryxtor"
#define MyAppVersion "1.6.2"
#define MyAppPublisher "Tryxtor"
#define MyAppExeName "Tryxtor.exe"

[Setup]
AppId={{25A59C34-1364-4F35-97C3-4F122A3CCCE9}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\Tryxtor
DefaultGroupName=Tryxtor
DisableProgramGroupPage=yes
MinVersion=10.0.22000
Uninstallable=yes
CreateUninstallRegKey=yes
UninstallDisplayName=Tryxtor
UninstallDisplayIcon={app}\Tryxtor.exe
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoVersion=1.6.2.0
OutputDir=installer-output
OutputBaseFilename=TryxtorSetup-1.6.2-x64
SetupLogging=yes
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=lowest
CloseApplications=yes
RestartApplications=no
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
SetupIconFile=Tryxtor.ico
ChangesAssociations=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
; The publish folder currently contains local WebView2 profile folders from development runs.
; Exclude them so browser data is never shipped or installed into Program Files.
Source: "publish\*"; DestDir: "{app}"; Excludes: "\Tryxtor.exe.WebView2\*,\WpfApp1.exe.WebView2\*"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\Tryxtor"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\Tryxtor"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; Registers Tryxtor as a web browser for the current user, so it shows up in
; Windows Settings > Apps > Default apps. (Windows does not let an installer pick the
; default itself; the user chooses it there. See the [Run] entry at the bottom.)
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor"; ValueType: string; ValueName: ""; ValueData: "Tryxtor"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"""
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "Tryxtor"
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Tryxtor web browser"
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities"; ValueType: string; ValueName: "ApplicationIcon"; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities\URLAssociations"; ValueType: string; ValueName: "http"; ValueData: "TryxtorURL"
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities\URLAssociations"; ValueType: string; ValueName: "https"; ValueData: "TryxtorURL"
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities\FileAssociations"; ValueType: string; ValueName: ".htm"; ValueData: "TryxtorHTML"
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities\FileAssociations"; ValueType: string; ValueName: ".html"; ValueData: "TryxtorHTML"
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities\FileAssociations"; ValueType: string; ValueName: ".xhtml"; ValueData: "TryxtorHTML"
Root: HKCU; Subkey: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities\StartMenu"; ValueType: string; ValueName: "StartMenuInternet"; ValueData: "Tryxtor"
Root: HKCU; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "Tryxtor"; ValueData: "Software\Clients\StartMenuInternet\Tryxtor\Capabilities"; Flags: uninsdeletevalue

; What Windows runs when a web link is opened.
Root: HKCU; Subkey: "Software\Classes\TryxtorURL"; ValueType: string; ValueName: ""; ValueData: "Tryxtor URL"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\TryxtorURL"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\TryxtorURL\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCU; Subkey: "Software\Classes\TryxtorURL\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""

; What Windows runs when a .htm / .html file is opened.
Root: HKCU; Subkey: "Software\Classes\TryxtorHTML"; ValueType: string; ValueName: ""; ValueData: "Tryxtor HTML Document"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\TryxtorHTML\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCU; Subkey: "Software\Classes\TryxtorHTML\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\.htm\OpenWithProgids"; ValueType: string; ValueName: "TryxtorHTML"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.html\OpenWithProgids"; ValueType: string; ValueName: "TryxtorHTML"; ValueData: ""; Flags: uninsdeletevalue

[Run]
; Optional last page of the installer: jumps straight to Tryxtor's page in Default apps.
Filename: "ms-settings:defaultapps?registeredAppUser=Tryxtor"; Description: "Choose Tryxtor as the default browser in Windows settings"; Flags: postinstall shellexec skipifsilent unchecked

[Code]
const
  WebView2RuntimeClientId = '{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  WebView2RuntimeDownloadUrl = 'https://go.microsoft.com/fwlink/p/?LinkId=2124701';
  WebView2RuntimeInstallerName = 'MicrosoftEdgeWebView2RuntimeInstallerX64.exe';

var
  WebView2DownloadPage: TDownloadWizardPage;

function HasValidRuntimeVersion(const RootKey: Integer; const SubKey: String): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(RootKey, SubKey, 'pv', Version);
  if Result then
    Result := (Version <> '') and (Version <> '0.0.0.0');
end;

function IsWebView2RuntimeInstalled: Boolean;
var
  ClientKey: String;
begin
  ClientKey := 'SOFTWARE\Microsoft\EdgeUpdate\Clients\' + WebView2RuntimeClientId;
  Result :=
    HasValidRuntimeVersion(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\' + WebView2RuntimeClientId) or
    HasValidRuntimeVersion(HKLM, ClientKey) or
    HasValidRuntimeVersion(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\' + WebView2RuntimeClientId) or
    HasValidRuntimeVersion(HKCU, 'Software\WOW6432Node\Microsoft\EdgeUpdate\Clients\' + WebView2RuntimeClientId);
end;

function AskToContinueWithoutRuntime(const FailureDetails: String): Boolean;
begin
  Result := MsgBox(
    'Tryxtor could not install the Microsoft Edge WebView2 Evergreen Runtime.' + #13#10 + #13#10 +
    FailureDetails + #13#10 + #13#10 +
    'You can continue installing Tryxtor, but web pages may not work until the Runtime is installed. ' +
    'You can download it later from:' + #13#10 + WebView2RuntimeDownloadUrl + #13#10 + #13#10 +
    'Continue installing Tryxtor anyway?',
    mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  InstallerPath: String;
  RuntimeFailure: String;
  ResultCode: Integer;
begin
  Result := '';
  if IsWebView2RuntimeInstalled then
    Exit;

  InstallerPath := ExpandConstant('{tmp}\' + WebView2RuntimeInstallerName);
  RuntimeFailure := '';

  WebView2DownloadPage.Clear;
  WebView2DownloadPage.Add(WebView2RuntimeDownloadUrl, WebView2RuntimeInstallerName, '');
  WebView2DownloadPage.Show;
  try
    try
      WebView2DownloadPage.Download;
    except
      RuntimeFailure := 'The download failed: ' + GetExceptionMessage;
    end;
  finally
    WebView2DownloadPage.Hide;
  end;

  if (RuntimeFailure = '') and not FileExists(InstallerPath) then
    RuntimeFailure := 'The Microsoft installer was not downloaded.';

  if RuntimeFailure = '' then
  begin
    if not Exec(InstallerPath, '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      RuntimeFailure := 'Windows could not start the Microsoft Runtime installer.'
    else if (ResultCode = 3010) or (ResultCode = 1641) then
    begin
      { 3010 means a restart is required; 1641 means one was initiated. Continue setup either way. }
      NeedsRestart := True;
      DeleteFile(InstallerPath);
      Exit;
    end
    else if ResultCode <> 0 then
      RuntimeFailure := 'The Microsoft Runtime installer returned exit code ' + IntToStr(ResultCode) + '.'
    else if not IsWebView2RuntimeInstalled then
      RuntimeFailure := 'The Microsoft installer finished, but Windows does not yet report the Runtime as installed.';
  end;

  DeleteFile(InstallerPath);

  if RuntimeFailure <> '' then
  begin
    if WizardSilent or not AskToContinueWithoutRuntime(RuntimeFailure) then
      Result := 'Tryxtor setup was canceled because the WebView2 Runtime could not be installed.';
  end;
end;

procedure InitializeWizard;
begin
  WebView2DownloadPage := CreateDownloadPage(
    'Microsoft Edge WebView2 Runtime',
    'The WebView2 Evergreen Runtime is required by Tryxtor. Downloading the official Microsoft x64 standalone installer...',
    nil);
  WebView2DownloadPage.ShowBaseNameInsteadOfUrl := True;
end;
