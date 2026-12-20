# Dev command module 'format' — extracted from tools/dev.ps1 in 0.1.28.
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevFormat {
            New-Item -ItemType Directory -Force -Path (Join-Path $toolsDir '.analysis/logs') | Out-Null
            $formatScript = Join-Path $devLibDir 'format-check.ps1'
            # Child-process argv alias: never assign the $args automatic variable.
            $childArgs = @('-Severity', $Severity, '-LogDir', (Join-Path $toolsDir '.analysis/logs'))
            Write-Output "format-start severity=$Severity"
            $code = Invoke-PwshFile -File $formatScript -Arguments $childArgs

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
            $verdict = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
            Write-Output "VERDICT: $verdict"
            Write-Output "EXIT: $code"
            Write-Output "ARTIFACT: $($reportPath.Substring($repoRoot.Length + 1))"
            exit $code
}
