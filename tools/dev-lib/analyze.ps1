# Dev command module 'analyze' — extracted from tools/dev.ps1 in 0.1.28.
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevAnalyze {
            if ($List) {
                # Read-only catalog: no build, no Roslynator pass.
                Write-Output 'ENUM analyze modes=2 source=dev.ps1 -AnalyzeMode'
                Write-Output 'MODE Gate - fatal on warning/error lines only; exit 0 when clean.'
                Write-Output 'MODE Triage - all severities incl. hidden/suppressed; exit 1 expected.'
                exit 0
            }

            $stamp = Stamp
            $runDir = Join-Path $toolsDir ".analysis/runs/$stamp-$AnalyzeMode"
            New-Item -ItemType Directory -Force -Path $runDir | Out-Null
            New-Item -ItemType Directory -Force -Path (Join-Path $toolsDir '.analysis/logs') | Out-Null

            Write-Output "build-for-analyze"
            & dotnet build (Join-Path $repoRoot 'CsSshClient.slnx') -c Debug
            if ($LASTEXITCODE -ne 0) { throw "build failed (exit $LASTEXITCODE)" }

            $analyzeScript = Join-Path $devLibDir 'analyze-cli.ps1'
            # Child-process argv alias: never assign the $args automatic variable.
            $childArgs = @('-Mode', $AnalyzeMode, '-Projects', $Projects, '-ReportDir', $runDir, '-LogDir', (Join-Path $toolsDir '.analysis/logs'))
            Write-Output "analyze-start mode=$AnalyzeMode"
            $code = Invoke-PwshFile -File $analyzeScript -Arguments $childArgs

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

            $verdict = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
            $report = @"
# Analyze for agent

mode: $AnalyzeMode
severity: $(if ($AnalyzeMode -eq 'Triage') { 'hidden' } else { 'warning' })
projects: $Projects
cli_exit_code: $code
blocking_diagnostics: $blocking
id_counts: $idSummary
run_dir: $($runDir.Substring($repoRoot.Length + 1))
summary_file: $($summaryFile.Substring($repoRoot.Length + 1))
file_log: $(if ($fileLog) { $fileLog.Substring($repoRoot.Length + 1) } else { 'none' })
verdict: $verdict
"@
            $reportPath = Join-Path $runDir 'analyze-for-agent.md'
            Write-Report -Path $reportPath -Content $report
            Write-Output "VERDICT: $verdict"
            Write-Output "EXIT: $code"
            Write-Output "ARTIFACT: $($reportPath.Substring($repoRoot.Length + 1))"
            exit $code
}
