param(
    [Parameter(Mandatory=$true)][string]$TrxPath,
    [string]$AllowlistPath = (Join-Path $PSScriptRoot 'skip-allowlist.json')
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path $TrxPath)) { throw "TRX not found: $TrxPath" }
[xml]$trx = Get-Content -Raw -LiteralPath $TrxPath
$ns = @{ t = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010' }
$skipped = @(Select-Xml -Xml $trx -XPath "//t:UnitTestResult[@outcome='NotExecuted']" -Namespace $ns | ForEach-Object {
    $n = $_.Node
    [pscustomobject]@{
        Name = [string]$n.testName
        Message = [string]$n.Output.ErrorInfo.Message
    }
})
$allow = @()
if (Test-Path $AllowlistPath) {
    $allow = @(Get-Content -Raw -LiteralPath $AllowlistPath | ConvertFrom-Json)
}
$today = [DateTime]::UtcNow.Date
$bad = @()
foreach ($s in $skipped) {
    $entry = $allow | Where-Object {
        ($_.name -and $_.name -eq $s.Name) -or ($_.namePattern -and $s.Name -match $_.namePattern)
    } | Select-Object -First 1
    if (-not $entry) { $bad += "UNTRACKED SKIP: $($s.Name) :: $($s.Message)"; continue }
    if (-not $entry.reason -or -not $entry.expires -or -not $entry.workItem) { $bad += "INVALID ALLOWLIST ENTRY: $($s.Name)"; continue }
    $exp = [DateTime]::Parse($entry.expires).ToUniversalTime().Date
    if ($exp -lt $today) { $bad += "EXPIRED SKIP: $($s.Name) (expired $($entry.expires), $($entry.workItem)) :: $($entry.reason)" }
}
if ($skipped.Count -eq 0) { Write-Host "Skip audit: no skipped tests in $TrxPath"; exit 0 }
Write-Host "Skip audit: $($skipped.Count) skipped test(s) in $TrxPath"
foreach ($s in $skipped) { Write-Host " - $($s.Name)" }
if ($bad.Count -gt 0) {
    Write-Host ""
    Write-Host "FAILURES:"
    $bad | ForEach-Object { Write-Host " - $_" }
    exit 1
}
Write-Host "All skips tracked and unexpired."
