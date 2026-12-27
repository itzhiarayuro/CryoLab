[CmdletBinding()]
param([string]$Out = (Join-Path (Split-Path $PSScriptRoot) 'artifacts\legacy'), [switch]$Test)
$ErrorActionPreference = 'Stop'
$base = Split-Path $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) { throw 'Windows .NET Framework compiler unavailable. Use a Native AOT build.' }
$files = @(Get-ChildItem "$base\src" -Filter *.cs -Recurse -File |
    Where-Object FullName -NotMatch '\\(bin|obj)\\' | ForEach-Object FullName)
New-Item -Path $Out -ItemType Directory -Force | Out-Null
& $csc /nologo /r:System.Management.dll /optimize+ /platform:x64 "/out:$Out\CryoCore.exe" $files
if ($LASTEXITCODE) { throw 'CLI compilation failed' }
& $csc /nologo /r:System.Management.dll /optimize+ /platform:x64 /target:winexe "/out:$Out\CryoOmni.exe" $files
if ($LASTEXITCODE) { throw 'Daemon compilation failed' }
if ($Test) {
    $cases = @(Get-ChildItem "$base\tests\CryoCore.Tests" -Filter *.cs -File | ForEach-Object FullName)
    & $csc /nologo /r:System.Management.dll /platform:x64 /main:Tests "/out:$Out\CryoTests.exe" $files $cases
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & "$Out\CryoTests.exe"
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
