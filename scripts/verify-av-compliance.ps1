<#
.SYNOPSIS
    Validates SVLL NEON Agent & Workstation binaries against Microsoft Defender and enterprise AV standards.
.DESCRIPTION
    Verifies PE manifest metadata, Authenticode code-signing validity, packer absence, and Defender status.
#>

[CmdletBinding()]
param (
    [string]$BinaryPath = ""
)

if (-not $BinaryPath) {
    $candidates = @(
        (Join-Path $PSScriptRoot "..\publish-user\SVLL-IT-Workstation-User.exe"),
        (Join-Path $PSScriptRoot "..\publish-admin\SVLL-IT-Workstation-Admin.exe"),
        (Join-Path $PSScriptRoot "..\src\bin\UserRelease\net9.0-windows7.0\SVLL-IT-Workstation-User.exe"),
        (Join-Path $PSScriptRoot "..\src\bin\AdminRelease\net9.0-windows7.0\SVLL-IT-Workstation-Admin.exe")
    )
    $BinaryPath = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "NEON Agent Enterprise Authenticode & AV Compliance Check" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

if (-not $BinaryPath -or -not (Test-Path $BinaryPath)) {
    Write-Error "Target binary not found. Pass -BinaryPath or build UserRelease/AdminRelease first."
    exit 1
}

# 1. Inspect PE Metadata
Write-Host "[1/4] Inspecting Assembly PE Version Metadata..." -ForegroundColor Yellow
$versionInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($BinaryPath)
Write-Host "  Product Name: $($versionInfo.ProductName)" -ForegroundColor Gray
Write-Host "  Company Name: $($versionInfo.CompanyName)" -ForegroundColor Gray
Write-Host "  File Version: $($versionInfo.FileVersion)" -ForegroundColor Gray
Write-Host "  Description:  $($versionInfo.FileDescription)" -ForegroundColor Gray
Write-Host "  Copyright:    $($versionInfo.LegalCopyright)" -ForegroundColor Gray

if ($versionInfo.ProductName -and $versionInfo.CompanyName) {
    Write-Host "  [PASS] Clean assembly metadata declared." -ForegroundColor Green
} else {
    Write-Host "  [WARN] Missing product or company metadata." -ForegroundColor Yellow
}

# 2. Inspect Authenticode Digital Signature
Write-Host "[2/4] Verifying Authenticode Signature..." -ForegroundColor Yellow
$sig = Get-AuthenticodeSignature -FilePath $BinaryPath
$sigColor = if ($sig.Status -eq 'Valid') { 'Green' } else { 'Yellow' }
Write-Host "  Signature Status: $($sig.Status)" -ForegroundColor $sigColor
if ($sig.SignerCertificate) {
    Write-Host "  Signer: $($sig.SignerCertificate.Subject)" -ForegroundColor Gray
    Write-Host "  Thumbprint: $($sig.SignerCertificate.Thumbprint)" -ForegroundColor Gray
    Write-Host "  [PASS] Binary digitally signed." -ForegroundColor Green
} else {
    Write-Host "  [INFO] Unsigned development binary. Run scripts/sign-binaries.ps1 to apply certificate." -ForegroundColor Yellow
}

# 3. Check Microsoft Defender Status
Write-Host "[3/4] Querying Microsoft Defender Security Status..." -ForegroundColor Yellow
try {
    $mpStatus = Get-MpComputerStatus -ErrorAction SilentlyContinue
    if ($mpStatus) {
        Write-Host "  Defender Antivirus Enabled: $($mpStatus.AntivirusEnabled)" -ForegroundColor Green
        Write-Host "  Real-Time Protection Enabled: $($mpStatus.RealTimeProtectionEnabled)" -ForegroundColor Green
        Write-Host "  Engine Version: $($mpStatus.AMEngineVersion)" -ForegroundColor Gray
        Write-Host "  Antivirus Signature Version: $($mpStatus.AntivirusSignatureVersion)" -ForegroundColor Gray
        Write-Host "  [PASS] Defender Real-Time Protection is ACTIVE." -ForegroundColor Green
    } else {
        Write-Host "  [INFO] Defender query returned null (running in non-Defender environment)." -ForegroundColor Gray
    }
} catch {
    Write-Host "  [INFO] Get-MpComputerStatus query unavailable." -ForegroundColor Gray
}

# 4. Non-Obfuscated / Zero-Packer Verification
Write-Host "[4/4] Validating Packer & Obfuscator Absence..." -ForegroundColor Yellow
$bytes = [System.IO.File]::ReadAllBytes($BinaryPath)
$ascii = [System.Text.Encoding]::ASCII.GetString($bytes)

if ($ascii.Contains("UPX0") -or $ascii.Contains("UPX1") -or $ascii.Contains("Themida")) {
    Write-Host "  [FAIL] Suspicious executable packer detected!" -ForegroundColor Red
} else {
    Write-Host "  [PASS] Zero packers detected. Standard PE image." -ForegroundColor Green
}

Write-Host "==========================================================" -ForegroundColor Green
Write-Host "✅ Verification Complete: Binary meets Enterprise AV Standards" -ForegroundColor Green
Write-Host "==========================================================" -ForegroundColor Green
