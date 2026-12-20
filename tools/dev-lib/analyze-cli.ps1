# Dev-only Roslynator CLI wrapper (static analysis gate helper).
# NOT a build/test gate by itself; build must run before analyze.
#
# Usage:
#   tools/dev-lib/analyze-cli.ps1 -Mode Triage [-Projects 'CsSshClient.Core,CsSshClient.Ssh,CsSshClient.Desktop']
#   tools/dev-lib/analyze-cli.ps1 -Mode Gate
#
# CAVEATS:
#   - The solution must be built first (`dotnet build CsSshClient.slnx -c Debug`):
#     Roslynator analyzes compiled projects.
#   - Triage uses --severity-level hidden, which intentionally includes rules configured
#     as 'silent'/'none' in .editorconfig (CLI exit 1 = diagnostics found, NOT a failure).
#   - Gate uses --severity-level warning: only diagnostics that would fail the
#     TreatWarningsAsErrors=true build are counted. Exit must be 0.
#   - Global tool is NOT on this shell's PATH; resolve from %USERPROFILE%\.dotnet\tools.
#   - Summary/log go to gitignored tools/.analysis/ by default.
param(
    [ValidateSet('Triage','Gate')]
    [string]$Mode = 'Triage',
    [string]$Workspace = 'CsSshClient.slnx',
    [string[]]$Projects = @(),
    [string]$ReportDir = 'tools/.analysis/roslynator',
    [string]$LogDir = 'tools/.analysis/roslynator'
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

# Resolve Roslynator: prefer local dotnet tool manifest, then PATH/global fallback.
function Resolve-Roslynator {
    $local = & dotnet tool list --local 2>$null | Select-String -Pattern 'roslynator\.dotnet\.cli' -SimpleMatch
    if ($LASTEXITCODE -eq 0 -and $local) { return @('dotnet','tool','run','roslynator','--') }
    $cmd = Get-Command 'roslynator' -ErrorAction SilentlyContinue
    if ($cmd) { return @($cmd.Source) }
    $fallback = Join-Path $env:USERPROFILE '.dotnet/tools/roslynator.exe'
    if (Test-Path $fallback) { return @($fallback) }
    throw 'roslynator not found; run: dotnet tool restore (or install Roslynator.DotNet.Cli)'
}

$exeParts = @(Resolve-Roslynator)
$exe = $exeParts[0]
$exePrefix = @()
if ($exeParts.Count -gt 1) { $exePrefix = @($exeParts[1..($exeParts.Count - 1)]) }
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
    "command: $exe " + (($exePrefix + $cliArgs) -join ' '),
    "severity-level: $severity",
    "file-log: $(Split-Path -Leaf $fileLog)",
    ""
)
$header | Set-Content -Path $summary

Write-Host ("Running: $exe " + (($exePrefix + $cliArgs) -join ' '))
& $exe @($exePrefix + $cliArgs) 2>&1 | Tee-Object -FilePath $summary -Append
$code = $LASTEXITCODE
"exit-code: $code" | Tee-Object -FilePath $summary -Append

$result = 'PASS'
$exitCode = 0
$blockingCount = 0
if ($Mode -eq 'Gate') {
    # CLI exit 1 means "a diagnostic was found" - including hidden/suppressed ones
    # from excluded scopes (vendor/test files). The build gate only fails on
    # warning/error severity, so filter the file log to those severities.
    $blocking = @()
    if (Test-Path $fileLog) {
        # RS0025 duplicate-public-API noise can appear under roslynator multi-target analysis; build is the source of truth.
        $blocking = @(Select-String -Path $fileLog -Pattern ':\s+(warning|error)\s+[A-Z]+\d{4}:' |
            Where-Object { $_.Line -notmatch 'RS0025:.*appears more than once in the public API files' })
    }
    $blockingCount = $blocking.Count
    "blocking-diagnostics: $blockingCount" | Tee-Object -FilePath $summary -Append
    if ($code -ne 0 -and $code -ne 1) {
        $result = 'FAIL'; $exitCode = $code
    } elseif ($blockingCount -gt 0) {
        $result = 'FAIL'; $exitCode = 2
    } elseif ($code -ne 0) {
        Write-Host "Gate: CLI exit $code came from hidden/non-blocking diagnostics only; no blocking warning/error diagnostics."
    }
}
if ($Mode -eq 'Triage') {
    if ($code -eq 1) {
        Write-Host "Triage: diagnostics found (exit 1 expected); full list in $fileLog"
    }
    elseif ($code -ne 0) {
        $result = 'FAIL'; $exitCode = $code
    }
}
Write-Host "VERDICT: $result"
Write-Host "EXIT: $exitCode"
Write-Host "ARTIFACT: $summary"
Write-Host "LOG: $fileLog"
exit $exitCode
