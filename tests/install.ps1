$ErrorActionPreference = 'Stop'
$base = Split-Path $PSScriptRoot
$dir = Join-Path ([IO.Path]::GetTempPath()) ("CryoLab-Test-" + [guid]::NewGuid())
$before = @(Get-ScheduledTask -ErrorAction Stop | Where-Object TaskName -like 'CryoLab*' | Select-Object -ExpandProperty TaskName) -join ','
try {
    $sample = Join-Path $env:TEMP ("CryoLab-Backup-" + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $sample | Out-Null
    try {
        'test' | Set-Content "$sample\fixture"
        & "$base\scripts\manifest.ps1" -Directory $sample
        $rows = @(Import-Csv "$sample\hashes.csv")
        if ($rows.Count -ne 1 -or $rows[0].Hash -ne (Get-FileHash "$sample\fixture").Hash) { throw 'Invalid manifest' }
    } finally { Remove-Item -LiteralPath $sample -Recurse -Force }
    & "$base\scripts\install.ps1" -DryRun -Destination $dir -Cells 3
    if (Test-Path $dir) { throw 'DryRun wrote to the installation directory' }
    & "$base\scripts\uninstall.ps1" -DryRun -Destination $dir
    $after = @(Get-ScheduledTask | Where-Object TaskName -like 'CryoLab*' | Select-Object -ExpandProperty TaskName) -join ','
    if ($before -ne $after) { throw 'DryRun changed scheduled tasks' }
    Write-Host 'Installer dry-run passed'
} catch { throw }
