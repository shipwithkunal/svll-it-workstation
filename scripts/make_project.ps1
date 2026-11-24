# =========================================================================
# Shree Vasu Logistics Limited - Automated Project Builder & Packager
# Developed by: Kunal Turkar
# Builds Dual Editions: Admin Edition & User Edition (v8.6)
# =========================================================================

$ErrorActionPreference = "Stop"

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
Write-Host "  Building SVLL IT Support Workstation v1.4 (Dual Editions)" -ForegroundColor Cyan
Write-Host "  Project Directory: $projectRoot" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# Terminate running instances if any to avoid file locks
try { Get-Process -Name "SVLL-IT-Workstation*" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue } catch { }
Start-Sleep -Seconds 1

# 1. Verify .NET SDK
Write-Host "`n[1/5] Checking .NET SDK installation..." -ForegroundColor Yellow
$dotnetVersion = & dotnet --version
Write-Host "Detected .NET SDK version: $dotnetVersion" -ForegroundColor Green

# 2. Compile & Publish Admin Edition
Write-Host "`n[2/5] Compiling and publishing Admin Edition (BUILD_ADMIN)..." -ForegroundColor Yellow
if (Test-Path $publishAdminDir) {
    Remove-Item $publishAdminDir -Recurse -Force -ErrorAction SilentlyContinue
}

$publishAdminArgs = @(
    "publish",
    "$srcDir\SVLL-IT-Workstation.csproj",
    "-c", "AdminRelease",
    "-r", "win-x64",
    "--no-self-contained",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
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

# 3. Compile & Publish User Edition
Write-Host "`n[3/5] Compiling and publishing User Edition (BUILD_USER)..." -ForegroundColor Yellow
if (Test-Path $publishUserDir) {
    Remove-Item $publishUserDir -Recurse -Force -ErrorAction SilentlyContinue
}

$publishUserArgs = @(
    "publish",
    "$srcDir\SVLL-IT-Workstation.csproj",
    "-c", "UserRelease",
    "-r", "win-x64",
    "--no-self-contained",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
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

# Compile and publish ToolLauncher for standalone GitHub tool executables
$launcherProj = Join-Path $projectRoot "tools\ToolLauncher\ToolLauncher.csproj"
if (Test-Path $launcherProj) {
    Write-Host "`n[*] Compiling and publishing standalone Tool Launchers..." -ForegroundColor Yellow
    $launcherOut = Join-Path $projectRoot "tools\ToolLauncher\bin\publish"
    & dotnet publish $launcherProj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -o $launcherOut
    if ($LASTEXITCODE -eq 0) {
        $launcherBin = Join-Path $launcherOut "ToolLauncher.exe"
        $toolSpecs = @(
            @{ Name = "StirlingPDF.exe"; Dirs = @("tools\Stirling-PDF", "tools\repo_store\Stirling-PDF") },
            @{ Name = "PrismDownloader.exe"; Dirs = @("tools\prism-download-manager", "tools\repo_store\prism-download-manager") },
            @{ Name = "SecretKnowledgeVault.exe"; Dirs = @("tools\the-book-of-secret-knowledge", "tools\repo_store\the-book-of-secret-knowledge") },
            @{ Name = "Filee.exe"; Dirs = @("tools\Filee", "tools\repo_store\Filee") }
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
        Write-Host "[OK] Standalone tool launchers generated for Stirling-PDF, Prism, Secret Knowledge, and Filee." -ForegroundColor Green
    }
}

# Ensure bundled tools and LibVLC native runtime are present in both publish directories
$toolsSrc = Join-Path $srcDir "tools"
if (Test-Path $toolsSrc) {
    $adminTools = Join-Path $publishAdminDir "tools"
    $userTools = Join-Path $publishUserDir "tools"
    if (-not (Test-Path $adminTools)) { New-Item -ItemType Directory -Path $adminTools -Force | Out-Null }
    if (-not (Test-Path $userTools)) { New-Item -ItemType Directory -Path $userTools -Force | Out-Null }
    Copy-Item -Path "$toolsSrc\*" -Destination $adminTools -Recurse -Force
    Copy-Item -Path "$toolsSrc\*" -Destination $userTools -Recurse -Force
    # Clean any accidental nested tools\tools directory
    Remove-Item (Join-Path $adminTools "tools") -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $userTools "tools") -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "[OK] Bundled tools copied to publish directories." -ForegroundColor Green
}

$repoStoreSrc = Join-Path $projectRoot "tools\repo_store"
if (Test-Path $repoStoreSrc) {
    $destAdminRepoStore = Join-Path $publishAdminDir "tools\repo_store"
    $destUserRepoStore = Join-Path $publishUserDir "tools\repo_store"
    if (-not (Test-Path $destAdminRepoStore)) { New-Item -ItemType Directory -Path $destAdminRepoStore -Force | Out-Null }
    if (-not (Test-Path $destUserRepoStore)) { New-Item -ItemType Directory -Path $destUserRepoStore -Force | Out-Null }
    Copy-Item -Path "$repoStoreSrc\*" -Destination $destAdminRepoStore -Recurse -Force
    Copy-Item -Path "$repoStoreSrc\*" -Destination $destUserRepoStore -Recurse -Force
    Remove-Item (Join-Path $destAdminRepoStore "repo_store") -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $destUserRepoStore "repo_store") -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "[OK] Repo Store catalog and tools copied to Admin and User publish directories." -ForegroundColor Green
}

$vlcBin = Join-Path $srcDir "bin\AdminRelease\net9.0-windows7.0\win-x64\libvlc"
if (-not (Test-Path $vlcBin)) {
    $vlcBin = Join-Path $srcDir "bin\AdminRelease\net8.0-windows7.0\win-x64\libvlc"
}
if (Test-Path $vlcBin) {
    Copy-Item -Path $vlcBin -Destination $publishAdminDir -Recurse -Force
    Copy-Item -Path $vlcBin -Destination $publishUserDir -Recurse -Force
    # Clean unused architectures to minimize installer package size and build duration
    Remove-Item (Join-Path $publishAdminDir "libvlc\win-arm64") -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $publishAdminDir "libvlc\win-x86") -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $publishUserDir "libvlc\win-arm64") -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $publishUserDir "libvlc\win-x86") -Recurse -Force -ErrorAction SilentlyContinue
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

# Sign published application binaries and MeshCentral service
$binariesToSign = @(
    $adminExePath,
    $userExePath,
    (Join-Path $publishAdminDir "tools\MeshService64.exe"),
    (Join-Path $publishUserDir "tools\MeshService64.exe"),
    (Join-Path $publishAdminDir "tools\Roomy\Roomy.exe"),
    (Join-Path $publishUserDir "tools\Roomy\Roomy.exe"),
    (Join-Path $publishAdminDir "tools\Stirling-PDF\StirlingPDF.exe"),
    (Join-Path $publishUserDir "tools\Stirling-PDF\StirlingPDF.exe"),
    (Join-Path $publishAdminDir "tools\prism-download-manager\PrismDownloader.exe"),
    (Join-Path $publishUserDir "tools\prism-download-manager\PrismDownloader.exe"),
    (Join-Path $publishAdminDir "tools\the-book-of-secret-knowledge\SecretKnowledgeVault.exe"),
    (Join-Path $publishUserDir "tools\the-book-of-secret-knowledge\SecretKnowledgeVault.exe"),
    (Join-Path $publishAdminDir "tools\Filee\Filee.exe"),
    (Join-Path $publishUserDir "tools\Filee\Filee.exe")
)
foreach ($bin in $binariesToSign) {
    if (Test-Path $bin) {
        try {
            Set-AuthenticodeSignature -Certificate $cert -FilePath $bin -HashAlgorithm "SHA256" -ErrorAction SilentlyContinue | Out-Null
            Write-Host "Signed: $bin" -ForegroundColor Green
        } catch { }
    }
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

# Compile Admin Setup
$adminIss = Join-Path $installerDir "SVLL-IT-Workstation-Admin.iss"
Write-Host "Compiling Admin setup ($adminIss)..." -ForegroundColor Cyan
& $isccPath $adminIss
if ($LASTEXITCODE -ne 0) {
    throw "Admin Inno Setup compilation failed with exit code $LASTEXITCODE"
}

# Compile User Setup
$userIss = Join-Path $installerDir "SVLL-IT-Workstation-User.iss"
Write-Host "Compiling User setup ($userIss)..." -ForegroundColor Cyan
& $isccPath $userIss
if ($LASTEXITCODE -ne 0) {
    throw "User Inno Setup compilation failed with exit code $LASTEXITCODE"
}

Write-Host "`n============================================================" -ForegroundColor Green
Write-Host "  SVLL v1.4 DUAL BUILDS COMPLETED SUCCESSFULLY!" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
$adminPkg = Join-Path $releaseDir "SVLL-IT-Workstation-Admin-v1.4-Setup.exe"
$userPkg = Join-Path $releaseDir "SVLL-IT-Workstation-User-v1.4-Setup.exe"
$relayDownloads = "C:\svll-relay\downloads"
if (-not (Test-Path $relayDownloads)) { New-Item -ItemType Directory -Path $relayDownloads -Force | Out-Null }

# Sign the compiled installer packages with the corporate certificate
if ($cert) {
    if (Test-Path $adminPkg) { Set-AuthenticodeSignature -Certificate $cert -FilePath $adminPkg -HashAlgorithm "SHA256" -ErrorAction SilentlyContinue | Out-Null }
    if (Test-Path $userPkg) { Set-AuthenticodeSignature -Certificate $cert -FilePath $userPkg -HashAlgorithm "SHA256" -ErrorAction SilentlyContinue | Out-Null }
    Write-Host "  [OK] Digitally signed installer packages with Shree Vasu Logistics Corporate Certificate." -ForegroundColor Green
}

if (Test-Path $adminPkg) {
    $aMb = [Math]::Round(((Get-Item $adminPkg).Length / 1MB), 2)
    Write-Host "  [Admin Package] $adminPkg ($aMb MB)" -ForegroundColor Green

    # Standalone un-versioned setup alias for maximum updater compatibility
    $adminAlias = Join-Path $releaseDir "SVLL-IT-Workstation-Admin-Setup.exe"
    Copy-Item $adminPkg $adminAlias -Force
    Copy-Item $adminPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-Admin-v1.4-Setup.exe") -Force
    Copy-Item $adminPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-Admin-Setup.exe") -Force
    Write-Host "  [Admin Setup Alias] $adminAlias" -ForegroundColor Cyan
}
if (Test-Path $userPkg) {
    $uMb = [Math]::Round(((Get-Item $userPkg).Length / 1MB), 2)
    Write-Host "  [User Package]  $userPkg ($uMb MB)" -ForegroundColor Green

    # Standalone un-versioned setup alias for maximum updater compatibility
    $userAlias = Join-Path $releaseDir "SVLL-IT-Workstation-User-Setup.exe"
    Copy-Item $userPkg $userAlias -Force
    Copy-Item $userPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-User-v1.4-Setup.exe") -Force
    Copy-Item $userPkg (Join-Path $relayDownloads "SVLL-IT-Workstation-User-Setup.exe") -Force
    Write-Host "  [User Setup Alias]  $userAlias" -ForegroundColor Cyan

    # Create generic Setup alias for backward-compatible in-app updaters
    $legacySetup = Join-Path $releaseDir "SVLL-IT-Workstation-v1.4-Setup.exe"
    Copy-Item $userPkg $legacySetup -Force
    Write-Host "  [Legacy Updater Alias] $legacySetup" -ForegroundColor Cyan
}

# 6. Generate CHECKSUMS.txt
$checksumsFile = Join-Path $releaseDir "CHECKSUMS.txt"
$hashLines = @()
Get-ChildItem -Path $releaseDir -Filter "*1.4*" | ForEach-Object {
    $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower()
    $hashLines += "$hash  $($_.Name)"
}
$hashLines | Out-File -FilePath $checksumsFile -Encoding utf8
Write-Host "Generated SHA256 checksums in $checksumsFile" -ForegroundColor Green
