# Replays one fuzz finding standalone (no instrumentation, no libFuzzer):
# the uninstrumented driver runs the input exactly once; a non-zero exit or
# exception output reproduces the crash. Used for triage + regression checks.
#   tools/dev-lib/fuzz-repro.ps1 -Target terminal -InputFile tools/fuzz-findings/terminal/crash-...
#   tools/dev-lib/fuzz-repro.ps1 -All   # 5 committed seeds, aggregate exit 0/2
# 0.1.30: -All ported from the one-off repro-all.ps1 probe.
param(
    [string]$Target = '',
    [string]$InputFile = '',
    [switch]$All
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Script lives in tools/dev-lib: registry and driver project stay in tools/.
$toolsDir = Split-Path -Parent $PSScriptRoot
$repoRoot = Split-Path -Parent $toolsDir

function Write-ReproError {
    param([string]$Message)
    [Console]::Error.WriteLine("ERROR $Message")
    [Console]::Error.WriteLine('Help: pwsh -NoProfile -File tools/dev.ps1 fuzz-repro help')
}

if ($All) {
    # -All is a batch smoke test of the five committed seeds. Reuse the single
    # replay path (child process) so batch and individual behavior cannot drift.
    if ($Target -or $InputFile) {
        Write-ReproError '-All conflicts with -Target/-InputFile; choose a batch or a single replay.'
        exit 2
    }
    $cases = @(
        @{ Target = 'terminal';  Seed = 'tools/fuzz-seeds/terminal/plain' }
        @{ Target = 'cli';       Seed = 'tools/fuzz-seeds/cli/basic' }
        @{ Target = 'json';      Seed = 'tools/fuzz-seeds/json/empty-obj' }
        @{ Target = 'agent';     Seed = 'tools/fuzz-seeds/agent/sign-ok' }
        @{ Target = 'sshconfig'; Seed = 'tools/fuzz-seeds/sshconfig/host-block' }
    )
    $failed = 0
    foreach ($case in $cases) {
        $absolute = Join-Path $repoRoot $case.Seed
        if (-not (Test-Path -LiteralPath $absolute)) {
            Write-Output "REPLAY target=$($case.Target) seed=$($case.Seed) exit=2"
            $failed++
            continue
        }
        # File FIRST is a SharpFuzz replay requirement; invoke the same script
        # used for single findings rather than duplicating driver logic.
        & pwsh -NoProfile -File $PSCommandPath -Target $case.Target -InputFile $absolute
        $code = $LASTEXITCODE
        Write-Output "REPLAY target=$($case.Target) seed=$($case.Seed) exit=$code"
        if ($code -ne 0) { $failed++ }
    }
    $passed = $cases.Count - $failed
    Write-Output "REPLAY-ALL cases=$($cases.Count) passed=$passed failed=$failed"
    if ($failed -gt 0) { exit 2 }
    exit 0
}

if (-not $Target -or -not $InputFile) {
    Write-ReproError 'single replay requires -Target and -InputFile (or use -All).'
    exit 2
}

$registry = Get-Content -Raw (Join-Path $toolsDir 'fuzz-targets.json') | ConvertFrom-Json -AsHashtable
$known = @($registry.targets | ForEach-Object { $_.name })
if ($Target -notin $known) { throw "unknown fuzz target '$Target'. known targets: $($known -join ', ')" }

$resolved = if ([System.IO.Path]::IsPathRooted($InputFile)) { $InputFile } else { Join-Path $repoRoot $InputFile }
if (-not (Test-Path -LiteralPath $resolved)) { throw "input not found: $InputFile" }

# Always rebuild uninstrumented: publish-* dirs contain instrumented dlls.
$project = Join-Path $toolsDir 'CsSshClient.Fuzz/CsSshClient.Fuzz.csproj'
# Redirect to a file, not Out-Null: MSBuild worker nodes can keep a pipe open
# after the parent exits, which makes `dotnet build | Out-Null` hang forever.
$buildLog = Join-Path $toolsDir '.analysis/logs/fuzz-repro-build.log'
$buildParent = Split-Path -Path $buildLog -Parent
if (-not (Test-Path -LiteralPath $buildParent)) { New-Item -ItemType Directory -Force -Path $buildParent | Out-Null }
dotnet build $project -c Release --nologo > $buildLog 2>&1
if ($LASTEXITCODE -ne 0) { throw "driver build failed (exit $LASTEXITCODE; see $buildLog)" }

# Linux builds emit an extensionless apphost; resolve the exact path before
# SharpFuzz replay so this works on both hosts without a platform switch.
$exe = Join-Path $toolsDir 'CsSshClient.Fuzz/bin/Release/net10.0/CsSshClient.Fuzz.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    $exe = Join-Path $toolsDir 'CsSshClient.Fuzz/bin/Release/net10.0/CsSshClient.Fuzz'
}
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "driver apphost not found: $exe" }
# SharpFuzz replay mode reads args[1] as the input path — file FIRST.
& $exe (Resolve-Path -LiteralPath $resolved).Path "--target=$Target"
$code = $LASTEXITCODE
if ($code -eq 0) { Write-Output "REPRO-CLEAN $Target (input did not crash)" }
else { Write-Output "REPRO-CRASH $Target (exit $code)" }
exit $code
