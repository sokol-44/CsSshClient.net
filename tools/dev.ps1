param(
    [Parameter(Position = 0)]
    [string]$Command = '',

    [Parameter(Position = 1)]
    [string]$SubTarget = '',

    [string]$Config = 'Debug',
    [string]$Rid = 'win-x64',

    [string]$Target = 'terminal',

    [int]$Seconds = 60,
    [int]$MaxLen = 65536,

    [ValidateSet('trace', 'counters', 'gcdump', 'dump', 'all')]
    [string]$Mode = 'all',

    [int]$ProcessId = 0,
    [string]$ProcessName = 'LightSshClient',

    [string]$Filter = '*',
    [string]$Project = 'tools/Benchmarks/LightSshClient.Benchmarks.csproj',

    [ValidateSet('Triage', 'Gate')]
    [string]$AnalyzeMode = 'Gate',

    [string]$Projects = 'LightSshClient.Core,LightSshClient.Ssh,LightSshClient.Desktop',
    [string]$Severity = 'warn',

    [switch]$All,
    [string[]]$Group = @(),
    [string]$Test = '',

    [string]$CleanTarget = '',
    [int]$OlderThanDays = 7,
    [switch]$Apply,
    [switch]$List,
    [string]$DeleteRun = '',

    [string]$OutputPath = '',
    [switch]$Help,
    [switch]$NoRender
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$toolsDir = $PSScriptRoot
$devLibDir = Join-Path $toolsDir 'dev-lib'
Push-Location $repoRoot

# Thin dispatcher: shared helpers + one module per command, all in-process.
. (Join-Path $devLibDir '_common.ps1')
$devCommands = @('build', 'fuzz', 'profile', 'bench', 'analyze', 'format', 'clean', 'test', 'install-hooks', 'linux-parity')
foreach ($module in $devCommands) { . (Join-Path $devLibDir "$module.ps1") }

function Show-CommandHelp([string]$Key) {
    $body = Get-CommandHelp -Name $Key
    if (-not $body) {
        # Fail-safe when docs/development/dev-commands.md (or a key) is absent.
        Write-Output 'dev.ps1 commands: build fuzz profile bench analyze format clean test install-hooks linux-parity'
        Write-Output 'Help documentation: docs/development/dev-commands.md'
        exit 0
    }
    Show-RenderedText -Text $body -NoRender:$NoRender
    exit 0
}

try {
    # Help wins over dispatch: '<cmd> help', 'help', '-Help' must never leak
    # the literal 'help' into clean/build/test argument handling.
    if ($Help -or $Command -eq 'help' -or ($Command -eq '' -and $SubTarget -eq 'help')) {
        $key = if ($Command -in $devCommands) { $Command } else { 'general' }
        Show-CommandHelp $key
    }
    if ($Command -eq '') { Show-CommandHelp 'general' }
    if ($SubTarget -eq 'help' -and $Command -in $devCommands) { Show-CommandHelp $Command }

    switch ($Command.ToLowerInvariant()) {
        'build'          { Invoke-DevBuild }
        'fuzz'           { Invoke-DevFuzz }
        'profile'        { Invoke-DevProfile }
        'bench'          { Invoke-DevBench }
        'analyze'        { Invoke-DevAnalyze }
        'format'         { Invoke-DevFormat }
        'clean'          { Invoke-DevClean }
        'test'           { Invoke-DevTest }
        'install-hooks'  { Invoke-DevInstallHooks }
        'linux-parity'   { Invoke-DevLinuxParity }
        default { throw "unknown command '$Command'. use: build fuzz profile bench analyze format clean test install-hooks linux-parity" }
    }
}
finally {
    Pop-Location
}
