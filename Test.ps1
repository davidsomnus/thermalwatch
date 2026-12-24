$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:exe /debug:full /platform:x64 /r:bin\LibreHardwareMonitorLib.dll /out:bin\Checks.exe /main:Runner src\*.cs tests\Checks.cs
if ($LASTEXITCODE) {throw 'Test compilation failed'}
& .\bin\Checks.exe
if ($LASTEXITCODE) {throw 'Test suite failed'}
