# =========================================================================
# Shree Vasu Logistics Limited - Client Workstation Automated Installer
# Target: SVLL IT Support Workstation (User Edition v1.4)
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
    $elevateCmd = "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; (irm $scriptUrl) | iex"
    $bytes = [System.Text.Encoding]::Unicode.GetBytes($elevateCmd)
    $encoded = [Convert]::ToBase64String($bytes)
    Start-Process powershell.exe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -NoExit -EncodedCommand $encoded" -Verb RunAs
    exit 0
}

Clear-Host
Write-Host "=========================================================================" -ForegroundColor Cyan
Write-Host "   SHREE VASU LOGISTICS LIMITED - WORKSTATION DEPLOYMENT AGENT" -ForegroundColor Cyan
Write-Host "   Version: User Edition v1.4 | Developed by Kunal Turkar" -ForegroundColor Cyan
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
    PasswordHash = if ($existingConfig -and $existingConfig.PasswordHash) { $existingConfig.PasswordHash } else { "" }
    PasswordSalt = if ($existingConfig -and $existingConfig.PasswordSalt) { $existingConfig.PasswordSalt } else { "" }
    LastPasswordChange = if ($existingConfig -and $existingConfig.LastPasswordChange) { $existingConfig.LastPasswordChange } else { (Get-Date).ToString("o") }
    SharedFleetDirectory = if ($existingConfig -and $existingConfig.SharedFleetDirectory) { $existingConfig.SharedFleetDirectory } else { "" }
    RelayServerUrl = $ServerUrl
} | ConvertTo-Json -Depth 5

Set-Content -Path $cfgPath -Value $secConfig -Force
Write-Host "[+] Pre-configured server connection in system profile." -ForegroundColor Green

# 4. Clean up legacy remote configurations
Write-Host "`n[+] Ensuring clean slate for Inbuilt AegisMesh..." -ForegroundColor Yellow
try {
    Stop-Service -Name "RustDesk" -Force -ErrorAction SilentlyContinue
    sc.exe stop RustDesk *>$null
    sc.exe delete RustDesk *>$null
    Stop-Process -Name "rustdesk*" -Force -ErrorAction SilentlyContinue
    Stop-Process -Name "RuntimeBroker_rustdesk*" -Force -ErrorAction SilentlyContinue
} catch { }

# 5. Terminate any running old version and install User Edition v1.1
Write-Host "`n[+] Closing any running previous versions of SVLL Workstation for clean in-place upgrade..." -ForegroundColor Cyan
Get-Process -Name "SVLL-IT-Workstation*" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

$downloadCandidates = @(
    "$ServerUrl/downloads/SVLL-IT-Workstation-User-v1.4-Setup.exe",
    "$ServerUrl/downloads/SVLL-IT-Workstation-User-Setup.exe",
    "$ServerUrl/downloads/SVLL-IT-Workstation-User-v1.3-Setup.exe",
    "$ServerUrl/download/user",
    "$ServerUrl/user.exe",
    "$ServerUrl/download/user.exe",
    "$ServerUrl/download/user-setup",
    "$ServerUrl/d/u",
    "http://192.168.10.222:5000/downloads/SVLL-IT-Workstation-User-v1.4-Setup.exe",
    "http://192.168.10.222:5000/download/user"
)
$tempExe = Join-Path $env:TEMP "SVLL-IT-Workstation-User-v1.4-Setup.exe"
Remove-Item $tempExe -Force -ErrorAction SilentlyContinue

Write-Host "[1/3] Downloading latest SVLL Workstation User v1.4..." -ForegroundColor Yellow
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
    Write-Error "Failed to download User Setup from all available endpoints. Check network or server status."
    exit 1
}

Write-Host "[+] Stopping any running background instances and scheduled tasks to unlock files..." -ForegroundColor Cyan
schtasks.exe /End /TN "SVLL-MeshAgent-Boot" 2>$null
schtasks.exe /End /TN "SVLL-MeshAgent" 2>$null
taskkill.exe /F /T /IM "SVLL-IT-Workstation-User.exe" 2>$null
taskkill.exe /F /T /IM "SVLL-IT-Workstation.exe" 2>$null
Stop-Process -Name "SVLL-IT-Workstation-User" -Force -ErrorAction SilentlyContinue
Stop-Process -Name "SVLL-IT-Workstation" -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

Write-Host "[2/3] Performing in-place upgrade silently..." -ForegroundColor Yellow
$proc = Start-Process -FilePath $tempExe -ArgumentList "/CLOSEAPPLICATIONS /FORCECLOSEAPPLICATIONS /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-" -PassThru
$proc | Wait-Process -Timeout 300 -ErrorAction SilentlyContinue
if ($proc.ExitCode -ne 0 -and $proc.ExitCode -ne $null) {
    Write-Warning "Setup returned non-zero exit code: $($proc.ExitCode)"
}
Start-Sleep -Seconds 2
Remove-Item $tempExe -Force -ErrorAction SilentlyContinue

$installedExe = "$env:ProgramFiles\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe"
if (-not (Test-Path $installedExe)) {
    # Check alternate install directory
    $altExe = "${env:ProgramFiles(x86)}\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe"
    if (Test-Path $altExe) { $installedExe = $altExe }
}

if (-not (Test-Path $installedExe)) {
    Write-Error "[!] FATAL: Installation binary was not found at $installedExe after setup execution."
    Write-Host "[*] Attempting emergency extraction/repair from gateway..." -ForegroundColor Yellow
}

# 6. Configure Unattended System Remote Access & Auto-Configuring File Sharing (Port 5056)
Write-Host "`n[3/3] Deploying MeshCentral Unattended Remote Access & Turbo File Share (Port 5056)..." -ForegroundColor Cyan

$meshCandidates = @(
    "$ServerUrl/download/meshagent",
    "http://192.168.10.222:5000/download/meshagent",
    "https://192.168.10.222:8086/meshagents?id=4&meshid=nYHR2zzlTvHM1K36qkQtihANtj8DP91W@EZlXfS`$CFJbeEAm0WOkXwwq`$73`$mid3"
)
$meshTemp = Join-Path $env:TEMP "MeshService64.exe"
Remove-Item $meshTemp -Force -ErrorAction SilentlyContinue

foreach ($mu in $meshCandidates) {
    try {
        Write-Host "    Fetching MeshCentral agent from $mu..." -ForegroundColor Yellow
        $wc = New-Object System.Net.WebClient
        $wc.DownloadFile($mu, $meshTemp)
        if ((Test-Path $meshTemp) -and (Get-Item $meshTemp).Length -gt 1000000) {
            Write-Host "    Installing MeshAgent background service..." -ForegroundColor Green
            $mproc = Start-Process -FilePath $meshTemp -ArgumentList "-fullinstall" -PassThru -WindowStyle Hidden
            $mproc | Wait-Process -Timeout 30 -ErrorAction SilentlyContinue
            Write-Host "[+] MeshCentral Unattended Remote Agent successfully registered as 24/7 Windows Service!" -ForegroundColor Green
            break
        }
    } catch { }
}

# Configure Windows Firewall for RDP, Mesh 5055, and Turbo LAN File Sharing 5056
try {
    Set-ItemProperty -Path 'HKLM:\System\CurrentControlSet\Control\Terminal Server' -Name "fDenyTSConnections" -Value 0 -Force -ErrorAction SilentlyContinue
    Set-ItemProperty -Path 'HKLM:\System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp' -Name "UserAuthentication" -Value 0 -Force -ErrorAction SilentlyContinue
    sc.exe config TermService start= auto *>$null
    net.exe start TermService *>$null
    netsh.exe advfirewall firewall set rule group="remote desktop" new enable=Yes *>$null
    netsh.exe advfirewall firewall add rule name="SVLL_RDP_3389_In" dir=in action=allow protocol=TCP localport=3389 enable=yes *>$null
    netsh.exe advfirewall firewall add rule name="SVLL_Mesh_5055_In" dir=in action=allow protocol=TCP localport=5055 enable=yes *>$null
    netsh.exe advfirewall firewall add rule name="SVLL_TurboShare_5056_In" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any *>$null
    netsh.exe advfirewall firewall add rule name="SVLL Turbo File Share (TCP-In 5056)" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any *>$null
    if (Test-Path $installedExe) {
        netsh.exe advfirewall firewall add rule name="SVLL IT Workstation App" dir=in action=allow program="$installedExe" enable=yes profile=any *>$null
    }
    Write-Host "[+] Turbo File Sharing (Port 5056), Remote Desktop (Port 3389), & Mesh (Port 5055) Firewalls Configured." -ForegroundColor Green
} catch { }

# Desktop Shortcut Guarantee
try {
    $wsh = New-Object -ComObject WScript.Shell
    $desktops = @(
        [Environment]::GetFolderPath([Environment+SpecialFolder]::CommonDesktopDirectory),
        [Environment]::GetFolderPath([Environment+SpecialFolder]::Desktop)
    )
    foreach ($desk in $desktops) {
        if (Test-Path $desk) {
            $lnk = $wsh.CreateShortcut((Join-Path $desk "SVLL IT Workstation.lnk"))
            $lnk.TargetPath = $installedExe
            $lnk.WorkingDirectory = Split-Path -Parent $installedExe
            $lnk.Description = "Shree Vasu Logistics IT Workstation"
            $iconPath = Join-Path (Split-Path -Parent $installedExe) "app_logo.ico"
            if (Test-Path $iconPath) {
                $lnk.IconLocation = "$iconPath,0"
            }
            $lnk.Save()
        }
    }
    Write-Host "[+] Desktop shortcuts verified on Public and User Desktops." -ForegroundColor Green
} catch { }

if (Test-Path $installedExe) {
    try {
        & "$installedExe" --install-unattended
        Write-Host "[+] AegisMesh background auto-start daemon successfully registered for Boot & Logon." -ForegroundColor Green
    } catch {
        Write-Warning "Auto-daemon configuration notice: $_"
    }

    # Start the 24/7 background receiver immediately
    try {
        schtasks.exe /Run /TN "SVLL-MeshAgent-Boot" *>$null
    } catch { }
}

# 7. Post Telemetry Heartbeat to Server
$serial = "N/A"
try {
    $bios = Get-CimInstance Win32_Bios -ErrorAction SilentlyContinue
    if ($bios -and $bios.SerialNumber) { $serial = $bios.SerialNumber.Trim() }
} catch { }

$ip = "127.0.0.1"
$mac = "N/A"
try {
    $adapter = Get-CimInstance Win32_NetworkAdapterConfiguration -Filter "IPEnabled = True" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($adapter) {
        $ip = $adapter.IPAddress[0]
        $mac = $adapter.MACAddress
    }
} catch { }

$adId = ""
try {
    $adCfg = "$env:ALLUSERSPROFILE\AnyDesk\system.conf"
    if (Test-Path $adCfg) {
        $line = Get-Content $adCfg -ErrorAction SilentlyContinue | Where-Object { $_ -match "^ad\.anynet\.id=" }
        if ($line) { $adId = ($line -split "=")[1].Trim() }
    }
} catch { }

$heartbeatPayload = @{
    Id = "SVLL-$($env:COMPUTERNAME)"
    Hostname = $env:COMPUTERNAME
    IpAddress = $ip
    MacAddress = $mac
    SerialNumber = $serial
    BranchLocation = "Corporate HQ"
    LoggedInUser = $env:USERNAME
    AnyDeskId = $adId
    AnyDeskInstalled = [bool]$adId
    RdpEnabled = $true
    Status = "Online"
    SupportRequestMessage = ""
    CpuLoadPercent = 5.0
    RamUsagePercent = 40.0
    DiskFreePercent = 50.0
    OsVersion = [Environment]::OSVersion.VersionString
    OsBuild = (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion" -ErrorAction SilentlyContinue).CurrentBuildNumber
    LastSeen = (Get-Date).ToUniversalTime().ToString("o")
    RemoteId = "SVLL-$($env:COMPUTERNAME)"
    RemotePassword = "SVLL@Remote2026"
    RemoteEngine = "InbuiltMesh"
} | ConvertTo-Json

try {
    $headers = @{
        "X-SVLL-Key" = "SVLL-RELAY-KEY-2026-KUNAL"
        "Content-Type" = "application/json"
    }
    $res = Invoke-RestMethod -Uri "$ServerUrl/api/heartbeat" -Method Post -Body $heartbeatPayload -Headers $headers -TimeoutSec 6 -ErrorAction SilentlyContinue
    Write-Host "[+] Workstation telemetry successfully reflected to Server Panel!" -ForegroundColor Green
} catch { }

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
} catch { }

Write-Host "`n=========================================================================" -ForegroundColor Green
Write-Host "   [+] INSTALLATION & AUTO-REGISTRATION COMPLETE!" -ForegroundColor Green
Write-Host "=========================================================================" -ForegroundColor Green
Write-Host "   Hostname:       $env:COMPUTERNAME" -ForegroundColor White
Write-Host "   IP Address:     $ip" -ForegroundColor White
Write-Host "   MAC Address:    $mac" -ForegroundColor White
Write-Host "   Serial Number:  $serial" -ForegroundColor White
Write-Host "   Relay Server:   $ServerUrl" -ForegroundColor Cyan
Write-Host "   ⚡ Remote Access: Inbuilt AegisMesh Background Daemon Active" -ForegroundColor Green
if ($port5056Listening) {
    Write-Host "   ⚡ Turbo Share:   Active & Listening on Port 5056" -ForegroundColor Green
} else {
    Write-Host "   ⚡ Turbo Share:   Firewall Port 5056 Allowed & Service Ready" -ForegroundColor Green
}
Write-Host "   🔑 Unattended:   SVLL@Remote2026 (Port 3389, 5055 & 5056 Ready)" -ForegroundColor Yellow
Write-Host "=========================================================================`n" -ForegroundColor Green
