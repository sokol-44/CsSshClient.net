# Runs all four fuzz campaigns sequentially; terse PASS/FAIL summary.
# Spec: docs/project-prompts/0.1.5-add-more-fuzzing.md item 2. Exit code = failing targets.
#   tools/fuzz-all.ps1 [-Seconds 60]
param(
    [int]$Seconds = 60,
    [int]$MaxLen = 65536
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Continue'
$failures = 0

foreach ($target in 'terminal', 'cli', 'json', 'agent') {
    # Each campaign is independent: one crash must not hide the other targets.
    & (Join-Path $PSScriptRoot 'fuzz.ps1') -Target $target -Seconds $Seconds -MaxLen $MaxLen *> (Join-Path $PSScriptRoot ".fuzz/campaign-$target.log")
    if ($LASTEXITCODE -eq 0) {
        Write-Output "PASS $target"
    }
    else {
        Write-Output "FAIL $target (exit $LASTEXITCODE; log: tools/.fuzz/campaign-$target.log)"
        $failures++
    }
}

Write-Output "campaigns: $($failures) failed / 4"
exit $failures
