# =========================================================================
# Shree Vasu Logistics Limited - Admin Workstation Automated Installer
# Target: SVLL IT Support Workstation (Admin Edition v1.6.2)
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
    $elevateCmd = "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; (irm '$scriptUrl') | iex"
    Start-Process powershell.exe -ArgumentList @("-NoProfile", "-NoExit", "-Command", $elevateCmd) -Verb RunAs
    exit 0
}

Clear-Host
Write-Host "=========================================================================" -ForegroundColor Cyan
Write-Host "   SHREE VASU LOGISTICS LIMITED - ADMIN CONSOLE DEPLOYMENT" -ForegroundColor Cyan
Write-Host "   Version: Admin Edition v1.6.2 | Developed by Kunal Turkar" -ForegroundColor Cyan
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
    PasswordHash         = if ($existingConfig -and $existingConfig.PasswordHash) { $existingConfig.PasswordHash } else { "" }
    PasswordSalt         = if ($existingConfig -and $existingConfig.PasswordSalt) { $existingConfig.PasswordSalt } else { "" }
    LastPasswordChange   = if ($existingConfig -and $existingConfig.LastPasswordChange) { $existingConfig.LastPasswordChange } else { (Get-Date).ToString("o") }
    SharedFleetDirectory = if ($existingConfig -and $existingConfig.SharedFleetDirectory) { $existingConfig.SharedFleetDirectory } else { "" }
    RelayServerUrl       = $ServerUrl
} | ConvertTo-Json -Depth 5

Set-Content -Path $cfgPath -Value $secConfig -Force
Write-Host "[+] Configured Admin Security and Relay settings." -ForegroundColor Green

# 4. Query latest available version dynamically and install Admin Edition
Write-Host "`n[+] Preparing SVLL Workstation Admin Edition upgrade..." -ForegroundColor Cyan
$verMeta = $null
try { $verMeta = Invoke-RestMethod -Uri "$ServerUrl/api/version" -TimeoutSec 4 -ErrorAction SilentlyContinue } catch { }
$targetVer = "1.6.2"
try {
    $metaVer = if ($verMeta -and $verMeta.adminVersion) { [string]$verMeta.adminVersion } elseif ($verMeta -and $verMeta.version) { [string]$verMeta.version } else { "1.6.2" }
    if ([version]($metaVer -replace '[^0-9.]', '') -gt [version]$targetVer) { $targetVer = $metaVer }
}
catch { }

$downloadCandidates = @()
if ($verMeta -and $verMeta.adminFileName) {
    $downloadCandidates += "$ServerUrl/downloads/$($verMeta.adminFileName)"
}
$downloadCandidates += @(
    "$ServerUrl/downloads/SVLL-IT-Workstation-Admin-v1.6.2-Setup.exe",
    "$ServerUrl/downloads/SVLL-IT-Workstation-Admin-Setup.exe",
    "$ServerUrl/downloads/SVLL-IT-Workstation-v1.6.2-FullOffline-Admin-Setup.exe",
    "$ServerUrl/download/admin",
    "$ServerUrl/admin.exe",
    "$ServerUrl/d/a",
    "http://192.168.10.222:5000/downloads/SVLL-IT-Workstation-Admin-v1.6.2-Setup.exe",
    "http://192.168.10.222:5000/downloads/SVLL-IT-Workstation-Admin-Setup.exe",
    "https://dt-asta.tail1b7972.ts.net:8443/downloads/SVLL-IT-Workstation-Admin-v1.6.2-Setup.exe",
    "https://dt-asta.tail1b7972.ts.net:8443/download/admin"
)
$tempExe = Join-Path $env:TEMP "SVLL-IT-Workstation-Admin-Latest-Setup.exe"
Get-ChildItem -Path $env:TEMP -Filter "SVLL-IT-Workstation*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

Write-Host "[1/2] Downloading latest SVLL Workstation Admin v$targetVer..." -ForegroundColor Yellow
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
    }
    catch {
        try {
            Invoke-WebRequest -Uri $u -OutFile $tempExe -UseBasicParsing -TimeoutSec 180 -ErrorAction Stop
            if ((Test-Path $tempExe) -and (Get-Item $tempExe).Length -gt 50000000) {
                $downloadSuccess = $true
                Write-Host "    Download completed via WebRequest ($([Math]::Round((Get-Item $tempExe).Length / 1MB, 2)) MB)." -ForegroundColor Green
                break
            }
        }
        catch {
            Write-Warning "    Download attempt failed from $u"
        }
    }
}

if (-not $downloadSuccess) {
    Write-Error "Failed to download Admin Setup from all available endpoints. Check network or server status."
    exit 1
}

# 5. Install Admin Workstation Silently (Windows Restart Manager closes open apps cleanly)
Write-Host "[2/2] Performing in-place upgrade of Admin Console silently..." -ForegroundColor Yellow
foreach ($tn in @("SVLL-NEON-Tray", "SVLL-MeshAgent", "SVLL-MeshAgent-Boot")) {
    schtasks.exe /End /TN $tn *>$null
    schtasks.exe /Delete /TN $tn /F *>$null
}
$proc = Start-Process -FilePath $tempExe -ArgumentList "/CLOSEAPPLICATIONS /RESTARTAPPLICATIONS /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-" -PassThru
$proc | Wait-Process -Timeout 300 -ErrorAction SilentlyContinue
if ($proc.ExitCode -ne 0 -and $proc.ExitCode -ne $null) {
    Write-Warning "Setup returned code: $($proc.ExitCode)"
}
Start-Sleep -Seconds 2
Remove-Item $tempExe -Force -ErrorAction SilentlyContinue
Get-ChildItem -Path $env:TEMP -Filter "SVLL-IT-Workstation*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
$userDownloads = Join-Path $env:USERPROFILE "Downloads"
if (Test-Path $userDownloads) {
    Get-ChildItem -Path $userDownloads -Filter "SVLL-IT-Workstation*Setup*.exe" -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -notlike "*v1.5.8*" } | Remove-Item -Force -ErrorAction SilentlyContinue
}

# Clean up any legacy or duplicate desktop shortcuts so only the official Program Files shortcut remains
$pubAdminLink = Join-Path ([Environment]::GetFolderPath("CommonDesktopDirectory")) "SVLL IT Workstation (Admin Edition).lnk"
$legacyDeskLinks = @(
    (Join-Path ([Environment]::GetFolderPath("CommonDesktopDirectory")) "SVLL IT Workstation.lnk"),
    (Join-Path ([Environment]::GetFolderPath("Desktop")) "SVLL IT Workstation (Admin Edition).lnk"),
    (Join-Path ([Environment]::GetFolderPath("Desktop")) "SVLL IT Workstation.lnk")
)
if (Test-Path $pubAdminLink) {
    foreach ($lnk in $legacyDeskLinks) {
        if (Test-Path $lnk) { Remove-Item $lnk -Force -ErrorAction SilentlyContinue }
    }
}

# 6. Configure unattended agent & launch Admin Workstation
$adminExe = if (Test-Path "$env:ProgramFiles\ShreeVasuLogistics\ITWorkstationAdmin\SVLL-IT-Workstation-Admin.exe") {
    "$env:ProgramFiles\ShreeVasuLogistics\ITWorkstationAdmin\SVLL-IT-Workstation-Admin.exe"
}
else {
    "$env:ProgramFiles\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-Admin.exe"
}
if (Test-Path $adminExe) {
    if (-not (Get-Process -Name "SVLL-IT-Workstation-Admin*" -ErrorAction SilentlyContinue)) {
        Start-Process $adminExe
    }
}

Write-Host "`n=========================================================================" -ForegroundColor Green
Write-Host "   [+] SVLL ADMIN WORKSTATION v$targetVer INSTALLED SUCCESSFULLY!" -ForegroundColor Green
Write-Host "=========================================================================" -ForegroundColor Green
Write-Host "   Edition:        Admin Edition (Full IT Control & Fleet Management)" -ForegroundColor White
Write-Host "   Relay Server:   $ServerUrl" -ForegroundColor Cyan
Write-Host "   Application:    $adminExe" -ForegroundColor White
Write-Host "   Shortcut:       Desktop & Start Menu" -ForegroundColor White
Write-Host "`n   [+] ADMIN FEATURES ACTIVE:" -ForegroundColor Green
Write-Host "       - Live Fleet Telemetry & Active Target Selection Deck" -ForegroundColor White
Write-Host "       - 1-Click Zero-Touch Remote Desktop (Inbuilt NEON Agent 60 FPS)" -ForegroundColor White
Write-Host "       - 1-Click Native Unattended Windows RDP (Port 3389)" -ForegroundColor White
Write-Host "       - Interactive Remote Terminal (PowerShell / CMD)" -ForegroundColor White
Write-Host "       - Remote Task & Process Manager with Kill Process" -ForegroundColor White
Write-Host "       - Real-Time IT Complaint Triage & Direct Toast Reply" -ForegroundColor White
Write-Host "=========================================================================`n" -ForegroundColor Green
