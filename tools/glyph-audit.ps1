#!/usr/bin/env pwsh
<# 
.SYNOPSIS
Runs Desktop glyph harness smoke tests (work item 1215) and stores results under artifacts/glyph-harness/.

.DESCRIPTION
Scoped helper for 1215. Runs targeted CsSshClient.Desktop.Tests glyph harness tests.
Writes TRX/log under artifacts/glyph-harness/ (gitignored by convention; confirm .gitignore).

Usage:
  pwsh -NoProfile -File tools/glyph-audit.ps1
  pwsh -NoProfile -File tools/glyph-audit.ps1 -Configuration Release
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Debug',
    [string]$Filter = 'FullyQualifiedName~GlyphHarnessSmokeTests',
    [string]$ArtifactsDir = ''
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $ArtifactsDir) {
    $ArtifactsDir = Join-Path $repoRoot 'artifacts/glyph-harness'
}
New-Item -ItemType Directory -Force -Path $ArtifactsDir | Out-Null

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$trx = Join-Path $ArtifactsDir "glyph-audit-$stamp.trx"
$log = Join-Path $ArtifactsDir "glyph-audit-$stamp.log"

$proj = Join-Path $repoRoot 'tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj'
Write-Host "Glyph audit (1215)" -ForegroundColor Cyan
Write-Host "  Project: $proj"
Write-Host "  Filter:  $Filter"
Write-Host "  TRX:     $trx"

$dotnetArgs = @(
    'test', $proj,
    '-c', $Configuration,
    '--filter', $Filter,
    '--logger', "trx;LogFileName=$trx"
)

& dotnet @dotnetArgs 2>&1 | Tee-Object -FilePath $log
$exit = $LASTEXITCODE
if ($exit -ne 0) {
    Write-Error "glyph-audit failed (exit $exit). See $log"
    exit $exit
}

Write-Host "PASS. Artifacts: $ArtifactsDir" -ForegroundColor Green
