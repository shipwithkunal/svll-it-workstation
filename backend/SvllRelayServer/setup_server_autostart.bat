@echo off
title Setup SVLL Server Auto-Start on Boot (MeshCentral + Relay + Agent)
echo ============================================================================
echo   SVLL Server Boot Auto-Start Setup (Port 5000 Relay + Port 8086 MeshCentral)
echo ============================================================================
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [!] Please right-click this file and select "Run as administrator".
    pause
    exit /b 1
)

echo.
echo [1/4] Registering MeshCentral Server (https://192.168.10.222:8086) as Windows Service...
powershell -NoProfile -Command "Get-NetTCPConnection -LocalPort 8086 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }" >nul 2>&1

sc.exe query "meshcentral.exe" >nul 2>&1
if %errorlevel% neq 0 (
    if exist "C:\meshcentral\WinService\daemon\meshcentral.exe" (
        "C:\meshcentral\WinService\daemon\meshcentral.exe" install
    ) else (
        cd /d "C:\meshcentral"
        node "C:\meshcentral\WinService\winservice.js" --install
    )
)
sc.exe config "meshcentral.exe" start= auto >nul 2>&1
sc.exe failure "meshcentral.exe" reset= 0 actions= restart/5000/restart/5000/restart/5000 >nul 2>&1
net.exe start "meshcentral.exe" >nul 2>&1
netsh advfirewall firewall add rule name="MeshCentral Web Console (8086)" dir=in action=allow protocol=TCP localport=8086 enable=yes profile=any >nul 2>&1

echo.
echo [2/4] Updating & Hardening SVLL Relay Server (Port 5000)...
net stop SvllRelay >nul 2>&1
timeout /t 2 /nobreak >nul
if exist "%~dp0bin\publish\SvllRelayServer.exe" (
    xcopy "%~dp0bin\publish\*" "C:\svll-relay\" /E /Y /I >nul
)
sc.exe config SvllRelay start= auto >nul 2>&1
sc.exe failure SvllRelay reset= 0 actions= restart/5000/restart/5000/restart/5000 >nul 2>&1
netsh advfirewall firewall add rule name="SVLL Relay Server (5000)" dir=in action=allow protocol=TCP localport=5000 enable=yes profile=any >nul 2>&1
net start SvllRelay

echo.
echo [3/4] Verifying SvllAgent and Mesh Agent boot auto-start + crash recovery...
sc.exe config "SvllAgent" start= auto >nul 2>&1
sc.exe failure "SvllAgent" reset= 0 actions= restart/5000/restart/5000/restart/5000 >nul 2>&1
net start "SvllAgent" >nul 2>&1

sc.exe config "Mesh Agent" start= auto >nul 2>&1
sc.exe failure "Mesh Agent" reset= 0 actions= restart/5000/restart/5000/restart/5000 >nul 2>&1
net start "Mesh Agent" >nul 2>&1

echo.
echo [4/4] Verification Summary:
powershell -NoProfile -Command "Get-Service SvllRelay, SvllAgent, 'Mesh Agent', 'meshcentral.exe' -ErrorAction SilentlyContinue | Format-Table Name, Status, StartType -AutoSize"
powershell -NoProfile -Command "foreach ($p in 5000,8086,5055,5056) { $ok = (Test-NetConnection 127.0.0.1 -Port $p -WarningAction SilentlyContinue).TcpTestSucceeded; Write-Host ('Port ' + $p + ' listening: ' + $ok) }"
echo.
echo [DONE] All servers are configured for automatic startup on Windows boot (even before logon).
pause
