param([string]$ReportDir = "docs/prompt/0.1.12")
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $ReportDir | Out-Null
$stamp = Get-Date -Format "yyyy-MM-dd"
$report = Join-Path $ReportDir "audit-$stamp.md"
$lines = @()
$lines += "# Dependency audit $stamp"
$lines += ""
$lines += "## dotnet list package --vulnerable"
$vuln = dotnet list package --vulnerable --include-transitive 2>&1
$lines += $vuln
$high = ($vuln | Select-String -Pattern "High|Critical" -CaseSensitive:$false)
if ($high) { $lines += ""; $lines += "RESULT: High/Critical advisories found"; exit 1 }
else { $lines += ""; $lines += "RESULT: no High/Critical advisories" }
$lines | Set-Content $report
Write-Host "Report: $report"