# Dev command module 'fuzz' — extracted from tools/dev.ps1 in 0.1.28.
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevFuzz {
            if ($List) {
                # Read-only catalog: never publish, instrument or start a campaign.
                $registry = Get-Content -Raw (Join-Path $toolsDir 'fuzz-targets.json') | ConvertFrom-Json -AsHashtable
                $want = if ($script:DevBoundParams.ContainsKey('Target')) { $Target } else { 'all' }
                $rows = @($registry.targets | Where-Object { $want -eq 'all' -or $_.name -eq $want } | ForEach-Object {
                    "TARGET $($_.name) enabled=$($_.enabled) seeds=$($_.seeds) corpus=$($_.corpus) - $($_.description)"
                })
                $config = Get-Content -Raw (Join-Path $toolsDir 'fuzz-config.json') | ConvertFrom-Json -AsHashtable
                $defaults = " defaults(seconds=$($config.defaults.seconds),max_len=$($config.defaults.max_len))"
                Write-Output "ENUM fuzz targets=$($rows.Count) source=tools/fuzz-targets.json$defaults"
                $rows | ForEach-Object { Write-Output $_ }
                exit 0
            }

            # 0.1.26 T2: enabled-target list comes from tools/fuzz-targets.json;
            # -Target all iterates the enabled registry entries (no hardcoded tuple).
            $registry = Get-Content -Raw (Join-Path $toolsDir 'fuzz-targets.json') | ConvertFrom-Json -AsHashtable
            $known = @($registry.targets | ForEach-Object { $_.name })
            if ($Target -ne 'all' -and $Target -notin $known) { throw "unknown fuzz target '$Target'. known: $($known -join ', ')" }
            $enabledNames = @($registry.targets | Where-Object { $_.enabled } | ForEach-Object { $_.name })
            if ($Target -ne 'all' -and $Target -notin $enabledNames) { throw "fuzz target '$Target' is disabled in registry. enabled: $($enabledNames -join ', ')" }
            $fuzzTargets = if ($Target -eq 'all') { $enabledNames } else { @($Target) }
            $reports = @()
            foreach ($ft in $fuzzTargets) {
                $stamp = Stamp
                $runDir = Join-Path $toolsDir ".fuzz/runs/$stamp-$ft"
                New-Item -ItemType Directory -Force -Path $runDir | Out-Null

                $fuzzScript = Join-Path $devLibDir 'fuzz-campaign.ps1'
                # Child-process argv alias: never assign the $args automatic variable.
                $childArgs = @('-Target', $ft, '-Seconds', "$Seconds", '-MaxLen', "$MaxLen", '-CampaignDir', $runDir)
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
                $codePaths = @('src/CsSshClient.Core', 'src/CsSshClient.Terminal', 'src/CsSshClient.Ssh', 'tools/CsSshClient.Fuzz')
                $codeCommit = (& git log -1 --format='%h' -- $codePaths 2>$null)
                if (-not $codeCommit) { $codeCommit = 'unknown' }
                $codeTimeRaw = (& git log -1 --format='%cI' -- $codePaths 2>$null)
                $codeTime = $null
                if ($codeTimeRaw) { try { $codeTime = [DateTimeOffset]::Parse($codeTimeRaw) } catch { $codeTime = $null } }
                $referenceTime = if ($codeTime) { $codeTime } else { $commitTime }

                Write-Output "fuzz-start target=$ft seconds=$Seconds maxlen=$MaxLen run=$runDir"
                $startedAt = (Get-Date).ToUniversalTime()
                $sw = [System.Diagnostics.Stopwatch]::StartNew()
                $code = Invoke-PwshFile -File $fuzzScript -Arguments $childArgs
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
                    $replayLines += "tools/dev-lib/fuzz-repro.ps1 -Target $ft -InputFile $rel"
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
                # Collect every generated report so 'fuzz -Target all' can print
                # the complete path list once all campaigns have finished.
                $reports += $reportPath.Substring($repoRoot.Length + 1)

                if ($code -eq 0) { Write-Output "NO FINDINGS target=$ft" }
                else { Write-Output "FINDINGS target=$ft exit=$code count=$($artifacts.Count)" }
            }
            if ($reports.Count -gt 0) {
                Write-Output '--- fuzz reports ---'
                foreach ($r in $reports) { Write-Output "REPORT $r" }
            }
            exit 0
}

