[CmdletBinding()]
param(
    [ValidateRange(0,8)][int]$Cells = 0,
    [string]$Destination = 'C:\CryoLab\Omni',
    [switch]$DryRun,
    [switch]$ReplaceLegacy
)
$ErrorActionPreference = 'Stop'
$task = 'CryoLab-Omni'
$old = 'CryoLab-Skylake-Governor'
$lab = 'C:\CryoLab'
$Destination = [IO.Path]::GetFullPath($Destination)
if ($Cells -eq 1 -or $Destination -notmatch '^[a-zA-Z]:\\[\w. \\-]+$') { throw 'Invalid arguments' }
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (!$DryRun -and !$admin) {
    $launch = "-NoProfile -ExecutionPolicy Bypass -File ""$PSCommandPath"" -Destination ""$Destination"" -Cells $Cells"
    if ($ReplaceLegacy) { $launch += ' -ReplaceLegacy' }
    $p = Start-Process -FilePath "$PSHOME\powershell.exe" -Verb RunAs -ArgumentList $launch -Wait -PassThru
    if ($p.ExitCode) { throw "Installation failed ($($p.ExitCode)). See the CryoLab-Install log in TEMP." }
    return
}
$flags = '--daemon'
if ($Cells) { $flags += " --cells $Cells" }
$stage = Join-Path $env:TEMP ("CryoLab-Build-" + [guid]::NewGuid())
$backup = Join-Path $lab ("Backups\pre-omni-" + (Get-Date -Format yyyyMMdd-HHmmss))
$legacyDisabled = $false
$registered = $false
$created = $false
if (!$DryRun) { Start-Transcript -Path "$env:TEMP\CryoLab-Install.log" -Force | Out-Null }
try {
    & "$PSScriptRoot\build.ps1" -Out $stage -Test
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)
    if ($settings.StopIfGoingOnBatteries -or $settings.DisallowStartIfOnBatteries) { throw 'Battery scheduling unsupported' }
    $user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
    $principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
    $action = New-ScheduledTaskAction -Execute "$Destination\CryoOmni.exe" -Argument $flags -WorkingDirectory $Destination
    if ($DryRun) { Write-Host "Verified build and task settings for $Destination $flags"; return }

    if ((Test-Path $Destination) -or (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue)) {
        throw 'Omni already exists. Uninstall the previous copy first.'
    }
    $legacy = Get-ScheduledTask -TaskName $old -ErrorAction SilentlyContinue
    $previousState = [string]$legacy.State
    if ($legacy -and (!$ReplaceLegacy -or $legacy.Actions.Execute -ne "$lab\CryoCoreDaemon.exe")) {
        throw 'Legacy governor detected. Verify its location and use -ReplaceLegacy.'
    }
    if (!$legacy -and (Get-Process CryoCoreDaemon -ErrorAction SilentlyContinue)) { throw 'Unmanaged legacy process detected' }
    if ($legacy) {
        Add-Type -AssemblyName System.Windows.Forms
        if ([Windows.Forms.SystemInformation]::PowerStatus.PowerLineStatus -ne 'Online') { throw 'Connect AC before migrating' }
        # The legacy daemon thaws applications on AC every two seconds.
        Start-Sleep -Seconds 5
    }
    New-Item -ItemType Directory -Path $backup -ErrorAction Stop | Out-Null
    $plan = [regex]::Match((powercfg /getactivescheme | Out-String),'[0-9a-fA-F-]{36}').Value
    if (!$plan) { throw 'No active scheme' }
    powercfg /export "$backup\before.pow" $plan
    if ($LASTEXITCODE -or !(Test-Path "$backup\before.pow")) { throw 'Power plan export failed' }
    $plan | Set-Content "$backup\plan.txt"
    if ($legacy) {
        Export-ScheduledTask -TaskName $old | Set-Content "$backup\legacy.xml" -Encoding Unicode
        [xml]$saved = Get-Content "$backup\legacy.xml" -Raw
        if ($saved.Task.Actions.Exec.Command -ne "$lab\CryoCoreDaemon.exe") { throw 'Task backup mismatch' }
        $previousState | Set-Content "$backup\state.txt"
    }
    foreach ($f in Get-ChildItem $lab -File) {
        Copy-Item -LiteralPath $f.FullName -Destination $backup
        $copy = Join-Path $backup $f.Name
        if ((Get-FileHash $copy).Hash -ne (Get-FileHash $f.FullName).Hash) { throw "Backup mismatch $($f.Name)" }
    }
    & "$PSScriptRoot\manifest.ps1" -Directory $backup
    Write-Host "Backup verified $backup"
    & "$stage\CryoCore.exe" --check-plan
    if ($LASTEXITCODE) { throw 'Disposable plan test failed' }
    New-Item -Path $Destination -ItemType Directory | Out-Null
    $created = $true
    Copy-Item "$stage\CryoCore.exe","$stage\CryoOmni.exe","$PSScriptRoot\quick-status.bat","$PSScriptRoot\uninstall.ps1","$PSScriptRoot\cryowsl-agent.sh" -Destination $Destination
    $backup | Set-Content "$Destination\backup.txt"
    if ($legacy) {
        if ([Windows.Forms.SystemInformation]::PowerStatus.PowerLineStatus -ne 'Online') { throw 'AC disconnected' }
        Disable-ScheduledTask -TaskName $old | Out-Null
        $legacyDisabled = $true
        Stop-ScheduledTask -TaskName $old
        Start-Sleep -Seconds 3
        if (Get-Process CryoCoreDaemon -ErrorAction SilentlyContinue) { throw 'Legacy daemon still running' }
    }
    Register-ScheduledTask -TaskName $task -Action $action -Trigger $trigger -Settings $settings -Principal $principal | Out-Null
    $registered = $true
    $start = [DateTime]::UtcNow
    Start-ScheduledTask -TaskName $task
    $live = Join-Path $env:LOCALAPPDATA 'CryoLab\Omni\live'
    for ($i=0; $i -lt 30; $i++) {
        Start-Sleep -Seconds 1
        if ((Test-Path $live) -and (Get-Item $live).LastWriteTimeUtc -gt $start.AddSeconds(2)) { break }
    }
    if (!(Test-Path $live) -or (Get-Item $live).LastWriteTimeUtc -le $start.AddSeconds(2) -or
        (Get-ScheduledTask -TaskName $task).State -ne 'Running' -or
        @(Get-Process CryoOmni -ErrorAction SilentlyContinue).Count -ne 1) { throw 'Heartbeat check failed' }
    & "$Destination\CryoCore.exe" --status
    if ($LASTEXITCODE -or (Get-ScheduledTask -TaskName $task).State -ne 'Running') { throw 'Status check failed' }
    Write-Host "Omni active. To roll back run $Destination\uninstall.ps1"
} catch {
    Write-Warning $_.Exception.Message
    if ($registered) {
        Disable-ScheduledTask -TaskName $task | Out-Null
        & "$stage\CryoCore.exe" --restore
        if ($LASTEXITCODE) { throw 'Automatic restore failed. Check the recovery journal before restarting legacy.' }
        Unregister-ScheduledTask -TaskName $task -Confirm:$false
    }
    if ($legacyDisabled -and $previousState -ne 'Disabled') {
        Enable-ScheduledTask -TaskName $old | Out-Null
        if ($previousState -eq 'Running') { Start-ScheduledTask -TaskName $old }
    }
    if ($created) { Move-Item -LiteralPath $Destination -Destination "$backup\failed" }
    throw
} finally {
    if (Test-Path $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    if (!$DryRun) { Stop-Transcript | Out-Null }
}
