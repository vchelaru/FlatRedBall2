<#
.SYNOPSIS
    Serves a static folder (a publish wwwroot), or runs a dev server, and kills the server's whole process
    tree when it stops: after -RunSeconds, on Ctrl+C, on error, or when this script itself is killed.

.DESCRIPTION
    MonoGame's `dotnet run` web host picks a random port, so serve a web head's publish wwwroot with
    -StaticDir:
        dotnet publish samples/Solitaire/Solitaire.Web -c Debug
        pwsh tools/serve-web.ps1 -StaticDir samples/Solitaire/Solitaire.Web/bin/Debug/net10.0/publish/wwwroot
    Project mode is for a dev server that honors --urls. `timeout <n> dotnet run` kills only the wrapper
    and leaves the `dotnet` server listening; use this instead.

    Only processes this script owns are killed: the tree it started, plus (project mode) any process
    whose command line carries both this project's path and this server URL, which also clears an
    orphan left by an earlier run. Never matched by process name alone. On Windows the server also goes
    in a kill-on-close job object, so it dies even when this script is killed without cleanup.
    Refuses a port that is already in use. Runs at below-normal priority.

.PARAMETER StaticDir   Serve this folder (e.g. a publish wwwroot) with tools/serve-static.ps1.
.PARAMETER Project     Or a .csproj, served with `dotnet run -- --urls http://127.0.0.1:<Port>` (MonoGame web heads ignore --urls).
.PARAMETER Port        Local port. Default 5199.
.PARAMETER RunSeconds  Stop after this many seconds once the server is up. 0 (default) runs until Ctrl+C.
.PARAMETER NoBuild     Pass --no-build to `dotnet run`.
.PARAMETER StartTimeoutSeconds  Give up if the server does not answer within this time (build included). Default 300.

.EXAMPLE
    pwsh tools/serve-web.ps1 -StaticDir samples/Solitaire/Solitaire.Web/bin/Debug/net10.0/publish/wwwroot -RunSeconds 600
#>
param(
    [string]$Project,
    [string]$StaticDir,
    [int]$Port = 5199,
    [int]$RunSeconds = 0,
    [switch]$NoBuild,
    [int]$StartTimeoutSeconds = 300
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'measure-web.lib.ps1')

$onWindows = $env:OS -eq 'Windows_NT'
$serverUrl = "http://127.0.0.1:$Port"

function Get-ProcessTable {
    if ($onWindows) {
        Get-CimInstance Win32_Process | ForEach-Object {
            [pscustomobject]@{ ProcessId = [int]$_.ProcessId; ParentProcessId = [int]$_.ParentProcessId; CommandLine = $_.CommandLine }
        }
    } else {
        ConvertFrom-PsOutput (& ps (Get-PsArguments))
    }
}

function Stop-Owned {
    param([int[]]$RootPids, [string]$ProjectDir)
    $table = @(Get-ProcessTable)
    $ids = [Collections.Generic.HashSet[int]]::new()
    foreach ($id in (Get-ProcessTreeIds -Table $table -RootPids $RootPids)) { [void]$ids.Add($id) }
    foreach ($p in (Select-OwnedProcess -Processes $table -ProjectPath $ProjectDir -ServerUrl $serverUrl)) { [void]$ids.Add($p.ProcessId) }
    foreach ($id in $ids) {
        if ($id -eq $PID) { continue }
        Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
    }
}

$projectDir = $null
if ($Project) {
    $Project = (Resolve-Path -LiteralPath $Project).Path
    $projectDir = if (Test-Path -LiteralPath $Project -PathType Container) { $Project } else { Split-Path -Parent $Project }
}
if ($StaticDir) { $StaticDir = (Resolve-Path -LiteralPath $StaticDir).Path }
$command = Get-ServeCommand -Project $Project -StaticDir $StaticDir -Port $Port -NoBuild $NoBuild.IsPresent -ScriptRoot $PSScriptRoot

# Children inherit below-normal priority.
[void](Set-ProcessPriorityBestEffort ([Diagnostics.Process]::GetCurrentProcess()) 'BelowNormal')
$job = if ($onWindows) { New-KillOnCloseJob } else { $null }

$started = [Collections.Generic.List[int]]::new()
try {
    if ($projectDir) { Stop-Owned -RootPids @() -ProjectDir $projectDir }
    Assert-PortFree $Port

    $server = Start-Process $command.Executable -ArgumentList (ConvertTo-QuotedArgument $command.Arguments) -PassThru -NoNewWindow
    $started.Add($server.Id)
    # Assign the server itself, not this script: under the Store (MSIX) pwsh, a non-packaged child such
    # as dotnet.exe breaks away from the script's jobs. Its own children inherit membership.
    if ($job) { [FrbKillOnCloseJob]::Assign($job, $server.Handle) }

    $deadline = [DateTime]::UtcNow.AddSeconds($StartTimeoutSeconds)
    $ready = $false
    while ([DateTime]::UtcNow -lt $deadline) {
        if ($server.HasExited) { throw "Server exited early (exit code $($server.ExitCode))." }
        try { [void](Invoke-WebRequest -Uri "$serverUrl/" -UseBasicParsing -TimeoutSec 2); $ready = $true; break }
        catch {
            # Any HTTP response means the server is up; only a connection failure means keep waiting.
            if ($_.Exception.Response) { $ready = $true; break }
            Start-Sleep -Milliseconds 500
        }
    }
    if (-not $ready) { throw "Server did not answer on $serverUrl within $StartTimeoutSeconds s." }

    # Poll rather than WaitForExit(), which Ctrl+C cannot interrupt.
    $end = if ($RunSeconds -gt 0) { [DateTime]::UtcNow.AddSeconds($RunSeconds) } else { [DateTime]::MaxValue }
    Write-Host "serve-web: $serverUrl/ is up; $(if ($RunSeconds -gt 0) { "stopping in $RunSeconds s" } else { 'Ctrl+C to stop' })"
    while ([DateTime]::UtcNow -lt $end -and -not $server.HasExited) { Start-Sleep -Milliseconds 500 }
}
finally {
    Invoke-CleanupSteps @(
        @{ Name = 'stop processes'; Action = { Stop-Owned -RootPids $started.ToArray() -ProjectDir $projectDir } }
    )
    Write-Host 'serve-web: stopped'
}
