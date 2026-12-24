[CmdletBinding()]
param([string]$Archive)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$hash = '086D9F1B5A99E643EDC2CFAAAC16051685B551E4C5AC0B32A57C58C0E529C001'
if (!$Archive) {
    $Archive = Join-Path $bin 'LibreHardwareMonitor.zip'
    if (!(Test-Path $Archive)) {
        Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/download/v0.9.6/LibreHardwareMonitor.zip' -OutFile $Archive
    }
}
if ((Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash -ne $hash) {
    throw 'Unexpected LibreHardwareMonitor archive. Check the release and checksum.'
}
$deps = Join-Path $bin 'upstream'
Expand-Archive -LiteralPath $Archive -DestinationPath $deps -Force
Copy-Item "$deps\*.dll" $bin -Force
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) { throw 'Install .NET Framework 4.8 on x64 Windows.' }
$shared = @('src\Dashboard.cs','src\Settings.cs','src\Trends.cs','src\Analysis.cs','src\Diagnostics.cs','src\Sampling.cs')
& $csc /nologo /target:winexe /platform:x64 /optimize+ /out:bin\Dashboard.exe @shared
if ($LASTEXITCODE) {throw 'Dashboard compilation failed'}
& $csc /nologo /target:winexe /platform:x64 /optimize+ /r:bin\LibreHardwareMonitorLib.dll /out:bin\ThermalWatchTray.exe /main:ThermalWatch src\ThermalWatch.cs @shared
if ($LASTEXITCODE) {throw 'Tray compilation failed'}
Write-Host "Built in $bin"
