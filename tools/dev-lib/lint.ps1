# Dev command module 'lint' — PSScriptAnalyzer gate with justified suppressions (0.1.30).
# Source spec: docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md
# Never uses -Fix: findings are reported as-is so an agent can triage them.
. (Join-Path $PSScriptRoot '_common.ps1')

$script:LintSuppressionReasons = @{
    PSAvoidUsingWriteHost          = 'plain/agent output contract on stdout and stderr'
    PSUseBOMForUnicodeEncodedFile  = 'UTF-8 no-BOM + CRLF convention in .gitattributes'
}

function Resolve-DevLintPath {
    param([string]$Value)
    if ([System.IO.Path]::IsPathRooted($Value)) { return $Value }
    return (Join-Path $repoRoot $Value)
}

function ConvertTo-DevRelPath {
    param([string]$Value)
    if ($Value.StartsWith($repoRoot, [StringComparison]::OrdinalIgnoreCase)) {
        return $Value.Substring($repoRoot.Length + 1).Replace('\', '/')
    }
    return $Value
}

function Get-DevLintSeverity {
    # -Severity is shared with 'format' (dotnet values). 'warn' is dev.ps1's
    # default, so for lint it means the spec default: Error + Warning.
    $explicit = $false
    if ($script:DevBoundParams -and $script:DevBoundParams.ContainsKey('Severity')) { $explicit = $true }
    $value = if ($explicit -and $Severity) { $Severity } else { 'warn' }
    switch ($value.ToLowerInvariant()) {
        'warning'     { return @('Warning') }
        'error'       { return @('Error') }
        'information' { return @('Information') }
        'all'         { return @('ParseError', 'Error', 'Warning', 'Information') }
        default       { return @('Error', 'Warning') }
    }
}

function Invoke-DevLint {
    if (-not (Get-Module -ListAvailable -Name PSScriptAnalyzer)) {
        Write-DevError -Message 'PSScriptAnalyzer not found; Install-Module PSScriptAnalyzer' -Command 'lint'
        exit 2
    }
    Import-Module PSScriptAnalyzer -ErrorAction SilentlyContinue
    if (-not (Get-Command -Name Invoke-ScriptAnalyzer -ErrorAction SilentlyContinue)) {
        Write-DevError -Message 'PSScriptAnalyzer not found; Install-Module PSScriptAnalyzer' -Command 'lint'
        exit 2
    }

    $scopeRel = if ($Path) { $Path } else { 'tools' }
    $scope = Resolve-DevLintPath -Value $scopeRel
    if (-not (Test-Path -LiteralPath $scope)) {
        Write-DevError -Message "-Path '$scopeRel' does not exist" -Command 'lint'
        exit 2
    }
    $scopeLabel = ConvertTo-DevRelPath -Value $scope

    $settingsRel = if ($Settings) { $Settings } else { 'tools/psscriptanalyzer-settings.psd1' }
    $settingsFile = Resolve-DevLintPath -Value $settingsRel
    if (-not (Test-Path -LiteralPath $settingsFile)) {
        Write-DevError -Message "-Settings '$settingsRel' does not exist" -Command 'lint'
        exit 2
    }
    # Copy the imported data so a CLI -Severity can override the settings file
    # (PSScriptAnalyzer gives settings precedence over the CLI parameter).
    $imported = Import-PowerShellDataFile -LiteralPath $settingsFile
    $settings = @{}
    foreach ($key in $imported.Keys) { $settings[$key] = $imported[$key] }
    $severity = Get-DevLintSeverity
    $explicitSeverity = $false
    if ($script:DevBoundParams -and $script:DevBoundParams.ContainsKey('Severity')) { $explicitSeverity = $true }
    if ($explicitSeverity) { $settings['Severity'] = $severity }
    $excluded = @($settings['ExcludeRules'])
    $severityText = ($severity -join ',')

    if ($List) {
        # Read-only catalog: no analyzer run and no artifact is written.
        Write-Output "ENUM lint scope=$scopeLabel severity=$severityText settings=$settingsRel"
        # Get-ScriptAnalyzerRule accepts Information|Warning|Error only (no
        # ParseError), so narrow the metadata query while keeping the scan
        # severity unchanged.
        $ruleSeverity = @($severity | Where-Object { $_ -in @('Error', 'Warning', 'Information') })
        if ($ruleSeverity.Count -eq 0) { $ruleSeverity = @('Error', 'Warning') }
        foreach ($rule in (Get-ScriptAnalyzerRule -Severity $ruleSeverity | Sort-Object RuleName)) {
            if ($rule.RuleName -in $excluded) { continue }
            Write-Output "RULE active $($rule.RuleName)"
        }
        foreach ($rule in $excluded) {
            $reason = if ($script:LintSuppressionReasons.ContainsKey($rule)) { $script:LintSuppressionReasons[$rule] } else { 'documented in settings' }
            Write-Output "RULE suppressed $rule reason=$reason"
        }
        exit 0
    }

    $invoke = @{ Path = $scope; Settings = $settings; Severity = $severity }
    if (Test-Path -LiteralPath $scope -PathType Container) { $invoke['Recurse'] = $true }
    $records = @(Invoke-ScriptAnalyzer @invoke)

    if ($records.Count -eq 0) {
        Write-Output "PASS lint scope=$scopeLabel findings=0"
        $exitCode = 0
    }
    else {
        foreach ($record in ($records | Sort-Object ScriptName, Line, RuleName)) {
            $file = ConvertTo-DevRelPath -Value $record.ScriptName
            Write-Output "FAIL $($record.RuleName) ${file}:$($record.Line) $($record.Message)"
        }
        $byRule = @($records | Group-Object RuleName | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Count)" }) -join ','
        Write-Output "FAIL lint scope=$scopeLabel findings=$($records.Count) rules=$byRule"
        $exitCode = 2
    }

    $savePath = if ($SaveTo) { $SaveTo } elseif ($OutputPath) { $OutputPath } else { '' }
    if ($savePath) {
        $reportPath = if ([System.IO.Path]::IsPathRooted($savePath)) { $savePath }
                      else { Join-Path $repoRoot $savePath }
        if ($savePath -eq '.') {
            $runDir = Join-Path $toolsDir ".analysis/runs/$(Stamp)-lint"
            New-Item -ItemType Directory -Force -Path $runDir | Out-Null
            $reportPath = Join-Path $runDir 'lint-for-agent.md'
        }
        else {
            $parent = Split-Path -Path $reportPath -Parent
            if ($parent -and -not (Test-Path -LiteralPath $parent)) {
                New-Item -ItemType Directory -Force -Path $parent | Out-Null
            }
        }
        $lines = [System.Collections.Generic.List[string]]::new()
        $lines.Add('# Lint for agent')
        $lines.Add('')
        $lines.Add("scope: $scopeLabel")
        $lines.Add("severity: $severityText")
        $lines.Add("settings: $settingsRel")
        $lines.Add("psscriptanalyzer_version: $((Get-Module PSScriptAnalyzer).Version)")
        $lines.Add("findings: $($records.Count)")
        $lines.Add("exit_code: $exitCode")
        $lines.Add('')
        $lines.Add('## Suppressions')
        foreach ($rule in $excluded) {
            $reason = if ($script:LintSuppressionReasons.ContainsKey($rule)) { $script:LintSuppressionReasons[$rule] } else { 'documented in settings' }
            $lines.Add("- $rule — $reason")
        }
        $lines.Add('')
        $lines.Add('## Findings')
        if ($records.Count -eq 0) { $lines.Add('none') }
        else {
            foreach ($record in ($records | Sort-Object ScriptName, Line, RuleName)) {
                $file = ConvertTo-DevRelPath -Value $record.ScriptName
                $lines.Add("- $($record.RuleName) ${file}:$($record.Line) $($record.Message)")
            }
        }
        Write-Report -Path $reportPath -Content ($lines -join [Environment]::NewLine)
    }

    exit $exitCode
}
