# Coverage-guided fuzzing of LightSshClient with SharpFuzz + libFuzzer.
# Spec: docs/project-prompts/0.1.5-add-more-fuzzing.md; plan: docs/prompt/0.1.5/plan.md.
#
# Bootstrap (one-time):
#   dotnet tool install --global SharpFuzz.CommandLine --version 2.2.0
#   libfuzzer-dotnet-windows.exe (release v2025.05.02.0904) from
#   https://github.com/Metalnem/libfuzzer-dotnet/releases into tools/.fuzz/
#   (this script auto-downloads it when missing).
#
# Usage:
#   tools/fuzz.ps1 -Target terminal [-Seconds 60] [-MaxLen 65536] [-Jobs 1]
#
# Instrumentation ALLOWLIST (spec item 2: exclude external libraries):
# only LightSshClient.Core.dll, LightSshClient.Terminal.dll,
# LightSshClient.Ssh.dll are instrumented. SSH.NET, Avalonia, SkiaSharp,
# NStack and the driver itself are NEVER touched.
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('terminal', 'cli', 'json', 'agent')]
    [string]$Target,
    [int]$Seconds = 60,
    [int]$MaxLen = 65536,
    [int]$Timeout = 10,
    [string]$Corpus = $null,
    [switch]$NoInstrument,
    [string]$CampaignDir = $null
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
# libFuzzer flags are -name=value; pwsh 7.3+ Standard passing re-quotes them
# and the native parser then misses --target_path. Windows mode passes raw.
$PSNativeCommandArgumentPassing = 'Windows'

$repoRoot = Split-Path -Parent $PSScriptRoot
$fuzzDir = Join-Path $PSScriptRoot '.fuzz'
$publishDir = Join-Path $fuzzDir "publish-$Target"
$findingsDir = if ($CampaignDir) { Join-Path $CampaignDir 'findings' } else { Join-Path $PSScriptRoot "fuzz-findings/$Target" }
$corpusDir = if ($Corpus) { $Corpus } else { Join-Path $PSScriptRoot "fuzz-corpus/$Target" }
$seedsDir = Join-Path $PSScriptRoot "fuzz-seeds/$Target"
$dict = Join-Path $PSScriptRoot 'fuzz.dict'
$driverProject = Join-Path $PSScriptRoot 'LightSshClient.Fuzz/LightSshClient.Fuzz.csproj'

if ($CampaignDir) { New-Item -ItemType Directory -Force -Path $CampaignDir, $findingsDir | Out-Null }
else { New-Item -ItemType Directory -Force -Path $fuzzDir, $findingsDir | Out-Null }
New-Item -ItemType Directory -Force -Path $corpusDir | Out-Null

# --- engine bootstrap -------------------------------------------------------
$libFuzzer = Join-Path $fuzzDir 'libfuzzer-dotnet-windows.exe'
if (-not (Test-Path $libFuzzer)) {
    Write-Output "downloading libfuzzer-dotnet-windows.exe (v2025.05.02.0904)"
    Invoke-WebRequest -Uri 'https://github.com/Metalnem/libfuzzer-dotnet/releases/download/v2025.05.02.0904/libfuzzer-dotnet-windows.exe' -OutFile $libFuzzer -TimeoutSec 120
}

$sharpfuzz = Get-Command sharpfuzz -ErrorAction SilentlyContinue
if (-not $sharpfuzz) {
    $toolPath = Join-Path $env:USERPROFILE '.dotnet/tools/sharpfuzz.exe'
    if (Test-Path $toolPath) { $sharpfuzz = $toolPath }
    else { throw 'SharpFuzz.CommandLine not found. Run: dotnet tool install --global SharpFuzz.CommandLine --version 2.2.0' }
}
else { $sharpfuzz = $sharpfuzz.Source }

# --- publish + instrument (allowlist only) ----------------------------------
if (-not $NoInstrument) {
    if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }
    dotnet publish $driverProject -c Release -o $publishDir --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "publish failed (exit $LASTEXITCODE)" }

    # Spec item 2: ONLY project assemblies. Everything else (SSH.NET,
    # Avalonia, SkiaSharp, NStack, SharpFuzz, System.*) stays uninstrumented.
    $allowlist = @('LightSshClient.Core.dll', 'LightSshClient.Terminal.dll', 'LightSshClient.Ssh.dll')
    foreach ($name in $allowlist) {
        $dll = Join-Path $publishDir $name
        if (-not (Test-Path $dll)) { throw "allowlist assembly missing: $dll" }
        Write-Output "instrumenting $name"
        & $sharpfuzz $dll
        if ($LASTEXITCODE -ne 0) { throw "instrumentation failed for $name (exit $LASTEXITCODE)" }
    }
}

# Use the published apphost exe as the child (avoids `dotnet <dll>` quoting
# issues with paths containing spaces); it loads the instrumented dlls.
$exePath = Join-Path $publishDir 'LightSshClient.Fuzz.exe'

# --- corpus bootstrap --------------------------------------------------------
# Seeds are copied (not moved): the seeds dir stays pristine in git; the
# working corpus grows under fuzz-corpus/ (gitignored).
if ((Get-ChildItem $corpusDir -File -ErrorAction SilentlyContinue | Measure-Object).Count -eq 0) {
    Get-ChildItem $seedsDir -File | ForEach-Object { Copy-Item $_.FullName $corpusDir }
}

# --- run ---------------------------------------------------------------------
# artifacts go to findings dir; -max_total_time bounds the campaign;
# -timeout guards hangs; rss limit guards runaway allocation in the parser.
# Splatting array (not backtick continuation): continuation lines after a
# native command silently corrupt argument passing in pwsh 7.6.
Write-Output "fuzzing $Target for ${Seconds}s (max_len=$MaxLen)"
$fuzzArgs = @(
    "-max_total_time=$Seconds",
    "-max_len=$MaxLen",
    "-timeout=$Timeout",
    '-rss_limit_mb=2048',
    "-artifact_prefix=$findingsDir/",
    "-dict=$dict",
    "--target_path=$exePath",
    "--target_arg=--target=$Target",
    $corpusDir
)
# Tee to the campaign log so direct fuzz.ps1 runs also leave a fresh log
# (fuzz-all.ps1 redirects console output too; a stale log from an earlier
# run once caused mis-triage of a finding written by a newer process).
$logFile = if ($CampaignDir) { Join-Path $CampaignDir 'campaign.log' } else { Join-Path $fuzzDir "campaign-$Target.log" }
& $libFuzzer @fuzzArgs 2>&1 | Tee-Object -FilePath $logFile
$code = $LASTEXITCODE
Write-Output "libFuzzer exit=$code (findings: $findingsDir)"
exit $code
