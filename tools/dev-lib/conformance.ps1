# Dev command module 'conformance' — xterm escape-sequence conformance runner wrapper (0.1.30).
# Source spec: docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md
# The runner has no CLI arguments; -Filter is applied to its printed lines only.
. (Join-Path $PSScriptRoot '_common.ps1')

function ConvertFrom-DevAnsi {
    param([string]$Text)
    # CSI + OSC sequences only; plain test names and coverage lines survive.
    $csi = [regex]::Replace($Text, "`e\[[0-9;?]*[A-Za-z]", '')
    return [regex]::Replace($csi, "`e\][^\a]*(`a|`e\\)", '')
}

function Get-DevFixtureCount {
    # The runner links fixtures from the Terminal test project into its output;
    # count the source of truth, with the copied output as a fallback.
    $dir = Join-Path $repoRoot 'tests/CsSshClient.Terminal.Tests/XtermEscapeSequences'
    if (-not (Test-Path -LiteralPath $dir)) {
        $dir = Join-Path $repoRoot 'tools/XtermEscapeSequenceRunner/bin/Debug/net10.0/XtermEscapeSequences'
    }
    if (-not (Test-Path -LiteralPath $dir)) { return 'unknown' }
    return @(Get-ChildItem -LiteralPath $dir -File -Filter '*.in').Count
}

function Invoke-DevConformance {
    if ($List) {
        # Read-only catalog: no dotnet run and no artifact.
        Write-Output "ENUM conformance fixtures=$(Get-DevFixtureCount) source=tests/CsSshClient.Terminal.Tests/XtermEscapeSequences"
        Write-Output 'ENUM conformance baseline=coverage 76/76 current (16/76 was 0.1.8); -Strict requires 100%'
        Write-Output 'ENUM conformance config=Debug|Release (default Debug); -Filter is output-only'
        exit 0
    }

    $project = Join-Path $repoRoot 'tools/XtermEscapeSequenceRunner/XtermEscapeSequenceRunner.csproj'
    $raw = @(& dotnet run --project $project -c $Config 2>&1 | ForEach-Object { $_.ToString() })
    $childExit = $LASTEXITCODE
    $plain = ConvertFrom-DevAnsi -Text ($raw -join [Environment]::NewLine)
    $lines = @($plain -split "`r?`n")

    $coverage = 'unknown'
    $passed = 0
    $total = 0
    foreach ($line in $lines) {
        $m = [regex]::Match($line, 'coverage:\s*(\d+)\s*/\s*(\d+)')
        if ($m.Success) {
            $passed = [int]$m.Groups[1].Value
            $total = [int]$m.Groups[2].Value
            $coverage = "$passed/$total"
        }
    }
    $badLines = @($lines | Where-Object { $_ -match '(?i)error|crash:' -and $_ -notmatch '(?i)not implemented' })
    $strictFail = $Strict -and (($total -eq 0 -or $passed -ne $total) -or $badLines.Count -gt 0 -or $childExit -ne 0)
    $exitCode = if ($strictFail) { 2 } else { 0 }

    # -Filter changes only what is printed; the full raw output still goes to
    # the report so an agent can triage fixtures that were filtered out.
    $printed = if ($Filter -and $Filter -ne '*') {
        @($lines | Where-Object { $_ -like "*$Filter*" -or $_ -match '(?i)coverage:' })
    } else { $lines }
    foreach ($line in $printed) { Write-Output $line }
    Write-Output "CONFORMANCE config=$Config coverage=$coverage filter=$(if ($Filter) { $Filter } else { 'none' }) exit=$exitCode"
    if ($badLines.Count -gt 0) {
        foreach ($line in ($badLines | Select-Object -First 20)) { Write-Output "FAIL $($line.Trim())" }
    }

    $stamp = Stamp
    $runDir = Join-Path $toolsDir ".analysis/runs/$stamp-conformance"
    if (-not (Test-Path -LiteralPath $runDir)) { New-Item -ItemType Directory -Force -Path $runDir | Out-Null }
    $savePath = if ($SaveTo) { $SaveTo } elseif ($OutputPath) { $OutputPath } else { '' }
    $reportPath = if ($savePath) {
        if ([System.IO.Path]::IsPathRooted($savePath)) { $savePath } else { Join-Path $repoRoot $savePath }
    } else { Join-Path $runDir 'conformance-for-agent.md' }
    $parent = Split-Path -Path $reportPath -Parent
    if ($parent -and -not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }

    $report = [System.Collections.Generic.List[string]]::new()
    $report.Add('# Conformance for agent')
    $report.Add('')
    $report.Add("config: $Config")
    $report.Add("filter: $(if ($Filter) { $Filter } else { 'none' })")
    $report.Add("coverage: $coverage")
    $report.Add("child_exit_code: $childExit")
    $report.Add("strict: $(if ($Strict) { 'true' } else { 'false' })")
    $report.Add("exit_code: $exitCode")
    $report.Add("fixtures: $(Get-DevFixtureCount)")
    $report.Add('')
    $report.Add('## Output (ANSI stripped)')
    $report.Add($plain)
    Write-Report -Path $reportPath -Content ($report -join [Environment]::NewLine)

    exit $exitCode
}
