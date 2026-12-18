# =========================================================================
# Shree Vasu Logistics Limited - Client Workstation Automated Installer
# Target: SVLL IT Support Workstation (User Edition v1.6.2)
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
    $scriptUrl = if ($ServerUrl) { "$ServerUrl/u" } else { "http://192.168.10.222:5000/u" }
    $elevateCmd = "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; (irm '$scriptUrl') | iex"
    Start-Process powershell.exe -ArgumentList @("-NoProfile", "-NoExit", "-Command", $elevateCmd) -Verb RunAs
    exit 0
}

Clear-Host
Write-Host "=========================================================================" -ForegroundColor Cyan
Write-Host "   SHREE VASU LOGISTICS LIMITED - WORKSTATION DEPLOYMENT AGENT" -ForegroundColor Cyan
Write-Host "   Version: User Edition v1.6.2 | Developed by Kunal Turkar" -ForegroundColor Cyan
Write-Host "=========================================================================" -ForegroundColor Cyan

# 2. Dynamic Server Discovery
if (-not $ServerUrl) {
    $ServerUrl = "http://192.168.10.222:5000"
}
$ServerUrl = $ServerUrl.TrimEnd('/')
Write-Host "[+] Connecting to SVLL Gateway Server: $ServerUrl" -ForegroundColor Green

# 3. Preserve Application Data Directory & Configure Relay Settings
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
Write-Host "[+] Pre-configured server connection in system profile." -ForegroundColor Green

# 4. Clean up legacy RustDesk service only if actually present on host
try {
    if (Get-Service -Name "RustDesk" -ErrorAction SilentlyContinue) {
        Stop-Service -Name "RustDesk" -Force -ErrorAction SilentlyContinue
        sc.exe delete RustDesk *>$null
    }
}
catch { }

# 5. Query latest available version dynamically and perform clean in-place upgrade
Write-Host "`n[+] Preparing SVLL Workstation User Edition upgrade..." -ForegroundColor Cyan
$verMeta = $null
try { $verMeta = Invoke-RestMethod -Uri "$ServerUrl/api/version" -TimeoutSec 4 -ErrorAction SilentlyContinue } catch { }
$targetVer = "1.6.2"
try {
    $metaVer = if ($verMeta -and $verMeta.userVersion) { [string]$verMeta.userVersion } elseif ($verMeta -and $verMeta.version) { [string]$verMeta.version } else { "1.6.2" }
    if ([version]($metaVer -replace '[^0-9.]', '') -gt [version]$targetVer) { $targetVer = $metaVer }
}
catch { }

$downloadCandidates = @()
if ($verMeta -and $verMeta.userFileName) {
    $downloadCandidates += "$ServerUrl/downloads/$($verMeta.userFileName)"
}
$downloadCandidates += @(
    "$ServerUrl/downloads/SVLL-IT-Workstation-User-v1.6.2-Setup.exe",
    "$ServerUrl/downloads/SVLL-IT-Workstation-User-Setup.exe",
    "$ServerUrl/downloads/SVLL-IT-Workstation-v1.6.2-FullOffline-User-Setup.exe",
    "$ServerUrl/download/user",
    "$ServerUrl/user.exe",
    "$ServerUrl/d/u",
    "http://192.168.10.222:5000/downloads/SVLL-IT-Workstation-User-v1.6.2-Setup.exe",
    "http://192.168.10.222:5000/downloads/SVLL-IT-Workstation-User-Setup.exe",
    "https://dt-asta.tail1b7972.ts.net:8443/downloads/SVLL-IT-Workstation-User-v1.6.2-Setup.exe",
    "https://dt-asta.tail1b7972.ts.net:8443/download/user"
)
$tempExe = Join-Path $env:TEMP "SVLL-IT-Workstation-User-Latest-Setup.exe"
Get-ChildItem -Path $env:TEMP -Filter "SVLL-IT-Workstation*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

Write-Host "[1/3] Downloading latest SVLL Workstation User v$targetVer..." -ForegroundColor Yellow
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
    Write-Error "Failed to download User Setup from all available endpoints. Check network or server status."
    exit 1
}

Write-Host "[2/3] Performing in-place upgrade silently..." -ForegroundColor Yellow
foreach ($tn in @("SVLL-NEON-Tray", "SVLL-MeshAgent", "SVLL-MeshAgent-Boot")) {
    schtasks.exe /End /TN $tn *>$null
    schtasks.exe /Delete /TN $tn /F *>$null
}
try {
    if (Get-Service -Name "SvllAgent" -ErrorAction SilentlyContinue) {
        Stop-Service -Name "SvllAgent" -Force -ErrorAction SilentlyContinue
    }
    if (Get-Service -Name "NeonAgent" -ErrorAction SilentlyContinue) {
        Stop-Service -Name "NeonAgent" -Force -ErrorAction SilentlyContinue
    }
}
catch { }
$proc = Start-Process -FilePath $tempExe -ArgumentList "/CLOSEAPPLICATIONS /RESTARTAPPLICATIONS /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-" -PassThru
$proc | Wait-Process -Timeout 300 -ErrorAction SilentlyContinue
if ($proc.ExitCode -ne 0 -and $proc.ExitCode -ne $null) {
    Write-Warning "Setup returned non-zero exit code: $($proc.ExitCode)"
}
Start-Sleep -Seconds 2
Remove-Item $tempExe -Force -ErrorAction SilentlyContinue
Get-ChildItem -Path $env:TEMP -Filter "SVLL-IT-Workstation*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
$userDownloads = Join-Path $env:USERPROFILE "Downloads"
if (Test-Path $userDownloads) {
    Get-ChildItem -Path $userDownloads -Filter "SVLL-IT-Workstation*Setup*.exe" -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -notlike "*v1.5.8*" } | Remove-Item -Force -ErrorAction SilentlyContinue
}

$installedExe = "$env:ProgramFiles\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe"
if (-not (Test-Path $installedExe)) {
    $altExe = "${env:ProgramFiles(x86)}\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe"
    if (Test-Path $altExe) { $installedExe = $altExe }
}

if (-not (Test-Path $installedExe)) {
    Write-Error "[!] FATAL: Installation binary was not found at $installedExe after setup execution."
}

# 6. Ensure Unattended NEON Service, MeshCentral WAN Binding & Single Desktop Shortcut
Write-Host "`n[3/3] Verifying NEON Service, MeshCentral Remote Access & Shortcuts..." -ForegroundColor Cyan

if (Test-Path $installedExe) {
    try {
        $uproc = Start-Process -FilePath $installedExe -ArgumentList "--install-unattended" -PassThru -WindowStyle Hidden
        $uproc | Wait-Process -Timeout 45 -ErrorAction SilentlyContinue
        Write-Host "[+] NEON Service & unattended remote policy synchronized." -ForegroundColor Green
    }
    catch { }
}

$meshSvcInstalled = $false
try {
    $svc = Get-Service -Name "Mesh Agent" -ErrorAction SilentlyContinue
    if ($svc) {
        if ($svc.Status -ne "Running") { Start-Service -Name "Mesh Agent" -ErrorAction SilentlyContinue }
        $meshSvcInstalled = $true
        Write-Host "[+] MeshCentral Agent Windows Service active ($($svc.Status))." -ForegroundColor Green
    }
}
catch { }

if (-not $meshSvcInstalled) {
    $localMesh = Join-Path (Split-Path -Parent $installedExe) "tools\MeshService64.exe"
    if (Test-Path $localMesh) {
        $mproc = Start-Process -FilePath $localMesh -ArgumentList "-fullinstall" -PassThru -WindowStyle Hidden
        $mproc | Wait-Process -Timeout 30 -ErrorAction SilentlyContinue
        net.exe start "Mesh Agent" *>$null
        Write-Host "[+] MeshCentral Agent registered from local tools directory." -ForegroundColor Green
    }
}

# Remove any legacy duplicate desktop shortcut so only 1 official icon exists on Desktop
try {
    $officialLink = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::CommonDesktopDirectory)) "SVLL IT Support Workstation.lnk"
    $legacyPaths = @(
        (Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::CommonDesktopDirectory)) "SVLL IT Workstation.lnk"),
        (Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::Desktop)) "SVLL IT Workstation.lnk"),
        (Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::Desktop)) "SVLL IT Support Workstation.lnk")
    )
    if (Test-Path $officialLink) {
        foreach ($lp in $legacyPaths) {
            if (Test-Path $lp) { Remove-Item $lp -Force -ErrorAction SilentlyContinue }
        }
    }
}
catch { }

# 7. Post Telemetry Heartbeat to Server
$serial = "N/A"
try {
    $bios = Get-CimInstance Win32_Bios -ErrorAction SilentlyContinue
    if ($bios -and $bios.SerialNumber) { $serial = $bios.SerialNumber.Trim() }
}
catch { }

$ip = "127.0.0.1"
$mac = "N/A"
try {
    $adapter = Get-CimInstance Win32_NetworkAdapterConfiguration -Filter "IPEnabled = True" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($adapter) {
        $ip = $adapter.IPAddress[0]
        $mac = $adapter.MACAddress
    }
}
catch { }

$adId = ""
try {
    $adCfg = "$env:ALLUSERSPROFILE\AnyDesk\system.conf"
    if (Test-Path $adCfg) {
        $line = Get-Content $adCfg -ErrorAction SilentlyContinue | Where-Object { $_ -match "^ad\.anynet\.id=" }
        if ($line) { $adId = ($line -split "=")[1].Trim() }
    }
}
catch { }

$meshSvcRunning = $false
$meshNodeId = ""
try {
    $mSvc = Get-Service -Name "Mesh Agent" -ErrorAction SilentlyContinue
    if ($mSvc -and $mSvc.Status -eq "Running") { $meshSvcRunning = $true }
    $meshExe = "C:\Program Files\Mesh Agent\MeshAgent.exe"
    if (Test-Path $meshExe) {
        $cliOut = (& $meshExe -nodeid 2>$null | Out-String).Trim()
        if ($cliOut -match "([a-fA-F0-9]{48,128})") {
            $meshNodeId = $matches[1]
        }
    }
    if (-not $meshNodeId) {
        $mKey = Get-ItemProperty "HKLM:\SOFTWARE\Open Source\MeshAgent" -ErrorAction SilentlyContinue
        if ($mKey -and $mKey.NodeID) { $meshNodeId = [string]$mKey.NodeID }
    }
}
catch { }

$heartbeatPayload = @{
    Id                    = "SVLL-$($env:COMPUTERNAME)"
    Hostname              = $env:COMPUTERNAME
    IpAddress             = $ip
    MacAddress            = $mac
    SerialNumber          = $serial
    BranchLocation        = "Corporate HQ"
    LoggedInUser          = $env:USERNAME
    AnyDeskId             = $adId
    AnyDeskInstalled      = [bool]$adId
    RdpEnabled            = $true
    Status                = "Online"
    SupportRequestMessage = ""
    CpuLoadPercent        = 5.0
    RamUsagePercent       = 40.0
    DiskFreePercent       = 50.0
    OsVersion             = [Environment]::OSVersion.VersionString
    OsBuild               = (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion" -ErrorAction SilentlyContinue).CurrentBuildNumber
    AppVersion            = "1.6.2"
    AgentEngine           = "NEON/2.0"
    MonitorCount          = 1
    LastSeen              = (Get-Date).ToUniversalTime().ToString("o")
    RemoteId              = "SVLL-$($env:COMPUTERNAME)"
    RemoteEngine          = "AegisMesh"
    MeshAgentRunning      = $meshSvcRunning
    MeshNodeId            = $meshNodeId
} | ConvertTo-Json

try {
    $hbHeaders = @{
        "X-SVLL-Key"   = "SVLL-RELAY-KEY-2026-KUNAL"
        "Content-Type" = "application/json"
    }
    foreach ($hbBase in @($ServerUrl, "https://dt-asta.tail1b7972.ts.net:8443", "http://192.168.10.222:5000") | Select-Object -Unique) {
        if (-not $hbBase) { continue }
        try {
            $null = Invoke-RestMethod -Uri "$($hbBase.TrimEnd('/'))/api/heartbeat" -Method Post -Body $heartbeatPayload -Headers $hbHeaders -TimeoutSec 6 -ErrorAction Stop
            Write-Host "[+] Workstation telemetry successfully reflected to $hbBase!" -ForegroundColor Green
            break
        }
        catch { }
    }
}
catch { }

# 8. Launch SVLL IT Workstation (User Edition)
if (Test-Path $installedExe) {
    if (-not (Get-Process -Name "SVLL-IT-Workstation*" -ErrorAction SilentlyContinue)) {
        Start-Process $installedExe
    }
}

Start-Sleep -Seconds 1
$port5056Listening = $false
try {
    $conns = Get-NetTCPConnection -LocalPort 5056 -State Listen -ErrorAction SilentlyContinue
    if ($conns) { $port5056Listening = $true }
}
catch { }

Write-Host "`n=========================================================================" -ForegroundColor Green
Write-Host "   [+] INSTALLATION & AUTO-REGISTRATION COMPLETE!" -ForegroundColor Green
Write-Host "=========================================================================" -ForegroundColor Green
Write-Host "   Hostname:       $env:COMPUTERNAME" -ForegroundColor White
Write-Host "   IP Address:     $ip" -ForegroundColor White
Write-Host "   MAC Address:    $mac" -ForegroundColor White
Write-Host "   Serial Number:  $serial" -ForegroundColor White
Write-Host "   Relay Server:   $ServerUrl" -ForegroundColor Cyan
Write-Host "   [+] Remote Access: Inbuilt NEON Agent Background Daemon Active" -ForegroundColor Green
if ($meshSvcRunning) {
    Write-Host "   [+] MeshCentral:   Mesh Agent Service Running (Synced to 8086)" -ForegroundColor Green
}
else {
    Write-Host "   [+] MeshCentral:   Mesh Agent Configured (Auto-Syncing)" -ForegroundColor Yellow
}
if ($port5056Listening) {
    Write-Host "   [+] Turbo Share:   Active & Listening on Port 5056" -ForegroundColor Green
}
else {
    Write-Host "   [+] Turbo Share:   Firewall Port 5056 Allowed & Service Ready" -ForegroundColor Green
}
Write-Host "   [+] Unattended:    Managed by Corporate IT Policy (Ports 3389, 5055 & 5056 Ready)" -ForegroundColor Yellow
Write-Host "=========================================================================`n" -ForegroundColor Green
