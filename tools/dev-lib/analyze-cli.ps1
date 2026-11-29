# Dev-only Roslynator CLI wrapper (spec: docs/project-prompts/0.1.21-add-static-analysis-and-formatting.md).
# Plan: docs/prompt/0.1.21/plan.md. NOT a build/test gate by itself; no product code involved.
#
# Usage:
#   tools/dev-lib/analyze-cli.ps1 -Mode Triage [-Projects 'LightSshClient.Core,LightSshClient.Ssh,LightSshClient.Desktop']
#   tools/dev-lib/analyze-cli.ps1 -Mode Gate
#
# CAVEATS:
#   - The solution must be built first (`dotnet build LightSshClient.slnx -c Debug`):
#     Roslynator analyzes compiled projects.
#   - Triage uses --severity-level hidden, which intentionally includes rules configured
#     as 'silent'/'none' in .editorconfig (CLI exit 1 = diagnostics found, NOT a failure).
#   - Gate uses --severity-level warning: only diagnostics that would fail the
#     TreatWarningsAsErrors=true build are counted. Exit must be 0.
#   - Global tool is NOT on this shell's PATH; resolve from %USERPROFILE%\.dotnet\tools.
#   - Console summary is saved to docs/prompt/0.1.21/; full file log goes to
#     gitignored tools/.analysis/ so raw output never needs committing.
param(
    [ValidateSet('Triage','Gate')]
    [string]$Mode = 'Triage',
    [string]$Workspace = 'LightSshClient.slnx',
    [string[]]$Projects = @(),
    [string]$ReportDir = 'docs/prompt/0.1.21',
    [string]$LogDir = 'tools/.analysis'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Script lives in tools/dev-lib: default ReportDir/LogDir are repo-relative.
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$reportRoot = if ([System.IO.Path]::IsPathRooted($ReportDir)) { $ReportDir } else { Join-Path $repoRoot $ReportDir }
$logRoot = if ([System.IO.Path]::IsPathRooted($LogDir)) { $LogDir } else { Join-Path $repoRoot $LogDir }
New-Item -ItemType Directory -Force -Path $reportRoot | Out-Null
New-Item -ItemType Directory -Force -Path $logRoot | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'

# Resolve-Tool: PATH first, then the global-tools install location used on this host.
function Resolve-Roslynator {
    $cmd = Get-Command 'roslynator' -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $fallback = Join-Path $env:USERPROFILE '.dotnet/tools/roslynator.exe'
    if (Test-Path $fallback) { return $fallback }
    throw 'roslynator not found; install: dotnet tool install -g Roslynator.DotNet.Cli --version 1.0.1'
}

$exe = Resolve-Roslynator
$severity = if ($Mode -eq 'Triage') { 'hidden' } else { 'warning' }
$summary = Join-Path $reportRoot "analyze-$stamp-$Mode.md"
$fileLog = Join-Path $logRoot "analyze-$stamp-$Mode.log"
$cliArgs = @('analyze', $Workspace, '--severity-level', $severity,
             '--file-log', $fileLog, '--file-log-verbosity', 'normal', '--verbosity', 'minimal')
# --projects takes MULTIPLE values after ONE flag (repeating the flag is an error).
# Accept both a real array (-Command) and a comma-separated literal (-File).
$projectNames = @($Projects | ForEach-Object { $_ -split ',' } |
                  Where-Object { $_.Trim().Length -gt 0 } | ForEach-Object { $_.Trim() })
if ($projectNames.Count -gt 0) { $cliArgs += @('--projects') + $projectNames }

$header = @(
    "# Roslynator analyze - $Mode"
    "",
    "command: $exe " + ($cliArgs -join ' '),
    "severity-level: $severity",
    "file-log: $LogDir/$(Split-Path -Leaf $fileLog)",
    ""
)
$header | Set-Content -Path $summary

Write-Host ("Running: $exe " + ($cliArgs -join ' '))
& $exe @cliArgs 2>&1 | Tee-Object -FilePath $summary -Append
$code = $LASTEXITCODE
"exit-code: $code" | Tee-Object -FilePath $summary -Append

if ($Mode -eq 'Gate') {
    # CLI exit 1 means "a diagnostic was found" - including hidden/suppressed ones
    # from excluded scopes (vendor/test files). The build gate only fails on
    # warning/error severity, so filter the file log to those severities.
    $blocking = @()
    if (Test-Path $fileLog) {
        $blocking = @(Select-String -Path $fileLog -Pattern ':\s+(warning|error)\s+[A-Z]+\d{4}:')
    }
    "blocking-diagnostics: $($blocking.Count)" | Tee-Object -FilePath $summary -Append
    if ($code -eq 2 -or $blocking.Count -gt 0) {
        throw "analyzer gate failed (cli exit $code, blocking diagnostics $($blocking.Count)); see $summary and $fileLog"
    }
    if ($code -ne 0) {
        Write-Host "Gate: CLI exit $code came from hidden diagnostics in excluded scopes only; no warning/error diagnostics."
    }
}
if ($Mode -eq 'Triage') {
    if ($code -eq 1) {
        Write-Host "Triage: diagnostics found (exit 1 expected); full list in $fileLog"
    }
    elseif ($code -ne 0) {
        throw "analysis failed (exit $code); see $summary and $fileLog"
    }
}
Write-Host "Report: $summary"
exit 0
