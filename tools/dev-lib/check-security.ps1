# Dev command module 'check-security' - local security gate (0.2.17).
# Aggregate: NuGet audit + optional gitleaks/OSV-Scanner (skip when absent).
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

    # 1) NuGet vulnerability audit (authoritative .NET gate)
    Write-Output "==> audit (nuget)"
    $auditArgs = @('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $toolsDir 'dev.ps1'),'audit')
    & pwsh @auditArgs
    $auditCode = $LASTEXITCODE
    $results += "audit=$auditCode"
    if ($auditCode -ne 0 -and $overall -eq 0) { $overall = $auditCode }

    # 2) gitleaks (optional) - working tree scan, redacted
    $gitleaks = Get-Command gitleaks -ErrorAction SilentlyContinue
    if ($gitleaks) {
        Write-Output "==> gitleaks (dir)"
        $gitleaksReport = Join-Path $runDir 'gitleaks-dir.json'
        & gitleaks dir . --redact --no-banner --report-format json --report-path $gitleaksReport --exit-code 1
        $glCode = $LASTEXITCODE
        $results += "gitleaks=$glCode"
        if ($glCode -ne 0 -and $overall -eq 0) { $overall = $glCode }
    } else {
        Write-Output "==> gitleaks SKIP (not installed; pin gitleaks v8.30.1, use 'gitleaks dir . --redact')"
        $results += "gitleaks=skip"
    }

    # 3) OSV-Scanner (optional) - source scan; NuGet lockfile-only coverage limitation applies
    $osv = Get-Command osv-scanner -ErrorAction SilentlyContinue
    if ($osv) {
        Write-Output "==> osv-scanner (source)"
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
        '- audit is authoritative NuGet vulnerability gate (High/Critical fail).'
        '- gitleaks/osv are optional; missing tool => SKIP (not PASS for that tool).'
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

