# Dev command module 'quality-report' - lizard/jscpd report-first guardrail (0.2.34).
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevQualityReport {
    # Report-only; optional tools are reported as SKIP instead of failing.
    $path = if ($script:DevBoundParams.ContainsKey('Path') -and $Path) { $Path } else { 'src' }

    Write-Output "== lizard (CCN>$CcnThreshold or NLOC>$LengthThreshold) =="
    if (Get-Command lizard -CommandType Application -ErrorAction SilentlyContinue) {
        & lizard $path -l csharp -C $CcnThreshold -L $LengthThreshold -w
    }
    else {
        Write-Output 'lizard not found on PATH (SKIP)'
    }

    Write-Output ''
    Write-Output '== jscpd (C# duplicates) =='
    if (Get-Command jscpd -CommandType Application -ErrorAction SilentlyContinue) {
        & jscpd $path --min-lines 10 --min-tokens 50 --format csharp --reporters console
    }
    else {
        Write-Output 'jscpd not found on PATH (SKIP)'
    }
}
