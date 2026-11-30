# Coverage-guided fuzzing of CsSshClient with SharpFuzz + libFuzzer.
# Spec: docs/project-prompts/0.1.5-add-more-fuzzing.md; plan: docs/prompt/0.1.5/plan.md.
# Config (0.1.26): tools/fuzz-config.json (engine/defaults/instrumentation/paths)
# + tools/fuzz-targets.json (per-target registry + overrides); dict stays native.
#
# Bootstrap (one-time):
#   dotnet tool install --global SharpFuzz.CommandLine --version 2.2.0
#   libfuzzer-dotnet engine (release v2025.05.02.0904) into tools/.fuzz/
#   Asset is platform-selected from tools/fuzz-config.json: Windows ->
#   libfuzzer-dotnet-windows.exe, Linux -> libfuzzer-dotnet-debian.
#   (this script auto-downloads the selected asset when missing).
#
# Usage:
#   tools/dev-lib/fuzz-campaign.ps1 -Target terminal [-Seconds 60] [-MaxLen 65536]
#
# Instrumentation ALLOWLIST (spec item 2: exclude external libraries):
# only CsSshClient.Core.dll, CsSshClient.Terminal.dll,
# CsSshClient.Ssh.dll are instrumented. SSH.NET, Avalonia, SkiaSharp,
# NStack and the driver itself are NEVER touched.
param(
    [Parameter(Mandatory = $true)]
    [string]$Target,
    [int]$Seconds = 0,
    [int]$MaxLen = 0,
    [int]$Timeout = 0,
    [string]$Corpus = $null,
    [switch]$NoInstrument,
    [string]$CampaignDir = $null
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
# libFuzzer flags are -name=value; pwsh 7.3+ Standard passing re-quotes them
# and the native parser then misses --target_path. Windows mode passes raw.
$PSNativeCommandArgumentPassing = 'Windows'

# 0.1.31: shared wine availability check for Windows-only fallback binaries.
. (Join-Path $PSScriptRoot '_common.ps1')

# Script lives in tools/dev-lib: data/config stay in tools/ (0.1.28 relocation).
$toolsDir = Split-Path -Parent $PSScriptRoot
$repoRoot = Split-Path -Parent $toolsDir
$fuzzDir = Join-Path $toolsDir '.fuzz'
$publishDir = Join-Path $fuzzDir "publish-$Target"
$findingsDir = if ($CampaignDir) { Join-Path $CampaignDir 'findings' } else { Join-Path $toolsDir "fuzz-findings/$Target" }
$corpusDir = if ($Corpus) { $Corpus } else { Join-Path $toolsDir "fuzz-corpus/$Target" }
$seedsDir = Join-Path $toolsDir "fuzz-seeds/$Target"
$driverProject = Join-Path $repoRoot 'tools/CsSshClient.Fuzz/CsSshClient.Fuzz.csproj'

if ($CampaignDir) { New-Item -ItemType Directory -Force -Path $CampaignDir, $findingsDir | Out-Null }
else { New-Item -ItemType Directory -Force -Path $fuzzDir, $findingsDir | Out-Null }
New-Item -ItemType Directory -Force -Path $corpusDir | Out-Null

# --- load + validate fuzz config (0.1.26 T2) --------------------------------
$configPath = Join-Path $toolsDir 'fuzz-config.json'
if (-not (Test-Path -LiteralPath $configPath)) { throw "fuzz config not found: $configPath" }
$config = Get-Content -Raw $configPath | ConvertFrom-Json -AsHashtable
if ($null -eq $config -or $config.Count -eq 0) { throw "fuzz config is empty or invalid: $configPath" }
if ($config.version -ne 1) { throw "unsupported fuzz-config version: $($config.version) (expected 1) in $configPath" }
if ($null -eq $config.defaults) { throw "fuzz-config missing 'defaults' section: $configPath" }
if ($null -eq $config.instrumentation) { throw "fuzz-config missing 'instrumentation' section: $configPath" }
if ($null -eq $config.paths) { throw "fuzz-config missing 'paths' section: $configPath" }
if ($null -eq $config.engine) { throw "fuzz-config missing 'engine' section: $configPath" }
if ($null -eq $config.engine.pinned_release) { throw "fuzz-config engine.pinned_release missing: $configPath" }
if ($null -eq $config.engine.platforms) { throw "fuzz-config engine.platforms missing: $configPath" }

$defaults = $config.defaults
if ($null -eq $defaults.seconds -or $defaults.seconds -lt 1) { throw "fuzz-config defaults.seconds invalid (<1): $($defaults.seconds) in $configPath" }
if ($null -eq $defaults.max_len -or $defaults.max_len -lt 1) { throw "fuzz-config defaults.max_len invalid (<1): $($defaults.max_len) in $configPath" }
if ($null -eq $defaults.timeout -or $defaults.timeout -lt 1) { throw "fuzz-config defaults.timeout invalid (<1): $($defaults.timeout) in $configPath" }
if ($null -eq $defaults.rss_limit_mb -or $defaults.rss_limit_mb -lt 1) { throw "fuzz-config defaults.rss_limit_mb invalid (<1): $($defaults.rss_limit_mb) in $configPath" }
if ($null -eq $defaults.dictionary -or $defaults.dictionary -notlike '*fuzz.dict') { throw "fuzz-config defaults.dictionary invalid: $($defaults.dictionary) in $configPath" }
if ($null -eq $defaults.extra_flags -or $defaults.extra_flags -isnot [System.Array]) { throw "fuzz-config defaults.extra_flags invalid in $configPath" }

$allowlist = @($config.instrumentation.allowlist)
foreach ($name in $allowlist) { if ([string]::IsNullOrWhiteSpace($name)) { throw "fuzz-config instrumentation.allowlist has an empty entry in $configPath" } }

if ($config.paths.fuzz_dir -isnot [string]) { throw "fuzz-config paths.fuzz_dir must be a string: $($config.paths.fuzz_dir) in $configPath" }
if ($config.paths.driver_project -isnot [string]) { throw "fuzz-config paths.driver_project must be a string: $($config.paths.driver_project) in $configPath" }
$fuzzDirAbs = Join-Path $repoRoot $config.paths.fuzz_dir
$driverProject = Join-Path $repoRoot $config.paths.driver_project

# --- load + validate target registry (0.1.26 T2) ---------------------------
$targetsPath = Join-Path $toolsDir 'fuzz-targets.json'
if (-not (Test-Path -LiteralPath $targetsPath)) { throw "fuzz target registry not found: $targetsPath" }
$registry = Get-Content -Raw $targetsPath | ConvertFrom-Json -AsHashtable
if ($null -eq $registry -or $registry.Count -eq 0) { throw "fuzz target registry is empty or invalid: $targetsPath" }
if ($registry.version -ne 1) { throw "unsupported fuzz-targets version: $($registry.version) (expected 1) in $targetsPath" }
if ($null -eq $registry.targets -or $registry.targets.Count -eq 0) { throw "fuzz target registry has no targets: $targetsPath" }

$targetRec = $null
foreach ($t in @($registry.targets)) {
    if ($t.name -eq $Target) { $targetRec = $t; break }
}
if ($null -eq $targetRec) {
    $known = (@($registry.targets | ForEach-Object { $_.name }) -join ', ')
    throw "unknown fuzz target '$Target'. known targets: $known"
}
if ($null -eq $targetRec.seeds -or -not (Test-Path -LiteralPath (Join-Path $repoRoot $targetRec.seeds))) { throw "seeds dir not found for target '$Target': $($targetRec.seeds)" }

$overrides = $targetRec.overrides
if ($null -eq $overrides) { throw "fuzz target '$Target' missing overrides section in $targetsPath" }

# Registry drives seeds/corpus when no CLI corpus override is given.
if (-not $Corpus) { $corpusDir = Join-Path $repoRoot $targetRec.corpus }
$seedsDir = Join-Path $repoRoot $targetRec.seeds

# --- resolve effective campaign settings (CLI > per-target > global > default) --
$secondsEff = if ($Seconds -gt 0) { $Seconds } elseif ($null -ne $overrides.seconds -and $overrides.seconds -gt 0) { [int]$overrides.seconds } else { [int]$defaults.seconds }
$maxLenEff = if ($MaxLen -gt 0) { $MaxLen } elseif ($null -ne $overrides.max_len -and $overrides.max_len -gt 0) { [int]$overrides.max_len } else { [int]$defaults.max_len }
$timeoutEff = if ($Timeout -gt 0) { $Timeout } elseif ($null -ne $overrides.timeout -and $overrides.timeout -gt 0) { [int]$overrides.timeout } else { [int]$defaults.timeout }
$extraFlags = @($defaults.extra_flags)
if ($null -ne $overrides.extra_flags -and $overrides.extra_flags -isnot [System.Array]) { throw "fuzz target '$Target' overrides.extra_flags invalid in $targetsPath" }
foreach ($f in @($overrides.extra_flags)) {
    if ($f -isnot [string]) { throw "fuzz target '$Target' overrides.extra_flags must be strings in $targetsPath" }
    $extraFlags += $f
}

$dictPath = if ($null -ne $defaults.dictionary -and $defaults.dictionary) { Join-Path $repoRoot $defaults.dictionary } else { Join-Path $toolsDir 'fuzz.dict' }

# --- engine bootstrap -------------------------------------------------------
# 0.1.31: the pinned release publishes native Windows + Debian/Ubuntu engines.
# Selecting by OS avoids launching a Windows PE through the shell on Linux.
$onWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
    [System.Runtime.InteropServices.OSPlatform]::Windows)
$platformKey = if ($onWindows) { 'windows' } else { 'linux' }
$engineEntry = $config.engine.platforms[$platformKey]
if ($null -eq $engineEntry -or [string]::IsNullOrWhiteSpace($engineEntry.exe)) {
    throw "fuzz-config missing engine.platforms.$platformKey.exe: $configPath"
}
$engineUrlBase = 'https://github.com/Metalnem/libfuzzer-dotnet/releases/download'
$engineAsset = [string]$engineEntry.exe
$libFuzzer = Join-Path $fuzzDirAbs $engineAsset
$usingWine = $false
$winePath = $null

if (-not (Test-Path -LiteralPath $libFuzzer -PathType Leaf)) {
    $engineUrl = "$engineUrlBase/$($config.engine.pinned_release)/$engineAsset"
    Write-Output "downloading $engineAsset ($($config.engine.pinned_release)) into $($config.paths.fuzz_dir) platform=$platformKey"
    try {
        Invoke-WebRequest -Uri $engineUrl -OutFile $libFuzzer -TimeoutSec 120
        if (-not (Test-Path -LiteralPath $libFuzzer -PathType Leaf)) { throw 'file missing after download' }
    }
    catch {
        # Fallback is the Windows binary via wine, and only when wine is detected.
        $fallbackAsset = $null
        if (-not $onWindows -and $engineEntry.ContainsKey('fallback_exe') -and $engineEntry.fallback_exe) {
            $fallbackAsset = [string]$engineEntry.fallback_exe
        }
        if (-not $fallbackAsset -or -not (Test-WineAvailable)) {
            throw "libFuzzer engine '$engineAsset' unavailable on this host; wine not detected or no fallback configured. No Windows PE was launched. Original error: $($_.Exception.Message)"
        }
        $engineAsset = $fallbackAsset
        $libFuzzer = Join-Path $fuzzDirAbs $fallbackAsset
        $winePath = (Get-Command wine).Source
        $usingWine = $true
        if (-not (Test-Path -LiteralPath $libFuzzer -PathType Leaf)) {
            $fallbackUrl = "$engineUrlBase/$($config.engine.pinned_release)/$fallbackAsset"
            Write-Output "downloading fallback engine $fallbackAsset for wine"
            Invoke-WebRequest -Uri $fallbackUrl -OutFile $libFuzzer -TimeoutSec 120
            if (-not (Test-Path -LiteralPath $libFuzzer -PathType Leaf)) { throw "fallback engine download failed: $fallbackUrl" }
        }
    }
}
# Release assets are not marked executable; chmod is required for native Linux launch.
if (-not $onWindows -and -not $usingWine) {
    $chmod = Get-Command chmod -ErrorAction SilentlyContinue
    if ($chmod) {
        & $chmod.Source +x $libFuzzer
        if ($LASTEXITCODE -ne 0) { throw "chmod +x failed for $libFuzzer (exit $LASTEXITCODE)" }
    }
    else {
        # Missing chmod is not fatal: the downloaded asset may already be executable.
        Write-Output "notice: chmod not found; ensure $engineAsset is executable"
    }
}
$launcher = if ($usingWine) { "wine $winePath" } else { 'native' }
Write-Output "engine platform=$platformKey asset=$engineAsset path=$libFuzzer launcher=$launcher"

$sharpfuzz = Get-Command sharpfuzz -ErrorAction SilentlyContinue
if (-not $sharpfuzz) {
    $toolPath = Join-Path $env:USERPROFILE '.dotnet/tools/sharpfuzz.exe'
    if (Test-Path $toolPath) { $sharpfuzz = $toolPath }
    else { throw 'SharpFuzz.CommandLine not found. Run: dotnet tool install --global SharpFuzz.CommandLine --version 2.2.0' }
}
else { $sharpfuzz = $sharpfuzz.Source }

# --- publish + instrument (allowlist only) ----------------------------------
if (-not $NoInstrument) {
    if (Test-Path -LiteralPath $publishDir) { Remove-Item -Recurse -Force $publishDir }
    dotnet publish $driverProject -c Release -o $publishDir --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "publish failed (exit $LASTEXITCODE)" }

    # Spec item 2: ONLY project assemblies. Everything else (SSH.NET,
    # Avalonia, SkiaSharp, NStack, SharpFuzz, System.*) stays uninstrumented.
    foreach ($name in @($allowlist)) {
        $dll = Join-Path $publishDir $name
        if (-not (Test-Path -LiteralPath $dll)) { throw "allowlist assembly missing: $dll" }
        Write-Output "instrumenting $name"
        & $sharpfuzz $dll
        if ($LASTEXITCODE -ne 0) { throw "instrumentation failed for $name (exit $LASTEXITCODE)" }
    }
}

# Use the published apphost as the child (avoids `dotnet <dll>` quoting issues
# with paths containing spaces); it loads the instrumented dlls. Linux publish
# emits no `.exe` suffix, so fall back to the extensionless apphost name —
# libFuzzer's execlp needs the exact path.
$exePath = Join-Path $publishDir 'CsSshClient.Fuzz.exe'
if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) {
    $exePath = Join-Path $publishDir 'CsSshClient.Fuzz'
}
if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) {
    throw "published driver apphost not found in $publishDir"
}

# --- corpus bootstrap --------------------------------------------------------
# Seeds are copied (not moved): the seeds dir stays pristine in git; the
# working corpus grows under fuzz-corpus/ (gitignored).
if ((Get-ChildItem -LiteralPath $corpusDir -File -ErrorAction SilentlyContinue | Measure-Object).Count -eq 0) {
    Get-ChildItem -LiteralPath $seedsDir -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $corpusDir }
}

# --- run ---------------------------------------------------------------------
# artifacts go to findings dir; -max_total_time bounds the campaign;
# -timeout guards hangs; rss limit guards runaway allocation in the parser.
# Splatting array (not backtick continuation): continuation lines after a
# native command silently corrupt argument passing in pwsh 7.6.
Write-Output "fuzzing $Target for ${secondsEff}s (max_len=$maxLenEff) resolved: max_total_time=${secondsEff} max_len=${maxLenEff} timeout=${timeoutEff} rss_limit_mb=$($defaults.rss_limit_mb) dict=$dictPath extra_flags=$(@($extraFlags) -join ',')"

$fuzzArgs = @(
    "-max_total_time=$secondsEff",
    "-max_len=$maxLenEff",
    "-timeout=$timeoutEff",
    "-rss_limit_mb=$($defaults.rss_limit_mb)",
    "-artifact_prefix=$findingsDir/",
    "-dict=$dictPath",
    "--target_path=$exePath",
    "--target_arg=--target=$Target",
    $corpusDir
)
foreach ($f in @($extraFlags)) {
    $fuzzArgs += if ($f.StartsWith('-')) { $f } else { "-$f" }
}
# Tee to the campaign log so direct fuzz.ps1 runs also leave a fresh log
# (fuzz-all.ps1 redirects console output too; a stale log from an earlier
# run once caused mis-triage of a finding written by a newer process).
$logFile = if ($CampaignDir) { Join-Path $CampaignDir 'campaign.log' } else { Join-Path $fuzzDir "campaign-$Target.log" }
# A launch failure (wrong binary format, missing execute bit) throws before
# libFuzzer can produce an exit code; report it instead of letting fuzz.ps1
# mislabel the run as a zero-finding crash report.
try {
    if ($usingWine) {
        # wine is the launcher; the Windows engine is the first argument.
        & $winePath $libFuzzer @fuzzArgs 2>&1 | Tee-Object -FilePath $logFile
    }
    else {
        & $libFuzzer @fuzzArgs 2>&1 | Tee-Object -FilePath $logFile
    }
}
catch {
    throw "libFuzzer engine launch failed for $engineAsset ($libFuzzer): $($_.Exception.Message)"
}
if ($null -eq $LASTEXITCODE) { throw "libFuzzer engine produced no exit code: $engineAsset" }
$code = $LASTEXITCODE
Write-Output "libFuzzer exit=$code (findings: $findingsDir)"
exit $code
