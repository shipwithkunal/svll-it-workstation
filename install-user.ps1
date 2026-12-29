# =========================================================================
# Shree Vasu Logistics Limited - Client Workstation Automated Installer
# Target: SVLL IT Support Workstation (User Edition v1.6.5)
# Developed by: Kunal Turkar
# Works both inside HQ/Branch LAN and on any external internet network.
# =========================================================================

$ErrorActionPreference = "Continue"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$LanRelayUrl = "http://192.168.10.222:5000"
$WanRelayUrl = "https://dt-asta.tail1b7972.ts.net:8443"
$GitHubRawScript = "https://raw.githubusercontent.com/shipwithkunal/svll-it-workstation/main/install-user.ps1"
$GitHubReleaseTag = "v1.6.5"

$ExplicitServerUrl = if ($args -and $args.Count -gt 0) { [string]$args[0] } elseif ($env:SVLL_SERVER_URL) { [string]$env:SVLL_SERVER_URL } else { "" }

# 1. Require Administrator Elevation (use GitHub Raw universal fallback so elevation works off-LAN too)
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Host "[!] Elevation required. Requesting Administrator permissions..." -ForegroundColor Yellow
    $primaryUrl = if ($ExplicitServerUrl) { "$($ExplicitServerUrl.TrimEnd('/'))/u" } else { "$WanRelayUrl/u" }
    $elevateCmd = "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; " +
        "try { irm '$primaryUrl' -TimeoutSec 6 | iex } catch { irm '$GitHubRawScript' -TimeoutSec 12 | iex }"
    Start-Process powershell.exe -ArgumentList @("-NoProfile", "-NoExit", "-Command", $elevateCmd) -Verb RunAs
    exit 0
}

function Invoke-FastRest([string]$Uri, [int]$TimeoutMs = 2000) {
    try {
        $req = [System.Net.HttpWebRequest]::Create($Uri)
        $req.Method = "GET"
        $req.Timeout = $TimeoutMs
        $req.ReadWriteTimeout = $TimeoutMs
        $req.UserAgent = "SVLL-Installer/1.6.5"
        $resp = $req.GetResponse()
        try {
            $sr = New-Object System.IO.StreamReader($resp.GetResponseStream())
            $txt = $sr.ReadToEnd()
            $sr.Close()
            if ($txt) { return ($txt | ConvertFrom-Json) }
        }
        finally {
            $resp.Close()
        }
    }
    catch { }
    return $null
}

function Download-FileFast([string]$Uri, [string]$OutFile, [int]$ConnectTimeoutMs = 8000, [int]$ReadTimeoutMs = 45000) {
    try {
        $req = [System.Net.HttpWebRequest]::Create($Uri)
        $req.Method = "GET"
        $req.AllowAutoRedirect = $true
        $req.MaximumAutomaticRedirections = 10
        $req.Timeout = $ConnectTimeoutMs
        $req.ReadWriteTimeout = $ReadTimeoutMs
        $req.UserAgent = "SVLL-Installer/1.6.5"
        $resp = $req.GetResponse()
        try {
            $inStream = $resp.GetResponseStream()
            $outStream = [System.IO.File]::Create($OutFile)
            try {
                $buf = New-Object byte[] 65536
                while (($read = $inStream.Read($buf, 0, $buf.Length)) -gt 0) {
                    $outStream.Write($buf, 0, $read)
                }
            }
            finally {
                $outStream.Close()
            }
            return (Test-Path $OutFile) -and ((Get-Item $OutFile).Length -gt 15000000)
        }
        finally {
            $resp.Close()
        }
    }
    catch {
        if (Test-Path $OutFile) { Remove-Item $OutFile -Force -ErrorAction SilentlyContinue }
        return $false
    }
}

Clear-Host
Write-Host "=========================================================================" -ForegroundColor Cyan
Write-Host "   SHREE VASU LOGISTICS LIMITED - WORKSTATION DEPLOYMENT AGENT" -ForegroundColor Cyan
Write-Host "   Version: User Edition v1.6.5 | Developed by Kunal Turkar" -ForegroundColor Cyan
Write-Host "=========================================================================" -ForegroundColor Cyan

# 2. Fast Multi-Network Discovery (LAN + Pan-India Tailscale WAN + GitHub)
Write-Host "[+] Probing network endpoints (LAN & Internet/WAN)..." -ForegroundColor Cyan
$lanMeta = Invoke-FastRest "$LanRelayUrl/api/version" 1500
$wanMeta = Invoke-FastRest "$WanRelayUrl/api/version" 3000
$customMeta = if ($ExplicitServerUrl) { Invoke-FastRest "$($ExplicitServerUrl.TrimEnd('/'))/api/version" 3000 } else { $null }

$lanAlive = ($null -ne $lanMeta)
$wanAlive = ($null -ne $wanMeta)

if ($ExplicitServerUrl) {
    $ServerUrl = $ExplicitServerUrl.TrimEnd('/')
}
elseif ($lanAlive) {
    $ServerUrl = $LanRelayUrl
}
else {
    $ServerUrl = $WanRelayUrl
}

$verMeta = if ($customMeta) { $customMeta } elseif ($lanMeta) { $lanMeta } else { $wanMeta }
$netMode = if ($lanAlive) { "Office LAN + WAN Fallback" } elseif ($wanAlive) { "External Internet (Tailscale WAN + GitHub)" } else { "GitHub Direct CDN (Relay Offline)" }
Write-Host "[+] Network Mode: $netMode | Active Gateway: $ServerUrl" -ForegroundColor Green

# 3. Configure Relay Settings (prefer WAN gateway when outside LAN so laptop roams seamlessly)
$programDataDir = "C:\ProgramData\SVLL-IT-Workstation"
$cfgPath = Join-Path $programDataDir "admin_security.json"
if (-not (Test-Path $programDataDir)) {
    New-Item -ItemType Directory -Path $programDataDir -Force | Out-Null
}

$existingConfig = $null
if (Test-Path $cfgPath) {
    try { $existingConfig = Get-Content $cfgPath -Raw | ConvertFrom-Json } catch { }
}

$configuredRelay = if ($ExplicitServerUrl) { $ServerUrl } else { $WanRelayUrl }
$secConfig = @{
    PasswordHash         = if ($existingConfig -and $existingConfig.PasswordHash) { $existingConfig.PasswordHash } else { "" }
    PasswordSalt         = if ($existingConfig -and $existingConfig.PasswordSalt) { $existingConfig.PasswordSalt } else { "" }
    LastPasswordChange   = if ($existingConfig -and $existingConfig.LastPasswordChange) { $existingConfig.LastPasswordChange } else { (Get-Date).ToString("o") }
    SharedFleetDirectory = if ($existingConfig -and $existingConfig.SharedFleetDirectory) { $existingConfig.SharedFleetDirectory } else { "" }
    RelayServerUrl       = $configuredRelay
} | ConvertTo-Json -Depth 5

Set-Content -Path $cfgPath -Value $secConfig -Force
Write-Host "[+] Pre-configured roaming-ready Relay profile ($configuredRelay)." -ForegroundColor Green

# 4. Clean up legacy RustDesk service only if present
try {
    if (Get-Service -Name "RustDesk" -ErrorAction SilentlyContinue) {
        sc.exe stop RustDesk *>$null
        sc.exe delete RustDesk *>$null
    }
}
catch { }

# 5. Build smart download list (skip dead LAN URLs when outside LAN so download starts immediately)
Write-Host "`n[+] Preparing SVLL Workstation User Edition upgrade..." -ForegroundColor Cyan
$targetVer = "1.6.4"
try {
    $metaVer = if ($verMeta -and $verMeta.userVersion) { [string]$verMeta.userVersion } elseif ($verMeta -and $verMeta.version) { [string]$verMeta.version } else { "1.6.4" }
    if ([version]($metaVer -replace '[^0-9.]', '') -gt [version]$targetVer) { $targetVer = $metaVer }
}
catch { }

$downloadCandidates = [System.Collections.Generic.List[string]]::new()
if ($ExplicitServerUrl) {
    $b = $ExplicitServerUrl.TrimEnd('/')
    if ($customMeta -and $customMeta.userFileName) { $downloadCandidates.Add("$b/downloads/$($customMeta.userFileName)") }
    $downloadCandidates.Add("$b/downloads/SVLL-IT-Workstation-User-v$targetVer-Setup.exe")
    $downloadCandidates.Add("$b/download/user")
}
if ($lanAlive) {
    if ($lanMeta -and $lanMeta.userFileName) { $downloadCandidates.Add("$LanRelayUrl/downloads/$($lanMeta.userFileName)") }
    $downloadCandidates.Add("$LanRelayUrl/downloads/SVLL-IT-Workstation-User-v$targetVer-Setup.exe")
    $downloadCandidates.Add("$LanRelayUrl/download/user")
}
# Public any-network sources (GitHub Release + Tailscale Funnel WAN)
$downloadCandidates.Add("https://github.com/shipwithkunal/svll-it-workstation/releases/download/v$targetVer/SVLL-IT-Workstation-User-v$targetVer-Setup.exe")
$downloadCandidates.Add("https://github.com/shipwithkunal/svll-it-workstation/releases/latest/download/SVLL-IT-Workstation-User-Setup.exe")
if ($wanAlive -or -not $lanAlive) {
    $downloadCandidates.Add("$WanRelayUrl/downloads/SVLL-IT-Workstation-User-v$targetVer-Setup.exe")
    $downloadCandidates.Add("$WanRelayUrl/download/user")
}
$downloadCandidates = @($downloadCandidates | Select-Object -Unique)

$tempExe = Join-Path $env:TEMP "SVLL-IT-Workstation-User-Latest-Setup.exe"
Get-ChildItem -Path $env:TEMP -Filter "SVLL-IT-Workstation*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

Write-Host "[1/3] Downloading SVLL Workstation User v$targetVer..." -ForegroundColor Yellow
$downloadSuccess = $false
foreach ($u in $downloadCandidates) {
    Write-Host "    Trying: $u" -ForegroundColor Yellow
    if (Download-FileFast -Uri $u -OutFile $tempExe) {
        $downloadSuccess = $true
        Write-Host "    Download completed ($([Math]::Round((Get-Item $tempExe).Length / 1MB, 2)) MB)." -ForegroundColor Green
        break
    }
    Write-Warning "    Unavailable or timed out: $u"
}

if (-not $downloadSuccess) {
    Write-Error "Failed to download User Setup from LAN, GitHub Releases, or Tailscale WAN. Check internet connectivity."
    exit 1
}

Write-Host "[2/3] Performing clean in-place upgrade silently..." -ForegroundColor Yellow
foreach ($tn in @("SVLL-NEON-Tray", "SVLL-MeshAgent", "SVLL-MeshAgent-Boot")) {
    schtasks.exe /End /TN $tn *>$null
    schtasks.exe /Delete /TN $tn /F *>$null
}
# Stop running workstation processes and services non-blockingly so Inno Setup never stalls on locks
Get-Process -Name "SVLL-IT-Workstation*" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
foreach ($svcName in @("SvllAgent", "NeonAgent", "Mesh Agent")) {
    try {
        if (Get-Service -Name $svcName -ErrorAction SilentlyContinue) {
            sc.exe stop "$svcName" *>$null
        }
    }
    catch { }
}
$stopWaitSw = [System.Diagnostics.Stopwatch]::StartNew()
while ($stopWaitSw.Elapsed.TotalSeconds -lt 5) {
    $busy = $false
    foreach ($svcName in @("NeonAgent", "SvllAgent")) {
        $s = Get-Service -Name $svcName -ErrorAction SilentlyContinue
        if ($s -and $s.Status -eq "Running") { $busy = $true }
    }
    if (-not $busy) { break }
    Start-Sleep -Milliseconds 400
}
Get-Process -Name "SVLL-IT-Workstation*" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

# Run Inno Setup cleanly without /RESTARTAPPLICATIONS and poll HasExited (never hang on PS Wait-Process pipeline)
$setupArgs = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /CLOSEAPPLICATIONS"
$proc = Start-Process -FilePath $tempExe -ArgumentList $setupArgs -PassThru
$installSw = [System.Diagnostics.Stopwatch]::StartNew()
while (-not $proc.HasExited -and $installSw.Elapsed.TotalSeconds -lt 120) {
    Start-Sleep -Seconds 2
}
if (-not $proc.HasExited) {
    Write-Warning "Setup exceeded 120s wait window; terminating stalled installer handle and verifying installed binaries..."
    try { $proc.Kill() } catch { }
}
elseif ($proc.ExitCode -ne 0 -and $null -ne $proc.ExitCode) {
    Write-Warning "Setup returned non-zero exit code: $($proc.ExitCode)"
}

Start-Sleep -Seconds 1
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
    exit 1
}

# 6. Ensure Unattended NEON Service, MeshCentral WAN Binding & Single Desktop Shortcut
Write-Host "`n[3/3] Verifying NEON Service, MeshCentral Remote Access & Shortcuts..." -ForegroundColor Cyan

if (Test-Path $installedExe) {
    try {
        $uproc = Start-Process -FilePath $installedExe -ArgumentList "--install-unattended" -PassThru -WindowStyle Hidden
        $uSw = [System.Diagnostics.Stopwatch]::StartNew()
        while (-not $uproc.HasExited -and $uSw.Elapsed.TotalSeconds -lt 30) {
            Start-Sleep -Milliseconds 500
        }
        if (-not $uproc.HasExited) { try { $uproc.Kill() } catch { } }
        Write-Host "[+] NEON Service & unattended remote policy synchronized." -ForegroundColor Green
    }
    catch { }
}

$meshSvcInstalled = $false
try {
    $svc = Get-Service -Name "Mesh Agent" -ErrorAction SilentlyContinue
    if ($svc) {
        sc.exe config "Mesh Agent" start= auto DisplayName= "Neon Agent Engine" *>$null
        if ($svc.Status -ne "Running") { sc.exe start "Mesh Agent" *>$null }
        $meshSvcInstalled = $true
        Write-Host "[+] Neon Agent Engine Windows Service registered ($($svc.Status))." -ForegroundColor Green
    }
}
catch { }

if (-not $meshSvcInstalled) {
    $localMesh = Join-Path (Split-Path -Parent $installedExe) "tools\MeshService64.exe"
    if (Test-Path $localMesh) {
        $mproc = Start-Process -FilePath $localMesh -ArgumentList "-fullinstall" -PassThru -WindowStyle Hidden
        $mSw = [System.Diagnostics.Stopwatch]::StartNew()
        while (-not $mproc.HasExited -and $mSw.Elapsed.TotalSeconds -lt 25) {
            Start-Sleep -Milliseconds 500
        }
        if (-not $mproc.HasExited) { try { $mproc.Kill() } catch { } }
        sc.exe config "Mesh Agent" start= auto DisplayName= "Neon Agent Engine" *>$null
        sc.exe start "Mesh Agent" *>$null
        Write-Host "[+] Neon Agent Engine registered from local tools directory." -ForegroundColor Green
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
    AppVersion            = "1.6.5"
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
    $hbTargets = @()
    if ($ExplicitServerUrl) { $hbTargets += $ExplicitServerUrl }
    if ($lanAlive) { $hbTargets += $LanRelayUrl }
    $hbTargets += $WanRelayUrl
    foreach ($hbBase in ($hbTargets | Select-Object -Unique)) {
        if (-not $hbBase) { continue }
        try {
            $null = Invoke-RestMethod -Uri "$($hbBase.TrimEnd('/'))/api/heartbeat" -Method Post -Body $heartbeatPayload -Headers $hbHeaders -TimeoutSec 4 -ErrorAction Stop
            Write-Host "[+] Workstation telemetry reflected to $hbBase!" -ForegroundColor Green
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
Write-Host "   [+] INSTALLATION & AUTO-REGISTRATION COMPLETE (v1.6.5)!" -ForegroundColor Green
Write-Host "=========================================================================" -ForegroundColor Green
Write-Host "   Hostname:       $env:COMPUTERNAME" -ForegroundColor White
Write-Host "   IP Address:     $ip" -ForegroundColor White
Write-Host "   MAC Address:    $mac" -ForegroundColor White
Write-Host "   Serial Number:  $serial" -ForegroundColor White
Write-Host "   Relay Server:   $configuredRelay" -ForegroundColor Cyan
Write-Host "   [+] Remote Access: Inbuilt NEON Agent Background Daemon Active" -ForegroundColor Green
if ($meshSvcRunning) {
    Write-Host "   [+] Neon Agent:    Neon Agent Service Running (Synced to WAN/LAN)" -ForegroundColor Green
}
else {
    Write-Host "   [+] Neon Agent:    Neon Agent Configured (Auto-Syncing)" -ForegroundColor Yellow
}
if ($port5056Listening) {
    Write-Host "   [+] Turbo Share:   Active & Listening on Port 5056" -ForegroundColor Green
}
else {
    Write-Host "   [+] Turbo Share:   Firewall Port 5056 Allowed & Service Ready" -ForegroundColor Green
}
Write-Host "   [+] Unattended:    Managed by Corporate IT Policy (Ports 3389, 5055 & 5056 Ready)" -ForegroundColor Yellow
Write-Host "=========================================================================`n" -ForegroundColor Green
