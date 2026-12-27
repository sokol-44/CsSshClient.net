# Dev command module 'check-skipped-tests' - TRX skip-audit policy (0.2.7).
. (Join-Path $PSScriptRoot '_common.ps1')

function Get-DevSkippedTestsFromTrx {
    param([string]$TrxFile)
    [xml]$trx = Get-Content -LiteralPath $TrxFile -Raw
    # local-name() tolerates TRX namespace variations across SDK versions.
    $nodes = @($trx.SelectNodes("//*[local-name()='UnitTestResult' and @outcome='NotExecuted']"))
    $rows = [System.Collections.Generic.List[object]]::new()
    foreach ($node in $nodes) {
        $msgNode = $node.SelectSingleNode("*[local-name()='Output']/*[local-name()='ErrorInfo']/*[local-name()='Message']")
        $rows.Add([PSCustomObject]@{
            Name    = [string]$node.GetAttribute('testName')
            Message = if ($msgNode) { [string]$msgNode.InnerText } else { '' }
        })
    }
    return $rows.ToArray()
}

function Invoke-DevCheckSkippedTest {
    $trxInputs = @()
    if ($script:DevBoundParams.ContainsKey('TrxPath')) {
        # -File does not expand comma-separated [string[]] values; split them here.
        $trxInputs = @($TrxPath | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    }
    if ($trxInputs.Count -eq 0) {
        Write-DevError -Message 'check-skipped-tests requires -TrxPath <path.trx>' -Command 'check-skipped-tests'
        exit 2
    }

    $allowlist = if ($script:DevBoundParams.ContainsKey('AllowlistPath') -and $AllowlistPath) {
        $AllowlistPath
    }
    else {
        Join-Path (Split-Path -Parent $devLibDir) 'skip-allowlist.json'
    }
    $allowlistFull = if ([System.IO.Path]::IsPathRooted($allowlist)) { $allowlist } else { Join-Path $repoRoot $allowlist }
    if (-not (Test-Path -LiteralPath $allowlistFull)) {
        Write-DevError -Message "skip allowlist not found: $allowlistFull" -Command 'check-skipped-tests'
        exit 2
    }
    $allow = @(Get-Content -LiteralPath $allowlistFull -Raw | ConvertFrom-Json)
    $today = [DateTime]::UtcNow.Date
    $bad = [System.Collections.Generic.List[string]]::new()
    $total = 0
    $names = [System.Collections.Generic.List[string]]::new()

    foreach ($trx in $trxInputs) {
        $trxFull = if ([System.IO.Path]::IsPathRooted($trx)) { $trx } else { Join-Path $repoRoot $trx }
        if (-not (Test-Path -LiteralPath $trxFull)) {
            $bad.Add("TRX not found: $trxFull")
            continue
        }
        $skipped = @(Get-DevSkippedTestsFromTrx -TrxFile $trxFull)
        $total += $skipped.Count
        foreach ($s in $skipped) {
            $names.Add($s.Name)
            $entry = $allow | Where-Object {
                $exact = if ($_.PSObject.Properties['name']) { [string]$_.name } else { '' }
                $pattern = if ($_.PSObject.Properties['namePattern']) { [string]$_.namePattern } else { '' }
                ($exact -and $s.Name -eq $exact) -or ($pattern -and $s.Name -match $pattern)
            } | Select-Object -First 1
            if (-not $entry) { $bad.Add("UNTRACKED SKIP: $($s.Name) :: $($s.Message)"); continue }
            $reason = if ($entry.PSObject.Properties['reason']) { [string]$entry.reason } else { '' }
            $expires = if ($entry.PSObject.Properties['expires']) { [string]$entry.expires } else { '' }
            $workItem = if ($entry.PSObject.Properties['workItem']) { [string]$entry.workItem } else { '' }
            if (-not $reason -or -not $expires -or -not $workItem) { $bad.Add("INVALID ALLOWLIST ENTRY: $($s.Name)"); continue }
            $exp = [DateTime]::Parse($expires).ToUniversalTime().Date
            if ($exp -lt $today) { $bad.Add("EXPIRED SKIP: $($s.Name) (expired $expires, $workItem) :: $reason") }
        }
    }

    if ($total -eq 0 -and $bad.Count -eq 0) {
        Write-Output "Skip audit: no skipped tests in $($trxInputs -join ', ')"
        exit 0
    }
    Write-Output "Skip audit: $total skipped test(s)"
    foreach ($name in $names) { Write-Output " - $name" }
    if ($bad.Count -gt 0) {
        Write-Output ''
        Write-Output 'FAILURES:'
        foreach ($line in $bad) { Write-Output " - $line" }
        exit 1
    }
    Write-Output 'All skips tracked and unexpired.'
    exit 0
}
