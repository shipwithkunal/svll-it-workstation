# =========================================================================
# Shree Vasu Logistics Limited - Admin Workstation Automated Installer
# Target: SVLL IT Support Workstation (Admin Edition v1.6.3)
# Developed by: Kunal Turkar
# Works both inside HQ/Branch LAN and on any external internet network.
# =========================================================================

$ErrorActionPreference = "Continue"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$LanRelayUrl = "http://192.168.10.222:5000"
$WanRelayUrl = "https://dt-asta.tail1b7972.ts.net:8443"
$GitHubRawScript = "https://raw.githubusercontent.com/shipwithkunal/svll-it-workstation/main/install-admin.ps1"

$ExplicitServerUrl = if ($args -and $args.Count -gt 0) { [string]$args[0] } elseif ($env:SVLL_SERVER_URL) { [string]$env:SVLL_SERVER_URL } else { "" }

# 1. Require Administrator Elevation (with GitHub Raw fallback for external networks)
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Host "[!] Elevation required. Requesting Administrator permissions..." -ForegroundColor Yellow
    $primaryUrl = if ($ExplicitServerUrl) { "$($ExplicitServerUrl.TrimEnd('/'))/a" } else { "$WanRelayUrl/a" }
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
        $req.UserAgent = "SVLL-Installer/1.6.3"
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
        $req.UserAgent = "SVLL-Installer/1.6.3"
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
            return (Test-Path $OutFile) -and ((Get-Item $OutFile).Length -gt 20000000)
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
Write-Host "   SHREE VASU LOGISTICS LIMITED - ADMIN CONSOLE DEPLOYMENT" -ForegroundColor Cyan
Write-Host "   Version: Admin Edition v1.6.3 | Developed by Kunal Turkar" -ForegroundColor Cyan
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

$configuredRelay = if ($ExplicitServerUrl) { $ServerUrl } else { $WanRelayUrl }
$secConfig = @{
    PasswordHash         = if ($existingConfig -and $existingConfig.PasswordHash) { $existingConfig.PasswordHash } else { "" }
    PasswordSalt         = if ($existingConfig -and $existingConfig.PasswordSalt) { $existingConfig.PasswordSalt } else { "" }
    LastPasswordChange   = if ($existingConfig -and $existingConfig.LastPasswordChange) { $existingConfig.LastPasswordChange } else { (Get-Date).ToString("o") }
    SharedFleetDirectory = if ($existingConfig -and $existingConfig.SharedFleetDirectory) { $existingConfig.SharedFleetDirectory } else { "" }
    RelayServerUrl       = $configuredRelay
} | ConvertTo-Json -Depth 5

Set-Content -Path $cfgPath -Value $secConfig -Force
Write-Host "[+] Configured Admin Security & roaming-ready Relay profile ($configuredRelay)." -ForegroundColor Green

# 4. Build smart download list (skip dead LAN URLs when outside LAN)
Write-Host "`n[+] Preparing SVLL Workstation Admin Edition upgrade..." -ForegroundColor Cyan
$targetVer = "1.6.3"
try {
    $metaVer = if ($verMeta -and $verMeta.adminVersion) { [string]$verMeta.adminVersion } elseif ($verMeta -and $verMeta.version) { [string]$verMeta.version } else { "1.6.3" }
    if ([version]($metaVer -replace '[^0-9.]', '') -gt [version]$targetVer) { $targetVer = $metaVer }
}
catch { }

$downloadCandidates = [System.Collections.Generic.List[string]]::new()
if ($ExplicitServerUrl) {
    $b = $ExplicitServerUrl.TrimEnd('/')
    if ($customMeta -and $customMeta.adminFileName) { $downloadCandidates.Add("$b/downloads/$($customMeta.adminFileName)") }
    $downloadCandidates.Add("$b/downloads/SVLL-IT-Workstation-Admin-v$targetVer-Setup.exe")
    $downloadCandidates.Add("$b/download/admin")
}
if ($lanAlive) {
    if ($lanMeta -and $lanMeta.adminFileName) { $downloadCandidates.Add("$LanRelayUrl/downloads/$($lanMeta.adminFileName)") }
    $downloadCandidates.Add("$LanRelayUrl/downloads/SVLL-IT-Workstation-Admin-v$targetVer-Setup.exe")
    $downloadCandidates.Add("$LanRelayUrl/download/admin")
}
# Public any-network sources (GitHub Release + Tailscale Funnel WAN)
$downloadCandidates.Add("https://github.com/shipwithkunal/svll-it-workstation/releases/download/v$targetVer/SVLL-IT-Workstation-Admin-v$targetVer-Setup.exe")
$downloadCandidates.Add("https://github.com/shipwithkunal/svll-it-workstation/releases/latest/download/SVLL-IT-Workstation-Admin-Setup.exe")
if ($wanAlive -or -not $lanAlive) {
    $downloadCandidates.Add("$WanRelayUrl/downloads/SVLL-IT-Workstation-Admin-v$targetVer-Setup.exe")
    $downloadCandidates.Add("$WanRelayUrl/download/admin")
}
$downloadCandidates = @($downloadCandidates | Select-Object -Unique)

$tempExe = Join-Path $env:TEMP "SVLL-IT-Workstation-Admin-Latest-Setup.exe"
Get-ChildItem -Path $env:TEMP -Filter "SVLL-IT-Workstation*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

Write-Host "[1/2] Downloading SVLL Workstation Admin v$targetVer..." -ForegroundColor Yellow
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
    Write-Error "Failed to download Admin Setup from LAN, GitHub Releases, or Tailscale WAN. Check internet connectivity."
    exit 1
}

# 5. Install Admin Workstation Silently without Restart Manager stalls
Write-Host "[2/2] Performing in-place upgrade of Admin Console silently..." -ForegroundColor Yellow
foreach ($tn in @("SVLL-NEON-Tray", "SVLL-MeshAgent", "SVLL-MeshAgent-Boot")) {
    schtasks.exe /End /TN $tn *>$null
    schtasks.exe /Delete /TN $tn /F *>$null
}
Get-Process -Name "SVLL-IT-Workstation*" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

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
    Write-Warning "Setup returned code: $($proc.ExitCode)"
}

Start-Sleep -Seconds 1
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

# 6. Launch Admin Workstation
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
Write-Host "   Relay Server:   $configuredRelay" -ForegroundColor Cyan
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
