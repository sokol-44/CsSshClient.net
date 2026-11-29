# Runs all enabled fuzz campaigns sequentially; terse PASS/FAIL summary.
# Spec: docs/project-prompts/0.1.5-add-more-fuzzing.md item 2; 0.1.26 T2: the
# enabled-target list is derived from tools/fuzz-targets.json (no hardcoded tuple).
#   tools/dev-lib/fuzz-all.ps1 [-Seconds 60]
param(
    [int]$Seconds = 60,
    [int]$MaxLen = 65536
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Continue'
$failures = 0

# Script lives in tools/dev-lib: fuzz-targets.json stays in tools/.
$toolsDir = Split-Path -Parent $PSScriptRoot
$registry = Get-Content -Raw (Join-Path $toolsDir 'fuzz-targets.json') | ConvertFrom-Json -AsHashtable
$enabledTargets = @($registry.targets | Where-Object { $_.enabled })
$targetCount = @($enabledTargets).Count

foreach ($t in $enabledTargets) {
    $ft = $t.name
    # Each campaign is independent: one crash must not hide the other targets.
    # Child writes its own campaign log via Tee-Object (fuzz.ps1); no *> redirect
    # here - redirecting to the same file would double-open it and deadlock on lock.
    & (Join-Path $PSScriptRoot 'fuzz-campaign.ps1') -Target $ft -Seconds $Seconds -MaxLen $MaxLen
    if ($LASTEXITCODE -eq 0) {
        Write-Output "PASS $ft"
    }
    else {
        Write-Output "FAIL $ft (exit $LASTEXITCODE; log: tools/.fuzz/campaign-$ft.log)"
        $failures++
    }
}

Write-Output "campaigns: $failures failed / $targetCount total"
exit $failures
