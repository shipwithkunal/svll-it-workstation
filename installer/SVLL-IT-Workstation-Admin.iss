; =========================================================================
; Shree Vasu Logistics Limited - IT Workstation ADMIN EDITION Setup Script
; Target: SVLL IT Workstation (Admin Edition v8.4)
; Developed by: Kunal Turkar
; =========================================================================

#define MyAppName "SVLL IT Workstation (Admin Edition)"
#define MyAppVersion "1.5.5"
#define MyAppPublisher "Shree Vasu Logistics Limited"
#define MyAppURL "https://svll.in"
#define MyAppExeName "SVLL-IT-Workstation-Admin.exe"

[Setup]
AppId={{5E97D4B6-6B22-4CA2-9D0E-C24A5FD029F1}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\ShreeVasuLogistics\ITWorkstationAdmin
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=..\release
OutputBaseFilename=SVLL-IT-Workstation-Admin-v1.5.5-Setup
SetupIconFile=app_logo.ico
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=classic
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=commandline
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
Source: "..\publish-admin\*"; DestDir: "{app}"; Excludes: "*.pdb,tools\*,libvlc\*"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\publish-admin\libvlc\win-x64\*"; DestDir: "{app}\libvlc\win-x64"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\publish-admin\tools\*"; DestDir: "{app}\tools"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "app_logo.ico"; DestDir: "{app}"; DestName: "app_logo.ico"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\app_logo.ico"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{commondesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\app_logo.ico"; Tasks: desktopicon

[Run]
Filename: "{tmp}\dotnet9-desktop-runtime-win-x64.exe"; Parameters: "/install /quiet /norestart"; Flags: runhidden waituntilterminated; Check: NeedsDotNet9()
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
    // Stop background scheduled tasks gracefully before replacing files
    Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent-Boot"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Install Corporate Code-Signing Certificate into Root & TrustedPublisher stores for Smart App Control & AV trust
    ExtractTemporaryFile('svll_cert.cer');
    Exec('certutil.exe', '-addstore -f "Root" "' + ExpandConstant('{tmp}\svll_cert.cer') + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('certutil.exe', '-addstore -f "TrustedPublisher" "' + ExpandConstant('{tmp}\svll_cert.cer') + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;

  if CurStep = ssPostInstall then
  begin
    // Auto-configure Windows Firewall for Turbo LAN File Share (Port 5056) & Mesh Listener (Port 5055) & Application Executable
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL_TurboShare_5056_In" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL Turbo File Share (TCP-In 5056)" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL Mesh Listener (TCP-In 5055)" dir=in action=allow protocol=TCP localport=5055 enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL IT Workstation App" dir=in action=allow program="' + ExpandConstant('{app}\{#MyAppExeName}') + '" enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Security policy: prevent remote takeover of Admin workstations via Mesh Agent
    Exec('net.exe', 'stop "Mesh Agent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'config "Mesh Agent" start= disabled', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Ensure no stale duplicate per-user desktop shortcut overrides the Program Files shortcut
    DeleteFile(ExpandConstant('{userdesktop}\SVLL IT Workstation (Admin Edition).lnk'));
    DeleteFile(ExpandConstant('{userdesktop}\SVLL IT Workstation.lnk'));
  end;
end;
