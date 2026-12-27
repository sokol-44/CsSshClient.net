# Dev command module 'check-security' - local security guardrails (0.2.35).
# Primary: bad security choices during development (DevSkim). Secondary: vuln/leak scans.
. (Join-Path $PSScriptRoot '_common.ps1')

function Get-ToolVersionLine([string]$name, [string[]]$toolArgs) {
    try {
        $out = & $name @toolArgs 2>&1 | Select-Object -First 1
        if ($LASTEXITCODE -eq 0 -and $out) { return [string]$out }
    } catch { return $null }
    return $null
}

function Invoke-DevCheckSecurity {
    $stamp = Stamp
    $runDir = Join-Path $toolsDir ".analysis/runs/$stamp-check-security"
    New-Item -ItemType Directory -Force -Path $runDir | Out-Null

    $results = @()
    $overall = 0

    # 1) DevSkim (PRIMARY) - dev-time bad security choice / insecure-pattern detection.
    $devskim = Get-Command devskim -ErrorAction SilentlyContinue
    if ($devskim) {
        Write-Output "==> devskim (bad-security-choice guardrail, primary)"
        $devskimReport = Join-Path $runDir 'devskim.sarif'
        # Suppressions are inline (`DevSkim: ignore DSxxxx - reason`). Use default severities/confidence.
        & devskim analyze -I src -f sarif -O $devskimReport
        $dsCode = $LASTEXITCODE
        $results += "devskim=$dsCode"
        if ($dsCode -ne 0 -and $overall -eq 0) { $overall = $dsCode }
    } else {
        Write-Output "==> devskim SKIP (not installed; install: dotnet tool install -g Microsoft.CST.DevSkim.CLI)"
        $results += "devskim=skip"
    }

    # 2) Semgrep (PRIMARY) - SAST rules for bad security choices (local rules/configurable).
    $semgrep = Get-Command semgrep -ErrorAction SilentlyContinue
    if ($semgrep) {
        Write-Output "==> semgrep (SAST bad-security-choice guardrail, primary)"
        $semgrepReport = Join-Path $runDir 'semgrep.json'
        # p/csharp is a stable public ruleset (no login/metrics requirement). Override with SEMGREP_CONFIG if needed.
        $semgrepConfig = if ($env:SEMGREP_CONFIG) { $env:SEMGREP_CONFIG } else { 'p/csharp' }
        & semgrep scan --config $semgrepConfig --json --output $semgrepReport --metrics=off src
        $sgCode = $LASTEXITCODE
        if ($sgCode -ne 0 -and -not (Test-Path -LiteralPath $semgrepReport)) {
            Write-Output "==> semgrep WARN (exit $sgCode, no report produced; config/network may be unavailable)"
            $results += "semgrep=warn($sgCode)"
        } else {
            $results += "semgrep=$sgCode"
            if ($sgCode -ne 0 -and $overall -eq 0) { $overall = $sgCode }
        }
    } else {
        Write-Output "==> semgrep SKIP (not installed; install: uv tool install semgrep)"
        $results += "semgrep=skip"
    }

    # 3) Opengrep (PRIMARY) - SAST rules for bad security choices (open-source semgrep-compatible).
    $opengrep = Get-Command opengrep -ErrorAction SilentlyContinue
    if (-not $opengrep) {
        $opengrepPath = 'D:\Users\msokolowski\.opengrep\cli\latest\opengrep.exe'
        if (Test-Path -LiteralPath $opengrepPath) { $opengrep = Get-Item -LiteralPath $opengrepPath }
    }
    if ($opengrep) {
        Write-Output "==> opengrep (SAST bad-security-choice guardrail, primary)"
        $opengrepReport = Join-Path $runDir 'opengrep.json'
        $opengrepCmd = if ($opengrep -is [System.Management.Automation.CommandInfo]) { $opengrep.Source } else { $opengrep.FullName }
        # opengrep is semgrep-compatible but does not accept --metrics.
        & $opengrepCmd scan --config auto --taint-intrafile --json --output $opengrepReport src
        $ogCode = $LASTEXITCODE
        if ($ogCode -ne 0 -and -not (Test-Path -LiteralPath $opengrepReport)) {
            Write-Output "==> opengrep WARN (exit $ogCode, no report produced; config/network may be unavailable)"
            $results += "opengrep=warn($ogCode)"
        } else {
            $results += "opengrep=$ogCode"
            if ($ogCode -ne 0 -and $overall -eq 0) { $overall = $ogCode }
        }
    } else {
        Write-Output "==> opengrep SKIP (not installed)"
        $results += "opengrep=skip"
    }

    # 4) NuGet vulnerability audit (secondary) - package vulnerability gate.
    Write-Output "==> audit (nuget, secondary)"
    $auditArgs = @('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $toolsDir 'dev.ps1'),'audit')
    & pwsh @auditArgs
    $auditCode = $LASTEXITCODE
    $results += "audit=$auditCode"
    if ($auditCode -ne 0 -and $overall -eq 0) { $overall = $auditCode }

    # 5) gitleaks (secondary, optional) - secret leak scan, redacted.
    $gitleaks = Get-Command gitleaks -ErrorAction SilentlyContinue
    if ($gitleaks) {
        Write-Output "==> gitleaks (dir, secondary)"
        $gitleaksReport = Join-Path $runDir 'gitleaks-dir.json'
        $gitleaksArgs = @('dir','.', '--redact','--no-banner','--report-format','json','--report-path',$gitleaksReport,'--exit-code','1')
        $gitleaksConfig = Join-Path $repoRoot '.gitleaks.toml'
        if (Test-Path -LiteralPath $gitleaksConfig) { $gitleaksArgs += @('--config', $gitleaksConfig) }
        & gitleaks @gitleaksArgs
        $glCode = $LASTEXITCODE
        $results += "gitleaks=$glCode"
        if ($glCode -ne 0 -and $overall -eq 0) { $overall = $glCode }
    } else {
        Write-Output "==> gitleaks SKIP (not installed; pin gitleaks v8.30.1, use 'gitleaks dir . --redact')"
        $results += "gitleaks=skip"
    }

    # 6) OSV-Scanner (secondary, optional) - source/package vuln scan.
    $osv = Get-Command osv-scanner -ErrorAction SilentlyContinue
    if ($osv) {
        Write-Output "==> osv-scanner (source, secondary)"
        $osvReport = Join-Path $runDir 'osv-scanner.json'
        & osv-scanner scan source -r . --format json --output $osvReport
        $osvCode = $LASTEXITCODE
        $results += "osv-scanner=$osvCode"
        if ($osvCode -ne 0 -and $overall -eq 0) { $overall = $osvCode }
    } else {
        Write-Output "==> osv-scanner SKIP (not installed; use 'osv-scanner scan source -r .')"
        $results += "osv-scanner=skip"
    }

    $verdict = if ($overall -eq 0) { 'PASS' } else { 'FAIL' }
    $report = @(
        '# Check-security for agent'
        ''
        "verdict: $verdict"
        "exit_code: $overall"
        "steps: $($results -join ', ')"
        "run_dir: $($runDir.Substring($repoRoot.Length + 1))"
        ''
        'notes:'
        '- PRIMARY: devskim scans src/ for bad security choices/insecure patterns; reviewed false positives suppressed inline (`DevSkim: ignore DSxxxx - reason`).'
        '- PRIMARY: semgrep/opengrep run SAST security rules (configurable; may require registry/network for `--config auto`).'
        '- Secondary: audit is NuGet vulnerability gate (High/Critical fail).'
        '- Secondary: gitleaks/osv are optional; missing tool => SKIP (not PASS for that tool).'
        '- OSV NuGet coverage requires supported lockfiles (deps.json/packages.config/packages.lock.json); repo has no packages.lock.json.'
        '- gitleaks: pin v8.30.1, use --redact; never commit secrets/baselines with raw values.'
    ) -join "`n"
    $reportPath = Join-Path $runDir 'check-security-for-agent.md'
    Write-Report -Path $reportPath -Content $report
    Write-Output "VERDICT: $verdict"
    Write-Output "EXIT: $overall"
    Write-Output "ARTIFACT: $($reportPath.Substring($repoRoot.Length + 1))"
    exit $overall
}
