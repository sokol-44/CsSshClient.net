# Dev-only profiling capture wrapper (spec: docs/project-prompts/0.1.19-add-profiling-toolchain.md).
# Plan: docs/prompt/0.1.19/plan.md. NOT a build/test gate; no product code involved.
#
# Usage:
#   tools/dev-lib/profile-capture.ps1 -Mode all -ProcessId <pid> [-Seconds 20]
#   tools/dev-lib/profile-capture.ps1 -Mode trace -ProcessName CsSshClient -Seconds 30
#
# Target: the Desktop app during RigProbe flood/urandom stress. A headless
# RigProbe/fuzz process is equally valid - it drives the same TerminalBridge
# feed and XtermEngine parse path without GUI automation.
#
# CAVEATS:
#   - dotnet-dump collect BRIEFLY PAUSES the target process. Local stress /
#     manual lock inspection ONLY - never inside test gates or automated
#     CMake/MSBuild steps.
#   - gcdump/dump/trace artifacts are written to gitignored tools/.profile/
#     under dated run directories; they are never committed.
#   - Global dotnet diagnostic tools are installed but may not be on PATH in
#     this shell; resolve from %USERPROFILE%\.dotnet\tools as fallback.
param(
    [ValidateSet('trace','counters','gcdump','dump','all')]
    [string]$Mode = 'all',
    [int]$ProcessId = 0,
    [string]$ProcessName = 'CsSshClient',
    [int]$Seconds = 20,
    [string]$OutputDir = $null,
    [string]$PerfViewExe = $null,
    [switch]$SkipPerfViewDownload
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# 0.1.31: shared wine availability check for the Windows-only PerfView binary.
. (Join-Path $PSScriptRoot '_common.ps1')

# Script lives in tools/dev-lib: capture artifacts stay in tools/.profile.
$toolsDir = Split-Path -Parent $PSScriptRoot
# No repo-root path is needed: every output path is anchored under toolsDir.
$profileRoot = Join-Path $toolsDir '.profile'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$runDir = if ($OutputDir) { $OutputDir } else { Join-Path $profileRoot "$stamp-$Mode-$ProcessName" }
New-Item -ItemType Directory -Force -Path $runDir | Out-Null
$log = Join-Path $runDir 'commands.log'
"run=$stamp mode=$Mode target=$ProcessName/$ProcessId seconds=$Seconds" | Tee-Object -FilePath $log

function Resolve-Tool([string]$name) {
    $cmd = Get-Command $name -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $fallback = Join-Path $env:USERPROFILE ".dotnet/tools/$name.exe"
    if (Test-Path $fallback) { return $fallback }
    throw "$name not found (install: dotnet tool install --global $name)"
}

function Invoke-Logged([string]$exe, [string[]]$cmdArgs) {
    $line = "$exe " + ($cmdArgs -join ' ')
    $line | Tee-Object -FilePath $log -Append
    & $exe @cmdArgs 2>&1 | Tee-Object -FilePath $log -Append
    if ($LASTEXITCODE -ne 0) { throw "command failed (exit $LASTEXITCODE): $line" }
}

# --- resolve target PID ------------------------------------------------------
if ($ProcessId -le 0) {
    $p = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { throw "no running process '$ProcessName'; start it (or pass -ProcessId)" }
    $ProcessId = $p.Id
}
"target_pid=$ProcessId" | Tee-Object -FilePath $log -Append

$wantTrace = $Mode -in @('trace','all')
$wantCounters = $Mode -in @('counters','all')
$wantGcdump = $Mode -in @('gcdump','all')
$wantDump = $Mode -in @('dump','all')

# --- PerfView 4.0.2 (Windows-only; wine fallback when detected) -------------
if ($wantTrace) {
    $onWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
        [System.Runtime.InteropServices.OSPlatform]::Windows)
    # PerfView has no native Linux build; check wine dynamically instead of
    # assuming a Windows exe can be launched on this host.
    if (-not $onWindows -and -not (Test-WineAvailable)) {
        "perfview=unsupported-on-linux reason=wine-not-detected; use dotnet-trace + SpeedScope" | Tee-Object -FilePath $log -Append
    }
    else {
        $pvDir = Join-Path $profileRoot 'perfview'
        $pv = $PerfViewExe
        if (-not $pv -and $env:PERFVIEW_EXE) { $pv = $env:PERFVIEW_EXE }
        if (-not $pv) { $pv = Join-Path $pvDir 'PerfView.exe' }
        if (-not (Test-Path $pv) -and -not $SkipPerfViewDownload) {
            New-Item -ItemType Directory -Force -Path $pvDir | Out-Null
            $url = 'https://github.com/microsoft/perfview/releases/download/v4.0.2/PerfView.exe'
            "downloading $url -> $pv" | Tee-Object -FilePath $log -Append
            Invoke-WebRequest -Uri $url -OutFile $pv -TimeoutSec 180
        }
        $launcher = if ($onWindows) { 'native' } else { "wine $((Get-Command wine).Source)" }
        "perfview=$pv (exists=$(Test-Path $pv)) launcher=$launcher" | Tee-Object -FilePath $log -Append
    }
}

if ($wantTrace) {
    $tracePath = Join-Path $runDir 'trace.nettrace'
    # SampleProfiler = CPU call stacks; DotNETRuntime GC keyword = GC/alloc events.
    # --format Speedscope emits a ready-to-open .speedscope.json beside the trace.
    $providers = 'Microsoft-DotNETCore-SampleProfiler:0:4,Microsoft-Windows-DotNETRuntime:0x1:4'
    $dur = '00:00:{0:D2}' -f $Seconds
    Invoke-Logged -exe (Resolve-Tool 'dotnet-trace') -cmdArgs @(
        'collect', '-p', "$ProcessId", '--duration', $dur,
        '--providers', $providers, '--format', 'Speedscope', '-o', $tracePath
    )
}

if ($wantCounters) {
    $countersPath = Join-Path $runDir 'counters.csv'
    $counters = 'System.Runtime[alloc-rate,gc-heap-size,gen-0-gc-count,gen-1-gc-count,gen-2-gc-count,time-in-gc]'
    $dur = '00:00:{0:D2}' -f $Seconds
    Invoke-Logged -exe (Resolve-Tool 'dotnet-counters') -cmdArgs @(
        'collect', '-p', "$ProcessId", '--counters', $counters,
        '--refresh-interval', '2', '--format', 'csv', '--duration', $dur, '-o', $countersPath
    )
}

if ($wantGcdump) {
    $heapPath = Join-Path $runDir 'heap.gcdump'
    Invoke-Logged -exe (Resolve-Tool 'dotnet-gcdump') -cmdArgs @(
        'collect', '-p', "$ProcessId", '-o', $heapPath, '-t', '120', '-v'
    )
}

if ($wantDump) {
    # PAUSES target - manual/local use only (see CAVEATS above).
    $dumpPath = Join-Path $runDir 'process.dmp'
    Invoke-Logged -exe (Resolve-Tool 'dotnet-dump') -cmdArgs @(
        'collect', '-p', "$ProcessId", '-o', $dumpPath, '--type', 'Full', '--diag'
    )
}

Write-Output "profile artifacts: $runDir"
Get-ChildItem $runDir -File | Select-Object Name, Length
