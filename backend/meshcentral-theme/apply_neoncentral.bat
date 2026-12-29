@echo off
title Apply NeonCentral Theme & Config (:8086)
echo ============================================================================
echo   Deploying NeonCentral UI + Team Access Manager to C:\meshcentral\
echo ============================================================================
xcopy "%~dp0public\*" "C:\meshcentral\meshcentral-web\public\" /E /Y /I >nul
if exist "C:\Program Files\nodejs\node.exe" (
    "C:\Program Files\nodejs\node.exe" "%~dp0apply_mesh_config.js" "C:\meshcentral\meshcentral-data\config.json"
) else (
    node "%~dp0apply_mesh_config.js" "C:\meshcentral\meshcentral-data\config.json"
)

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [NOTE] CSS/JS and config.json were updated. To restart the meshcentral.exe Windows service,
    echo        right-click this file and select "Run as administrator" if config title hasn't refreshed.
    pause
    exit /b 0
)

net stop "meshcentral.exe" >nul 2>&1
timeout /t 2 /nobreak >nul
net start "meshcentral.exe"
echo [OK] NeonCentral (:8086) restarted and ready!
pause
