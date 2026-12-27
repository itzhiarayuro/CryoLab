[CmdletBinding()]
param([string]$Destination = 'C:\CryoLab\Omni', [switch]$DryRun)
$ErrorActionPreference = 'Stop'
$task = 'CryoLab-Omni'
$old = 'CryoLab-Skylake-Governor'
$Destination = [IO.Path]::GetFullPath($Destination)
if ($Destination -notmatch '^[a-zA-Z]:\\[\w. \\-]+$') { throw 'Invalid path' }
if ($DryRun) { Write-Host "Would restore settings and remove $task from $Destination"; return }
if (!([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $launch = "-NoProfile -ExecutionPolicy Bypass -File ""$PSCommandPath"" -Destination ""$Destination"""
    $p = Start-Process -FilePath "$PSHOME\powershell.exe" -Verb RunAs -ArgumentList $launch -Wait -PassThru
    if ($p.ExitCode) { throw 'Uninstall failed' }
    return
}
$existing = Get-ScheduledTask -TaskName $task
if ($existing.Actions.Execute -ne "$Destination\CryoOmni.exe") { throw 'Task path mismatch' }
$backup = (Get-Content "$Destination\backup.txt" -Raw).Trim()
if (!(Test-Path "$backup\before.pow")) { throw 'Backup missing' }
Disable-ScheduledTask -TaskName $task | Out-Null
& "$Destination\CryoCore.exe" --restore
if ($LASTEXITCODE) { throw 'Recovery failed. Backup and files preserved.' }
Unregister-ScheduledTask -TaskName $task -Confirm:$false
if (Test-Path "$backup\legacy.xml") {
    $legacy = Get-ScheduledTask -TaskName $old
    if ($legacy.Actions.Execute -ne 'C:\CryoLab\CryoCoreDaemon.exe') { throw 'Legacy task path mismatch' }
    $state = (Get-Content "$backup\state.txt" -Raw).Trim()
    if ($state -ne 'Disabled') { Enable-ScheduledTask -TaskName $old | Out-Null }
    if ($state -eq 'Running') { Start-ScheduledTask -TaskName $old }
}
foreach ($name in 'CryoCore.exe','CryoOmni.exe','quick-status.bat','cryowsl-agent.sh','backup.txt','uninstall.ps1') {
    $path = Join-Path $Destination $name
    if (Test-Path $path) { Remove-Item -LiteralPath $path -Force }
}
if (!(Get-ChildItem -LiteralPath $Destination -Force)) { [IO.Directory]::Delete($Destination) }
Write-Host "Previous settings restored. Backup retained at $backup"
