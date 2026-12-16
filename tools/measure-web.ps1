<#
.SYNOPSIS
    Headless measurement of a FlatRedBall2 web build: serve it, load it in a headless
    Chrome/Edge, and print the page's console output (e.g. the [frb-diag] line from ?diag=perf, or the
    StartupProfiler tree from EngineInitSettings.ProfileStartup).

.DESCRIPTION
    Safe to run on a working machine: one server and one browser at a time, below-normal priority, a
    hard time cap, a lock file against a second copy, and only processes this script started (matched by
    PID tree, the unique --user-data-dir, or project path + server URL) are ever killed. The user's own
    browser is never touched. Refuses a port that is already in use.

    Publish the head first. The default serves a Release publish of Solitaire.Web:
        dotnet publish samples/Solitaire/Solitaire.Web -c Release
    MonoGame's `dotnet run` web host picks a random port, so a publish wwwroot served with -StaticDir
    is the way to measure a web head.

.PARAMETER StaticDir    Folder to serve with tools/serve-static.ps1 (a publish wwwroot, experiment pages).
                        Default: samples/Solitaire/Solitaire.Web/bin/Release/net10.0/publish/wwwroot.
.PARAMETER Project      Serve a .csproj with `dotnet run --no-build -- --urls <url>` instead. Only for a dev server
                        that honors --urls; MonoGame web heads do not.
.PARAMETER Query        Appended to the URL, e.g. '?diag=perf&frames=300'.
.PARAMETER StopPattern  Regex; stop as soon as a console line matches (e.g. '\[frb-diag\]'). Without it, runs to -RunSeconds.
.PARAMETER RunSeconds   How long to let the page run once the server is up. Default 30.
.PARAMETER TimeoutSeconds  Hard cap on the whole script, server startup included. Default 120.
.PARAMETER Angle        d3d11 (real GPU, Windows), metal (real GPU, macOS), swiftshader (software GL on any OS;
                        inflates GPU time, not managed CPU time), gl.
.PARAMETER ProfileDir   Browser profile. Default: fresh temp dir (cold shader cache), deleted afterwards.
                        Pass a persistent dir to measure with a warm shader cache; it is kept.
                        macOS caveat: the Metal shader cache is system-wide, so a fresh profile does NOT make
                        the next `-Angle metal` run cold. Use swiftshader for repeatable cold runs on a Mac.
                        macOS also refuses to lower the script's priority; it only warns there.
.PARAMETER OutFile      Also write the captured console lines here.
.PARAMETER BrowserPath  Chrome/Edge executable; auto-detected otherwise.
.PARAMETER Port         Local port. Default 5199.
.PARAMETER WindowSize   Headless window size as 'width,height'. Default '1280,720'. The canvas fills it, so
                        this sets the back-buffer size (fill-rate comparisons).
.PARAMETER KeepLogs     Keep the server/browser raw logs and print their folder (for debugging a silent run).
.PARAMETER Uncapped     Lift Chrome's vsync/rAF frame cap (--disable-gpu-vsync --disable-frame-rate-limit), so FPS is
                        not clamped to the display refresh rate.

.EXAMPLE
    pwsh tools/measure-web.ps1 -Query '?diag=perf&frames=300' -StopPattern '\[frb-diag\]'
#>
param(
    [string]$StaticDir,
    [string]$Project,
    [string]$Query = '',
    [string]$StopPattern,
    [int]$RunSeconds = 30,
    [int]$TimeoutSeconds = 120,
    [ValidateSet('d3d11', 'swiftshader', 'gl', 'metal')][string]$Angle = 'd3d11',
    [string]$ProfileDir,
    [string]$OutFile,
    [string]$BrowserPath,
    [int]$Port = 5199,
    [string]$WindowSize = '1280,720',
    [switch]$KeepLogs,
    [switch]$Uncapped
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'measure-web.lib.ps1')

$onWindows = $env:OS -eq 'Windows_NT'
$lockPath = Join-Path ([IO.Path]::GetTempPath()) 'frb-measure-web.lock'
$serverUrl = "http://127.0.0.1:$Port"
$deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)

function Get-ProcessTable {
    if ($onWindows) {
        Get-CimInstance Win32_Process | ForEach-Object {
            [pscustomobject]@{ ProcessId = [int]$_.ProcessId; ParentProcessId = [int]$_.ParentProcessId; CommandLine = $_.CommandLine }
        }
    } else {
        ConvertFrom-PsOutput (& ps (Get-PsArguments))
    }
}

# Kills only what this script owns: the PID trees it started, plus anything carrying its unique
# profile dir or (project path + server URL). Never matches by process name alone.
function Stop-Owned {
    param([int[]]$RootPids, [string]$Profile, [string]$ProjectDir)
    $table = @(Get-ProcessTable)
    $ids = [Collections.Generic.HashSet[int]]::new()
    foreach ($id in (Get-ProcessTreeIds -Table $table -RootPids $RootPids)) { [void]$ids.Add($id) }
    foreach ($p in (Select-OwnedProcess -Processes $table -ProfileDir $Profile -ProjectPath $ProjectDir -ServerUrl $serverUrl)) { [void]$ids.Add($p.ProcessId) }
    foreach ($id in $ids) {
        if ($id -eq $PID) { continue }
        Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
    }
}

if (-not $StaticDir -and -not $Project) {
    $StaticDir = Join-Path $PSScriptRoot '..\samples\Solitaire\Solitaire.Web\bin\Release\net10.0\publish\wwwroot'
    if (-not (Test-Path -LiteralPath $StaticDir)) { throw "No publish at $StaticDir. Run: dotnet publish samples/Solitaire/Solitaire.Web -c Release" }
}
$projectDir = if ($StaticDir) { $null } else { Split-Path -Parent (Resolve-Path -LiteralPath $Project).Path }
$ownsProfile = -not $ProfileDir
if ($ownsProfile) { $ProfileDir = Join-Path ([IO.Path]::GetTempPath()) ("frb-measure-profile-" + [guid]::NewGuid().ToString('N').Substring(0, 8)) }
else { $ProfileDir = [IO.Path]::GetFullPath($ProfileDir) }

# Lock against a second copy; a stale lock (dead owner) is cleaned up, including its leftovers.
$stale = ConvertFrom-LockFile $lockPath
if ($stale) {
    if (Get-Process -Id $stale.pid -ErrorAction SilentlyContinue) { throw "Another measure-web run is active (PID $($stale.pid)); lock: $lockPath" }
    Stop-Owned -RootPids @() -Profile $stale.profileDir -ProjectDir $stale.projectDir
    Remove-Item -LiteralPath $lockPath -Force -ErrorAction SilentlyContinue
}
# After the stale-lock cleanup, which may free the port by killing an orphaned server.
Assert-PortFree $Port

if (-not $BrowserPath) {
    $candidates = @(
        "$env:ProgramFiles\Google\Chrome\Application\chrome.exe"
        "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe"
        "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
        "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe"
        '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
        '/usr/bin/google-chrome'
        '/usr/bin/chromium'
    )
    $BrowserPath = $candidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
    if (-not $BrowserPath) { throw 'No Chrome/Edge found; pass -BrowserPath.' }
}

$tag = [guid]::NewGuid().ToString('N').Substring(0, 8)
$work = Join-Path ([IO.Path]::GetTempPath()) "frb-measure-$tag"
New-Item -ItemType Directory -Path $work | Out-Null
$serverLog = Join-Path $work 'server.log'
$serverErr = Join-Path $work 'server.err'
$browserOut = Join-Path $work 'browser.out'
$browserErr = Join-Path $work 'browser.err'

$hidden = Get-HiddenWindowArguments
$started = [Collections.Generic.List[int]]::new()
$oldPriority = [Diagnostics.Process]::GetCurrentProcess().PriorityClass
$captured = [Collections.Generic.List[string]]::new()
$exitCode = 0
try {
    @{ pid = $PID; profileDir = $ProfileDir; projectDir = $projectDir; port = $Port } | ConvertTo-Json | Set-Content -LiteralPath $lockPath

    # Children inherit this, which covers the browser's GPU/renderer processes spawned immediately.
    [void](Set-ProcessPriorityBestEffort ([Diagnostics.Process]::GetCurrentProcess()) 'BelowNormal')

    if ($StaticDir) {
        $serverArgs = @('-NoProfile', '-File', (Join-Path $PSScriptRoot 'serve-static.ps1'), '-Root', $StaticDir, '-Port', $Port)
        $server = Start-Process pwsh -ArgumentList (ConvertTo-QuotedArgument $serverArgs) -PassThru @hidden -RedirectStandardOutput $serverLog -RedirectStandardError $serverErr
    } else {
        $serverArgs = @('run', '--project', $Project, '--no-build', '--no-launch-profile', '--', '--urls', $serverUrl)
        $server = Start-Process dotnet -ArgumentList (ConvertTo-QuotedArgument $serverArgs) -PassThru @hidden -RedirectStandardOutput $serverLog -RedirectStandardError $serverErr
    }
    $started.Add($server.Id)

    $ready = $false
    while ([DateTime]::UtcNow -lt $deadline) {
        if ($server.HasExited) { throw "Server exited early ($($server.ExitCode)):`n$(Get-Content -LiteralPath $serverLog, $serverErr -ErrorAction SilentlyContinue | Out-String)" }
        try { if ((Invoke-WebRequest -Uri "$serverUrl/" -UseBasicParsing -TimeoutSec 2).StatusCode -eq 200) { $ready = $true; break } } catch { Start-Sleep -Milliseconds 500 }
    }
    if (-not $ready) { throw "Server not ready within $TimeoutSeconds s:`n$(Get-Content -LiteralPath $serverLog, $serverErr -ErrorAction SilentlyContinue | Out-String)" }

    $browserArgs = Get-BrowserArguments -Url "$serverUrl/$Query" -ProfileDir $ProfileDir -Angle $Angle -WindowSize $WindowSize -Uncapped:$Uncapped
    $browser = Start-Process $BrowserPath -ArgumentList (ConvertTo-QuotedArgument $browserArgs) -PassThru -RedirectStandardOutput $browserOut -RedirectStandardError $browserErr
    $started.Add($browser.Id)

    $runEnd = [DateTime]::UtcNow.AddSeconds($RunSeconds)
    $reader = $null
    $matched = $false
    try {
        while ([DateTime]::UtcNow -lt $runEnd -and [DateTime]::UtcNow -lt $deadline -and -not $matched) {
            if (-not $reader -and (Test-Path -LiteralPath $browserErr)) {
                $fs = [IO.FileStream]::new($browserErr, 'Open', 'Read', 'ReadWrite,Delete')
                $reader = [IO.StreamReader]::new($fs)
            }
            while ($reader -and ($line = $reader.ReadLine()) -ne $null) {
                $text = ConvertFrom-ChromeLogLine $line
                if ($null -eq $text) { continue }
                $captured.Add($text)
                Write-Output $text
                if ($StopPattern -and $text -match $StopPattern) { $matched = $true; break }
            }
            Start-Sleep -Milliseconds 250
        }
    } finally { if ($reader) { $reader.Dispose() } }

    if ($StopPattern -and -not $matched) { Write-Warning "StopPattern '$StopPattern' never matched within the run window."; $exitCode = 2 }
    if ($captured.Count -eq 0) { Write-Warning 'No console output captured.' }
    if ($OutFile) { $captured | Set-Content -LiteralPath $OutFile }
}
finally {
    Invoke-CleanupSteps @(
        @{ Name = 'stop processes'; Action = { Stop-Owned -RootPids $started.ToArray() -Profile $ProfileDir -ProjectDir $projectDir } }
        @{ Name = 'restore priority'; Action = { [void](Set-ProcessPriorityBestEffort ([Diagnostics.Process]::GetCurrentProcess()) $oldPriority) } }
        @{ Name = 'remove profile'; Action = { if ($ownsProfile) { Remove-Item -LiteralPath $ProfileDir -Recurse -Force -ErrorAction SilentlyContinue } } }
        @{ Name = 'remove work dir'; Action = { if ($KeepLogs) { Write-Host "raw logs kept in $work" } else { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } } }
        @{ Name = 'remove lock file'; Action = {
            $lock = ConvertFrom-LockFile $lockPath
            if ($lock -and $lock.pid -eq $PID) { Remove-Item -LiteralPath $lockPath -Force -ErrorAction SilentlyContinue }
        } }
    )
}
exit $exitCode
