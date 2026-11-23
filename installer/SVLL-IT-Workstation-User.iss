; =========================================================================
; Shree Vasu Logistics Limited - IT Workstation USER EDITION Setup Script
; Target: SVLL IT Support Workstation (User Edition v8.4)
; Developed by: Kunal Turkar
; =========================================================================

#define MyAppName "SVLL IT Support Workstation"
#define MyAppVersion "1.4"
#define MyAppPublisher "Shree Vasu Logistics Limited"
#define MyAppURL "https://svll.in"
#define MyAppExeName "SVLL-IT-Workstation-User.exe"

[Setup]
AppId={{8B31E97C-3944-4DE5-B002-32988DC039F2}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\ShreeVasuLogistics\ITWorkstation
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=..\release
OutputBaseFilename=SVLL-IT-Workstation-User-v1.4-Setup
SetupIconFile=app_logo.ico
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=classic
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=commandline
SetupLogging=yes
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "svll_cert.cer"; DestDir: "{tmp}"; Flags: ignoreversion dontcopy
Source: "dotnet9-desktop-runtime-win-x64.exe"; DestDir: "{tmp}"; Flags: ignoreversion deleteafterinstall
Source: "..\publish-user\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish-user\libvlc\win-x64\*"; DestDir: "{app}\libvlc\win-x64"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\publish-user\tools\*"; DestDir: "{app}\tools"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "app_logo.ico"; DestDir: "{app}"; DestName: "app_logo.ico"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\app_logo.ico"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{commondesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\app_logo.ico"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\app_logo.ico"

[Registry]
Root: HKLM; Subkey: "System\CurrentControlSet\Control\Terminal Server"; ValueType: dword; ValueName: "fDenyTSConnections"; ValueData: "0"; Flags: noerror
Root: HKLM; Subkey: "System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp"; ValueType: dword; ValueName: "UserAuthentication"; ValueData: "0"; Flags: noerror

[Run]
Filename: "{tmp}\dotnet9-desktop-runtime-win-x64.exe"; Parameters: "/install /quiet /norestart"; Flags: runhidden waituntilterminated; Check: NeedsDotNet9()
Filename: "{app}\{#MyAppExeName}"; Parameters: "--install-unattended"; Flags: runhidden waituntilterminated
Filename: "schtasks.exe"; Parameters: "/Run /TN ""SVLL-MeshAgent-Boot"""; Flags: runhidden
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
function NeedsDotNet9(): Boolean;
var
  FindRec: TFindRec;
begin
  // Check if .NET 9 Desktop runtime is already present
  if FindFirst('C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App\9.*', FindRec) or
     FindFirst(ExpandConstant('{commonpf}\dotnet\shared\Microsoft.WindowsDesktop.App\9.*'), FindRec) then
  begin
    FindClose(FindRec);
    Result := False;
    Exit;
  end;
  Result := True;
end;

function InitializeSetup(): Boolean;
var
  ResultCode: Integer;
begin
  // Kill any older version and stop background scheduled tasks before upgrading
  Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent-Boot"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /T /IM SVLL-IT-Workstation-User.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /T /IM SVLL-IT-Workstation.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /T /IM rustdesk.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('net.exe', 'stop RustDesk', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(500);

  // Pre-emptively register Windows Defender process exclusions before files are unpacked
  Exec('powershell.exe', '-ExecutionPolicy Bypass -WindowStyle Hidden -Command "Add-MpPreference -ExclusionProcess ''MeshAgent.exe'', ''MeshService64.exe'', ''SVLL-IT-Workstation-User.exe'', ''SVLL-IT-Workstation-Admin.exe'' -ErrorAction SilentlyContinue"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

  Result := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssInstall then
  begin
    // Install Corporate Code-Signing Certificate into Root & TrustedPublisher stores for Smart App Control trust
    ExtractTemporaryFile('svll_cert.cer');
    Exec('certutil.exe', '-addstore -f "Root" "' + ExpandConstant('{tmp}\svll_cert.cer') + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('certutil.exe', '-addstore -f "TrustedPublisher" "' + ExpandConstant('{tmp}\svll_cert.cer') + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Re-assert exclusions right as installation directory is created
    Exec('powershell.exe', '-ExecutionPolicy Bypass -WindowStyle Hidden -Command "Add-MpPreference -ExclusionPath ''' + ExpandConstant('{app}') + ''', ''C:\Program Files\Mesh Agent'' -ErrorAction SilentlyContinue; Add-MpPreference -ExclusionProcess ''MeshAgent.exe'', ''MeshService64.exe'', ''' + ExpandConstant('{#MyAppExeName}') + ''' -ErrorAction SilentlyContinue"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;

  if CurStep = ssPostInstall then
  begin
    // 0. Finalize Windows Defender exclusions
    Exec('powershell.exe', '-ExecutionPolicy Bypass -WindowStyle Hidden -Command "Add-MpPreference -ExclusionPath ''' + ExpandConstant('{app}') + ''', ''C:\Program Files\Mesh Agent'' -ErrorAction SilentlyContinue; Add-MpPreference -ExclusionProcess ''MeshAgent.exe'', ''MeshService64.exe'', ''' + ExpandConstant('{#MyAppExeName}') + ''' -ErrorAction SilentlyContinue"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // 1. Auto-install and start MeshCentral Agent Windows Service silently under SYSTEM
    if FileExists(ExpandConstant('{app}\tools\MeshService64.exe')) then
    begin
      Exec(ExpandConstant('{app}\tools\MeshService64.exe'), '-fullinstall', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('sc.exe', 'failure "Mesh Agent" reset= 0 actions= restart/5000/restart/5000/restart/5000', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('netsh.exe', 'advfirewall firewall add rule name="MeshCentral Agent" dir=in action=allow program="C:\Program Files\Mesh Agent\MeshAgent.exe" enable=yes', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('net.exe', 'start "Mesh Agent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    end;

    // Enable RDP & AegisMesh in Windows Firewall silently
    Exec('netsh.exe', 'advfirewall firewall set rule group="remote desktop" new enable=Yes', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL_RDP_3389_In" dir=in action=allow protocol=TCP localport=3389 enable=yes', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL_Mesh_5055_In" dir=in action=allow protocol=TCP localport=5055 enable=yes', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL_TurboShare_5056_In" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL Turbo File Share (TCP-In 5056)" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL IT Workstation App" dir=in action=allow program="' + ExpandConstant('{app}\{#MyAppExeName}') + '" enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'config TermService start= auto', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('net.exe', 'start TermService', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;
