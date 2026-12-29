@echo off
title Deploy Updated SVLL IT Relay Server + MeshCentral Modern UI
echo ============================================================================
echo   Deploying SVLL IT Relay Server (:5000) + MeshCentral UI Theme (:8086)
echo ============================================================================
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [!] Please right-click this file and select "Run as administrator".
    pause
    exit /b 1
)

echo [1/5] Stopping SvllRelay Windows Service...
net stop SvllRelay >nul 2>&1
timeout /t 2 /nobreak >nul

echo [2/5] Copying compiled Relay Server binaries and installers to C:\svll-relay\...
if exist "%~dp0publish\SvllRelayServer.dll" (
    xcopy "%~dp0publish\*" "C:\svll-relay\" /E /Y /I >nul
) else (
    xcopy "%~dp0bin\publish\*" "C:\svll-relay\" /E /Y /I >nul
)
if exist "%~dp0..\..\install-user.ps1" copy /Y "%~dp0..\..\install-user.ps1" "C:\svll-relay\" >nul
if exist "%~dp0..\..\install.ps1" copy /Y "%~dp0..\..\install.ps1" "C:\svll-relay\" >nul
if exist "%~dp0..\..\install-admin.ps1" copy /Y "%~dp0..\..\install-admin.ps1" "C:\svll-relay\" >nul
if exist "%~dp0..\..\install-server.ps1" copy /Y "%~dp0..\..\install-server.ps1" "C:\svll-relay\" >nul
if not exist "C:\svll-relay\downloads" mkdir "C:\svll-relay\downloads" >nul 2>&1
if exist "%~dp0..\..\release\SVLL-IT-Workstation-*.exe" copy /Y "%~dp0..\..\release\SVLL-IT-Workstation-*.exe" "C:\svll-relay\downloads\" >nul

echo [3/5] Starting SvllRelay Windows Service...
net start SvllRelay

echo [4/5] Deploying MeshCentral upgrade-safe theme (custom.css) and nightMode setting...
if exist "C:\meshcentral" (
    if exist "%~dp0..\meshcentral-theme\public\*" (
        xcopy "%~dp0..\meshcentral-theme\public\*" "C:\meshcentral\meshcentral-web\public\" /E /Y /I >nul
    )
    if exist "C:\meshcentral\meshcentral-data\config.json" (
        if exist "C:\Program Files\nodejs\node.exe" (
            "C:\Program Files\nodejs\node.exe" "%~dp0..\meshcentral-theme\apply_mesh_config.js" "C:\meshcentral\meshcentral-data\config.json"
        ) else (
            node "%~dp0..\meshcentral-theme\apply_mesh_config.js" "C:\meshcentral\meshcentral-data\config.json"
        )
    )
)

echo [5/5] Restarting MeshCentral Server (https://192.168.10.222:8086)...
sc.exe query "meshcentral.exe" >nul 2>&1
if %errorlevel% equ 0 (
    net stop "meshcentral.exe" >nul 2>&1
    timeout /t 3 /nobreak >nul
    net start "meshcentral.exe"
) else (
    echo [*] Restarting standalone MeshCentral node processes...
    powershell -NoProfile -Command "Get-NetTCPConnection -LocalPort 8086 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { $p = Get-CimInstance Win32_Process -Filter ('ProcessId=' + $_.OwningProcess); if ($p.ParentProcessId) { Stop-Process -Id $p.ParentProcessId -Force -ErrorAction SilentlyContinue }; Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }"
    timeout /t 2 /nobreak >nul
    start "" /min cmd /c "C:\meshcentral\start_meshcentral.bat"
    timeout /t 4 /nobreak >nul
)

echo.
echo [DONE] Testing live Relay and MeshCentral endpoints...
curl -s http://127.0.0.1:5000/api/version
echo.
echo Verify /panel/api/fleet is locked (should return HTTP 401 without session cookie):
curl -s -o nul -w "Fleet API HTTP Status: %%{http_code}\n" http://127.0.0.1:5000/panel/api/fleet
echo Waiting up to 15s for MeshCentral :8086 TLS listener...
powershell -NoProfile -Command "$ok=$false; for($i=0;$i -lt 15;$i++){ if((Test-NetConnection 127.0.0.1 -Port 8086 -WarningAction SilentlyContinue).TcpTestSucceeded){ $ok=$true; break }; Start-Sleep -Seconds 1 }; Write-Output ('MeshCentral :8086 Listening: ' + $ok)"
echo.
pause
