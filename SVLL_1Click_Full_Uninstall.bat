@echo off
setlocal EnableExtensions EnableDelayedExpansion
title SVLL IT Workstation & Mesh Agent - 1-Click Full Uninstaller
color 0C

:: ============================================================================
:: SVLL IT Support Workstation & Mesh Agent - Standalone 1-Click Uninstaller
:: Removes:
::   - SVLL IT Support Workstation (User Edition & Admin Edition)
::   - SvllAgent Windows Service & Scheduled Tasks
::   - Mesh Agent Windows Service, Driver/Exe & Registry Keys
::   - Restrictive NTFS/Service Lockouts, Firewall Rules & Shortcuts
:: Does NOT remove central server services (SvllRelay / MeshCentral Server).
:: ============================================================================

:: 1. Self-elevate to Administrator (true 1-click on double-click)
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Requesting Administrator privileges...
    set "__SELF=%~f0"
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath $env:__SELF -Verb RunAs"
    exit /b 0
)

cls
echo ============================================================================
echo   SVLL IT Support Workstation ^& Mesh Agent - 1-Click Full Uninstaller
echo ============================================================================
echo.
echo Stopping and removing SVLL Workstation (User/Admin) and Mesh Agent...
echo Central servers (SvllRelay / MeshCentral Server) will NOT be touched.
echo.

set "REBOOT_NEEDED=0"

:: ----------------------------------------------------------------------------
:: Step 1: Kill running SVLL & Mesh Agent processes
:: ----------------------------------------------------------------------------
echo [1/8] Stopping running processes...
for %%P in (
    "SVLL-IT-Workstation-User.exe"
    "SVLL-IT-Workstation-Admin.exe"
    "MeshAgent.exe"
    "MeshService64.exe"
) do (
    taskkill /F /IM %%~P /T >nul 2>&1
)

:: ----------------------------------------------------------------------------
:: Step 2: Remove Scheduled Tasks
:: ----------------------------------------------------------------------------
echo [2/8] Removing scheduled tasks...
schtasks /Delete /TN "SVLL-MeshAgent" /F >nul 2>&1
schtasks /Delete /TN "SVLL-MeshAgent-Boot" /F >nul 2>&1

:: ----------------------------------------------------------------------------
:: Step 3: Run Mesh Agent native uninstaller (if present)
:: ----------------------------------------------------------------------------
echo [3/8] Running Mesh Agent built-in uninstaller if present...
if exist "%ProgramFiles%\Mesh Agent\MeshAgent.exe" (
    "%ProgramFiles%\Mesh Agent\MeshAgent.exe" -fulluninstall >nul 2>&1
)
if exist "%ProgramFiles(x86)%\Mesh Agent\MeshAgent.exe" (
    "%ProgramFiles(x86)%\Mesh Agent\MeshAgent.exe" -fulluninstall >nul 2>&1
)
:: Kill again in case service respawned briefly during uninstall
taskkill /F /IM "MeshAgent.exe" /T >nul 2>&1
taskkill /F /IM "MeshService64.exe" /T >nul 2>&1

:: ----------------------------------------------------------------------------
:: Step 4: Stop and Delete Windows Services (with locked-DACL registry fallback)
:: ----------------------------------------------------------------------------
echo [4/8] Stopping and deleting Windows services (SvllAgent, Mesh Agent)...
for %%S in ("SvllAgent" "Mesh Agent") do (
    sc.exe query "%%~S" >nul 2>&1
    if !errorlevel! equ 0 (
        sc.exe config "%%~S" start= disabled >nul 2>&1
        net stop "%%~S" /y >nul 2>&1
        sc.exe stop "%%~S" >nul 2>&1
        timeout /t 2 /nobreak >nul
        sc.exe delete "%%~S" >nul 2>&1
        if !errorlevel! neq 0 (
            echo   - Service "%%~S" was tamper-locked; removing service registry key...
            reg delete "HKLM\SYSTEM\CurrentControlSet\Services\%%~S" /f >nul 2>&1
            set "REBOOT_NEEDED=1"
        )
    ) else (
        reg delete "HKLM\SYSTEM\CurrentControlSet\Services\%%~S" /f >nul 2>&1
    )
)

:: ----------------------------------------------------------------------------
:: Step 5: Run Inno Setup Silent Uninstallers (if present)
:: ----------------------------------------------------------------------------
echo [5/8] Running application uninstallers if present...
for %%U in (
    "%ProgramFiles%\ShreeVasuLogistics\ITWorkstation\unins000.exe"
    "%ProgramFiles%\ShreeVasuLogistics\ITWorkstationAdmin\unins000.exe"
    "%ProgramFiles(x86)%\ShreeVasuLogistics\ITWorkstation\unins000.exe"
    "%ProgramFiles(x86)%\ShreeVasuLogistics\ITWorkstationAdmin\unins000.exe"
) do (
    if exist "%%~U" (
        "%%~U" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART >nul 2>&1
    )
)

:: Ensure no residual processes hold folder locks
taskkill /F /IM "SVLL-IT-Workstation-User.exe" /T >nul 2>&1
taskkill /F /IM "SVLL-IT-Workstation-Admin.exe" /T >nul 2>&1
taskkill /F /IM "MeshAgent.exe" /T >nul 2>&1
taskkill /F /IM "MeshService64.exe" /T >nul 2>&1

:: ----------------------------------------------------------------------------
:: Step 6: Reset Restrictive NTFS Permissions & Delete Program/Data Folders
:: ----------------------------------------------------------------------------
echo [6/8] Resetting folder permissions and removing installation directories...
for %%D in (
    "%ProgramFiles%\ShreeVasuLogistics"
    "%ProgramFiles(x86)%\ShreeVasuLogistics"
    "%ProgramFiles%\Mesh Agent"
    "%ProgramFiles(x86)%\Mesh Agent"
    "%ProgramData%\SVLL-IT-Workstation"
    "%AppData%\SVLL_IT_Workstation"
    "%LocalAppData%\SVLL_IT_Workstation"
) do (
    if exist "%%~D" (
        takeown /F "%%~D" /A /R /D Y >nul 2>&1
        icacls "%%~D" /reset /T /C /Q >nul 2>&1
        rmdir /S /Q "%%~D" >nul 2>&1
        if exist "%%~D" (
            echo   - Notice: Some locked files remain in "%%~D" ^(reboot will release locks^).
            set "REBOOT_NEEDED=1"
        )
    )
)

:: ----------------------------------------------------------------------------
:: Step 7: Remove Registry Entries (Run keys, MeshAgent config, Uninstall entries)
:: ----------------------------------------------------------------------------
echo [7/8] Cleaning registry entries...
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "SVLL-IT-Workstation-Agent" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v "SVLL-IT-Workstation-Agent" /f >nul 2>&1

reg delete "HKLM\SOFTWARE\Open Source\MeshAgent" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\WOW6432Node\Open Source\MeshAgent" /f >nul 2>&1

reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8B31E97C-3944-4DE5-B002-32988DC039F2}_is1" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{5E97D4B6-6B22-4CA2-9D0E-C24A5FD029F1}_is1" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{8B31E97C-3944-4DE5-B002-32988DC039F2}_is1" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{5E97D4B6-6B22-4CA2-9D0E-C24A5FD029F1}_is1" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Mesh Agent" /f >nul 2>&1

:: ----------------------------------------------------------------------------
:: Step 8: Remove Shortcuts & Firewall Rules
:: ----------------------------------------------------------------------------
echo [8/8] Removing Desktop/Start Menu shortcuts and firewall rules...
del /F /Q "%PUBLIC%\Desktop\SVLL IT*.lnk" >nul 2>&1
del /F /Q "%USERPROFILE%\Desktop\SVLL IT*.lnk" >nul 2>&1

if exist "%ProgramData%\Microsoft\Windows\Start Menu\Programs\SVLL IT Support Workstation" (
    rmdir /S /Q "%ProgramData%\Microsoft\Windows\Start Menu\Programs\SVLL IT Support Workstation" >nul 2>&1
)
for /d %%M in ("%ProgramData%\Microsoft\Windows\Start Menu\Programs\SVLL IT*") do (
    rmdir /S /Q "%%~M" >nul 2>&1
)
for /d %%M in ("%AppData%\Microsoft\Windows\Start Menu\Programs\SVLL IT*") do (
    rmdir /S /Q "%%~M" >nul 2>&1
)

for %%R in (
    "MeshCentral Agent"
    "MeshCentral Agent Inbound"
    "MeshCentral Agent Outbound"
    "SVLL_Mesh_5055_In"
    "SVLL_TurboShare_5056_In"
    "SVLL Turbo File Share (TCP-In 5056)"
    "SVLL Mesh Listener (TCP-In 5055)"
    "SVLL_RDP_3389_In"
    "SVLL IT Workstation App"
) do (
    netsh advfirewall firewall delete rule name=%%R >nul 2>&1
)

echo.
color 0A
echo ============================================================================
echo   UNINSTALL COMPLETE
echo ============================================================================
if "%REBOOT_NEEDED%"=="1" (
    echo   Status: Completed with pending reboot cleanup.
    echo   Note:   Locked services/files from an earlier tamper-protected build
    echo           were unregistered. Please RESTART Windows to finalize removal.
) else (
    echo   Status: SVLL IT Support Workstation and Mesh Agent completely removed.
)
echo.
pause
exit /b 0
