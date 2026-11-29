# Dev-only dependency vulnerability audit (moved to tools/dev-lib in 0.1.28).
# ReportDir is repo-relative; anchor it so direct invocation works from any cwd.
param([string]$ReportDir = "docs/prompt/0.1.12")
$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Push-Location $repoRoot
try {
    New-Item -ItemType Directory -Force -Path $ReportDir | Out-Null
    $stamp = Get-Date -Format "yyyy-MM-dd"
    $report = Join-Path $ReportDir "audit-$stamp.md"
    $lines = @()
    $lines += "# Dependency audit $stamp"
    $lines += ""
    $lines += "## dotnet list package --vulnerable"
    $vuln = dotnet list package --vulnerable --include-transitive 2>&1
    $lines += $vuln
    # Echo raw output + verdict so a wrapper can build its consolidated report
    # even on the High/Critical path, where this script exits before Set-Content.
    Write-Output $vuln
    $high = ($vuln | Select-String -Pattern "High|Critical" -CaseSensitive:$false)
    if ($high) {
        $lines += ""; $lines += "RESULT: High/Critical advisories found"
        Write-Output "RESULT: High/Critical advisories found"
        exit 1
    }
    else {
        $lines += ""; $lines += "RESULT: no High/Critical advisories"
        Write-Output "RESULT: no High/Critical advisories"
    }
    $lines | Set-Content $report
    Write-Host "Report: $report"
}
finally { Pop-Location }
