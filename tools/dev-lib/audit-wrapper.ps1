# Dev command module 'audit' — wrapper for the standalone dependency-audit script (0.1.30).
# Source spec: docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Resolve-DevAuditPath {
    param([string]$Value)
    if ([System.IO.Path]::IsPathRooted($Value)) { return $Value }
    return (Join-Path $repoRoot $Value)
}

function Invoke-DevAudit {
    if ($List) {
        # Read-only catalog: no dotnet list, no directory creation.
        Write-Output 'ENUM audit command=dotnet list package --vulnerable --include-transitive'
        Write-Output "ENUM audit default_report_dir=tools/.analysis/runs/<stamp>-audit/"
        Write-Output 'ENUM audit exit_semantics=0 clean | 2 High-or-Critical (child exit 1)'
        Write-Output 'ENUM audit agent_report=audit-for-agent.md (written on both paths)'
        exit 0
    }

    $stamp = Stamp
    $runDir = Resolve-DevAuditPath -Value "tools/.analysis/runs/$stamp-audit"
    # ReportDir is always passed explicitly: the standalone script's historical
    # default (docs/prompt/0.1.12) is stale and must never be used.
    $reportDir = if ($ReportDir) { Resolve-DevAuditPath -Value $ReportDir } else { $runDir }
    if (-not (Test-Path -LiteralPath $reportDir)) {
        New-Item -ItemType Directory -Force -Path $reportDir | Out-Null
    }

    $auditScript = Join-Path $devLibDir 'audit.ps1'
    $result = Invoke-PwshFile -File $auditScript -Arguments @('-ReportDir', $reportDir) -Capture
    $childExit = $result.ExitCode
    $exitCode = if ($childExit -eq 1) { 2 } else { $childExit }
    $verdict = if ($childExit -eq 0) { 'clean' } elseif ($childExit -eq 1) { 'High/Critical advisories' } else { "tool failure (exit $childExit)" }

    $savePath = if ($SaveTo) { $SaveTo } elseif ($OutputPath) { $OutputPath } else { '' }
    $reportPath = if ($savePath) { Resolve-DevAuditPath -Value $savePath }
                  else { Join-Path $reportDir 'audit-for-agent.md' }
    $parent = Split-Path -Path $reportPath -Parent
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
    }

    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add('# Audit for agent')
    $lines.Add('')
    $lines.Add('command: dotnet list package --vulnerable --include-transitive')
    $lines.Add("report_dir: $reportDir")
    $lines.Add("child_exit_code: $childExit")
    $lines.Add("verdict: $verdict")
    $lines.Add("exit_code: $exitCode")
    $lines.Add('')
    $lines.Add('## Raw output')
    $lines.Add([string]$result.Output)
    Write-Report -Path $reportPath -Content ($lines -join [Environment]::NewLine)

    Write-Output "AUDIT verdict=$verdict exit=$exitCode report=$reportPath"
    exit $exitCode
}
