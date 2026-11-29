<#
.SYNOPSIS
    Normalize line endings to CRLF for staged first-party text files.
.DESCRIPTION
    Reads the staged file list (git diff --cached --name-only --diff-filter=ACMR),
    converts any bare LF to CRLF in the working tree for first-party text files,
    and re-stages them. Excludes vendored XtermEngine, fuzz byte-exact inputs,
    and binary extensions. Idempotent and safe to run from a git pre-commit hook.
#>
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = (& git rev-parse --show-toplevel 2>$null)
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($repoRoot)) {
    throw 'not inside a git work tree'
}
$repoRoot = $repoRoot.Trim()
Set-Location $repoRoot

$binaryExt = @('.png', '.jpg', '.jpeg', '.ico', '.ttf', '.otf', '.woff', '.woff2',
    '.snk', '.pfx', '.zip', '.exe', '.dll', '.ppk', '.bin', '.dat')

$staged = @(git diff --cached --name-only --diff-filter=ACMR 2>$null)
$converted = 0
foreach ($rel in $staged) {
    if ([string]::IsNullOrWhiteSpace($rel)) { continue }

    # Exclude vendored / byte-exact / binary inputs.
    if ($rel -match '(^|/)XtermEngine/') { continue }
    if ($rel -match '(^|/)fuzz-seeds/') { continue }
    if ($rel -match '(^|/)fuzz-findings/') { continue }
    if ($rel -match '(^|/)fuzz-corpus/') { continue }
    if ($rel -match '(^|/)XtermEscapeSequences/') { continue }
    # Shell shims must stay LF (Git for Windows executes them via sh).
    if ($rel -eq 'tools/hooks/pre-commit') { continue }
    if ($rel -match '\.sh$') { continue }

    $ext = [System.IO.Path]::GetExtension($rel).ToLowerInvariant()
    if ($binaryExt -contains $ext) { continue }

    $full = Join-Path $repoRoot $rel
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { continue }

    $info = Get-Item -LiteralPath $full
    if ($info.Length -gt 1048576) { continue }  # skip files > 1 MB

    $bytes = [System.IO.File]::ReadAllBytes($full)
    $out = New-Object System.Collections.Generic.List[byte]
    $changed = $false
    for ($i = 0; $i -lt $bytes.Length; $i++) {
        if ($bytes[$i] -eq 10 -and ($i -eq 0 -or $bytes[$i - 1] -ne 13)) {
            $out.Add(13)
            $out.Add(10)
            $changed = $true
        }
        else {
            $out.Add($bytes[$i])
        }
    }

    if ($changed) {
        [System.IO.File]::WriteAllBytes($full, $out.ToArray())
        & git add -- $rel
        if ($LASTEXITCODE -ne 0) { throw "git add failed for $rel" }
        $converted++
    }
}

if ($converted -gt 0) {
    Write-Output "Normalize-LineEndings: converted $converted file(s) to CRLF."
}
exit 0