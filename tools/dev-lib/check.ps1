# Dev command module 'check' - local quality gate meta-command (0.2.11).
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevCheck {
    $stamp = Stamp
    $runDir = Join-Path $toolsDir ".analysis/runs/$stamp-check"
    $trxDir = Join-Path $runDir 'trx'
    New-Item -ItemType Directory -Force -Path $runDir | Out-Null

    $steps = @('lint','build','format','analyze','quality-report','test','check-skipped-tests')
    $results = @()
    $overall = 0
    foreach ($step in $steps) {
        Write-Output "==> $step"
        if ($step -eq 'check-skipped-tests') {
            # Soft fail when no TRX artifacts exist (e.g. test step unavailable).
            $trxFiles = @(Get-ChildItem -LiteralPath $trxDir -Filter '*.trx' -File -ErrorAction SilentlyContinue)
            if ($trxFiles.Count -eq 0) {
                Write-Output 'SKIP check-skipped-tests reason=no TRX artifacts'
                $results += 'check-skipped-tests=SKIP'
                continue
            }
            $stepArgs = @('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $toolsDir 'dev.ps1'),$step)
            foreach ($trx in ($trxFiles | Sort-Object Name)) {
                $stepArgs += @('-TrxPath', $trx.FullName)
            }
            & pwsh @stepArgs
            $code = $LASTEXITCODE
            $results += "${step}=$code"
            if ($code -ne 0 -and $overall -eq 0) { $overall = $code }
            continue
        }
        $stepArgs = @('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $toolsDir 'dev.ps1'),$step)
        switch ($step) {
            'build'   { $stepArgs += @('-Config', $Config) }
            'format'  { $stepArgs += @('-Severity', $Severity) }
            'analyze' { $stepArgs += @('-AnalyzeMode', 'Gate') }
            'test'    { $stepArgs += @('-All', '-ResultsDir', $trxDir) }
        }
        & pwsh @stepArgs
        $code = $LASTEXITCODE
        $results += "${step}=$code"
        if ($code -ne 0 -and $overall -eq 0) { $overall = $code }
    }

    $verdict = if ($overall -eq 0) { 'PASS' } else { 'FAIL' }
    $log = Join-Path $runDir 'check.log'
    ($results -join [Environment]::NewLine) | Set-Content -Path $log -Encoding utf8
    $report = @(
        '# Check for agent'
        ''
        "verdict: $verdict"
        "exit_code: $overall"
        "steps: $($results -join ', ')"
        "run_dir: $($runDir.Substring($repoRoot.Length + 1))"
    ) -join "`n"
    $reportPath = Join-Path $runDir 'check-for-agent.md'
    Write-Report -Path $reportPath -Content $report
    Write-Output "VERDICT: $verdict"
    Write-Output "EXIT: $overall"
    Write-Output "ARTIFACT: $($reportPath.Substring($repoRoot.Length + 1))"
    exit $overall
}
