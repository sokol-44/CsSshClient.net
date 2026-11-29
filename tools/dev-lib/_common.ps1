# Shared helpers for tools/dev.ps1 command modules (0.1.28).
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Captured at load time: valid whether this file is dot-sourced by dev.ps1 or
# by a command module, both of which live in tools/dev-lib/.
$devLibDir = $PSScriptRoot

function Stamp { Get-Date -Format 'yyyyMMdd-HHmmss' }

function Sha256([string]$Path) { (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash }

function Resolve-Tool([string]$Name) {
    $cmd = Get-Command $Name -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $fallback = Join-Path $env:USERPROFILE ".dotnet/tools/$Name.exe"
    if (Test-Path -LiteralPath $fallback) { return $fallback }
    throw "$Name not found"
}

function Write-Report([string]$Path, [string]$Content) {
    $Content | Set-Content -LiteralPath $Path -Encoding UTF8
    Write-Output "===== $Path ====="
    Get-Content -LiteralPath $Path
    Write-Output "===== END $Path ====="
}

function Invoke-PwshFile([string]$File, [string[]]$Arguments) {
    $psi = $null
    $proc = Start-Process -FilePath 'pwsh' -ArgumentList (@('-NoProfile', '-File', $File) + $Arguments) -NoNewWindow -Wait -PassThru
    return $proc.ExitCode
}

# Help text has a single source of truth: docs/development/dev-commands.md.
# Markers delimit one section per key ('general' plus each command). Missing
# markers or a missing doc fall back to a terse catalog in dev.ps1.
function Get-CommandHelp([string]$Name) {
    $doc = Join-Path (Split-Path -Parent (Split-Path -Parent $devLibDir)) 'docs/development/dev-commands.md'
    if (-not (Test-Path -LiteralPath $doc)) { return $null }
    $startMarker = "<!-- help:start $Name -->"
    $endMarker = "<!-- help:end $Name -->"
    $inSection = $false
    $buffer = [System.Collections.Generic.List[string]]::new()
    foreach ($line in @(Get-Content -LiteralPath $doc)) {
        if (-not $inSection) {
            if ($line.Trim() -eq $startMarker) { $inSection = $true }
            continue
        }
        if ($line.Trim() -eq $endMarker) { break }
        $buffer.Add($line)
    }
    if ($buffer.Count -eq 0) { return $null }
    return ($buffer -join "`n")
}
