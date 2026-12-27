param(
    [Parameter(Position = 0)]
    [string]$Command = '',

    [Parameter(Position = 1)]
    [string]$SubTarget = '',

    [string]$Config = 'Debug',
    [string]$Rid = 'win-x64',

    [string]$Target = 'terminal',
    [string]$InputFile = '',
    [string]$ReportDir = '',

    [switch]$Strict,

    # rig (manual-only live sshd probe).
    [string]$Scenario = '',
    [int]$DebugLevel = 0,
    [string[]]$IdentityFile = @(),
    [string]$IdentityAgent = '',
    [switch]$IdentitiesOnly,

    [int]$Seconds = 60,
    [int]$MaxLen = 65536,

    [string]$Mode = 'all',

    [int]$ProcessId = 0,
    [string]$ProcessName = 'CsSshClient',

    [string]$Filter = '*',
    [string]$Project = 'tools/Benchmarks/CsSshClient.Benchmarks.csproj',

    [string]$AnalyzeMode = 'Gate',

    [string]$Projects = 'CsSshClient.Core,CsSshClient.Ssh,CsSshClient.Desktop',
    [string]$Severity = 'warn',

    # quality-report (0.2.36) lizard/jscpd thresholds.
    [int]$CcnThreshold = 15,
    [int]$LengthThreshold = 80,

    # check-skipped-tests (0.2.36) TRX skip-audit policy.
    [string[]]$TrxPath = @(),
    [string]$AllowlistPath = '',

    # lint scope/settings (0.1.30). -Severity is shared with format, which uses
    # dotnet values; lint interprets its default 'warn' as Error+Warning.
    [string]$Path = '',
    [string]$Settings = '',

    # agent-env output shape (0.1.30).
    [string]$Format = 'keyvalue',

    [switch]$All,
    [string[]]$Group = @(),
    [string]$Test = '',
    [switch]$ListGroups,

    [string]$CleanTarget = '',
    [int]$OlderThanDays = 7,
    [switch]$Apply,
    [switch]$List,
    [string]$DeleteRun = '',
    [string]$ResultsDir = '',

    [string]$OutputPath = '',
    [string]$SaveTo = '',
    [switch]$Help,
    [switch]$NoRender,

    # dump-capture (0.1.40): native crash dump helper. -DryRun prints the
    # resolved procdump command without launching anything; -ApplyWer/-RemoveWer
    # manage the per-image WER LocalDumps key (elevated, never silent).
    [string]$DumpDir = '',
    [int]$DumpCount = 1,
    [string]$AppPath = '',
    [string[]]$AppArgs = @(),
    [switch]$DryRun,
    [switch]$ApplyWer,
    [switch]$RemoveWer,

    # Captures unknown switches/positionals so they get a friendly error
    # instead of PowerShell's parameter-binding diagnostic (exit 1).
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Rest = @()
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$toolsDir = $PSScriptRoot
$devLibDir = Join-Path $toolsDir 'dev-lib'
Push-Location $repoRoot

# Thin dispatcher: shared helpers + one module per command, all in-process.
. (Join-Path $devLibDir '_common.ps1')
# Sorted alphabetically by command name: this is the single catalog used by
# dispatch, validation and fallback help.
$devCommands = @('agent-env', 'analyze', 'audit', 'bench', 'build', 'check', 'check-security', 'check-skipped-tests', 'clean', 'conformance', 'dump-capture', 'format', 'fuzz', 'fuzz-repro', 'glyph-audit', 'install-hooks', 'lint', 'linux-parity', 'profile', 'quality-report', 'rig', 'test')
foreach ($module in $devCommands) {
    # Standalone scripts with their own param blocks (fuzz-repro, audit) get a
    # separate front-end module so dot-sourcing cannot shadow dev.ps1 params.
    $moduleFile = switch ($module) {
        'fuzz-repro' { 'fuzz-repro-command.ps1' }
        'audit'      { 'audit-wrapper.ps1' }
        default      { "$module.ps1" }
    }
    . (Join-Path $devLibDir $moduleFile)
}

function Show-CommandHelp([string]$Key) {
    $body = Get-CommandHelp -Name $Key
    if (-not $body) {
        # Fail-safe when docs/development/dev-commands.md (or a key) is absent.
        Write-Output "dev.ps1 commands: $($devCommands -join ' ')"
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
        $key = if ($Command -in $devCommands) { $Command }
               elseif ($Command -eq 'help' -and $SubTarget -in $devCommands) { $SubTarget }
               else { 'general' }
        Show-CommandHelp $key
    }
    if ($Command -eq '') {
        if ($List) { Show-DevEnumeration; exit 0 }
        Show-CommandHelp 'general'
    }
    if ($SubTarget -eq 'help' -and $Command -in $devCommands) { Show-CommandHelp $Command }

    # Extra/unknown arguments are bound into $Rest; fail before any command body.
    if ($Rest.Count -gt 0) {
        $bad = @($Rest | Where-Object { $_ -like '-*' } | Select-Object -First 1)
        $detail = if ($bad.Count -gt 0) { "unknown switch '$($bad[0])'" }
                  else { "unexpected argument '$($Rest[0])'" }
        Write-DevError -Message "$detail; run '$Command help' for valid arguments" -Command $Command
        exit 2
    }

    # Reject nonsense before any command body runs; validation is data-driven in
    # _common.ps1 and mirrors the Switches table in dev-commands.md.
    $problem = Test-DevCommandArgument -Command $Command -Bound $PSBoundParameters -ValidCommands $devCommands
    if ($problem) {
        $hint = if ($problem -like 'unknown command*') { '' } else { $Command }
        Write-DevError -Message $problem -Command $hint
        exit 2
    }

    # Command modules read this to distinguish explicit selectors from defaults.
    $script:DevBoundParams = $PSBoundParameters

    switch ($Command.ToLowerInvariant()) {
        'build'          { Invoke-DevBuild }
        'fuzz'           { Invoke-DevFuzz }
        'fuzz-repro'     { Invoke-DevFuzzRepro }
        'profile'        { Invoke-DevProfile }
        'quality-report' { Invoke-DevQualityReport }
        'bench'          { Invoke-DevBench }
        'analyze'        { Invoke-DevAnalyze }
        'format'         { Invoke-DevFormat }
        'lint'           { Invoke-DevLint }
        'audit'          { Invoke-DevAudit }
        'check-security' { Invoke-DevCheckSecurity }
        'check-skipped-tests' { Invoke-DevCheckSkippedTest }
        'conformance'    { Invoke-DevConformance }
        'rig'            { Invoke-DevRig }
        'agent-env'      { Invoke-DevAgentEnv }
        'clean'          { Invoke-DevClean }
        'test'           { Invoke-DevTest }
        'install-hooks'  { Invoke-DevInstallHook }
        'linux-parity'   { Invoke-DevLinuxParity }
        'dump-capture'   { Invoke-DevDumpCapture }
        'glyph-audit'    { Invoke-DevGlyphAudit }
        'check'          { Invoke-DevCheck }
        default {
            Write-DevError -Message "unknown command '$Command'. valid: $($devCommands -join ' ')"
            exit 2
        }
    }
}
catch {
    # Any escaped throw becomes a short diagnostic, never a stack trace.
    Write-DevError -Message $_.Exception.Message -Command $Command
    exit 2
}
finally {
    Pop-Location
}

