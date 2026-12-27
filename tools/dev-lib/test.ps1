# Dev command module 'test' — build, run, list or save test results (0.1.29).
# Source spec: docs/project-prompts/0.1.29-dev-help-errors-and-linux-guide.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Save-DevTestFile {
    param([string]$Path, [string]$Content)
    $full = if ([System.IO.Path]::IsPathRooted($Path)) { $Path } else { Join-Path $repoRoot $Path }
    $parent = Split-Path -Path $full -Parent
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
    }
    $Content | Set-Content -LiteralPath $full -Encoding UTF8
    $rel = if ($full.StartsWith($repoRoot, [StringComparison]::OrdinalIgnoreCase)) { $full.Substring($repoRoot.Length + 1) } else { $full }
    Write-Output "TEST-RESULTS saved=$rel"
}

# Singular noun in 0.1.30: PSUseSingularNouns; the report layout and callers
# are unchanged.
function Write-DevTestResult {
    param([array]$Rows, [array]$Raw, [string]$SavePath, [switch]$NoRender)
    $passed = ($Rows | Measure-Object -Property Passed -Sum).Sum
    $failed = ($Rows | Measure-Object -Property Failed -Sum).Sum
    $skipped = ($Rows | Measure-Object -Property Skipped -Sum).Sum
    $summary = [System.Collections.Generic.List[string]]::new()
    $summary.Add('# Test results')
    $summary.Add('')
    $summary.Add('| Group | Passed | Failed | Skipped | Duration | Status |')
    $summary.Add('|---|---:|---:|---:|---:|---|')
    foreach ($r in $Rows) {
        $status = if ($r.Exit -eq 0) { 'PASS' } else { 'FAIL' }
        $summary.Add("| $($r.Group) | $($r.Passed) | $($r.Failed) | $($r.Skipped) | $($r.Duration)s | $status |")
    }
    $summary.Add('')
    $summary.Add("Aggregate: groups=$($Rows.Count) passed=$passed failed=$failed skipped=$skipped")
    $summaryText = $summary -join "`n"

    if ($SavePath) {
        # Consolidated file keeps both the machine-readable summary and the raw
        # dotnet output; per-group logs under .analysis/logs stay as before.
        $report = @('# Test results (0.1.29)', "Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')", '', $summaryText, '', '## Raw output') + $Raw
        Save-DevTestFile -Path $SavePath -Content ($report -join [Environment]::NewLine)
    }
    Show-RenderedText -Text $summaryText -NoRender:$NoRender
}

function Invoke-DevTest {
            $manifestPath = Join-Path $toolsDir 'test-groups.json'
            $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
            $savePath = if ($SaveTo) { $SaveTo } elseif ($OutputPath) { $OutputPath } else { '' }
            $resultsDir = if ($script:DevBoundParams.ContainsKey('ResultsDir') -and $ResultsDir) {
                if ([System.IO.Path]::IsPathRooted($ResultsDir)) { $ResultsDir } else { Join-Path $repoRoot $ResultsDir }
            }
            else { '' }

            if ($ListGroups -or $List) {
                # Read-only catalog: no build, no test run.
                $props = @($manifest.groups.PSObject.Properties)
                $lines = [System.Collections.Generic.List[string]]::new()
                $lines.Add("ENUM test groups=$($props.Count) source=tools/test-groups.json")
                foreach ($p in $props) {
                    $filters = @($p.Value.filters).Count
                    $lines.Add("GROUP $($p.Name) project=$($p.Value.project) filters=$filters")
                }
                $lines | ForEach-Object { Write-Output $_ }
                if ($savePath) {
                    Save-DevTestFile -Path $savePath -Content (($lines -join [Environment]::NewLine) + [Environment]::NewLine)
                }
                exit 0
            }

            & dotnet build (Join-Path $repoRoot 'CsSshClient.slnx') -c Debug
            if ($LASTEXITCODE -ne 0) { throw "build failed (exit $LASTEXITCODE)" }

            $stamp = Stamp
            $logDir = Join-Path $toolsDir '.analysis/logs'
            New-Item -ItemType Directory -Force -Path $logDir | Out-Null
            $rows = [System.Collections.Generic.List[object]]::new()
            $raw = [System.Collections.Generic.List[string]]::new()

            if ($All) {
                $log = Join-Path $logDir "test-all-$stamp.log"
                $testArgs = @('test', (Join-Path $repoRoot 'CsSshClient.slnx'), '--no-build')
                if ($resultsDir) { $testArgs += @('--results-directory', $resultsDir, '--logger', 'trx') }
                $start = Get-Date
                & dotnet @testArgs 2>&1 | Tee-Object -FilePath $log
                $code = $LASTEXITCODE
                $duration = [math]::Round(((Get-Date) - $start).TotalSeconds, 2)
                $logText = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Raw } else { '' }
                $m = [regex]::Match($logText, 'Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+)')
                $failed = if ($m.Success) { [int]$m.Groups[1].Value } else { 0 }
                $passed = if ($m.Success) { [int]$m.Groups[2].Value } else { 0 }
                $skipped = if ($m.Success) { [int]$m.Groups[3].Value } else { 0 }
                $rows.Add([PSCustomObject]@{ Group = 'all'; Passed = $passed; Failed = $failed; Skipped = $skipped; Duration = $duration; Exit = $code })
                $raw.Add("## all`n$logText")
                $trxRel = if ($resultsDir) {
                    if ($resultsDir.StartsWith($repoRoot, [StringComparison]::OrdinalIgnoreCase)) { $resultsDir.Substring($repoRoot.Length + 1) } else { $resultsDir }
                }
                else { '' }
                $trxNote = if ($trxRel) { " trx=$trxRel" } else { '' }
                Write-Output "TEST all exit=$code duration=${duration}s log=$($log.Substring($repoRoot.Length + 1))$trxNote"
                Write-DevTestResult -Rows $rows.ToArray() -Raw $raw.ToArray() -SavePath $savePath -NoRender:$NoRender
                exit $code
            }

            $selectedGroups = @($Group)
            if ($selectedGroups.Count -eq 0 -and [string]::IsNullOrWhiteSpace($Test)) {
                throw 'test requires -All, -Group, -Test or -ListGroups'
            }

            # Unknown groups are already rejected by Test-DevCommandArgument; this
            # check keeps the module safe when invoked directly.
            if ($selectedGroups.Count -gt 0) {
                foreach ($g in $selectedGroups) {
                    if (-not $manifest.groups.PSObject.Properties.Name.Contains($g)) {
                        $available = ($manifest.groups.PSObject.Properties.Name | Sort-Object) -join ', '
                        throw "unknown group '$g'. available: $available"
                    }
                }
            }

            $projectGroups = [ordered]@{}
            if ($selectedGroups.Count -gt 0) {
                foreach ($g in $selectedGroups) { $projectGroups[$g] = $manifest.groups.$g }
            }
            else {
                foreach ($alias in @('core', 'ssh', 'desktop')) {
                    $projectGroups[$alias] = $manifest.groups.$alias
                }
            }

            $anyFailure = $false
            foreach ($entry in $projectGroups.GetEnumerator()) {
                $groupName = $entry.Key
                $groupDef = $entry.Value
                $projectRel = $groupDef.project
                $projectAbs = Join-Path $repoRoot $projectRel
                $filters = @($groupDef.filters)

                if (-not [string]::IsNullOrWhiteSpace($Test)) {
                    $filter = "FullyQualifiedName~$Test"
                }
                elseif ($filters.Count -gt 0) {
                    $filter = ($filters | ForEach-Object { "FullyQualifiedName~$_" }) -join '|'
                }
                else {
                    $filter = ''
                }

                $log = Join-Path $logDir "test-$groupName-$stamp.log"
                # Child-process argv alias: avoid assigning the $args automatic
                # variable, which is reserved for unbound script arguments.
                $childArgs = @('test', $projectAbs, '--no-build')
                if ($filter) { $childArgs += @('--filter', $filter) }

                $start = Get-Date
                & dotnet @childArgs 2>&1 | Tee-Object -FilePath $log
                $code = $LASTEXITCODE
                $duration = [math]::Round(((Get-Date) - $start).TotalSeconds, 2)

                $passed = 0; $failed = 0; $skipped = 0
                $logText = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Raw } else { '' }
                $m = [regex]::Match($logText, 'Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+)')
                if ($m.Success) {
                    $failed = [int]$m.Groups[1].Value
                    $passed = [int]$m.Groups[2].Value
                    $skipped = [int]$m.Groups[3].Value
                }
                if ($logText -match 'No test matches') { $code = 1 }
                if (($passed + $failed + $skipped) -eq 0 -and $code -eq 0) { $code = 1 }

                $status = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
                if ($code -ne 0) { $anyFailure = $true }
                Write-Output "$status group=$groupName passed=$passed failed=$failed skipped=$skipped duration=${duration}s exit=$code"
                $rows.Add([PSCustomObject]@{ Group = $groupName; Passed = $passed; Failed = $failed; Skipped = $skipped; Duration = $duration; Exit = $code })
                $raw.Add("## $groupName`n$logText")
            }

            Write-DevTestResult -Rows $rows.ToArray() -Raw $raw.ToArray() -SavePath $savePath -NoRender:$NoRender
            if ($anyFailure) { exit 1 } else { exit 0 }
}

