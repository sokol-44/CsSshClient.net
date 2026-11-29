# Dev-only dotnet format verification gate (spec: docs/project-prompts/0.1.21-add-static-analysis-and-formatting.md).
# Plan: docs/prompt/0.1.21/plan.md. Check ONLY - never rewrites source files.
#
# Usage: tools/dev-lib/format-check.ps1 [-Severity warn] [-Verbosity minimal]
#
# VENDOR-PRISTINE RULE (0.1.1/0.1.5 vendor policy): XtermEngine/ is upstream code and
# must stay byte-for-byte pristine; stash/ holds an abandoned adapter. Both are
# excluded below even though --include already omits them - belt and braces.
# A repo-wide `dotnet format` sweep would corrupt both and break re-vendoring.
# We therefore enumerate OUR code explicitly: Core, Ssh, Desktop, plus the four
# hand-written Terminal files (KeyMapper, TerminalBridge, SearchMatchInfo, TerminalControl).
# --verify-no-changes sets ChangesAreErrors=true / SaveFormattedFiles=false:
# exit 0 = clean, 2 = would change files, 1/3/4 = tool failure. No --include-generated.
param(
    [string]$Workspace = 'LightSshClient.slnx',
    [string]$Severity = 'warn',
    [string]$Verbosity = 'minimal',
    [string]$LogDir = 'tools/.analysis'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Script lives in tools/dev-lib: default LogDir is repo-relative (tools/.analysis).
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$logRoot = if ([System.IO.Path]::IsPathRooted($LogDir)) { $LogDir } else { Join-Path $repoRoot $LogDir }
New-Item -ItemType Directory -Force -Path $logRoot | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$log = Join-Path $logRoot "format-$stamp.log"

# Folder paths end with a separator (required by dotnet format's path matcher).
$include = @(
    './src/LightSshClient.Core/',
    './src/LightSshClient.Ssh/',
    './src/LightSshClient.Desktop/',
    './src/LightSshClient.Terminal/Input/KeyMapper.cs',
    './src/LightSshClient.Terminal/Bridge/TerminalBridge.cs',
    './src/LightSshClient.Terminal/Bridge/SearchMatchInfo.cs',
    './src/LightSshClient.Terminal/Controls/TerminalControl.cs'
)
$exclude = @(
    './src/LightSshClient.Terminal/XtermEngine/',
    './stash/'
)
$formatArgs = @('format', $Workspace, '--verify-no-changes', '--severity', $Severity,
                '--include') + $include + @('--exclude') + $exclude + @('--verbosity', $Verbosity)

Push-Location $repoRoot
try {
    $line = 'dotnet ' + ($formatArgs -join ' ')
    Write-Host "Running: $line"
    $line | Tee-Object -FilePath $log
    & dotnet @formatArgs 2>&1 | Tee-Object -FilePath $log -Append
    $code = $LASTEXITCODE
    "exit-code: $code" | Tee-Object -FilePath $log -Append
    switch ($code) {
        0 { Write-Host 'FORMAT CHECK: clean' }
        2 { Write-Host 'FORMAT CHECK: would change files (exit 2); no files were written' }
        default { Write-Host "FORMAT CHECK: tool failure (exit $code)" }
    }
    Write-Host "Log: $LogDir/$(Split-Path -Leaf $log)"
    exit $code
}
finally {
    Pop-Location
}
