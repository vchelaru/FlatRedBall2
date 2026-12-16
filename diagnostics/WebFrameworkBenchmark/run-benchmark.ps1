<#
.SYNOPSIS
    Runs every scenario on both heads through tools/measure-web.ps1 (headless Chrome, ANGLE d3d11,
    fresh profile per run, frame cap lifted) and appends each "[bench]" JSON line to -OutFile.
    Publish both heads first:  dotnet publish -c Debug  in each head folder.
#>
param(
    [string]$Configuration = 'Debug',
    [string]$OutFile = (Join-Path $PSScriptRoot 'results.jsonl'),
    [string[]]$Only
)
$ErrorActionPreference = 'Stop'
$measure = Join-Path $PSScriptRoot '..\..\tools\measure-web.ps1'
$runs = @(
    'sameTexture:2000', 'sameTexture:10000', 'sameTexture:30000',
    'manyTextures:2000', 'manyTextures:10000',
    'atlasSorted:2000', 'atlasSorted:10000', 'atlasSorted:30000',
    'text:200', 'text:1000',
    'renderTarget:2000', 'renderTarget:10000',
    'startup:0', 'startup:0'
)
if ($Only) { $runs = $runs | Where-Object { $Only -contains ($_ -split ':')[0] } }

foreach ($run in $runs) {
    $scenario, $count = $run -split ':'
    $query = if ($scenario -eq 'startup') { "?scenario=startup&count=0&warmup=0&frames=30" } else { "?scenario=$scenario&count=$count" }
    foreach ($head in 'MonoGame', 'Kni') {
        $dir = Join-Path $PSScriptRoot "WebFrameworkBenchmark.$head\bin\$Configuration\net10.0\publish\wwwroot"
        $lines = & pwsh -NoProfile -File $measure -StaticDir $dir -Query $query -StopPattern '^\[bench\] ' -RunSeconds 60 -TimeoutSeconds 90 -Uncapped 2>&1
        $startup = $lines | Where-Object { "$_" -match '^\[bench-startup\] ' } | Select-Object -First 1
        $result = $lines | Where-Object { "$_" -match '^\[bench\] ' } | Select-Object -First 1
        if (-not $result) { Write-Warning "$head $run produced no result"; $lines | Select-Object -Last 5 | Write-Host; continue }
        $json = ("$result" -replace '^\[bench\] ', '') | ConvertFrom-Json
        $json | Add-Member firstFrameMs ((("$startup" -replace '^\[bench-startup\] ', '') | ConvertFrom-Json).firstFrameMs)
        $json | ConvertTo-Json -Compress | Add-Content -LiteralPath $OutFile
        '{0,-8} {1,-13} {2,6}  cpu {3,7:0.00} ms (p95 {4,6:0.0}, halves {5:0.00}/{6:0.00})  fps {7,7:0.0}  firstFrame {8:0} ms' -f `
            $json.framework, $json.scenario, $json.count, $json.cpuAvgMs, $json.cpuP95Ms, $json.cpuFirstHalfMs, $json.cpuSecondHalfMs, $json.fps, $json.firstFrameMs
    }
}
