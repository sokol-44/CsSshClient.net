# Replays one fuzz finding standalone (no instrumentation, no libFuzzer):
# the uninstrumented driver runs the input exactly once; a non-zero exit or
# exception output reproduces the crash. Used for triage + regression checks.
#   tools/dev-lib/fuzz-repro.ps1 -Target terminal -InputFile tools/fuzz-findings/terminal/crash-...
param(
    [Parameter(Mandatory = $true)]
    [string]$Target,
    [Parameter(Mandatory = $true)]
    [string]$InputFile
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Script lives in tools/dev-lib: registry and driver project stay in tools/.
$toolsDir = Split-Path -Parent $PSScriptRoot
$registry = Get-Content -Raw (Join-Path $toolsDir 'fuzz-targets.json') | ConvertFrom-Json -AsHashtable
$known = @($registry.targets | ForEach-Object { $_.name })
if ($Target -notin $known) { throw "unknown fuzz target '$Target'. known targets: $($known -join ', ')" }

if (-not (Test-Path -LiteralPath $InputFile)) { throw "input not found: $InputFile" }

# Always rebuild uninstrumented: publish-* dirs contain instrumented dlls.
$project = Join-Path $toolsDir 'LightSshClient.Fuzz/LightSshClient.Fuzz.csproj'
dotnet build $project -c Release --nologo | Out-Null
if ($LASTEXITCODE -ne 0) { throw "driver build failed (exit $LASTEXITCODE)" }

$exe = Join-Path $toolsDir 'LightSshClient.Fuzz/bin/Release/net10.0/LightSshClient.Fuzz.exe'
# SharpFuzz replay mode reads args[1] as the input path — file FIRST.
& $exe (Resolve-Path -LiteralPath $InputFile).Path "--target=$Target"
$code = $LASTEXITCODE
if ($code -eq 0) { Write-Output "REPRO-CLEAN $Target (input did not crash)" }
else { Write-Output "REPRO-CRASH $Target (exit $code)" }
exit $code
