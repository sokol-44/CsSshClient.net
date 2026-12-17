# Dev command module 'glyph-audit' - run Desktop glyph harness smoke tests (1215).
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevGlyphAudit {
    param()

    $config = if ($script:DevBoundParams.ContainsKey('Config')) { $Config } else { 'Debug' }
    $filter = if ($script:DevBoundParams.ContainsKey('Filter')) { $Filter } else { 'FullyQualifiedName~GlyphHarnessSmokeTests' }

    if ($List) {
        Write-Output 'glyph-audit targets:'
        Write-Output '  GlyphHarnessSmokeTests (default filter: FullyQualifiedName~GlyphHarnessSmokeTests)'
        Write-Output 'Usage: pwsh -NoProfile -File tools/dev.ps1 glyph-audit [-Config Debug|Release] [-Filter <xUnitFilter>]'
        return
    }

    $proj = Join-Path $repoRoot 'tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj'
    $artifacts = Join-Path $repoRoot 'artifacts/glyph-harness'
    New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $trx = Join-Path $artifacts "glyph-audit-$stamp.trx"
    $log = Join-Path $artifacts "glyph-audit-$stamp.log"

    Write-Output "GLYPH-AUDIT config=$config filter=$filter"
    Write-Output "TRX: $trx"

    & dotnet test $proj -c $config --filter $filter --logger "trx;LogFileName=$trx" 2>&1 | Tee-Object -FilePath $log
    $exit = $LASTEXITCODE
    if ($exit -ne 0) {
        throw "glyph-audit failed (exit $exit). See $log"
    }
    Write-Output "GLYPH-AUDIT PASS. Artifacts: $artifacts"
}
