; =========================================================================
; Shree Vasu Logistics Limited - IT Workstation USER EDITION Setup Script
; Target: SVLL IT Support Workstation (User Edition v8.4)
; Developed by: Kunal Turkar
; =========================================================================

#define MyAppName "SVLL IT Support Workstation"
#define MyAppVersion "1.6.5"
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
OutputBaseFilename=SVLL-IT-Workstation-User-v1.6.5-Setup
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
Source: "{#PublishUserDir}\tools\*"; DestDir: "{app}\tools"; Excludes: "obscura\*"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "app_logo.ico"; DestDir: "{app}"; DestName: "app_logo.ico"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\app_logo.ico"
Name: "{commondesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\app_logo.ico"; Tasks: desktopicon

[Registry]
Root: HKLM; Subkey: "System\CurrentControlSet\Control\Terminal Server"; ValueType: dword; ValueName: "fDenyTSConnections"; ValueData: "0"; Flags: noerror
Root: HKLM; Subkey: "System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp"; ValueType: dword; ValueName: "UserAuthentication"; ValueData: "0"; Flags: noerror

[Run]
Filename: "{tmp}\dotnet9-desktop-runtime-win-x64.exe"; Parameters: "/install /quiet /norestart"; Flags: runhidden waituntilterminated; Check: NeedsDotNet9()
Filename: "{app}\{#MyAppExeName}"; Parameters: "--install-unattended"; Flags: runhidden nowait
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

function ExtractExeFromCmd(Cmd: String): String;
var
  Trimmed: String;
  P: Integer;
begin
  Result := '';
  Trimmed := Trim(Cmd);
  if Trimmed = '' then Exit;
  if Copy(Trimmed, 1, 1) = '"' then
  begin
    Delete(Trimmed, 1, 1);
    P := Pos('"', Trimmed);
    if P > 0 then
      Result := Copy(Trimmed, 1, P - 1);
  end
  else
  begin
    P := Pos('.exe', Lowercase(Trimmed));
    if P > 0 then
      Result := Copy(Trimmed, 1, P + 3)
    else
      Result := Trimmed;
  end;
end;

procedure RunAndWaitUninstaller(UninstExe: String);
var
  ResultCode: Integer;
begin
  if (UninstExe <> '') and FileExists(UninstExe) then
  begin
    Exec(UninstExe, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(500);
  end;
end;

procedure TryUninstallLegacyUserKey(RootKey: Integer; SubKeyPath: String);
var
  UninstCmd, UninstExe, InstallLoc: String;
begin
  InstallLoc := '';
  RegQueryStringValue(RootKey, SubKeyPath, 'InstallLocation', InstallLoc);
  // Never remove Admin Edition when installing User Edition
  if Pos('itworkstationadmin', Lowercase(InstallLoc)) > 0 then Exit;

  UninstCmd := '';
  if not RegQueryStringValue(RootKey, SubKeyPath, 'QuietUninstallString', UninstCmd) then
    RegQueryStringValue(RootKey, SubKeyPath, 'UninstallString', UninstCmd);

  UninstExe := ExtractExeFromCmd(UninstCmd);
  if (UninstExe <> '') and (Pos('itworkstationadmin', Lowercase(UninstExe)) = 0) then
    RunAndWaitUninstaller(UninstExe);

  RegDeleteKeyIncludingSubkeys(RootKey, SubKeyPath);
end;

procedure CleanupDirectoryPattern(DirPath, Pattern: String);
var
  FindRec: TFindRec;
  FilePath: String;
begin
  if not DirExists(DirPath) then Exit;
  if FindFirst(AddBackslash(DirPath) + Pattern, FindRec) then
  begin
    try
      repeat
        if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) = 0 then
        begin
          FilePath := AddBackslash(DirPath) + FindRec.Name;
          DeleteFile(FilePath);
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

procedure CleanupOlderSetupFilesInDir(DirPath, SrcExeLower: String; IsTempDir: Boolean);
var
  FindRec: TFindRec;
  LowerName, FullPath: String;
begin
  if (DirPath = '') or (not DirExists(DirPath)) then Exit;
  if FindFirst(AddBackslash(DirPath) + 'SVLL-IT-Workstation*Setup*.exe', FindRec) then
  begin
    try
      repeat
        if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) = 0 then
        begin
          FullPath := AddBackslash(DirPath) + FindRec.Name;
          LowerName := Lowercase(FindRec.Name);
          if Lowercase(FullPath) <> SrcExeLower then
          begin
            if IsTempDir or (Pos('-v{#MyAppVersion}-', LowerName) = 0) then
              DeleteFile(FullPath);
          end;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

procedure RemovePreviousUserVersions(AppDir: String);
var
  SubKeys: array[0..3] of String;
  I: Integer;
begin
  SubKeys[0] := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8B31E97C-3944-4DE5-B002-32988DC039F2}_is1';
  SubKeys[1] := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SVLL IT Support Workstation_is1';
  SubKeys[2] := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SVLL IT Workstation_is1';
  SubKeys[3] := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{5E97D4B6-6B22-4CA2-9D0E-C24A5FD029F1}_is1';

  for I := 0 to 3 do
  begin
    TryUninstallLegacyUserKey(HKLM64, SubKeys[I]);
    TryUninstallLegacyUserKey(HKLM32, SubKeys[I]);
    TryUninstallLegacyUserKey(HKCU, SubKeys[I]);
  end;

  RunAndWaitUninstaller(AddBackslash(AppDir) + 'unins000.exe');
  RunAndWaitUninstaller(AddBackslash(AppDir) + 'unins001.exe');

  // Remove stale orphaned binaries and manifests from earlier User versions before writing v1.5.7
  CleanupDirectoryPattern(AppDir, 'unins00*.exe');
  CleanupDirectoryPattern(AppDir, 'unins00*.dat');
  CleanupDirectoryPattern(AppDir, 'SVLL-IT-Workstation*.exe');
  CleanupDirectoryPattern(AppDir, '*.dll');
  CleanupDirectoryPattern(AppDir, '*.deps.json');
  CleanupDirectoryPattern(AppDir, '*.runtimeconfig.json');
  DelTree(AddBackslash(AppDir) + 'tools', True, True, True);
  DelTree(AddBackslash(AppDir) + 'libvlc', True, True, True);

  // Remove legacy 32-bit / old path User installations if present
  if DirExists(ExpandConstant('{commonpf32}\ShreeVasuLogistics\ITWorkstation')) then
    DelTree(ExpandConstant('{commonpf32}\ShreeVasuLogistics\ITWorkstation'), True, True, True);
  if DirExists(ExpandConstant('{commonpf64}\SVLL Workstation')) and
     FileExists(ExpandConstant('{commonpf64}\SVLL Workstation\SVLL-IT-Workstation-User.exe')) then
    DelTree(ExpandConstant('{commonpf64}\SVLL Workstation'), True, True, True);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  AppDir, SrcExe, SrcExeLower, TempRoot, DownloadsDir: String;
begin
  if CurStep = ssInstall then
  begin
    AppDir := ExpandConstant('{app}');
    // Stop and delete legacy background logon/boot scheduled tasks so Startup Apps is respected
    Exec('schtasks.exe', '/End /TN "SVLL-NEON-Tray"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/Delete /TN "SVLL-NEON-Tray" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent-Boot"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/Delete /TN "SVLL-MeshAgent-Boot" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/Delete /TN "SVLL-MeshAgent" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'sdset "NeonAgent" "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'sdset "SvllAgent" "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'sdset "Mesh Agent" "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('taskkill.exe', '/F /IM "SVLL-IT-Workstation-User.exe"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('taskkill.exe', '/F /IM "SVLL-IT-Workstation.exe"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'stop "NeonAgent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'stop "SvllAgent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'stop "Mesh Agent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'stop RustDesk', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Clear legacy Run values so old auto-start entries never re-trigger
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SVLL-IT-Workstation-Agent');
    RegDeleteValue(HKLM, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SVLL-IT-Workstation-Agent');
    RegDeleteValue(HKLM, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SVLL-NEON-Workstation-Agent');

    // Uninstall older setups and remove stale binaries before extracting v1.5.7
    RemovePreviousUserVersions(AppDir);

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
      Exec('icacls.exe', '"C:\Program Files\Mesh Agent" /grant *S-1-5-32-544:(OI)(CI)F /grant *S-1-5-18:(OI)(CI)F /T /C /Q', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec(ExpandConstant('{app}\tools\MeshService64.exe'), '-fullinstall', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('sc.exe', 'config "Mesh Agent" start= auto DisplayName= "Neon Agent Engine"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('sc.exe', 'failure "Mesh Agent" reset= 0 actions= restart/5000/restart/5000/restart/5000', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('netsh.exe', 'advfirewall firewall delete rule name="MeshCentral Agent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('netsh.exe', 'advfirewall firewall add rule name="Neon Agent" dir=in action=allow program="C:\Program Files\Mesh Agent\MeshAgent.exe" enable=yes', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec('sc.exe', 'start "Mesh Agent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    end;

    // Remove any legacy Control Panel uninstall entries or Start Menu uninstallers from earlier installs
    RegDeleteKeyIncludingSubkeys(HKLM, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8B31E97C-3944-4DE5-B002-32988DC039F2}_is1');
    DeleteFile(ExpandConstant('{app}\unins000.exe'));
    DeleteFile(ExpandConstant('{app}\unins000.dat'));
    DeleteFile(ExpandConstant('{group}\Uninstall {#MyAppName}.lnk'));

    // Re-ensure logon scheduled tasks stay deleted after post-install steps
    Exec('schtasks.exe', '/Delete /TN "SVLL-NEON-Tray" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/Delete /TN "SVLL-MeshAgent" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/Delete /TN "SVLL-MeshAgent-Boot" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Enable RDP & AegisMesh in Windows Firewall silently
    Exec('netsh.exe', 'advfirewall firewall set rule group="remote desktop" new enable=Yes', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL_RDP_3389_In" dir=in action=allow protocol=TCP localport=3389 enable=yes', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL_Mesh_5055_In" dir=in action=allow protocol=TCP localport=5055 enable=yes', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL_TurboShare_5056_In" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL Turbo File Share (TCP-In 5056)" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('netsh.exe', 'advfirewall firewall add rule name="SVLL IT Workstation App" dir=in action=allow program="' + ExpandConstant('{app}\{#MyAppExeName}') + '" enable=yes profile=any', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'config TermService start= auto', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'start TermService', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Remove older downloaded setup EXEs from %TEMP% and user Downloads
    SrcExe := ExpandConstant('{srcexe}');
    SrcExeLower := Lowercase(SrcExe);
    TempRoot := ExtractFileDir(RemoveBackslashUnlessRoot(ExpandConstant('{tmp}')));
    CleanupOlderSetupFilesInDir(TempRoot, SrcExeLower, True);
    if (GetEnv('TEMP') <> '') and (Lowercase(GetEnv('TEMP')) <> Lowercase(TempRoot)) then
      CleanupOlderSetupFilesInDir(GetEnv('TEMP'), SrcExeLower, True);
    DownloadsDir := GetEnv('USERPROFILE') + '\Downloads';
    CleanupOlderSetupFilesInDir(DownloadsDir, SrcExeLower, False);

    if (TempRoot <> '') and (Pos(Lowercase(TempRoot), SrcExeLower) = 1) then
      Exec('cmd.exe', '/C ping -n 4 127.0.0.1 >nul & del /F /Q "' + SrcExe + '"', '', SW_HIDE, ewNoWait, ResultCode);
  end;
end;
