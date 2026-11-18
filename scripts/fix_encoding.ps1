$srcDir = "d:\SVLL-WORKSTATION\svll-it-workstation\src"

$replacements = [System.Collections.Generic.Dictionary[string, string]]::new()
$replacements.Add([string][char]0x00F0 + [char]0x009F + [char]0x0094 + [char]0x008D, [char]::ConvertFromUtf32(0x1F50D))
$replacements.Add([string][char]0x00E2 + [char]0x009A + [char]0x00A0 + [char]0x00EF + [char]0x00B8 + [char]0x008F, [char]::ConvertFromUtf32(0x26A0) + [char]0xFE0F)
$replacements.Add([string][char]0x00F0 + [char]0x009F + [char]0x0092 + [char]0x00A1, [char]::ConvertFromUtf32(0x1F4A1))
$replacements.Add([string][char]0x00F0 + [char]0x009F + [char]0x0093 + [char]0x008B, [char]::ConvertFromUtf32(0x1F4CB))
$replacements.Add([string][char]0x00E2 + [char]0x009C + [char]0x0094, [string][char]0x2714)
$replacements.Add([string][char]0x00E2 + [char]0x009A + [char]0x00A1, [string][char]0x26A1)
$replacements.Add([string][char]0x00E2 + [char]0x0080 + [char]0x00A2, [string][char]0x2022)
$replacements.Add([string][char]0x00E2 + [char]0x009C + [char]0x0095, [string][char]0x2715)

$utf8Bom = [System.Text.UTF8Encoding]::new($true)

Get-ChildItem -Path $srcDir -Filter *.cs | ForEach-Object {
    $content = [System.IO.File]::ReadAllText($_.FullName, [System.Text.Encoding]::UTF8)
    $modified = $false

    foreach ($kv in $replacements) {
        if ($content.Contains($kv.Key)) {
            $content = $content.Replace($kv.Key, $kv.Value)
            $modified = $true
        }
    }

    $bytes = [System.IO.File]::ReadAllBytes($_.FullName)
    $hasBom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)

    if ($modified -or -not $hasBom) {
        [System.IO.File]::WriteAllText($_.FullName, $content, $utf8Bom)
        Write-Host "Updated $($_.Name) (Modified: $modified, Added BOM: $(-not $hasBom))"
    }
}

Write-Host "Encoding cleanup complete."
