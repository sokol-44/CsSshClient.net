# Shared helpers for tools/dev.ps1 command modules (0.1.29).
# Source spec: docs/project-prompts/0.1.29-dev-help-errors-and-linux-guide.md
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
# 'general' = doc intro + ## Command line (up to ## Switches); command keys are
# '### <key>' sections inside ## Examples, ending at the next heading or EOF.
# A missing doc/section falls back to a terse catalog in dev.ps1.
function Get-CommandHelp([string]$Name) {
    $doc = Join-Path (Split-Path -Parent (Split-Path -Parent $devLibDir)) 'docs/development/dev-commands.md'
    if (-not (Test-Path -LiteralPath $doc)) { return $null }
    $lines = @(Get-Content -LiteralPath $doc)
    $buffer = [System.Collections.Generic.List[string]]::new()

    if ($Name -eq 'general') {
        # Keep the intro and both Command line subsections; Switches is the
        # boundary so the catalog stays short enough for a no-arg invocation.
        foreach ($line in $lines) {
            if ($line -match '^##\s+Switches\s*$') { break }
            $buffer.Add($line)
        }
    }
    else {
        $needle = "### $Name"
        $inExamples = $false
        $inSection = $false
        foreach ($line in $lines) {
            if (-not $inExamples) {
                if ($line -match '^##\s+Examples\s*$') { $inExamples = $true }
                continue
            }
            if ($line -match '^##\s+') { break }
            if (-not $inSection) {
                if ($line.Trim() -eq $needle) {
                    $inSection = $true
                    $buffer.Add($line)
                }
                continue
            }
            # A command section ends at the next ###/## heading or at EOF.
            if ($line -match '^\s*#{2,3}\s+') { break }
            $buffer.Add($line)
        }
    }

    if ($buffer.Count -eq 0) { return $null }
    return ($buffer -join "`n")
}

# Render help/results as markdown only on an interactive stdout. Redirected
# output (pipes, just, agents) would otherwise carry VT100 escapes, so it stays
# plain; rendering failures are cosmetic and never surface as an exception.
function Show-RenderedText {
    param([string]$Text, [switch]$NoRender)
    if ($NoRender -or [Console]::IsOutputRedirected) { Write-Output $Text; return }
    try {
        $rendered = @(Show-Markdown -InputObject $Text -ErrorAction Stop)
        if ($rendered.Count -gt 0) { Write-Output $rendered } else { Write-Output $Text }
    }
    catch {
        Write-Output $Text
    }
}
