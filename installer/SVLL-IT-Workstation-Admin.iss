; =========================================================================
; Shree Vasu Logistics Limited - IT Workstation ADMIN EDITION Setup Script
; Target: SVLL IT Workstation (Admin Edition v8.4)
; Developed by: Kunal Turkar
; =========================================================================

#define MyAppName "SVLL IT Workstation (Admin Edition)"
#define MyAppVersion "1.6.3"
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
OutputBaseFilename=SVLL-IT-Workstation-Admin-v1.6.3-Setup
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

procedure TryUninstallLegacyAdminKey(RootKey: Integer; SubKeyPath: String);
var
  UninstCmd, UninstExe, InstallLoc, LowerLoc: String;
begin
  InstallLoc := '';
  RegQueryStringValue(RootKey, SubKeyPath, 'InstallLocation', InstallLoc);
  LowerLoc := Lowercase(InstallLoc);

  // Protect standalone User Edition folder unless legacy Admin binaries exist there
  if (Pos('itworkstation', LowerLoc) > 0) and (Pos('itworkstationadmin', LowerLoc) = 0) then
  begin
    if FileExists(AddBackslash(InstallLoc) + 'SVLL-IT-Workstation-User.exe') and
       (not FileExists(AddBackslash(InstallLoc) + 'SVLL-IT-Workstation-Admin.exe')) then
      Exit;
  end;

  UninstCmd := '';
  if not RegQueryStringValue(RootKey, SubKeyPath, 'QuietUninstallString', UninstCmd) then
    RegQueryStringValue(RootKey, SubKeyPath, 'UninstallString', UninstCmd);

  UninstExe := ExtractExeFromCmd(UninstCmd);
  if UninstExe <> '' then
    RunAndWaitUninstaller(UninstExe);

  if (InstallLoc <> '') and (Pos('itworkstation', LowerLoc) > 0) and (Pos('itworkstationadmin', LowerLoc) = 0) then
  begin
    if FileExists(AddBackslash(InstallLoc) + 'SVLL-IT-Workstation-Admin.exe') and
       (not FileExists(AddBackslash(InstallLoc) + 'SVLL-IT-Workstation-User.exe')) then
    begin
      DelTree(InstallLoc, True, True, True);
      RegDeleteKeyIncludingSubkeys(RootKey, SubKeyPath);
    end;
  end;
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

procedure RemovePreviousAdminVersions(AppDir: String);
var
  SubKeys: array[0..2] of String;
  I: Integer;
begin
  SubKeys[0] := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{5E97D4B6-6B22-4CA2-9D0E-C24A5FD029F1}_is1';
  SubKeys[1] := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SVLL IT Workstation (Admin Edition)_is1';
  SubKeys[2] := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SVLL IT Workstation_is1';

  for I := 0 to 2 do
  begin
    TryUninstallLegacyAdminKey(HKLM64, SubKeys[I]);
    TryUninstallLegacyAdminKey(HKLM32, SubKeys[I]);
    TryUninstallLegacyAdminKey(HKCU, SubKeys[I]);
  end;

  RunAndWaitUninstaller(AddBackslash(AppDir) + 'unins000.exe');
  RunAndWaitUninstaller(AddBackslash(AppDir) + 'unins001.exe');

  // Remove stale orphaned binaries and manifests left by earlier versions before writing v1.5.7
  CleanupDirectoryPattern(AppDir, 'unins00*.exe');
  CleanupDirectoryPattern(AppDir, 'unins00*.dat');
  CleanupDirectoryPattern(AppDir, 'SVLL-IT-Workstation*.exe');
  CleanupDirectoryPattern(AppDir, '*.dll');
  CleanupDirectoryPattern(AppDir, '*.deps.json');
  CleanupDirectoryPattern(AppDir, '*.runtimeconfig.json');
  DelTree(AddBackslash(AppDir) + 'tools', True, True, True);
  DelTree(AddBackslash(AppDir) + 'libvlc', True, True, True);

  // Clean legacy 32-bit or v1.0 Admin directories if present
  if DirExists(ExpandConstant('{commonpf32}\ShreeVasuLogistics\ITWorkstationAdmin')) then
    DelTree(ExpandConstant('{commonpf32}\ShreeVasuLogistics\ITWorkstationAdmin'), True, True, True);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  AppDir, SrcExe, SrcExeLower, TempRoot, DownloadsDir: String;
begin
  if CurStep = ssInstall then
  begin
    AppDir := ExpandConstant('{app}');
    Exec('taskkill.exe', '/F /IM "SVLL-IT-Workstation-Admin.exe"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('taskkill.exe', '/F /IM "SVLL-IT-Workstation.exe"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    // Stop background scheduled tasks & services gracefully before replacing files
    Exec('schtasks.exe', '/End /TN "SVLL-NEON-Tray"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/Delete /TN "SVLL-NEON-Tray" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent-Boot"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/Delete /TN "SVLL-MeshAgent-Boot" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/End /TN "SVLL-MeshAgent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('schtasks.exe', '/Delete /TN "SVLL-MeshAgent" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Uninstall older Admin setups and clear stale binaries before laying down v1.5.7
    RemovePreviousAdminVersions(AppDir);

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
    Exec('sc.exe', 'stop "Mesh Agent"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('sc.exe', 'config "Mesh Agent" start= disabled', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

    // Ensure no stale duplicate per-user desktop shortcut overrides the Program Files shortcut
    DeleteFile(ExpandConstant('{userdesktop}\SVLL IT Workstation (Admin Edition).lnk'));
    DeleteFile(ExpandConstant('{userdesktop}\SVLL IT Workstation.lnk'));

    // Clean older downloaded setup EXEs from %TEMP% and user Downloads
    SrcExe := ExpandConstant('{srcexe}');
    SrcExeLower := Lowercase(SrcExe);
    TempRoot := ExtractFileDir(RemoveBackslashUnlessRoot(ExpandConstant('{tmp}')));
    CleanupOlderSetupFilesInDir(TempRoot, SrcExeLower, True);
    if (GetEnv('TEMP') <> '') and (Lowercase(GetEnv('TEMP')) <> Lowercase(TempRoot)) then
      CleanupOlderSetupFilesInDir(GetEnv('TEMP'), SrcExeLower, True);
    DownloadsDir := GetEnv('USERPROFILE') + '\Downloads';
    CleanupOlderSetupFilesInDir(DownloadsDir, SrcExeLower, False);

    // If this setup itself ran out of Temp (e.g. auto-updater), delete it shortly after setup exits
    if (TempRoot <> '') and (Pos(Lowercase(TempRoot), SrcExeLower) = 1) then
      Exec('cmd.exe', '/C ping -n 4 127.0.0.1 >nul & del /F /Q "' + SrcExe + '"', '', SW_HIDE, ewNoWait, ResultCode);
  end;
end;
