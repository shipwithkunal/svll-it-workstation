# =========================================================================
# Shree Vasu Logistics Limited - Automated Project Builder & Packager
# Developed by: Kunal Turkar
# Builds Dual Editions: Admin Edition & User Edition (v8.6)
# =========================================================================

param(
    [ValidateSet("All", "Admin", "User")]
    [string]$Edition = "All"
)

$ErrorActionPreference = "Stop"

$adminVer = "1.6.3"
$userVer = "1.6.3"
$buildAdmin = ($Edition -eq "All" -or $Edition -eq "Admin")
$buildUser = ($Edition -eq "All" -or $Edition -eq "User")

if (Test-Path "$env:ProgramFiles\dotnet\dotnet.exe") {
    $env:PATH = "$env:ProgramFiles\dotnet;$env:PATH"
}

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectRoot = Split-Path -Parent $scriptDir
$srcDir = Join-Path $projectRoot "src"
$publishAdminDir = Join-Path $projectRoot "publish-admin"
$publishUserDir = Join-Path $projectRoot "publish-user"
$installerDir = Join-Path $projectRoot "installer"
$releaseDir = Join-Path $projectRoot "release"

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "  Building SVLL IT Support Workstation (Admin v$adminVer / User v$userVer) [$Edition]" -ForegroundColor Cyan
Write-Host "  Project Directory: $projectRoot" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# Terminate running instances if any to avoid file locks
try { Get-Process -Name "SVLL-IT-Workstation*" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue } catch { }
Start-Sleep -Seconds 1

# 1. Verify .NET SDK
Write-Host "`n[1/5] Checking .NET SDK installation..." -ForegroundColor Yellow
$dotnetVersion = & dotnet --version
Write-Host "Detected .NET SDK version: $dotnetVersion" -ForegroundColor Green

# 1.5 Build Native Rust Core (svll_core.dll)
$rustCoreDir = Join-Path $projectRoot "native\svll_core"
if (Test-Path (Join-Path $rustCoreDir "Cargo.toml")) {
    $cargoBin = Join-Path $env:USERPROFILE ".cargo\bin"
    if (Test-Path $cargoBin) { $env:PATH = "$cargoBin;$env:PATH" }
    $winLibsBin = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\BrechtSanders.WinLibs.POSIX.UCRT*" -ErrorAction SilentlyContinue |
        ForEach-Object { Get-ChildItem $_.FullName -Directory -Filter "mingw64" -ErrorAction SilentlyContinue } |
        ForEach-Object { Join-Path $_.FullName "bin" } | Select-Object -First 1
    if ($winLibsBin -and (Test-Path $winLibsBin)) { $env:PATH = "$winLibsBin;$env:PATH" }
    $wingetLinks = Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Links"
    if (Test-Path $wingetLinks) { $env:PATH = "$wingetLinks;$env:PATH" }

    if (Get-Command cargo -ErrorAction SilentlyContinue) {
        Write-Host "`n[1.5/5] Compiling Rust Native Engine (svll_core.dll)..." -ForegroundColor Yellow
        Push-Location $rustCoreDir
        try {
            & cargo build --release --target x86_64-pc-windows-gnu
            if ($LASTEXITCODE -ne 0) { throw "Rust svll_core build failed with exit code $LASTEXITCODE" }
            $builtDll = Join-Path $rustCoreDir "target\x86_64-pc-windows-gnu\release\svll_core.dll"
            if (Test-Path $builtDll) {
                Copy-Item -Path $builtDll -Destination (Join-Path $srcDir "svll_core.dll") -Force
                Write-Host "[OK] Built and staged Rust svll_core.dll" -ForegroundColor Green
            }
        }
        finally {
            Pop-Location
        }
    }
    else {
        Write-Warning "cargo not found; reusing existing src\svll_core.dll if present."
    }
}

# 2. Compile & Publish Admin Edition
if ($buildAdmin) {
    Write-Host "`n[2/5] Compiling and publishing Admin Edition v$adminVer (BUILD_ADMIN)..." -ForegroundColor Yellow
    if (Test-Path $publishAdminDir) {
        Remove-Item $publishAdminDir -Recurse -Force -ErrorAction SilentlyContinue
    }

    $publishAdminArgs = @(
        "publish",
        "$srcDir\SVLL-IT-Workstation.csproj",
        "-c", "AdminRelease",
        "-r", "win-x64",
        "--no-self-contained",
        "-p:PublishSingleFile=false",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
        "-o", $publishAdminDir
    )

    & dotnet @publishAdminArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Admin publish failed with exit code $LASTEXITCODE"
    }

    $adminExePath = Join-Path $publishAdminDir "SVLL-IT-Workstation-Admin.exe"
    if (-not (Test-Path $adminExePath)) {
        throw "Admin binary was not found at $adminExePath"
    }
    $adminMb = [Math]::Round(((Get-Item $adminExePath).Length / 1MB), 2)
    Write-Host "[OK] Admin Edition published: $adminExePath ($adminMb MB)" -ForegroundColor Green
}

# 3. Compile & Publish User Edition
if ($buildUser) {
    Write-Host "`n[3/5] Compiling and publishing User Edition v$userVer (BUILD_USER)..." -ForegroundColor Yellow
    if (Test-Path $publishUserDir) {
        Remove-Item $publishUserDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    $userProbeFile = Join-Path $publishUserDir ".write_probe"
    $userWritable = $false
    try {
        if (-not (Test-Path $publishUserDir)) { New-Item -ItemType Directory -Path $publishUserDir -Force | Out-Null }
        Set-Content -Path $userProbeFile -Value "ok" -ErrorAction Stop
        Remove-Item $userProbeFile -Force -ErrorAction SilentlyContinue
        $userWritable = $true
    }
    catch { }
    if (-not $userWritable) {
        $publishUserDir = Join-Path $projectRoot "publish-user-stage"
        Write-Host "[!] publish-user is locked/read-only; staging User publish cleanly into $publishUserDir" -ForegroundColor Yellow
        if (Test-Path $publishUserDir) { Remove-Item $publishUserDir -Recurse -Force -ErrorAction SilentlyContinue }
    }

    $publishUserArgs = @(
        "publish",
        "$srcDir\SVLL-IT-Workstation.csproj",
        "-c", "UserRelease",
        "-r", "win-x64",
        "--no-self-contained",
        "-p:PublishSingleFile=false",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
        "-o", $publishUserDir
    )

    & dotnet @publishUserArgs
    if ($LASTEXITCODE -ne 0) {
        throw "User publish failed with exit code $LASTEXITCODE"
    }

    $userExePath = Join-Path $publishUserDir "SVLL-IT-Workstation-User.exe"
    if (-not (Test-Path $userExePath)) {
        throw "User binary was not found at $userExePath"
    }
    $userMb = [Math]::Round(((Get-Item $userExePath).Length / 1MB), 2)
    Write-Host "[OK] User Edition published: $userExePath ($userMb MB)" -ForegroundColor Green
}

# Compile Roomy disk cleaner tool
$roomyProj = Join-Path $projectRoot "tools\Roomy\Roomy.csproj"
if (Test-Path $roomyProj) {
    Write-Host "`n[*] Compiling and publishing Roomy Disk Cleaner Studio..." -ForegroundColor Yellow
    $roomyOut = Join-Path $srcDir "tools\Roomy"
    & dotnet publish $roomyProj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -o $roomyOut
    if ($LASTEXITCODE -eq 0) {
        Write-Host "[OK] Roomy Disk Cleaner published successfully: $roomyOut\Roomy.exe" -ForegroundColor Green
    }
}

# Compile and publish ToolLauncher for standalone GitHub tool executables (Secret Knowledge vault)
$launcherProj = Join-Path $projectRoot "tools\ToolLauncher\ToolLauncher.csproj"
if (Test-Path $launcherProj) {
    Write-Host "`n[*] Compiling and publishing standalone Tool Launchers..." -ForegroundColor Yellow
    $launcherOut = Join-Path $projectRoot "tools\ToolLauncher\bin\publish"
    & dotnet publish $launcherProj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -o $launcherOut
    if ($LASTEXITCODE -eq 0) {
        $launcherBin = Join-Path $launcherOut "ToolLauncher.exe"
        $toolSpecs = @(
            @{ Name = "SecretKnowledgeVault.exe"; Dirs = @("tools\the-book-of-secret-knowledge", "tools\repo_store\the-book-of-secret-knowledge") }
        )
        foreach ($spec in $toolSpecs) {
            foreach ($subDir in $spec.Dirs) {
                $targetDir = Join-Path $projectRoot $subDir
                if (-not (Test-Path $targetDir)) { New-Item -ItemType Directory -Path $targetDir -Force | Out-Null }
                Copy-Item -Path $launcherBin -Destination (Join-Path $targetDir $spec.Name) -Force

                $srcTargetDir = Join-Path $srcDir $subDir
                if (-not (Test-Path $srcTargetDir)) { New-Item -ItemType Directory -Path $srcTargetDir -Force | Out-Null }
                Copy-Item -Path $launcherBin -Destination (Join-Path $srcTargetDir $spec.Name) -Force
            }
        }
        Write-Host "[OK] Standalone tool launcher generated for Secret Knowledge." -ForegroundColor Green
    }
}

# 3. Optimized Tool Bundling: Copy canonical tools from tools\repo_store and clean duplicate suites
$activePubDirs = @()
$activeToolDirs = @()
if ($buildAdmin) {
    $activePubDirs += $publishAdminDir
    $adminTools = Join-Path $publishAdminDir "tools"
    if (Test-Path $adminTools) { Remove-Item $adminTools -Recurse -Force -ErrorAction SilentlyContinue }
    New-Item -ItemType Directory -Path $adminTools -Force | Out-Null
    $activeToolDirs += $adminTools
}
if ($buildUser) {
    $activePubDirs += $publishUserDir
    $userTools = Join-Path $publishUserDir "tools"
    if (Test-Path $userTools) { Remove-Item $userTools -Recurse -Force -ErrorAction SilentlyContinue }
    New-Item -ItemType Directory -Path $userTools -Force | Out-Null
    $activeToolDirs += $userTools
}

$repoStoreSrc = Join-Path $projectRoot "tools\repo_store"
if (Test-Path $repoStoreSrc) {
    $destRepoStores = @()
    foreach ($td in $activeToolDirs) {
        $destRepoStore = Join-Path $td "repo_store"
        New-Item -ItemType Directory -Path $destRepoStore -Force | Out-Null
        Copy-Item -Path "$repoStoreSrc\*" -Destination $destRepoStore -Recurse -Force
        $destRepoStores += $destRepoStore
    }

    # Clean non-runtime assets from repo_store copies to ensure lean package size
    foreach ($targetRepoStore in $destRepoStores) {
        Remove-Item (Join-Path $targetRepoStore "repo_store") -Recurse -Force -ErrorAction SilentlyContinue
        # Remove any leftover MSI archives (unneeded at runtime)
        Get-ChildItem -Path $targetRepoStore -Filter "*.msi" -Recurse -File -ErrorAction SilentlyContinue | Remove-Item -Force
        # Remove build artifacts in roomy
        Remove-Item (Join-Path $targetRepoStore "roomy\bin") -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item (Join-Path $targetRepoStore "roomy\obj") -Recurse -Force -ErrorAction SilentlyContinue
        # Remove non-runtime assets in prism
        Remove-Item (Join-Path $targetRepoStore "prism-download-manager\marketing") -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item (Join-Path $targetRepoStore "prism-download-manager\design") -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item (Join-Path $targetRepoStore "prism-download-manager\crates") -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item (Join-Path $targetRepoStore "prism-download-manager\site") -Recurse -Force -ErrorAction SilentlyContinue
        # Remove non-runtime source trees in Stirling-PDF (the JAR has everything)
        Remove-Item (Join-Path $targetRepoStore "Stirling-PDF\frontend") -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item (Join-Path $targetRepoStore "Stirling-PDF\app") -Recurse -Force -ErrorAction SilentlyContinue
        # Remove duplicate StirlingPDF.exe (identical to Stirling-PDF.exe)
        Remove-Item (Join-Path $targetRepoStore "Stirling-PDF\StirlingPDF.exe") -Force -ErrorAction SilentlyContinue
    }
    Write-Host "[OK] Optimized Repo Store catalog and tools copied." -ForegroundColor Green
}

# Copy Roomy standalone binary (single file) to tools\Roomy
$roomySrc = Join-Path $projectRoot "tools\Roomy\Roomy.exe"
if (-not (Test-Path $roomySrc)) { $roomySrc = Join-Path $projectRoot "tools\repo_store\roomy\Roomy.exe" }
if (Test-Path $roomySrc) {
    foreach ($td in $activeToolDirs) {
        $rDir = Join-Path $td "Roomy"
        if (-not (Test-Path $rDir)) { New-Item -ItemType Directory -Path $rDir -Force | Out-Null }
        Copy-Item -Path $roomySrc -Destination (Join-Path $rDir "Roomy.exe") -Force
    }
    Write-Host "[OK] Bundled Roomy standalone executable." -ForegroundColor Green
}

# Copy forwarder stubs to tools\Filee, tools\Stirling-PDF, tools\prism-download-manager
$launcherBin = Join-Path $projectRoot "tools\ToolLauncher\bin\publish\ToolLauncher.exe"
if (Test-Path $launcherBin) {
    foreach ($td in $activeToolDirs) {
        $fDir = Join-Path $td "Filee"; if (-not (Test-Path $fDir)) { New-Item -ItemType Directory -Path $fDir -Force | Out-Null }
        Copy-Item -Path $launcherBin -Destination (Join-Path $fDir "Filee.exe") -Force

        $sDir = Join-Path $td "Stirling-PDF"; if (-not (Test-Path $sDir)) { New-Item -ItemType Directory -Path $sDir -Force | Out-Null }
        Copy-Item -Path $launcherBin -Destination (Join-Path $sDir "Stirling-PDF.exe") -Force
        Copy-Item -Path $launcherBin -Destination (Join-Path $sDir "StirlingPDF.exe") -Force

        $pDir = Join-Path $td "prism-download-manager"; if (-not (Test-Path $pDir)) { New-Item -ItemType Directory -Path $pDir -Force | Out-Null }
        Copy-Item -Path $launcherBin -Destination (Join-Path $pDir "PrismDownloader.exe") -Force
        Copy-Item -Path $launcherBin -Destination (Join-Path $pDir "prism.exe") -Force

        $kDir = Join-Path $td "the-book-of-secret-knowledge"; if (-not (Test-Path $kDir)) { New-Item -ItemType Directory -Path $kDir -Force | Out-Null }
        Copy-Item -Path $launcherBin -Destination (Join-Path $kDir "SecretKnowledgeVault.exe") -Force
    }
    Write-Host "[OK] Integrated lightweight native forwarder stubs in tools root." -ForegroundColor Green
}

# Copy usbmmidd virtual display driver if present
$usbSrc = Join-Path $projectRoot "tools\usbmmidd_v2"
if (Test-Path $usbSrc) {
    foreach ($td in $activeToolDirs) {
        Copy-Item -Path $usbSrc -Destination (Join-Path $td "usbmmidd_v2") -Recurse -Force
    }
}

# Copy Obscura Chromium-free Headless Browser runtime ONLY to Admin Edition tools\obscura
$obscuraSrc = Join-Path $srcDir "tools\obscura"
if ($buildAdmin -and (Test-Path (Join-Path $obscuraSrc "obscura.exe"))) {
    $adminToolsRoot = Join-Path $publishAdminDir "tools"
    $adminObscuraDest = Join-Path $adminToolsRoot "obscura"
    Copy-Item -Path $obscuraSrc -Destination $adminObscuraDest -Recurse -Force
    Write-Host "[OK] Bundled Obscura headless browser engine (Admin Edition only)." -ForegroundColor Green
}

# Copy MeshCentral Windows Service installer (MeshService64.exe) so setups & self-healing always bundle it offline
$meshSvcSrc = @(
    (Join-Path $srcDir "tools\MeshService64.exe"),
    (Join-Path $projectRoot "tools\MeshService64.exe"),
    "C:\svll-relay\downloads\MeshService64.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if ($meshSvcSrc) {
    foreach ($td in $activeToolDirs) {
        Copy-Item -Path $meshSvcSrc -Destination (Join-Path $td "MeshService64.exe") -Force
    }
    Write-Host "[OK] Bundled MeshService64.exe ($meshSvcSrc)." -ForegroundColor Green
}
else {
    Write-Warning "MeshService64.exe not found! User setups will rely on relay /download/meshagent fallback."
}

$vlcBin = Join-Path $srcDir "bin\AdminRelease\net9.0-windows7.0\win-x64\libvlc"
if (-not (Test-Path $vlcBin)) {
    $vlcBin = Join-Path $srcDir "bin\AdminRelease\net8.0-windows7.0\win-x64\libvlc"
}
if (Test-Path $vlcBin) {
    foreach ($pub in $activePubDirs) {
        Copy-Item -Path $vlcBin -Destination $pub -Recurse -Force
        Remove-Item (Join-Path $pub "libvlc\win-arm64") -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item (Join-Path $pub "libvlc\win-x86") -Recurse -Force -ErrorAction SilentlyContinue
    }
    Write-Host "[OK] LibVLC native runtime and 400+ plugins copied to publish directories." -ForegroundColor Green
}

# 3.5 Corporate Authenticode Code Signing & Certificate Provisioning
Write-Host "`n[3.5/5] Provisioning Corporate Code Signing Certificate & Signing Binaries..." -ForegroundColor Yellow
$cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Subject -like "*Shree Vasu*" } | Select-Object -First 1
if (-not $cert) {
    Write-Host "Creating enterprise self-signed code signing certificate for Shree Vasu Logistics Limited..." -ForegroundColor Cyan
    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=Shree Vasu Logistics Limited, O=Shree Vasu Logistics Limited, OU=IT Infrastructure" -CertStoreLocation "Cert:\CurrentUser\My" -NotAfter (Get-Date).AddYears(10) -HashAlgorithm "SHA256"
}
$certPath = Join-Path $installerDir "svll_cert.cer"
Export-Certificate -Cert $cert -FilePath $certPath -Force | Out-Null
Write-Host "Exported public certificate to: $certPath" -ForegroundColor Green

# Sign primary application binaries, managed assemblies, and bundled SVLL tool executables (skip third-party libvlc plugins & already-valid vendor signatures)
foreach ($pubDir in @($publishAdminDir, $publishUserDir)) {
    if (-not (Test-Path $pubDir)) { continue }
    $targetsToSign = Get-ChildItem -Path $pubDir -Include *.exe, *.dll -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notlike "*\libvlc\*" -and $_.Name -ne "MeshService64.exe" }

    $signedCount = 0
    foreach ($bin in $targetsToSign) {
        try {
            $sig = Get-AuthenticodeSignature -FilePath $bin.FullName -ErrorAction SilentlyContinue
            $isSvllSigned = $sig -and $sig.SignerCertificate -and ($sig.SignerCertificate.Subject -like "*Shree Vasu*")
            $needsSigning = (-not $sig) -or ($sig.Status -eq "NotSigned") -or $isSvllSigned
            if ($needsSigning) {
                Set-AuthenticodeSignature -Certificate $cert -FilePath $bin.FullName -HashAlgorithm "SHA256" -ErrorAction SilentlyContinue | Out-Null
                $signedCount++
            }
        }
        catch { }
    }
    Write-Host "[OK] Authenticode signed $signedCount SVLL binaries in $pubDir" -ForegroundColor Green
}

# 4. Locate Inno Setup Compiler (ISCC.exe)
Write-Host "`n[4/5] Searching for Inno Setup Compiler (ISCC.exe)..." -ForegroundColor Yellow

$isccCandidates = @(
    "ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 7\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramData\chocolatey\bin\ISCC.exe"
)

$isccPath = $null
foreach ($candidate in $isccCandidates) {
    if (Get-Command $candidate -ErrorAction SilentlyContinue) {
        $isccPath = $candidate
        break
    }
    if (Test-Path $candidate) {
        $isccPath = $candidate
        break
    }
}

if (-not $isccPath) {
    Write-Warning "ISCC.exe could not be found. Skipping installer package build."
    Write-Host "Self-contained binaries are ready in:" -ForegroundColor Green
    Write-Host "  Admin: $publishAdminDir" -ForegroundColor Green
    Write-Host "  User:  $publishUserDir" -ForegroundColor Green
    exit 0
}

Write-Host "Found Inno Setup Compiler at: $isccPath" -ForegroundColor Green

# 5. Compile Inno Setup Installers
Write-Host "`n[5/5] Building installer packages for Admin and User editions..." -ForegroundColor Yellow
if (-not (Test-Path $releaseDir)) {
    New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null
}
# Remove older compiled setups only for the edition(s) being rebuilt
if ($buildAdmin) {
    Get-ChildItem -Path $releaseDir -Filter "*Admin*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    $adminIss = Join-Path $installerDir "SVLL-IT-Workstation-Admin.iss"
    Write-Host "Compiling Admin setup v$adminVer ($adminIss)..." -ForegroundColor Cyan
    & $isccPath $adminIss
    if ($LASTEXITCODE -ne 0) {
        throw "Admin Inno Setup compilation failed with exit code $LASTEXITCODE"
    }
}

if ($buildUser) {
    Get-ChildItem -Path $releaseDir -Filter "*User*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    $userIss = Join-Path $installerDir "SVLL-IT-Workstation-User.iss"
    Write-Host "Compiling User setup v$userVer ($userIss)..." -ForegroundColor Cyan
    & $isccPath "/DPublishUserDir=$publishUserDir" $userIss
    if ($LASTEXITCODE -ne 0) {
        throw "User Inno Setup compilation failed with exit code $LASTEXITCODE"
    }
}

Write-Host "`n============================================================" -ForegroundColor Green
Write-Host "  SVLL BUILD COMPLETED (Admin v$adminVer / User v$userVer) [$Edition]" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
$adminPkg = Join-Path $releaseDir "SVLL-IT-Workstation-Admin-v$adminVer-Setup.exe"
$userPkg = Join-Path $releaseDir "SVLL-IT-Workstation-User-v$userVer-Setup.exe"
$relayRoot = "C:\svll-relay"
$relayDownloads = "C:\svll-relay\downloads"
if (-not (Test-Path $relayDownloads)) { New-Item -ItemType Directory -Path $relayDownloads -Force | Out-Null }
if ($buildAdmin) {
    Get-ChildItem -Path $relayDownloads -Filter "*Admin*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
}
if ($buildUser) {
    Get-ChildItem -Path $relayDownloads -Filter "*User*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    Get-ChildItem -Path $relayDownloads -Filter "SVLL-IT-Workstation-Setup.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
}
foreach ($ps1 in @("install-user.ps1", "install-admin.ps1", "install.ps1")) {
    $ps1Src = Join-Path $projectRoot $ps1
    if (Test-Path $ps1Src) { Copy-Item $ps1Src (Join-Path $relayRoot $ps1) -Force -ErrorAction SilentlyContinue }
}

# Sign the compiled installer packages with the corporate certificate
if ($cert) {
    if ($buildAdmin -and (Test-Path $adminPkg)) { Set-AuthenticodeSignature -Certificate $cert -FilePath $adminPkg -HashAlgorithm "SHA256" -ErrorAction SilentlyContinue | Out-Null }
    if ($buildUser -and (Test-Path $userPkg)) { Set-AuthenticodeSignature -Certificate $cert -FilePath $userPkg -HashAlgorithm "SHA256" -ErrorAction SilentlyContinue | Out-Null }
    Write-Host "  [OK] Digitally signed installer packages with Shree Vasu Logistics Corporate Certificate." -ForegroundColor Green
}

if ($buildAdmin -and (Test-Path $adminPkg)) {
    $aMb = [Math]::Round(((Get-Item $adminPkg).Length / 1MB), 2)
    Write-Host "  [Admin Package] $adminPkg ($aMb MB)" -ForegroundColor Green

    # Standalone un-versioned + Full Offline setup aliases
    $adminAlias = Join-Path $releaseDir "SVLL-IT-Workstation-Admin-Setup.exe"
    $adminFullOffline = Join-Path $releaseDir "SVLL-IT-Workstation-v$adminVer-FullOffline-Admin-Setup.exe"
    Copy-Item $adminPkg $adminAlias -Force
    Copy-Item $adminPkg $adminFullOffline -Force
    Copy-Item $adminPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-Admin-v$adminVer-Setup.exe") -Force
    Copy-Item $adminPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-Admin-Setup.exe") -Force
    Copy-Item $adminPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-v$adminVer-FullOffline-Admin-Setup.exe") -Force
    Write-Host "  [Admin Full Offline] $adminFullOffline" -ForegroundColor Cyan
}
if ($buildUser -and (Test-Path $userPkg)) {
    $uMb = [Math]::Round(((Get-Item $userPkg).Length / 1MB), 2)
    Write-Host "  [User Package]  $userPkg ($uMb MB)" -ForegroundColor Green

    # Standalone un-versioned + Full Offline setup aliases
    $userAlias = Join-Path $releaseDir "SVLL-IT-Workstation-User-Setup.exe"
    $userFullOffline = Join-Path $releaseDir "SVLL-IT-Workstation-v$userVer-FullOffline-User-Setup.exe"
    Copy-Item $userPkg $userAlias -Force
    Copy-Item $userPkg $userFullOffline -Force
    Copy-Item $userPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-User-v$userVer-Setup.exe") -Force
    Copy-Item $userPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-User-Setup.exe") -Force
    Copy-Item $userPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-v$userVer-FullOffline-User-Setup.exe") -Force
    Write-Host "  [User Full Offline]  $userFullOffline" -ForegroundColor Cyan

    # Create generic Setup alias for backward-compatible in-app updaters
    $legacySetup = Join-Path $releaseDir "SVLL-IT-Workstation-v$userVer-Setup.exe"
    Copy-Item $userPkg $legacySetup -Force
    Copy-Item $userPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-Setup.exe") -Force
    Write-Host "  [Legacy Updater Alias] $legacySetup" -ForegroundColor Cyan
}

# 5.5 Assemble 1-Click USB / Disk Offline Deployment Kit
$usbKitDir = Join-Path $releaseDir "SVLL-USB-Offline-Deployment-Kit"
if (-not (Test-Path $usbKitDir)) { New-Item -ItemType Directory -Path $usbKitDir -Force | Out-Null }

if ($buildUser -and (Test-Path $userPkg)) { Copy-Item $userPkg (Join-Path $usbKitDir "SVLL-IT-Workstation-User-v$userVer-Setup.exe") -Force }
if ($buildAdmin -and (Test-Path $adminPkg)) {
    Get-ChildItem -Path $usbKitDir -Filter "*Admin*Setup*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    Copy-Item $adminPkg (Join-Path $usbKitDir "SVLL-IT-Workstation-Admin-v$adminVer-Setup.exe") -Force
}
if (Test-Path $certPath) { Copy-Item $certPath (Join-Path $usbKitDir "svll_cert.cer") -Force }

$userBat = @"
@echo off
title SVLL IT Support Workstation v$userVer - 1-Click Offline Installer
echo ============================================================================
echo   Shree Vasu Logistics Limited - 1-Click Offline Setup (User Edition v$userVer)
echo ============================================================================
echo.
net session >nul 2>&1
if %errorlevel% equ 0 (
    echo [1/2] Trusting Shree Vasu Logistics Corporate Certificate...
    certutil.exe -addstore -f "Root" "%~dp0svll_cert.cer" >nul 2>&1
    certutil.exe -addstore -f "TrustedPublisher" "%~dp0svll_cert.cer" >nul 2>&1
)
echo [2/2] Installing User Edition completely offline (.NET 9 Runtime + App + Tools)...
"%~dp0SVLL-IT-Workstation-User-v$userVer-Setup.exe" /SILENT /NORESTART /CLOSEAPPLICATIONS /SP-
if %errorlevel% equ 0 (
    echo.
    echo [SUCCESS] SVLL IT Support Workstation v$userVer installed successfully!
) else (
    echo.
    echo [INFO] Setup finished with exit code %errorlevel%.
)
pause
"@
Set-Content -Path (Join-Path $usbKitDir "1-Click_Install_User_Offline.bat") -Value $userBat -Encoding Ascii

$adminBat = @"
@echo off
title SVLL IT Workstation Admin Edition v$adminVer - 1-Click Offline Installer
echo ============================================================================
echo   Shree Vasu Logistics Limited - 1-Click Offline Setup (Admin Edition v$adminVer)
echo ============================================================================
echo.
net session >nul 2>&1
if %errorlevel% equ 0 (
    echo [1/2] Trusting Shree Vasu Logistics Corporate Certificate...
    certutil.exe -addstore -f "Root" "%~dp0svll_cert.cer" >nul 2>&1
    certutil.exe -addstore -f "TrustedPublisher" "%~dp0svll_cert.cer" >nul 2>&1
)
echo [2/2] Installing Admin Edition completely offline (.NET 9 Runtime + App + Tools)...
"%~dp0SVLL-IT-Workstation-Admin-v$adminVer-Setup.exe" /SILENT /NORESTART /CLOSEAPPLICATIONS /SP-
if %errorlevel% equ 0 (
    echo.
    echo [SUCCESS] SVLL IT Workstation Admin Edition v$adminVer installed successfully!
) else (
    echo.
    echo [INFO] Setup finished with exit code %errorlevel%.
)
pause
"@
Set-Content -Path (Join-Path $usbKitDir "1-Click_Install_Admin_Offline.bat") -Value $adminBat -Encoding Ascii

$certBat = @"
@echo off
title Trust SVLL Corporate Signing Certificate
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Please right-click this script and choose "Run as administrator".
    pause
    exit /b 1
)
certutil.exe -addstore -f "Root" "%~dp0svll_cert.cer"
certutil.exe -addstore -f "TrustedPublisher" "%~dp0svll_cert.cer"
echo.
echo [OK] Corporate certificate trusted in LocalMachine Root and TrustedPublisher stores.
pause
"@
Set-Content -Path (Join-Path $usbKitDir "1-Click_Trust_Corporate_Certificate.bat") -Value $certBat -Encoding Ascii

$readmeTxt = @"
SVLL IT Workstation v$userVer - Full Offline USB / Disk Deployment Kit
==================================================================

How to deploy on any offline Windows 10/11 (x64) workstation:
1. Copy this entire folder (SVLL-USB-Offline-Deployment-Kit) onto your USB drive or target PC disk.
2. Double-click:
   - "1-Click_Install_User_Offline.bat"  -> For Employee / Branch PCs (User Edition)
   - "1-Click_Install_Admin_Offline.bat" -> For IT Admin PCs (Admin Edition)
   Or run the Setup .exe directly with a normal wizard UI.
3. Zero internet required: .NET 9 Desktop Runtime, LibVLC, Mesh Agent, and all Repo Tools are bundled offline.

Seqrite / Quick Heal Endpoint Antivirus Guidance:
- This installer no longer uses PowerShell AV-exclusion scripts or single-file self-extracting binaries.
- All SVLL executables and managed assemblies are SHA-256 Authenticode signed with svll_cert.cer.
- If your corporate Seqrite EPS / Quick Heal policy uses strict application control, import svll_cert.cer
  (using 1-Click_Trust_Corporate_Certificate.bat as Admin) or allow C:\Program Files\ShreeVasuLogistics\
  and C:\Program Files\Mesh Agent in your Seqrite EPS console.
"@
Set-Content -Path (Join-Path $usbKitDir "README_USB_OFFLINE_INSTALL.txt") -Value $readmeTxt -Encoding Ascii
Write-Host "  [USB Offline Kit] $usbKitDir" -ForegroundColor Green

# 6. Generate CHECKSUMS.txt
$checksumsFile = Join-Path $releaseDir "CHECKSUMS.txt"
$hashLines = @()
Get-ChildItem -Path $releaseDir -Filter "*Setup*.exe" -File | ForEach-Object {
    $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower()
    $hashLines += "$hash  $($_.Name)"
}
$hashLines | Out-File -FilePath $checksumsFile -Encoding utf8
Write-Host "Generated SHA256 checksums in $checksumsFile" -ForegroundColor Green
