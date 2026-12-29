# =========================================================================
# Shree Vasu Logistics Limited - GitHub Release Publisher
# Developed by: Kunal Turkar
# Publishes Workstation v1.1 (Client & Admin) and Server v1.1 Releases to GitHub
# =========================================================================

param(
    [string]$Target = "all" # "all", "client", "server"
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectRoot = Split-Path -Parent $scriptDir
$releaseDir = Join-Path $projectRoot "release"
$publishAdminDir = Join-Path $projectRoot "publish-admin"
$publishUserDir = Join-Path $projectRoot "publish-user"
$backendDir = Join-Path $projectRoot "backend\SvllRelayServer"

Write-Host "Fetching GitHub credentials..." -ForegroundColor Cyan
$token = $env:GITHUB_TOKEN

if (-not $token) {
    $mcpPath = "$env:USERPROFILE\.gemini\config\mcp_config.json"
    if (Test-Path $mcpPath) {
        try {
            $mcpJson = Get-Content $mcpPath -Raw | ConvertFrom-Json
            if ($mcpJson.mcpServers.github.headers.Authorization) {
                $token = $mcpJson.mcpServers.github.headers.Authorization
            }
        } catch { }
    }
}

if (-not $token) {
    $pinfo = New-Object System.Diagnostics.ProcessStartInfo
    $pinfo.FileName = "git.exe"
    $pinfo.Arguments = "credential fill"
    $pinfo.UseShellExecute = $false
    $pinfo.RedirectStandardInput = $true
    $pinfo.RedirectStandardOutput = $true
    $pinfo.CreateNoWindow = $true

    $proc = [System.Diagnostics.Process]::Start($pinfo)
    $proc.StandardInput.WriteLine("protocol=https")
    $proc.StandardInput.WriteLine("host=github.com")
    $proc.StandardInput.Close()

    while (-not $proc.StandardOutput.EndOfStream) {
        $line = $proc.StandardOutput.ReadLine()
        if ($line.StartsWith("password=")) {
            $token = $line.Substring(9)
            break
        }
    }
    if (-not $proc.WaitForExit(5000)) {
        try { $proc.Kill() } catch { }
    }
}

if (-not $token) {
    throw "GitHub token could not be retrieved from environment or git credential manager."
}

$repo = "shipwithkunal/svll-it-workstation"
$headers = @{
    "Authorization" = "token " + $token
    "User-Agent"    = "SVLL-Release-Script"
    "Accept"        = "application/vnd.github.v3+json"
}

function Publish-GitHubRelease {
    param(
        [string]$Tag,
        [string]$ReleaseName,
        [string]$NotesPath,
        [array]$Assets
    )

    $body = if (Test-Path $NotesPath) { [System.IO.File]::ReadAllText($NotesPath, [System.Text.Encoding]::UTF8) } else { "$ReleaseName" }

    Write-Host "`n============================================================" -ForegroundColor Cyan
    Write-Host "  Publishing GitHub Release: $Tag ($ReleaseName)" -ForegroundColor Cyan
    Write-Host "============================================================" -ForegroundColor Cyan

    # 1. Check if release already exists
    Write-Host "Checking if release '$Tag' exists..." -ForegroundColor Yellow
    $release = $null
    try {
        $existing = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases/tags/$Tag" -Headers $headers -Method Get
        if ($existing -and $existing.id) {
            $release = $existing
            Write-Host ("Found existing release ID: " + $release.id) -ForegroundColor Green
        }
    } catch { }

    # 2. Create release if not found
    if (-not $release) {
        Write-Host "Creating GitHub Release '$Tag'..." -ForegroundColor Yellow
        $payload = @{
            tag_name         = $Tag
            target_commitish = "main"
            name             = $ReleaseName
            body             = $body
            draft            = $false
            prerelease       = $false
        } | ConvertTo-Json

        $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases" -Headers $headers -Method Post -Body $payload -ContentType "application/json; charset=utf-8"
        Write-Host ("Created Release ID: " + $release.id) -ForegroundColor Green
    }

    $releaseId = $release.id
    $uploadBase = "https://uploads.github.com/repos/" + $repo + "/releases/" + $releaseId + "/assets"

    # Fetch existing assets on the release
    $existingAssets = Invoke-RestMethod -Uri ("https://api.github.com/repos/" + $repo + "/releases/" + $releaseId + "/assets") -Headers $headers -Method Get

    foreach ($asset in $Assets) {
        $assetPath = $asset.Path
        $assetName = $asset.Name
        $assetType = $asset.Type

        if (-not $assetPath -or -not (Test-Path $assetPath)) {
            Write-Warning ("Asset not found: " + $assetPath)
            continue
        }

        $sizeMb = [Math]::Round(((Get-Item $assetPath).Length / 1MB), 2)

        # If asset already exists, check if size matches, otherwise replace
        if ($existingAssets) {
            $match = $existingAssets | Where-Object { $_.name -eq $assetName }
            if ($match -and $match.size -eq (Get-Item $assetPath).Length) {
                Write-Host ("Asset " + $match.name + " already exists with matching size (" + $sizeMb + " MB), skipping.") -ForegroundColor Green
                continue
            }
            elseif ($match) {
                Write-Host ("Deleting existing asset " + $match.name + " to re-upload...") -ForegroundColor Yellow
                Invoke-RestMethod -Uri ("https://api.github.com/repos/" + $repo + "/releases/assets/" + $match.id) -Headers $headers -Method Delete
                Start-Sleep -Seconds 10
            }
        }

        Write-Host ("Uploading " + $assetName + " (" + $sizeMb + " MB)...") -ForegroundColor Cyan
        $uploadUri = $uploadBase + "?name=" + $assetName

        $retryCount = 0
        $uploaded = $false

        while ($retryCount -lt 4 -and -not $uploaded) {
            try {
                $retryCount++
                $curlOutput = & curl.exe -s -S -X POST `
                    -H ("Authorization: token " + $token) `
                    -H "User-Agent: SVLL-Release-Script" `
                    -H ("Content-Type: " + $assetType) `
                    --data-binary ("@" + $assetPath) `
                    $uploadUri

                $res = $curlOutput | ConvertFrom-Json
                if ($res -and $res.name -and ($res.state -eq "uploaded" -or $res.browser_download_url)) {
                    Write-Host ("Uploaded: " + $res.name + " -> " + $res.browser_download_url) -ForegroundColor Green
                    $uploaded = $true
                } else {
                    $errMsg = if ($res -and $res.message) { $res.message } else { $curlOutput }
                    throw ("Upload failed: " + $errMsg)
                }
            } catch {
                Write-Warning ("Upload attempt $retryCount failed: " + $_)
                if ($retryCount -lt 4) {
                    Write-Host "Waiting 10 seconds before retry..." -ForegroundColor Yellow
                    Start-Sleep -Seconds 10
                } else {
                    throw $_
                }
            }
        }
    }

    Write-Host "Release '$Tag' ready at: $($release.html_url)" -ForegroundColor Green
}

# -- 1. Publish Workstation v1.6.5 Release (Client & Admin) ---------------------------
if ($Target -eq "all" -or $Target -eq "client" -or $Target -eq "workstation") {
    $notesFile = Join-Path $releaseDir "RELEASE_NOTES_v1.6.5.md"
    if (-not (Test-Path $notesFile)) {
        @"
## SVLL IT Workstation v1.6.4 (Rust-Accelerated & Lean Release)

- **Rust Native Engines (`svll_core.dll`)**: Rewrote hot scanning, socket inspection, Win32 ICMP subnet sweeps, process/SHA-256 verification, RAM working-set trimming, USB Depot folder scan, and parallel storage cleanup in Rust.
- **CCTV Performance & Responsive UI**: Deferred `LibVLC` initialization asynchronously off the UI thread, paginated the 46-NVR sidebar to 14 cards/page, pre-probed NVRs in Rust batches, and fixed white-on-white controls.
- **USB Depot Rewrite**: Strictly scans only the selected folder by default (zero unintended recursion, eliminated double-scan race), plus individual file picker, extension filters, Up/Down queue reordering, and saved presets.
- **Enterprise Figma Card Overhaul & Contrast Guard**: Replaced line-by-line tool rows across Hubs with interactive card grids and enforced button text contrast in both Light and Dark themes.
- **Lean Packaging**: Eliminated duplicate third-party source/JRE bundles while preserving 100% of Hub 1-10 tools cleanly in-app.
"@ | Out-File -FilePath $notesFile -Encoding utf8
    }

    $checksumPath = Join-Path $releaseDir "CHECKSUMS.txt"
    $sumTargets = @(
        "SVLL-IT-Workstation-User-v1.6.5-Setup.exe",
        "SVLL-IT-Workstation-User-Setup.exe",
        "SVLL-IT-Workstation-Admin-v1.6.5-Setup.exe",
        "SVLL-IT-Workstation-Admin-Setup.exe"
    )
    $sumLines = @()
    foreach ($fn in $sumTargets) {
        $fp = Join-Path $releaseDir $fn
        if (Test-Path $fp) {
            $h = (Get-FileHash -Path $fp -Algorithm SHA256).Hash
            $sumLines += "$h  $fn"
        }
    }
    if ($sumLines.Count -gt 0) {
        [System.IO.File]::WriteAllLines($checksumPath, $sumLines, (New-Object System.Text.UTF8Encoding($false)))
    }

    $clientAssets = @(
        @{
            Path = Join-Path $releaseDir "SVLL-IT-Workstation-User-v1.6.5-Setup.exe"
            Name = "SVLL-IT-Workstation-User-v1.6.5-Setup.exe"
            Type = "application/vnd.microsoft.portable-executable"
        },
        @{
            Path = Join-Path $releaseDir "SVLL-IT-Workstation-Admin-v1.6.5-Setup.exe"
            Name = "SVLL-IT-Workstation-Admin-v1.6.5-Setup.exe"
            Type = "application/vnd.microsoft.portable-executable"
        },
        @{
            Path = Join-Path $releaseDir "SVLL-IT-Workstation-User-Setup.exe"
            Name = "SVLL-IT-Workstation-User-Setup.exe"
            Type = "application/vnd.microsoft.portable-executable"
        },
        @{
            Path = Join-Path $releaseDir "SVLL-IT-Workstation-Admin-Setup.exe"
            Name = "SVLL-IT-Workstation-Admin-Setup.exe"
            Type = "application/vnd.microsoft.portable-executable"
        },
        @{
            Path = $checksumPath
            Name = "CHECKSUMS.txt"
            Type = "text/plain"
        }
    )

    Publish-GitHubRelease `
        -Tag "v1.6.5" `
        -ReleaseName "SVLL IT Support Workstation v1.6.5 (Neon Agent & Master Admin Control Panel)" `
        -NotesPath $notesFile `
        -Assets $clientAssets
}

# -- 2. Publish Server v1.1 Release -------------------------------------------
if ($Target -eq "all" -or $Target -eq "server") {
    $serverAssets = @(
        @{
            Path = Join-Path $releaseDir "SVLL-Relay-Server-v1.1-win-x64.zip"
            Name = "SVLL-Relay-Server-v1.1-win-x64.zip"
            Type = "application/zip"
        },
        @{
            Path = Join-Path $backendDir "DEPLOY.md"
            Name = "DEPLOY.md"
            Type = "text/markdown"
        }
    )

    Publish-GitHubRelease `
        -Tag "server-v1.1" `
        -ReleaseName "SVLL IT Relay Server v1.1" `
        -NotesPath (Join-Path $releaseDir "RELEASE_NOTES_SERVER_v1.1.md") `
        -Assets $serverAssets
}

Write-Host "`n============================================================" -ForegroundColor Green
Write-Host "  ALL RELEASES PUBLISHED TO GITHUB SUCCESSFULLY!" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
