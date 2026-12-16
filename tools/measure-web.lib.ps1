# Pure helpers for measure-web.ps1 and serve-static.ps1. Dot-sourced; no side effects on load.
# Tested by tools/measure-web.tests.ps1.

$script:AngleBackends = @{
    d3d11       = @('--use-gl=angle', '--use-angle=d3d11')
    swiftshader = @('--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader')
    gl          = @('--use-gl=angle', '--use-angle=gl')
    metal       = @('--use-gl=angle', '--use-angle=metal')
}

# Chrome flags for a headless run whose console output lands on stderr.
function Get-BrowserArguments {
    param(
        [Parameter(Mandatory)][string]$Url,
        [Parameter(Mandatory)][string]$ProfileDir,
        [ValidateSet('d3d11', 'swiftshader', 'gl', 'metal')][string]$Angle = 'd3d11',
        [ValidatePattern('^\d+,\d+$')][string]$WindowSize = '1280,720',
        # Lifts Chrome's vsync/rAF cap so FPS can exceed the display refresh rate (throughput benchmarks).
        [switch]$Uncapped
    )
    @(
        '--headless=new'
        '--enable-logging=stderr'
        '--v=0'
        "--user-data-dir=$ProfileDir"
        '--no-first-run'
        '--no-default-browser-check'
        '--disable-extensions'
        '--disable-background-networking'
        "--window-size=$WindowSize"
        '--autoplay-policy=no-user-gesture-required'
    ) + $script:AngleBackends[$Angle] + $(if ($Uncapped) { @('--disable-gpu-vsync', '--disable-frame-rate-limit') } else { @() }) + @($Url)
}

# Returns the page's console text from one Chrome stderr line, or $null for any other log line.
# Chrome format: [pid:tid:MMDD/HHMMSS.mmm:INFO:CONSOLE:line] "text", source: url (line)
function ConvertFrom-ChromeLogLine {
    param([string]$Line)
    if ($Line -match '^\[\d+:\d+:[\d/\.]+:\w+:CONSOLE(?::\d+)?\] "(?<text>.*)", source: .* \(\d+\)\s*$') {
        return $Matches['text']
    }
    if ($Line -match '^\[\d+:\d+:[\d/\.]+:\w+:CONSOLE(?::\d+)?\] (?<text>.*)$') {
        return $Matches['text']
    }
    return $null
}

# Chooses which processes this script owns. Never matches by image name alone, so the user's own
# browser (different --user-data-dir) and dev servers are never selected.
#   -Processes: objects with ProcessId, CommandLine (Windows Win32_Process shape).
function Select-OwnedProcess {
    param(
        [object[]]$Processes,
        [string]$ProfileDir,
        [string]$ProjectPath,
        [string]$ServerUrl
    )
    $profileFlag = if ($ProfileDir) { "--user-data-dir=$ProfileDir" } else { $null }
    $normalize = { param($s) ($s -replace '/', '\').TrimEnd('\') }
    $projNorm = if ($ProjectPath) { & $normalize $ProjectPath } else { $null }
    foreach ($p in $Processes) {
        $cmd = $p.CommandLine
        if (-not $cmd) { continue }
        $cmdNorm = $cmd -replace '/', '\'
        if ($profileFlag -and $cmdNorm.Contains(($profileFlag -replace '/', '\'))) { $p; continue }
        if ($projNorm -and $ServerUrl -and $cmdNorm.Contains($projNorm) -and $cmd.Contains($ServerUrl)) { $p; continue }
    }
}

# Parses a lock file's JSON; $null when missing or malformed.
function ConvertFrom-LockFile {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    try { Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json } catch { $null }
}

# Maps a request path onto a file under Root. Returns $null for traversal or a missing file.
function Resolve-StaticPath {
    param([Parameter(Mandatory)][string]$Root, [Parameter(Mandatory)][string]$UrlPath)
    $rel = [Uri]::UnescapeDataString(($UrlPath -split '\?')[0]).TrimStart('/', '\')
    if ($rel -eq '' -or $rel.EndsWith('/')) { $rel += 'index.html' }
    $rootFull = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    $full = [IO.Path]::GetFullPath([IO.Path]::Combine($rootFull, $rel))
    if (-not $full.StartsWith($rootFull, [StringComparison]::OrdinalIgnoreCase)) { return $null }
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { return $null }
    $full
}

function Get-StaticContentType {
    param([string]$Path)
    switch ([IO.Path]::GetExtension($Path).ToLowerInvariant()) {
        '.html' { 'text/html; charset=utf-8' }
        '.js'   { 'text/javascript; charset=utf-8' }
        '.mjs'  { 'text/javascript; charset=utf-8' }
        '.css'  { 'text/css; charset=utf-8' }
        '.json' { 'application/json; charset=utf-8' }
        '.wasm' { 'application/wasm' }
        '.png'  { 'image/png' }
        '.jpg'  { 'image/jpeg' }
        '.svg'  { 'image/svg+xml' }
        '.wav'  { 'audio/wav' }
        '.ogg'  { 'audio/ogg' }
        '.mp3'  { 'audio/mpeg' }
        default { 'application/octet-stream' }
    }
}

# Processes in -Table (ProcessId, ParentProcessId) that descend from any of -RootPids, roots included.
function Get-ProcessTreeIds {
    param([object[]]$Table, [int[]]$RootPids)
    $found = [Collections.Generic.HashSet[int]]::new()
    foreach ($r in $RootPids) { [void]$found.Add($r) }
    do {
        $before = $found.Count
        foreach ($p in $Table) {
            if ($found.Contains([int]$p.ParentProcessId)) { [void]$found.Add([int]$p.ProcessId) }
        }
    } while ($found.Count -ne $before)
    $found
}

# Start-Process -ArgumentList joins with spaces and does not quote, so quote anything containing whitespace.
function ConvertTo-QuotedArgument {
    param([string[]]$Arguments)
    $Arguments | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }
}

# `ps` arguments that list every process as "pid ppid command". The BSD form is the only one that
# works on both macOS (BSD ps rejects `-e` with `args=`) and Linux (procps accepts it too).
function Get-PsArguments { @('-axo', 'pid=,ppid=,command=') }

# Parses `ps -axo pid=,ppid=,command=` output into ProcessId / ParentProcessId / CommandLine objects.
function ConvertFrom-PsOutput {
    param([string[]]$Lines)
    foreach ($line in $Lines) {
        if ($line -match '^\s*(\d+)\s+(\d+)\s+(.*)$') {
            [pscustomobject]@{ ProcessId = [int]$Matches[1]; ParentProcessId = [int]$Matches[2]; CommandLine = $Matches[3] }
        }
    }
}

# Sets a process priority, warning instead of throwing when the OS refuses (macOS denies lowering
# priority of the current process). Returns whether the change took effect.
function Set-ProcessPriorityBestEffort {
    param([Parameter(Mandatory)]$Process, [Parameter(Mandatory)]$Priority)
    try { $Process.PriorityClass = $Priority; return $true }
    catch { Write-Warning "Could not set process priority to ${Priority}: $($_.Exception.Message)"; return $false }
}

# Start-Process splat for hiding the child's window. pwsh on macOS/Linux rejects -WindowStyle.
function Get-HiddenWindowArguments {
    param([bool]$OnWindows = ($env:OS -eq 'Windows_NT'))
    if ($OnWindows) { @{ WindowStyle = 'Hidden' } } else { @{} }
}

# Runs cleanup steps (@{ Name; Action }) independently: one that throws only warns, so it can never
# skip the steps after it (killing processes must not prevent removing the lock file and temp dirs).
function Invoke-CleanupSteps {
    param([Parameter(Mandatory)][hashtable[]]$Steps)
    foreach ($step in $Steps) {
        try { & $step.Action }
        catch { Write-Warning "Cleanup step '$($step.Name)' failed: $($_.Exception.Message)" }
    }
}

# Throws when something already accepts connections on 127.0.0.1:$Port. Call before starting a server:
# otherwise its readiness check succeeds against someone else's server and the wrong build is used.
function Assert-PortFree {
    param([Parameter(Mandatory)][int]$Port)
    $probe = [Net.Sockets.TcpClient]::new()
    try { if ($probe.ConnectAsync('127.0.0.1', $Port).Wait(500)) { throw "Port $Port is already in use by a process this script does not own; pick another -Port." } }
    catch [AggregateException] { } finally { $probe.Dispose() }
}

# serve-web.ps1's server command: `dotnet run` for -Project, serve-static.ps1 for -StaticDir (exactly one).
# Returns @{ Executable; Arguments } with Arguments unquoted.
function Get-ServeCommand {
    param([string]$Project, [string]$StaticDir, [int]$Port, [bool]$NoBuild, [string]$ScriptRoot)
    if ([bool]$Project -eq [bool]$StaticDir) { throw 'Pass exactly one of -Project or -StaticDir.' }
    if ($StaticDir) {
        return @{ Executable = 'pwsh'; Arguments = @('-NoProfile', '-File', (Join-Path $ScriptRoot 'serve-static.ps1'), '-Root', $StaticDir, '-Port', "$Port") }
    }
    $runArgs = @('run', '--project', $Project)
    if ($NoBuild) { $runArgs += '--no-build' }
    # --no-launch-profile so launchSettings.json's applicationUrl cannot override --urls.
    @{ Executable = 'dotnet'; Arguments = $runArgs + @('--no-launch-profile', '--', '--urls', "http://127.0.0.1:$Port") }
}

# Windows only: a job object that kills every process assigned to it, and their descendants, when its
# last handle closes. That includes this script being killed outright, when no finally block runs.
function New-KillOnCloseJob {
    if (-not ('FrbKillOnCloseJob' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class FrbKillOnCloseJob
{
    [StructLayout(LayoutKind.Sequential)]
    struct BasicLimits { public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass, SchedulingClass; }
    [StructLayout(LayoutKind.Sequential)]
    struct IoCounters { public ulong A, B, C, D, E, F; }
    [StructLayout(LayoutKind.Sequential)]
    struct ExtendedLimits { public BasicLimits Basic; public IoCounters Io; public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateJobObject(IntPtr attributes, string name);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref ExtendedLimits info, int length);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    const uint KillOnJobClose = 0x2000;
    const int ExtendedLimitInformation = 9;
    public static IntPtr Create()
    {
        IntPtr job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        var info = new ExtendedLimits();
        info.Basic.LimitFlags = KillOnJobClose;
        if (!SetInformationJobObject(job, ExtendedLimitInformation, ref info, Marshal.SizeOf(typeof(ExtendedLimits)))) throw new System.ComponentModel.Win32Exception();
        return job;
    }
    public static void Assign(IntPtr job, IntPtr process)
    {
        if (!AssignProcessToJobObject(job, process)) throw new System.ComponentModel.Win32Exception();
    }
}
'@
    }
    [FrbKillOnCloseJob]::Create()
}
