# =========================================================================
# Shree Vasu Logistics Limited - Admin Workstation Automated Installer
# Target: SVLL IT Support Workstation (Admin Edition v1.4)
# Developed by: Kunal Turkar
# Compatible with Windows 10/11 & Windows Server (x64)
# =========================================================================

$ErrorActionPreference = "Continue"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$ServerUrl = if ($args -and $args.Count -gt 0) { [string]$args[0] } elseif ($env:SVLL_SERVER_URL) { [string]$env:SVLL_SERVER_URL } else { "http://192.168.10.222:5000" }

# 1. Require Administrator Elevation
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Host "[!] Elevation required. Requesting Administrator permissions..." -ForegroundColor Yellow
    $scriptUrl = if ($ServerUrl) { "$ServerUrl/a" } else { "http://192.168.10.222:5000/a" }
    $elevateCmd = "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; (irm $scriptUrl) | iex"
    $bytes = [System.Text.Encoding]::Unicode.GetBytes($elevateCmd)
    $encoded = [Convert]::ToBase64String($bytes)
    Start-Process powershell.exe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -NoExit -EncodedCommand $encoded" -Verb RunAs
    exit 0
}

Clear-Host
Write-Host "=========================================================================" -ForegroundColor Cyan
Write-Host "   SHREE VASU LOGISTICS LIMITED - ADMIN CONSOLE DEPLOYMENT" -ForegroundColor Cyan
Write-Host "   Version: Admin Edition v1.4 | Developed by Kunal Turkar" -ForegroundColor Cyan
Write-Host "=========================================================================" -ForegroundColor Cyan

# 2. Dynamic Server Discovery
if (-not $ServerUrl) {
    $ServerUrl = "http://192.168.10.222:5000"
}
$ServerUrl = $ServerUrl.TrimEnd('/')
Write-Host "[+] Connecting Admin Console to Gateway: $ServerUrl" -ForegroundColor Green

# 3. Configure Security Settings Profile
$programDataDir = "C:\ProgramData\SVLL-IT-Workstation"
$cfgPath = Join-Path $programDataDir "admin_security.json"
if (-not (Test-Path $programDataDir)) {
    New-Item -ItemType Directory -Path $programDataDir -Force | Out-Null
}

$existingConfig = $null
if (Test-Path $cfgPath) {
    try { $existingConfig = Get-Content $cfgPath -Raw | ConvertFrom-Json } catch { }
}

$secConfig = @{
    PasswordHash = if ($existingConfig -and $existingConfig.PasswordHash) { $existingConfig.PasswordHash } else { "" }
    PasswordSalt = if ($existingConfig -and $existingConfig.PasswordSalt) { $existingConfig.PasswordSalt } else { "" }
    LastPasswordChange = if ($existingConfig -and $existingConfig.LastPasswordChange) { $existingConfig.LastPasswordChange } else { (Get-Date).ToString("o") }
    SharedFleetDirectory = if ($existingConfig -and $existingConfig.SharedFleetDirectory) { $existingConfig.SharedFleetDirectory } else { "" }
    RelayServerUrl = $ServerUrl
} | ConvertTo-Json -Depth 5

Set-Content -Path $cfgPath -Value $secConfig -Force
Write-Host "[+] Configured Admin Security and Relay settings." -ForegroundColor Green

# 4. Terminate any running old version and install Admin Edition v1.1
Write-Host "`n[+] Closing any running previous versions of SVLL Workstation for clean in-place upgrade..." -ForegroundColor Cyan
Get-Process -Name "SVLL-IT-Workstation*" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

$downloadCandidates = @(
    "$ServerUrl/downloads/SVLL-IT-Workstation-Admin-v1.4-Setup.exe",
    "$ServerUrl/downloads/SVLL-IT-Workstation-Admin-Setup.exe",
    "$ServerUrl/downloads/SVLL-IT-Workstation-Admin-v1.3-Setup.exe",
    "$ServerUrl/download/admin",
    "$ServerUrl/admin.exe",
    "$ServerUrl/download/admin.exe",
    "$ServerUrl/download/admin-setup",
    "$ServerUrl/d/a",
    "http://192.168.10.222:5000/downloads/SVLL-IT-Workstation-Admin-v1.4-Setup.exe",
    "http://192.168.10.222:5000/download/admin"
)
$tempExe = Join-Path $env:TEMP "SVLL-IT-Workstation-Admin-v1.4-Setup.exe"
Remove-Item $tempExe -Force -ErrorAction SilentlyContinue

Write-Host "[1/2] Downloading latest SVLL Workstation Admin v1.4..." -ForegroundColor Yellow
$downloadSuccess = $false
foreach ($u in $downloadCandidates) {
    try {
        Write-Host "    Connecting to: $u..." -ForegroundColor Yellow
        $wc = New-Object System.Net.WebClient
        $wc.DownloadFile($u, $tempExe)
        if ((Test-Path $tempExe) -and (Get-Item $tempExe).Length -gt 50000000) {
            $downloadSuccess = $true
            Write-Host "    Download completed successfully ($([Math]::Round((Get-Item $tempExe).Length / 1MB, 2)) MB)." -ForegroundColor Green
            break
        }
    } catch {
        try {
            Invoke-WebRequest -Uri $u -OutFile $tempExe -UseBasicParsing -TimeoutSec 180 -ErrorAction Stop
            if ((Test-Path $tempExe) -and (Get-Item $tempExe).Length -gt 50000000) {
                $downloadSuccess = $true
                Write-Host "    Download completed via WebRequest ($([Math]::Round((Get-Item $tempExe).Length / 1MB, 2)) MB)." -ForegroundColor Green
                break
            }
        } catch {
            Write-Warning "    Download attempt failed from $u"
        }
    }
}

if (-not $downloadSuccess) {
    Write-Error "Failed to download Admin Setup from all available endpoints. Check network or server status."
    exit 1
}

# 5. Install Admin Workstation Silently
Write-Host "[+] Stopping any running background instances and scheduled tasks to unlock files..." -ForegroundColor Cyan
schtasks.exe /End /TN "SVLL-MeshAgent-Boot" 2>$null
schtasks.exe /End /TN "SVLL-MeshAgent" 2>$null
taskkill.exe /F /T /IM "SVLL-IT-Workstation-Admin.exe" 2>$null
taskkill.exe /F /T /IM "SVLL-IT-Workstation.exe" 2>$null
Stop-Process -Name "SVLL-IT-Workstation-Admin" -Force -ErrorAction SilentlyContinue
Stop-Process -Name "SVLL-IT-Workstation" -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

Write-Host "[2/2] Performing in-place upgrade of Admin Console silently..." -ForegroundColor Yellow
$proc = Start-Process -FilePath $tempExe -ArgumentList "/CLOSEAPPLICATIONS /FORCECLOSEAPPLICATIONS /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-" -PassThru
$proc | Wait-Process -Timeout 300 -ErrorAction SilentlyContinue
if ($proc.ExitCode -ne 0 -and $proc.ExitCode -ne $null) {
    Write-Warning "Setup returned code: $($proc.ExitCode)"
}
Start-Sleep -Seconds 2
Remove-Item $tempExe -Force -ErrorAction SilentlyContinue

# 6. Create Desktop Shortcut for Web Admin Console
$desktopPath = [Environment]::GetFolderPath("Desktop")
$shortcutFile = Join-Path $desktopPath "SVLL Fleet Web Console.url"
@"
[InternetShortcut]
URL=$ServerUrl
IconIndex=0
IconFile=C:\Windows\System32\shell32.dll
"@ | Set-Content -Path $shortcutFile -Force
Write-Host "[+] Created 'SVLL Fleet Web Console' shortcut on Administrator Desktop." -ForegroundColor Green

# 7. Launch Admin Workstation
$adminExe = if (Test-Path "$env:ProgramFiles\ShreeVasuLogistics\ITWorkstationAdmin\SVLL-IT-Workstation-Admin.exe") {
    "$env:ProgramFiles\ShreeVasuLogistics\ITWorkstationAdmin\SVLL-IT-Workstation-Admin.exe"
} else {
    "$env:ProgramFiles\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-Admin.exe"
}
if (Test-Path $adminExe) {
    Start-Process $adminExe
}

Write-Host "`n=========================================================================" -ForegroundColor Green
Write-Host "   [+] SVLL ADMIN WORKSTATION v1.4 INSTALLED SUCCESSFULLY!" -ForegroundColor Green
Write-Host "=========================================================================" -ForegroundColor Green
Write-Host "   Edition:        Admin Edition (Full IT Control & Fleet Management)" -ForegroundColor White
Write-Host "   Relay Server:   $ServerUrl" -ForegroundColor Cyan
Write-Host "   Application:    $adminExe" -ForegroundColor White
Write-Host "   Shortcut:       Desktop & Start Menu" -ForegroundColor White
Write-Host "`n   👑 ADMIN FEATURES ACTIVE:" -ForegroundColor Green
Write-Host "       • Live Fleet Telemetry & Active Target Selection Deck" -ForegroundColor White
Write-Host "       • 1-Click Zero-Touch Remote Desktop (Inbuilt AegisMesh 60 FPS)" -ForegroundColor White
Write-Host "       • 1-Click Native Unattended Windows RDP (Port 3389)" -ForegroundColor White
Write-Host "       • Interactive Remote Terminal (PowerShell / CMD)" -ForegroundColor White
Write-Host "       • Remote Task & Process Manager with Kill Process" -ForegroundColor White
Write-Host "       • Real-Time IT Complaint Triage & Direct Toast Reply" -ForegroundColor White
Write-Host "=========================================================================`n" -ForegroundColor Green
