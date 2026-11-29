param(
    [Parameter(Position = 0)]
    [string]$Command = '',

    [Parameter(Position = 1)]
    [string]$SubTarget = '',

    [string]$Config = 'Debug',
    [string]$Rid = 'win-x64',

    [string]$Target = 'terminal',

    [int]$Seconds = 60,
    [int]$MaxLen = 65536,

    [ValidateSet('trace', 'counters', 'gcdump', 'dump', 'all')]
    [string]$Mode = 'all',

    [int]$ProcessId = 0,
    [string]$ProcessName = 'LightSshClient',

    [string]$Filter = '*',
    [string]$Project = 'tools/Benchmarks/LightSshClient.Benchmarks.csproj',

    [ValidateSet('Triage', 'Gate')]
    [string]$AnalyzeMode = 'Gate',

    [string]$Projects = 'LightSshClient.Core,LightSshClient.Ssh,LightSshClient.Desktop',
    [string]$Severity = 'warn',

    [switch]$All,
    [string[]]$Group = @(),
    [string]$Test = '',

    [string]$CleanTarget = '',
    [int]$OlderThanDays = 7,
    [switch]$Apply,
    [switch]$List,
    [string]$DeleteRun = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$toolsDir = $PSScriptRoot
Push-Location $repoRoot

function Stamp { Get-Date -Format 'yyyyMMdd-HHmmss' }

function Sha256([string]$Path) { (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash }

function Resolve-Tool([string]$Name) {
    $cmd = Get-Command $Name -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $fallback = Join-Path $env:USERPROFILE ".dotnet/tools/$Name.exe"
    if (Test-Path -LiteralPath $fallback) { return $fallback }
    throw "$Name not found"
}

function Write-Report([string]$Path, [string]$Content) {
    $Content | Set-Content -LiteralPath $Path -Encoding UTF8
    Write-Output "===== $Path ====="
    Get-Content -LiteralPath $Path
    Write-Output "===== END $Path ====="
}

function Invoke-PwshFile([string]$File, [string[]]$Arguments) {
    $psi = $null
    $proc = Start-Process -FilePath 'pwsh' -ArgumentList (@('-NoProfile', '-File', $File) + $Arguments) -NoNewWindow -Wait -PassThru
    return $proc.ExitCode
}

try {
    if ([string]::IsNullOrWhiteSpace($Command)) {
        Write-Output 'dev.ps1 commands: build fuzz profile bench analyze format clean test'
        exit 0
    }

    switch ($Command.ToLowerInvariant()) {

        'build' {
            if ($Config -notin @('Debug', 'Release', 'Both')) { throw "invalid Config: $Config" }
            $configs = if ($Config -eq 'Both') { @('Debug', 'Release') } else { @($Config) }
            New-Item -ItemType Directory -Force -Path (Join-Path $repoRoot 'release') | Out-Null
            New-Item -ItemType Directory -Force -Path (Join-Path $repoRoot 'release/debug') | Out-Null
            New-Item -ItemType Directory -Force -Path (Join-Path $repoRoot 'release/prod') | Out-Null

            foreach ($cfg in $configs) {
                $outRel = if ($cfg -eq 'Debug') { 'release/debug' } else { 'release/prod' }
                $outAbs = Join-Path $repoRoot $outRel
                New-Item -ItemType Directory -Force -Path $outAbs | Out-Null
                Write-Output "=== publish $cfg ($Rid) -> $outRel ==="
                & dotnet publish (Join-Path $repoRoot 'src/LightSshClient.Desktop/LightSshClient.Desktop.csproj') -c $cfg -r $Rid --self-contained -o $outAbs
                if ($LASTEXITCODE -ne 0) { throw "publish failed for $cfg (exit $LASTEXITCODE)" }

                $exeCandidates = @('LightSshClient.exe', 'LightSshClient.Desktop.exe')
                $exe = $null
                foreach ($name in $exeCandidates) {
                    $candidate = Join-Path $outAbs $name
                    if (Test-Path -LiteralPath $candidate) { $exe = $candidate; break }
                }
                if (-not $exe) { throw "apphost missing in $outAbs (expected LightSshClient.exe or LightSshClient.Desktop.exe)" }
                & $exe -V 2>&1 | Tee-Object -Variable versionOut | Out-Null
                if ($LASTEXITCODE -ne 0) { throw "launch check failed for $cfg (exit $LASTEXITCODE)" }
                $fileCount = (Get-ChildItem -LiteralPath $outAbs -Recurse -File | Measure-Object).Count
                Write-Output "build-ok config=$cfg rid=$Rid exe=$exe files=$fileCount version=$($versionOut -join ' ')"
            }
            exit 0
        }

        'fuzz' {
            # 0.1.26 T2: enabled-target list comes from tools/fuzz-targets.json;
            # -Target all iterates the enabled registry entries (no hardcoded tuple).
            $registry = Get-Content -Raw (Join-Path $toolsDir 'fuzz-targets.json') | ConvertFrom-Json -AsHashtable
            $known = @($registry.targets | ForEach-Object { $_.name })
            if ($Target -ne 'all' -and $Target -notin $known) { throw "unknown fuzz target '$Target'. known: $($known -join ', ')" }
            $enabledNames = @($registry.targets | Where-Object { $_.enabled } | ForEach-Object { $_.name })
            if ($Target -ne 'all' -and $Target -notin $enabledNames) { throw "fuzz target '$Target' is disabled in registry. enabled: $($enabledNames -join ', ')" }
            $fuzzTargets = if ($Target -eq 'all') { $enabledNames } else { @($Target) }
            foreach ($ft in $fuzzTargets) {
                $stamp = Stamp
                $runDir = Join-Path $toolsDir ".fuzz/runs/$stamp-$ft"
                New-Item -ItemType Directory -Force -Path $runDir | Out-Null

                $fuzzScript = Join-Path $toolsDir 'fuzz.ps1'
                $args = @('-Target', $ft, '-Seconds', "$Seconds", '-MaxLen', "$MaxLen", '-CampaignDir', $runDir)
                # 0.1.27 T5: capture provenance before the campaign. Without these
                # headers a crash from stale instrumented binaries reads as a current
                # code regression, and an early death reads as a full-length run.
                $sourceCommit = (& git rev-parse --short HEAD 2>$null)
                if (-not $sourceCommit) { $sourceCommit = 'unknown' }
                $commitTimeRaw = (& git log -1 --format='%cI' 2>$null)
                $commitTime = $null
                if ($commitTimeRaw) { try { $commitTime = [DateTimeOffset]::Parse($commitTimeRaw) } catch { $commitTime = $null } }

                # Staleness tracks code, not docs-only HEAD commits: compare publish
                # time against the newest commit touching instrumented sources.
                $codePaths = @('src/LightSshClient.Core', 'src/LightSshClient.Terminal', 'src/LightSshClient.Ssh', 'tools/LightSshClient.Fuzz')
                $codeCommit = (& git log -1 --format='%h' -- $codePaths 2>$null)
                if (-not $codeCommit) { $codeCommit = 'unknown' }
                $codeTimeRaw = (& git log -1 --format='%cI' -- $codePaths 2>$null)
                $codeTime = $null
                if ($codeTimeRaw) { try { $codeTime = [DateTimeOffset]::Parse($codeTimeRaw) } catch { $codeTime = $null } }
                $referenceTime = if ($codeTime) { $codeTime } else { $commitTime }

                Write-Output "fuzz-start target=$ft seconds=$Seconds maxlen=$MaxLen run=$runDir"
                $startedAt = (Get-Date).ToUniversalTime()
                $sw = [System.Diagnostics.Stopwatch]::StartNew()
                $code = Invoke-PwshFile -File $fuzzScript -Arguments $args
                $sw.Stop()
                $finishedAt = (Get-Date).ToUniversalTime()

                # Publish happens INSIDE fuzz.ps1: read the timestamp only afterwards,
                # otherwise -NoInstrument runs get credited with a fresh publish.
                $publishDir = Join-Path $toolsDir ".fuzz/publish-$ft"
                $published = $null
                $publishedAt = 'unknown'
                $dlls = @(Get-ChildItem -LiteralPath $publishDir -Filter '*.dll' -File -ErrorAction SilentlyContinue)
                if ($dlls.Count -gt 0) {
                    $newest = $dlls | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
                    $published = [DateTimeOffset]$newest.LastWriteTimeUtc
                    $publishedAt = $published.ToString('o')
                }
                $stale = if ($published -and $referenceTime -and $published -lt $referenceTime) { 'true' } else { 'false' }

                $findingsDir = Join-Path $runDir 'findings'
                New-Item -ItemType Directory -Force -Path $findingsDir | Out-Null
                $artifacts = @(Get-ChildItem -LiteralPath $findingsDir -File -ErrorAction SilentlyContinue | Sort-Object Name)
                $campaignLog = Join-Path $runDir 'campaign.log'
                $excerpts = @()
                if (Test-Path -LiteralPath $campaignLog) {
                    $matched = @(Get-Content -LiteralPath $campaignLog | Select-String -Pattern 'Exception|Unhandled|ERROR:|SUMMARY:|at .+\(' | Select-Object -Last 40)
                    if ($matched.Count -gt 0) { $excerpts = $matched | ForEach-Object { $_.Line } }
                    else { $excerpts = @(Get-Content -LiteralPath $campaignLog | Select-Object -Last 40) }
                }

                $artifactLines = @()
                $replayLines = @()
                foreach ($a in $artifacts) {
                    $rel = $a.FullName.Substring($repoRoot.Length + 1)
                    $artifactLines += "- $($a.Name) bytes=$($a.Length) sha256=$(Sha256 $a.FullName)"
                    $replayLines += "tools/fuzz-repro.ps1 -Target $ft -InputFile $rel"
                }
                if ($artifacts.Count -eq 0) { $artifactLines += '- none' }

                $report = @"
# Fuzz findings for agent

target: $ft
source_commit: $sourceCommit
source_commit_time: $(if ($commitTime) { $commitTime.ToString('o') } else { 'unknown' })
source_code_commit: $codeCommit
source_code_commit_time: $(if ($codeTime) { $codeTime.ToString('o') } else { 'unknown' })
published_at: $publishedAt
stale_binaries: $stale
started_at: $($startedAt.ToString('o'))
finished_at: $($finishedAt.ToString('o'))
requested_seconds: $Seconds
elapsed_seconds: $([math]::Round($sw.Elapsed.TotalSeconds, 1))
max_len: $MaxLen
exit_code: $code
result: $(if ($code -eq 0) { 'NO FINDINGS' } else { 'FINDINGS' })
run_dir: $($runDir.Substring($repoRoot.Length + 1))
campaign_log: $($campaignLog.Substring($repoRoot.Length + 1))

## Artifacts
$($artifactLines -join "`n")

## Replay commands
$($replayLines -join "`n")

## Log excerpts (from this run only)
$($excerpts -join "`n")
"@
                $reportPath = Join-Path $runDir 'findings-for-agent.md'
                Write-Report -Path $reportPath -Content $report

                if ($code -eq 0) { Write-Output "NO FINDINGS target=$ft" }
                else { Write-Output "FINDINGS target=$ft exit=$code count=$($artifacts.Count)" }
            }
            exit 0
        }

        'profile' {
            $targetName = if ($ProcessName) { $ProcessName } else { "pid$ProcessId" }
            $stamp = Stamp
            $runDir = Join-Path $toolsDir ".profile/runs/$stamp-$Mode-$targetName"
            New-Item -ItemType Directory -Force -Path $runDir | Out-Null

            $profileScript = Join-Path $toolsDir 'profile.ps1'
            $args = @('-Mode', $Mode, '-ProcessId', "$ProcessId", '-ProcessName', $ProcessName, '-Seconds', "$Seconds", '-OutputDir', $runDir)
            Write-Output "profile-start mode=$Mode target=$targetName seconds=$Seconds run=$runDir"
            $code = Invoke-PwshFile -File $profileScript -Arguments $args

            $commandsLog = Join-Path $runDir 'commands.log'
            $trace = Join-Path $runDir 'trace.nettrace'
            $heap = Join-Path $runDir 'heap.gcdump'
            $dump = Join-Path $runDir 'process.dmp'
            $counters = Join-Path $runDir 'counters.csv'

            # Lightweight analysis excerpts (never run dotnet-dump collect here).
            $analysisLines = @()
            try {
                if (Test-Path -LiteralPath $trace) {
                    $traceTool = Resolve-Tool 'dotnet-trace'
                    & $traceTool report $trace topN -n 12 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'trace-topN.txt') | Out-Null
                    if (Test-Path -LiteralPath (Join-Path $runDir 'trace-topN.txt')) {
                        $analysisLines += '--- dotnet-trace topN ---'
                        $analysisLines += (Get-Content -LiteralPath (Join-Path $runDir 'trace-topN.txt') | Select-Object -First 40)
                    }
                }
                if (Test-Path -LiteralPath $heap) {
                    $gcdumpTool = Resolve-Tool 'dotnet-gcdump'
                    & $gcdumpTool report $heap 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'gcdump-report.txt') | Out-Null
                    if (Test-Path -LiteralPath (Join-Path $runDir 'gcdump-report.txt')) {
                        $analysisLines += '--- dotnet-gcdump report ---'
                        $analysisLines += (Get-Content -LiteralPath (Join-Path $runDir 'gcdump-report.txt') | Select-Object -First 40)
                    }
                }
                if (Test-Path -LiteralPath $dump) {
                    $dumpTool = Resolve-Tool 'dotnet-dump'
                    & $dumpTool analyze $dump -c 'clrthreads' 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'dump-clrthreads.txt') | Out-Null
                    if (Test-Path -LiteralPath (Join-Path $runDir 'dump-clrthreads.txt')) {
                        $analysisLines += '--- dotnet-dump clrthreads ---'
                        $analysisLines += (Get-Content -LiteralPath (Join-Path $runDir 'dump-clrthreads.txt') | Select-Object -First 40)
                    }
                }
                $pv = $null
                if ($env:PERFVIEW_EXE) { $pv = $env:PERFVIEW_EXE }
                if (-not $pv) { $pv = Join-Path $toolsDir '.profile/perfview/PerfView.exe' }
                if ((Test-Path -LiteralPath $trace) -and (Test-Path -LiteralPath $pv)) {
                    & $pv /NoGui UserCommand GCStats $trace 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'perfview-gcstats.log') | Out-Null
                }
                $gcHtml = Join-Path $runDir 'trace.gcStats.html'
                if (Test-Path -LiteralPath $gcHtml) {
                    $pandoc = Get-Command 'pandoc' -ErrorAction SilentlyContinue
                    if ($pandoc) {
                        & pandoc -f html -t markdown --extract-media=media $gcHtml -o (Join-Path $runDir 'trace.gcStats.md') 2>&1 | Out-Null
                    }
                }
            }
            catch {
                $analysisLines += "analysis-error: $($_.Exception.Message)"
            }

            $artifacts = @(Get-ChildItem -LiteralPath $runDir -File -ErrorAction SilentlyContinue | Sort-Object Name)
            $artifactLines = foreach ($a in $artifacts) {
                "- $($a.Name) bytes=$($a.Length) sha256=$(Sha256 $a.FullName)"
            }
            if ($artifacts.Count -eq 0) { $artifactLines = @('- none') }

            $commandLines = @()
            if (Test-Path -LiteralPath $commandsLog) { $commandLines = Get-Content -LiteralPath $commandsLog }

            $report = @"
# Profile for agent

mode: $Mode
target_name: $targetName
process_id: $ProcessId
process_name: $ProcessName
seconds: $Seconds
exit_code: $code
run_dir: $($runDir.Substring($repoRoot.Length + 1))

## Command lines (this run)
$($commandLines -join "`n")

## Artifacts
$($artifactLines -join "`n")

## Analysis excerpts
$($analysisLines -join "`n")
"@
            $reportPath = Join-Path $runDir 'profile-for-agent.md'
            Write-Report -Path $reportPath -Content $report
            exit 0
        }

        'bench' {
            $stamp = Stamp
            $runDir = Join-Path $toolsDir ".bench/runs/$stamp"
            New-Item -ItemType Directory -Force -Path $runDir | Out-Null

            $projectAbs = Join-Path $repoRoot $Project
            Write-Output "bench-start filter=$Filter project=$Project run=$runDir"
            & dotnet run -c Release --project $projectAbs -- --filter $Filter --artifacts $runDir 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'bench.log')
            $code = $LASTEXITCODE

            $mdReports = @(Get-ChildItem -LiteralPath $runDir -Recurse -File -Filter *.md -ErrorAction SilentlyContinue | Sort-Object FullName)
            $reportBodies = @()
            foreach ($m in $mdReports) { $reportBodies += "### $($m.FullName.Substring($runDir.Length + 1))`n`n" + (Get-Content -LiteralPath $m.FullName -Raw) }

            $artifacts = @(Get-ChildItem -LiteralPath $runDir -File -Recurse -ErrorAction SilentlyContinue | Sort-Object FullName)
            $artifactLines = foreach ($a in $artifacts) { "- $($a.FullName.Substring($runDir.Length + 1)) bytes=$($a.Length) sha256=$(Sha256 $a.FullName)" }
            if ($artifacts.Count -eq 0) { $artifactLines = @('- none') }

            $baseline = @"
Baseline (docs/prompt/0.1.20/results.md, 13 benchmarks, 4 suites, 204.23 s):
- CommandLineParser ParseFullMatrix 1087.99 ns / 1088 B
- CommandLineParser ParseMinimal 79.63 ns / 256 B
- CommandLineParser ParseRejectedSwitch 95.78 ns / 384 B
- JsonSessionStorage LoadLargeKnownHosts 4.630 ms / 837.12 KB
- JsonSessionStorage SaveProfiles 1.410 ms / 6.35 KB
- JsonSessionStorage SaveKnownHostUpsert 25.211 ms / 876.15 KB
- TerminalBridge Feed512BytePacket 10336.919 ns / 680 B
- TerminalBridge Feed8KPacketsIn512ByteSlices 180972.368 ns / 10280 B
- TerminalBridge FeedEscapeHeavy8K 777875.977 ns / 163416 B
- TerminalBridge ConsumeDirtyFlag 6.326 ns / 0 B
- XtermEngine ParsePlain8K 149.2 us / 9.19 KB
- XtermEngine ParseEscapeHeavy8K 766.3 us / 154.73 KB
- XtermEngine ParseCrashReplays 8545.3 us / 17846.48 KB
"@

            $report = @"
# Bench for agent

command: dotnet run -c Release --project $Project -- --filter $Filter --artifacts $runDir
filter: $Filter
exit_code: $code
run_dir: $($runDir.Substring($repoRoot.Length + 1))
host: SDK 10.0.404, BenchmarkDotNet 0.15.8

$baseline

## Generated reports
$($reportBodies -join "`n")

## Artifacts
$($artifactLines -join "`n")
"@
            $reportPath = Join-Path $runDir 'bench-for-agent.md'
            Write-Report -Path $reportPath -Content $report
            exit 0
        }

        'analyze' {
            $stamp = Stamp
            $runDir = Join-Path $toolsDir ".analysis/runs/$stamp-$AnalyzeMode"
            New-Item -ItemType Directory -Force -Path $runDir | Out-Null
            New-Item -ItemType Directory -Force -Path (Join-Path $toolsDir '.analysis/logs') | Out-Null

            Write-Output "build-for-analyze"
            & dotnet build (Join-Path $repoRoot 'LightSshClient.slnx') -c Debug
            if ($LASTEXITCODE -ne 0) { throw "build failed (exit $LASTEXITCODE)" }

            $analyzeScript = Join-Path $toolsDir 'analyze.ps1'
            $args = @('-Mode', $AnalyzeMode, '-Projects', $Projects, '-ReportDir', $runDir, '-LogDir', (Join-Path $toolsDir '.analysis/logs'))
            Write-Output "analyze-start mode=$AnalyzeMode"
            $code = Invoke-PwshFile -File $analyzeScript -Arguments $args

            $logDir = Join-Path $toolsDir '.analysis/logs'
            $summaryCandidates = @(Get-ChildItem -LiteralPath $runDir -File -Filter "analyze-*-$AnalyzeMode.md" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending)
            $summaryFile = if ($summaryCandidates.Count -gt 0) { $summaryCandidates[0].FullName } else { Join-Path $runDir "analyze-$stamp-$AnalyzeMode.md" }
            $logCandidates = @(Get-ChildItem -LiteralPath $logDir -File -Filter "analyze-*-$AnalyzeMode.log" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending)
            $fileLog = if ($logCandidates.Count -gt 0) { $logCandidates[0].FullName } else { $null }

            $blocking = 0
            if ($fileLog -and (Test-Path -LiteralPath $fileLog)) {
                $blocking = @(Select-String -LiteralPath $fileLog -Pattern ':\s+(warning|error)\s+[A-Z]+\d{4}:').Count
            }

            $idCounts = @{}
            if ($fileLog -and (Test-Path -LiteralPath $fileLog)) {
                foreach ($m in (Select-String -LiteralPath $fileLog -Pattern '\b(RCS|CA|CS)\d{4}\b' -AllMatches)) {
                    foreach ($mm in $m.Matches) {
                        $prefix = $mm.Value -replace '\d{4}$', ''
                        if (-not $idCounts.ContainsKey($prefix)) { $idCounts[$prefix] = 0 }
                        $idCounts[$prefix]++
                    }
                }
            }

            $idSummary = if ($idCounts.Count -gt 0) { ($idCounts.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ', ' } else { 'none' }

            $report = @"
# Analyze for agent

mode: $AnalyzeMode
severity: $(if ($AnalyzeMode -eq 'Triage') { 'hidden' } else { 'warning' })
projects: $Projects
cli_exit_code: $code
blocking_diagnostics: $blocking
id_counts: $idSummary
fixed_ids: RCS1069,RCS1235,RCS1238x2,RCS1074
deferred: 92 (see docs/todo-static-analysis.md)
run_dir: $($runDir.Substring($repoRoot.Length + 1))
summary_file: $($summaryFile.Substring($repoRoot.Length + 1))
file_log: $(if ($fileLog) { $fileLog.Substring($repoRoot.Length + 1) } else { 'none' })
"@
            $reportPath = Join-Path $runDir 'analyze-for-agent.md'
            Write-Report -Path $reportPath -Content $report
            exit 0
        }

        'format' {
            New-Item -ItemType Directory -Force -Path (Join-Path $toolsDir '.analysis/logs') | Out-Null
            $formatScript = Join-Path $toolsDir 'format-check.ps1'
            $args = @('-Severity', $Severity, '-LogDir', (Join-Path $toolsDir '.analysis/logs'))
            Write-Output "format-start severity=$Severity"
            $code = Invoke-PwshFile -File $formatScript -Arguments $args

            $logDir = Join-Path $toolsDir '.analysis/logs'
            $logs = @(Get-ChildItem -LiteralPath $logDir -File -Filter 'format-*.log' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending)
            $formatLog = if ($logs.Count -gt 0) { $logs[0].FullName } else { '' }
            $firings = @()
            if ($formatLog -and (Test-Path -LiteralPath $formatLog)) {
                $firings = Get-Content -LiteralPath $formatLog | Select-String -Pattern 'would change|->|\.cs' | Select-Object -Last 40 | ForEach-Object { $_.Line }
            }

            $report = @"
# Format for agent

severity: $Severity
exit_code: $code
result: $(if ($code -eq 0) { 'clean' } elseif ($code -eq 2) { 'would change' } else { 'tool failure' })
format_log: $(if ($formatLog) { $formatLog.Substring($repoRoot.Length + 1) } else { 'none' })

## Firings / log excerpts
$($firings -join "`n")
"@
            $reportDir = Join-Path $toolsDir '.analysis/runs'
            # Reuse the newest analysis run dir if present, otherwise create a format-only dir.
            $targetDir = $null
            if (Test-Path -LiteralPath $reportDir) {
                $dirs = @(Get-ChildItem -LiteralPath $reportDir -Directory | Sort-Object LastWriteTime -Descending)
                if ($dirs.Count -gt 0) { $targetDir = $dirs[0].FullName }
            }
            if (-not $targetDir) {
                $targetDir = Join-Path $toolsDir ".analysis/runs/$(Stamp)-format"
                New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
            }
            $reportPath = Join-Path $targetDir 'format-for-agent.md'
            Write-Report -Path $reportPath -Content $report
            exit 0
        }

        'clean' {
            $ct = if ($SubTarget) { $SubTarget } elseif ($CleanTarget) { $CleanTarget } elseif ($Target -ne 'terminal') { $Target } else { '' }
            if ($ct -notin @('fuzz', 'profile', 'bench', 'analyze', 'all')) { throw "clean target must be fuzz|profile|bench|analyze|all (got '$ct')" }

            if ($List) {
                Write-Output '--- fuzz runs ---'
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.fuzz/runs') -Directory -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                Write-Output '--- profile runs ---'
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.profile/runs') -Directory -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.profile') -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^\d{8}-\d{6}' } | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                Write-Output '--- bench runs ---'
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.bench/runs') -Directory -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                Write-Output '--- analysis runs ---'
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.analysis/runs') -Directory -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                exit 0
            }

            $cutoff = (Get-Date).AddDays(-$OlderThanDays)
            $candidates = @()
            function Add-Candidate([string]$Path) {
                if (-not (Test-Path -LiteralPath $Path)) { return }
                $full = (Resolve-Path -LiteralPath $Path).Path
                $excluded = $false
                foreach ($needle in @('fuzz-seeds', 'fuzz-corpus', 'fuzz-findings', '.profile\perfview', 'libfuzzer-dotnet-windows.exe', 'BenchmarkDotNet.Artifacts')) {
                    if ($full -like "*$needle*") { $excluded = $true }
                }
                if ($excluded) { return }
                if ($script:candidates -notcontains $full) { $script:candidates += $full }
            }

            $wantFuzz = $ct -in @('fuzz', 'all')
            $wantProfile = $ct -in @('profile', 'all')
            $wantBench = $ct -in @('bench', 'all')
            $wantAnalyze = $ct -in @('analyze', 'all')

            if ($wantFuzz) {
                $runsRoot = Join-Path $toolsDir '.fuzz/runs'
                if (Test-Path -LiteralPath $runsRoot) {
                    Get-ChildItem -LiteralPath $runsRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -and $_.Name -like "$DeleteRun*") { Add-Candidate $_.FullName }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '^\d{8}-\d{6}') { Add-Candidate $_.FullName }
                    }
                }
                $fuzzRoot = Join-Path $toolsDir '.fuzz'
                if (Test-Path -LiteralPath $fuzzRoot) {
                    Get-ChildItem -LiteralPath $fuzzRoot -File -Filter 'campaign-*.log' -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -or $_.LastWriteTime -lt $cutoff) { Add-Candidate $_.FullName }
                    }
                    Get-ChildItem -LiteralPath $fuzzRoot -Directory -Filter 'publish-*' -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -or $_.LastWriteTime -lt $cutoff) { Add-Candidate $_.FullName }
                    }
                }
            }

            if ($wantProfile) {
                $runsRoot = Join-Path $toolsDir '.profile/runs'
                if (Test-Path -LiteralPath $runsRoot) {
                    Get-ChildItem -LiteralPath $runsRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -and $_.Name -like "$DeleteRun*") { Add-Candidate $_.FullName }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '^\d{8}-\d{6}') { Add-Candidate $_.FullName }
                    }
                }
                $profileRoot = Join-Path $toolsDir '.profile'
                if (Test-Path -LiteralPath $profileRoot) {
                    Get-ChildItem -LiteralPath $profileRoot -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne 'perfview' -and $_.Name -match '^\d{8}-\d{6}' } | ForEach-Object {
                        if ($DeleteRun -or $_.LastWriteTime -lt $cutoff) { Add-Candidate $_.FullName }
                    }
                }
            }

            if ($wantBench) {
                $runsRoot = Join-Path $toolsDir '.bench/runs'
                if (Test-Path -LiteralPath $runsRoot) {
                    Get-ChildItem -LiteralPath $runsRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -and $_.Name -like "$DeleteRun*") { Add-Candidate $_.FullName }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '^\d{8}-\d{6}') { Add-Candidate $_.FullName }
                    }
                }
            }

            if ($wantAnalyze) {
                $runsRoot = Join-Path $toolsDir '.analysis/runs'
                if (Test-Path -LiteralPath $runsRoot) {
                    Get-ChildItem -LiteralPath $runsRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -and $_.Name -like "$DeleteRun*") { Add-Candidate $_.FullName }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '^\d{8}-\d{6}') { Add-Candidate $_.FullName }
                    }
                }
                $logsRoot = Join-Path $toolsDir '.analysis/logs'
                if (Test-Path -LiteralPath $logsRoot) {
                    Get-ChildItem -LiteralPath $logsRoot -File -ErrorAction SilentlyContinue | ForEach-Object {
                        $match = $false
                        if ($DeleteRun -and $_.Name -like "*$DeleteRun*") { $match = $true }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '-\d{8}-\d{6}-') { $match = $true }
                        if ($match) { Add-Candidate $_.FullName }
                    }
                }
            }

            Write-Output "clean-plan target=$ct older_than_days=$OlderThanDays apply=$Apply delete_run=$DeleteRun candidates=$($candidates.Count)"
            foreach ($c in ($candidates | Sort-Object)) { Write-Output "CANDIDATE $c" }

            $deleted = 0
            if ($Apply) {
                foreach ($c in ($candidates | Sort-Object)) {
                    Remove-Item -LiteralPath $c -Recurse -Force
                    $deleted++
                    Write-Output "DELETED $c"
                }
            }
            Write-Output "clean-summary candidates=$($candidates.Count) deleted=$deleted kept=$($candidates.Count - $deleted)"
            exit 0
        }

        'test' {
            $manifestPath = Join-Path $toolsDir 'test-groups.json'
            $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json

            & dotnet build (Join-Path $repoRoot 'LightSshClient.slnx') -c Debug
            if ($LASTEXITCODE -ne 0) { throw "build failed (exit $LASTEXITCODE)" }

            $stamp = Stamp
            $logDir = Join-Path $toolsDir '.analysis/logs'
            New-Item -ItemType Directory -Force -Path $logDir | Out-Null

            if ($All) {
                $log = Join-Path $logDir "test-all-$stamp.log"
                $start = Get-Date
                & dotnet test (Join-Path $repoRoot 'LightSshClient.slnx') --no-build 2>&1 | Tee-Object -FilePath $log
                $code = $LASTEXITCODE
                $duration = [math]::Round(((Get-Date) - $start).TotalSeconds, 2)
                Write-Output "TEST all exit=$code duration=${duration}s log=$($log.Substring($repoRoot.Length + 1))"
                exit $code
            }

            $selectedGroups = @($Group)
            if ($selectedGroups.Count -eq 0 -and [string]::IsNullOrWhiteSpace($Test)) {
                throw 'test requires -All, -Group, or -Test'
            }

            if ($selectedGroups.Count -gt 0) {
                foreach ($g in $selectedGroups) {
                    if (-not $manifest.groups.PSObject.Properties.Name.Contains($g)) {
                        $available = ($manifest.groups.PSObject.Properties.Name | Sort-Object) -join ', '
                        throw "unknown group '$g'. available: $available"
                    }
                }
            }

            $projectGroups = [ordered]@{}
            if ($selectedGroups.Count -gt 0) {
                foreach ($g in $selectedGroups) { $projectGroups[$g] = $manifest.groups.$g }
            }
            else {
                foreach ($alias in @('core', 'ssh', 'terminal', 'desktop')) {
                    $projectGroups[$alias] = $manifest.groups.$alias
                }
            }

            $anyFailure = $false
            foreach ($entry in $projectGroups.GetEnumerator()) {
                $groupName = $entry.Key
                $groupDef = $entry.Value
                $projectRel = $groupDef.project
                $projectAbs = Join-Path $repoRoot $projectRel
                $filters = @($groupDef.filters)

                if (-not [string]::IsNullOrWhiteSpace($Test)) {
                    $filter = "FullyQualifiedName~$Test"
                }
                elseif ($filters.Count -gt 0) {
                    $filter = ($filters | ForEach-Object { "FullyQualifiedName~$_" }) -join '|'
                }
                else {
                    $filter = ''
                }

                $log = Join-Path $logDir "test-$groupName-$stamp.log"
                $args = @('test', $projectAbs, '--no-build')
                if ($filter) { $args += @('--filter', $filter) }

                $start = Get-Date
                & dotnet @args 2>&1 | Tee-Object -FilePath $log
                $code = $LASTEXITCODE
                $duration = [math]::Round(((Get-Date) - $start).TotalSeconds, 2)

                $passed = 0; $failed = 0; $skipped = 0
                $logText = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Raw } else { '' }
                $m = [regex]::Match($logText, 'Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+)')
                if ($m.Success) {
                    $failed = [int]$m.Groups[1].Value
                    $passed = [int]$m.Groups[2].Value
                    $skipped = [int]$m.Groups[3].Value
                }
                if ($logText -match 'No test matches') { $code = 1 }
                if (($passed + $failed + $skipped) -eq 0 -and $code -eq 0) { $code = 1 }

                $status = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
                if ($code -ne 0) { $anyFailure = $true }
                Write-Output "$status group=$groupName passed=$passed failed=$failed skipped=$skipped duration=${duration}s exit=$code"
            }

            if ($anyFailure) { exit 1 } else { exit 0 }
        }

        'install-hooks' {
            $hooksPath = Join-Path $repoRoot 'tools/hooks'
            if (-not (Test-Path -LiteralPath (Join-Path $hooksPath 'pre-commit'))) {
                throw "pre-commit hook missing at $hooksPath"
            }
            & git config core.hooksPath 'tools/hooks'
            if ($LASTEXITCODE -ne 0) { throw 'git config core.hooksPath failed' }
            $configured = (& git config --get core.hooksPath).Trim()
            Write-Output "install-hooks: core.hooksPath=$configured"
            Write-Output "install-hooks: run 'git config --get core.hooksPath' to verify; hook converts LF->CRLF on commit."
            exit 0
        }

        default {
            throw "unknown command '$Command'. use: build fuzz profile bench analyze format clean test install-hooks"
        }
    }
}
finally {
    Pop-Location
}