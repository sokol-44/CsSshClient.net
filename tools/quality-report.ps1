param(
    [string]$Path = 'src',
    [int]$CcnThreshold = 15,
    [int]$LengthThreshold = 80
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Continue'

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    Write-Output "== lizard (CCN>$CcnThreshold or NLOC>$LengthThreshold) =="
    if (Get-Command lizard -ErrorAction SilentlyContinue) {
        lizard $Path -l csharp -C $CcnThreshold -L $LengthThreshold -w
    } else {
        Write-Output "lizard not found on PATH"
    }

    Write-Output ""
    Write-Output "== jscpd (C# duplicates) =="
    if (Get-Command jscpd -ErrorAction SilentlyContinue) {
        jscpd $Path --min-lines 10 --min-tokens 50 --format csharp --reporters console
    } else {
        Write-Output "jscpd not found on PATH"
    }
}
finally {
    Pop-Location
}
