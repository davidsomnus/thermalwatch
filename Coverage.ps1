[CmdletBinding()]
param([string]$Tool = 'dotnet-coverage')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
& .\Test.ps1
$arguments = @('collect','-f','cobertura','-o','bin/coverage.xml','.\bin\Checks.exe')
if ($Tool.EndsWith('.dll')) { & dotnet $Tool @arguments } else { & $Tool @arguments }
if ($LASTEXITCODE) {throw 'Coverage collection failed'}
[xml]$result = Get-Content bin/coverage.xml -Raw
$classes = $result.coverage.packages.package.classes.class
$all = 0
$hit = 0
$core = $false
$sampling = $false
foreach ($source in Get-ChildItem src/*.cs) {
    $items = $classes | Where-Object { [IO.Path]::GetFileName($_.filename) -eq $source.Name }
    $lines = @($items | ForEach-Object {$_.lines.line} | Where-Object { $_.number } | Group-Object number)
    if (!$lines.Count) {throw "Missing coverage for $source"}
    $covered = @($lines | Where-Object { $_.Group.hits -gt 0 }).Count
    Write-Host "$($source.Name) $covered / $($lines.Count)"
    $hit += $covered
    $all += $lines.Count
    if ($source.Name -eq 'Sampling.cs') {$sampling = $covered -eq $lines.Count}
    if ($source.Name -eq 'Analysis.cs') {$core = $covered -eq $lines.Count}
}
Write-Host ("C# production lines {0}/{1} ({2:P2})" -f $hit,$all,($hit/$all))
if (!$core) {throw 'Analysis.cs must retain 100% measured line coverage.'}
if (!$sampling) {throw 'Sampling.cs must retain 100% measured line coverage.'}
