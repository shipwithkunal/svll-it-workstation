; =========================================================================
; Shree Vasu Logistics Limited - IT Workstation USER EDITION Setup Script
; Target: SVLL IT Support Workstation (User Edition v8.4)
; Developed by: Kunal Turkar
; =========================================================================

#define MyAppName "SVLL IT Support Workstation"
#define MyAppVersion "1.5.5"
#define MyAppPublisher "Shree Vasu Logistics Limited"
#define MyAppURL "https://svll.in"
#define MyAppExeName "SVLL-IT-Workstation-User.exe"
#ifndef PublishUserDir
#define PublishUserDir "..\publish-user"
#endif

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
OutputBaseFilename=SVLL-IT-Workstation-User-v1.5.5-Setup
SetupIconFile=app_logo.ico
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=classic
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=commandline
Uninstallable=no
CreateUninstallRegKey=no
SetupLogging=yes
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
CloseApplicationsFilter=*.exe
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "svll_cert.cer"; DestDir: "{tmp}"; Flags: ignoreversion dontcopy
Source: "dotnet9-desktop-runtime-win-x64.exe"; DestDir: "{tmp}"; Flags: ignoreversion deleteafterinstall
Source: "{#PublishUserDir}\*"; DestDir: "{app}"; Excludes: "*.pdb,tools\*,libvlc\*"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PublishUserDir}\libvlc\win-x64\*"; DestDir: "{app}\libvlc\win-x64"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PublishUserDir}\tools\*"; DestDir: "{app}\tools"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "app_logo.ico"; DestDir: "{app}"; DestName: "app_logo.ico"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\app_logo.ico"
Name: "{commondesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\app_logo.ico"; Tasks: desktopicon

[Registry]
Root: HKLM; Subkey: "System\CurrentControlSet\Control\Terminal Server"; ValueType: dword; ValueName: "fDenyTSConnections"; ValueData: "0"; Flags: noerror
Root: HKLM; Subkey: "System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp"; ValueType: dword; ValueName: "UserAuthentication"; ValueData: "0"; Flags: noerror

[Run]
Filename: "{tmp}\dotnet9-desktop-runtime-win-x64.exe"; Parameters: "/install /quiet /norestart"; Flags: runhidden waituntilterminated; Check: NeedsDotNet9()
Filename: "{app}\{#MyAppExeName}"; Parameters: "--install-unattended"; Flags: runhidden waituntilterminated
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
begin
  // Running instances are closed cleanly by Windows Restart Manager (CloseApplications=yes)
  // to avoid aggressive process-termination / AV behavioral triggers.
  Result := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssInstall then
  begin
    // Stop background scheduled tasks & services gracefully before replacing files
    Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent-Boot"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('net.exe', 'stop "SvllAgent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('net.exe', 'stop "Mesh Agent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('net.exe', 'stop RustDesk', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Install Corporate Code-Signing Certificate into Root & TrustedPublisher stores for Smart App Control & AV trust
    ExtractTemporaryFile('svll_cert.cer');
    Exec('certutil.exe', '-addstore -f "Root" "' + ExpandConstant('{tmp}\svll_cert.cer') + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('certutil.exe', '-addstore -f "TrustedPublisher" "' + ExpandConstant('{tmp}\svll_cert.cer') + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;

  if CurStep = ssPostInstall then
  begin
    // 1. Auto-install and start MeshCentral Agent Windows Service silently under SYSTEM
    if FileExists(ExpandConstant('{app}\tools\MeshService64.exe')) then
    begin
      Exec(ExpandConstant('{app}\tools\MeshService64.exe'), '-fullinstall', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('sc.exe', 'config "Mesh Agent" start= auto', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('sc.exe', 'failure "Mesh Agent" reset= 0 actions= restart/5000/restart/5000/restart/5000', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('netsh.exe', 'advfirewall firewall add rule name="MeshCentral Agent" dir=in action=allow program="C:\Program Files\Mesh Agent\MeshAgent.exe" enable=yes', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('net.exe', 'start "Mesh Agent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    end;

    // Remove any legacy Control Panel uninstall entries or Start Menu uninstallers from earlier installs
    RegDeleteKeyIncludingSubkeys(HKLM, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8B31E97C-3944-4DE5-B002-32988DC039F2}_is1');
    DeleteFile(ExpandConstant('{app}\unins000.exe'));
    DeleteFile(ExpandConstant('{app}\unins000.dat'));
    DeleteFile(ExpandConstant('{group}\Uninstall {#MyAppName}.lnk'));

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
