[CmdletBinding()]
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
$files = @(Get-ChildItem -LiteralPath $Directory -File | Where-Object Name -ne 'hashes.csv')
if (!$files.Count) { throw 'Empty backup' }
$hashes = @($files | Get-FileHash -Algorithm SHA256)
$hashes | Export-Csv "$Directory\hashes.csv" -NoTypeInformation -Encoding UTF8
$rows = @(Import-Csv "$Directory\hashes.csv")
if ($rows.Count -ne $files.Count) { throw 'Incomplete manifest' }
foreach ($row in $rows) {
    if ((Get-FileHash -LiteralPath $row.Path).Hash -ne $row.Hash) { throw 'Backup integrity check failed' }
}
