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

# 0.1.40 T7: external tools (procdump and friends) live at machine-specific
# paths, so no path is hard-coded here. tools-config.json carries the committed
# schema; tools-config.local.json (gitignored) holds per-machine entries. Both
# are read once per process; the local file wins per tool.
$script:ToolsConfigCache = $null

function Clear-ToolsConfigCache {
    # Test/diagnostic seam: forces the next Get-ToolsConfig to re-read the files.
    $script:ToolsConfigCache = $null
}

function Get-ToolsConfig {
    if ($null -ne $script:ToolsConfigCache) { return $script:ToolsConfigCache }

    # dev-lib lives in tools/, so the repo root is one level up.
    $toolsDir = Split-Path -Parent $devLibDir
    $repoRoot = Split-Path -Parent $toolsDir
    $files = @(
        @{ Path = Join-Path $toolsDir 'tools-config.json'; Source = 'base' },
        @{ Path = Join-Path $toolsDir 'tools-config.local.json'; Source = 'local' }
    )

    $config = @{ Version = 1; Tools = @{} }
    foreach ($entry in $files) {
        $file = $entry.Path
        # Missing files are normal (fresh checkout, no local overrides).
        if (-not (Test-Path -LiteralPath $file)) { continue }

        try {
            $doc = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json
        }
        catch {
            throw "tools config '$file' is not valid JSON: $($_.Exception.Message)"
        }
        if ($null -eq $doc) { throw "tools config '$file' is empty" }

        $versionProperty = $doc.PSObject.Properties['version']
        if ($null -eq $versionProperty) { throw "tools config '$file' is missing 'version'" }
        if ([int]$versionProperty.Value -ne 1) {
            throw "tools config '$file' has unsupported version '$($versionProperty.Value)' (expected 1)"
        }

        $toolsProperty = $doc.PSObject.Properties['tools']
        if ($null -eq $toolsProperty -or $null -eq $toolsProperty.Value) { continue }

        # Unknown tool names are kept (the caller decides what it needs);
        # unknown top-level keys are ignored on purpose.
        foreach ($tool in $toolsProperty.Value.PSObject.Properties) {
            $spec = $tool.Value
            $path = $null
            $toolArgs = @()
            $toolEnv = @{}
            if ($null -ne $spec) {
                $pathProperty = $spec.PSObject.Properties['path']
                if ($null -ne $pathProperty -and -not [string]::IsNullOrWhiteSpace([string]$pathProperty.Value)) {
                    $path = [string]$pathProperty.Value
                    # Repo-relative paths resolve against the repo root so the
                    # config stays portable between checkouts.
                    if (-not [System.IO.Path]::IsPathRooted($path)) {
                        $path = Join-Path $repoRoot $path
                    }
                }
                $argsProperty = $spec.PSObject.Properties['args']
                if ($null -ne $argsProperty -and $null -ne $argsProperty.Value) {
                    $toolArgs = @($argsProperty.Value)
                }
                $envProperty = $spec.PSObject.Properties['env']
                if ($null -ne $envProperty -and $null -ne $envProperty.Value) {
                    foreach ($variable in $envProperty.Value.PSObject.Properties) {
                        $toolEnv[$variable.Name] = [string]$variable.Value
                    }
                }
            }
            # Local wins per tool: whole entry replaces the base entry.
            $config.Tools[$tool.Name] = @{
                Path   = $path
                Args   = $toolArgs
                Env    = $toolEnv
                Source = $entry.Source
                File   = $file
            }
        }
    }

    $script:ToolsConfigCache = $config
    return $config
}

# 0.1.40 T7: resolves an external tool without hard-coded search paths.
# Precedence (first existing hit wins): -ExplicitPath > environment variable >
# tools-config.local.json > tools-config.json > PATH. Returns $null (and prints
# the full five-source trace plus guidance) when nothing is found. -DryRun
# always prints the trace without launching anything.
function Resolve-ExternalTool {
    param(
        [Parameter(Mandatory = $true)] [string] $Name,
        [string] $ExplicitPath,
        [string] $EnvVar,
        [switch] $DryRun
    )

    $config = Get-ToolsConfig
    $candidates = @()

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        $candidates += [PSCustomObject]@{ Source = 'explicit'; Value = $ExplicitPath }
    }
    if (-not [string]::IsNullOrWhiteSpace($EnvVar)) {
        $value = [Environment]::GetEnvironmentVariable($EnvVar)
        if (-not [string]::IsNullOrWhiteSpace($value)) {
            $candidates += [PSCustomObject]@{ Source = "env:$EnvVar"; Value = $value }
        }
    }
    foreach ($sourceName in @('local', 'base')) {
        if ($config.Tools.ContainsKey($Name)) {
            $tool = $config.Tools[$Name]
            if ($tool.Source -eq $sourceName -and -not [string]::IsNullOrWhiteSpace($tool.Path)) {
                $candidates += [PSCustomObject]@{ Source = "config:$sourceName"; Value = $tool.Path }
            }
        }
    }
    $onPath = Get-Command $Name -ErrorAction SilentlyContinue
    if ($onPath) {
        $candidates += [PSCustomObject]@{ Source = 'path'; Value = $onPath.Source }
    }

    # Lazy validation: only the use site touches the filesystem, so a dead
    # entry cannot break unrelated commands.
    $trace = foreach ($candidate in $candidates) {
        [PSCustomObject]@{
            Source = $candidate.Source
            Value  = $candidate.Value
            Exists = Test-Path -LiteralPath $candidate.Value
        }
    }

    if ($DryRun) {
        Write-Information -InformationAction Continue "tool '$Name' resolution:"
        if ($null -eq $trace -or @($trace).Count -eq 0) {
            Write-Information -InformationAction Continue '  (no candidate configured)'
        }
        foreach ($row in @($trace)) {
            $state = if ($row.Exists) { 'exists' } else { 'missing' }
            Write-Information -InformationAction Continue "  $($row.Source): $($row.Value) [$state]"
        }
    }

    $chosen = @($trace) | Where-Object { $_.Exists } | Select-Object -First 1
    if ($chosen) {
        Write-Information -InformationAction Continue "tool '$Name' -> $($chosen.Value) (source=$($chosen.Source))"
        return [PSCustomObject]@{
            Path       = $chosen.Value
            Source     = $chosen.Source
            Candidates = @($trace)
        }
    }

    Write-Information -InformationAction Continue "tool '$Name' not found. Checked, in order:"
    Write-Information -InformationAction Continue '  1. -ExplicitPath parameter (absolute path to the executable)'
    Write-Information -InformationAction Continue "  2. environment variable $(if ($EnvVar) { $EnvVar } else { '<none supplied>' })"
    Write-Information -InformationAction Continue "  3. tools/tools-config.local.json -> tools.$Name.path (gitignored, per machine)"
    Write-Information -InformationAction Continue "  4. tools/tools-config.json -> tools.$Name.path (committed, shared)"
    Write-Information -InformationAction Continue "  5. PATH (Get-Command $Name)"
    Write-Information -InformationAction Continue "  Set one of them; the local file is the recommended place for a machine path."
    return $null
}

# 0.1.31: wine is optional on Linux. Check it at runtime instead of assuming a
# Windows-only binary can run; cache the result per process. No hardcoded path.
$script:WineAvailable = $null
function Test-WineAvailable {
    if ($null -ne $script:WineAvailable) { return $script:WineAvailable }
    $cmd = Get-Command wine -ErrorAction SilentlyContinue
    if (-not $cmd) {
        $script:WineAvailable = $false
        return $false
    }
    try {
        # wine --version prints e.g. "wine-10.0 (Debian 10.0~repack-6)".
        $version = @(& $cmd.Source --version 2>&1) -join ' '
        $script:WineAvailable = ($version -match 'wine-\d')
    }
    catch {
        # Found but unusable: treat as absent, never guess a wine invocation.
        $script:WineAvailable = $false
    }
    return $script:WineAvailable
}

function Write-Report([string]$Path, [string]$Content) {
    $Content | Set-Content -LiteralPath $Path -Encoding UTF8
    Write-Output "===== $Path ====="
    Get-Content -LiteralPath $Path
    Write-Output "===== END $Path ====="
}

# 0.1.38 T4/T6: signal a hung client, wait a bounded interval, verify exit,
# and force-kill ONLY after the signal path failed. Shared by build/rig.
function Invoke-DevDumpAndExit {
    param(
        [Parameter(Mandatory = $true)] [int[]] $ProcessId,
        [int] $WaitSeconds = 10
    )
    $results = @()
    foreach ($procId in $ProcessId) {
        $signaled = $false
        $proc = Get-Process -Id $procId -ErrorAction SilentlyContinue
        if (-not $proc) {
            $results += [PSCustomObject]@{ Pid = $procId; Signaled = $false; Exited = $true; Forced = $false }
            continue
        }

        if ($IsWindows -or $env:OS -eq 'Windows_NT') {
            try {
                $dumpEvent = [System.Threading.EventWaitHandle]::OpenExisting('Global\CsSshClient_DumpAndExit')
                try { [void]$dumpEvent.Set() } finally { $dumpEvent.Dispose() }
                $signaled = $true
            }
            catch [System.Threading.WaitHandleCannotBeOpenedException] {
                # No listener (older build or already exiting): fall through.
                $signaled = $false
            }
        }
        else {
            try {
                & /bin/kill -USR1 $procId 2>$null
                $signaled = ($LASTEXITCODE -eq 0)
            }
            catch {
                $signaled = $false
            }
        }

        $exited = $false
        try { $exited = $proc.WaitForExit($WaitSeconds * 1000) } catch { $exited = $false }
        if (-not $exited) {
            $proc = Get-Process -Id $procId -ErrorAction SilentlyContinue
            $exited = ($null -eq $proc)
        }
        $forced = $false
        if (-not $exited) {
            # Recorded as an ignored-signal case before the last resort.
            Stop-Process -Id $procId -Force -ErrorAction SilentlyContinue
            $forced = $true
        }
        $results += [PSCustomObject]@{ Pid = $procId; Signaled = $signaled; Exited = $exited; Forced = $forced }
    }
    return $results
}

# 0.1.38 T6: processes running from a published output directory hold its DLLs
# and make MSBuild emit MSB3021. Detect by executable path, not by name alone.
function Get-DevLockedProcess {
    param([Parameter(Mandatory = $true)] [string] $OutputDirectory)
    $full = if ([System.IO.Path]::IsPathRooted($OutputDirectory)) {
        $OutputDirectory
    } else {
        Join-Path $repoRoot $OutputDirectory
    }
    $found = @()
    foreach ($name in @('CsSshClient.Desktop', 'CsSshClient')) {
        foreach ($proc in @(Get-Process -Name $name -ErrorAction SilentlyContinue)) {
            try {
                if ($proc.Path -and $proc.Path.StartsWith($full, [System.StringComparison]::OrdinalIgnoreCase)) {
                    $found += $proc
                }
            }
            catch {
                # A protected process path is not evidence of a DLL lock.
                continue
            }
        }
    }
    return $found
}

function Invoke-PwshFile {
    param([string]$File, [string[]]$Arguments, [switch]$Capture)
    if ($Capture) {
        # Report-on-failure wrappers need the child's stdout even when the
        # child exits before writing its own file (audit High/Critical path).
        $captured = @(& pwsh -NoProfile -File $File @Arguments 2>&1)
        return [PSCustomObject]@{ ExitCode = $LASTEXITCODE; Output = ($captured -join [Environment]::NewLine) }
    }
    # No ProcessStartInfo object is needed: Start-Process already returns the
    # child handle and we only consume ExitCode after -Wait.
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

# Friendly errors go to stderr with a help hint; no throw/stack trace reaches
# the caller (dev.ps1 catches any remaining throw with the same formatting).
function Write-DevError {
    param([string]$Message, [string]$Command = '')
    [Console]::Error.WriteLine("ERROR $Message")
    $hint = if ($Command) { "pwsh -NoProfile -File tools/dev.ps1 $Command help" }
            else { 'pwsh -NoProfile -File tools/dev.ps1' }
    [Console]::Error.WriteLine("Help: $hint")
}

# Validation data: switches are the union of dev.ps1 params that a command
# actually understands; conflicts are pairs that cannot produce a meaningful
# run. Both are mirrored in docs/development/dev-commands.md (Switches table).
$script:DevAllowedSwitches = @{
    'agent-env'   = @('Format', 'List', 'SaveTo', 'OutputPath', 'NoRender')
    analyze       = @('AnalyzeMode', 'Projects', 'List', 'NoRender')
    audit         = @('ReportDir', 'List', 'SaveTo', 'OutputPath', 'NoRender')
    bench         = @('Filter', 'Project', 'NoRender')
    build         = @('Config', 'Rid', 'List', 'NoRender')
    check         = @('Config', 'Severity', 'NoRender')
    'check-security'     = @('NoRender')
    'check-skipped-tests' = @('TrxPath', 'AllowlistPath', 'NoRender')
    clean         = @('SubTarget', 'CleanTarget', 'Target', 'OlderThanDays', 'List', 'Apply', 'DeleteRun', 'NoRender')
    conformance   = @('Config', 'Filter', 'Strict', 'List', 'SaveTo', 'OutputPath', 'NoRender')
    'dump-capture'  = @('DumpDir', 'DumpCount', 'Seconds', 'AppPath', 'AppArgs', 'DryRun', 'ApplyWer', 'RemoveWer', 'NoRender')
    format        = @('Severity', 'NoRender')
    fuzz          = @('Target', 'Seconds', 'MaxLen', 'List', 'NoRender')
    'fuzz-repro'  = @('Target', 'InputFile', 'All', 'List', 'NoRender')
    'glyph-audit'   = @('Config', 'Filter', 'List', 'NoRender')
    'install-hooks' = @('NoRender')
    lint          = @('Path', 'Severity', 'Settings', 'List', 'SaveTo', 'OutputPath', 'NoRender')
    'linux-parity'  = @('OutputPath', 'NoRender')
    profile       = @('Mode', 'ProcessId', 'ProcessName', 'Seconds', 'List', 'NoRender')
    'quality-report' = @('Path', 'CcnThreshold', 'LengthThreshold', 'NoRender')
    rig           = @('Scenario', 'Config', 'DebugLevel', 'IdentityFile', 'IdentityAgent', 'IdentitiesOnly', 'List', 'SaveTo', 'OutputPath', 'NoRender')
    test          = @('All', 'Group', 'Test', 'ListGroups', 'List', 'SaveTo', 'OutputPath', 'ResultsDir', 'NoRender')
}

$script:DevConflicts = @(
    @{ Command = 'clean'; A = 'List';       B = 'Apply';         Reason = '-List is read-only; remove -Apply to list, or remove -List to apply.' }
    @{ Command = 'clean'; A = 'List';       B = 'DeleteRun';     Reason = '-List enumerates dated runs; use -DeleteRun without -List to select one run.' }
    @{ Command = 'clean'; A = 'DeleteRun';  B = 'OlderThanDays'; Reason = '-DeleteRun selects by stamp prefix, so an age cutoff would be ignored.' }
    @{ Command = 'test';  A = 'ListGroups'; B = 'All';           Reason = '-ListGroups only lists groups; remove the run selectors.' }
    @{ Command = 'test';  A = 'ListGroups'; B = 'Group';         Reason = '-ListGroups only lists groups; remove the run selectors.' }
    @{ Command = 'test';  A = 'ListGroups'; B = 'Test';          Reason = '-ListGroups only lists groups; remove the run selectors.' }
    @{ Command = 'test';  A = 'List';       B = 'All';           Reason = '-List only lists groups; remove the run selectors.' }
    @{ Command = 'test';  A = 'List';       B = 'Group';         Reason = '-List only lists groups; remove the run selectors.' }
    @{ Command = 'test';  A = 'List';       B = 'Test';          Reason = '-List only lists groups; remove the run selectors.' }
    @{ Command = 'test';  A = 'All';        B = 'Group';         Reason = '-All runs the whole suite; drop -Group or -All.' }
    @{ Command = 'test';  A = 'All';        B = 'Test';          Reason = '-All runs the whole suite; drop -Test or -All.' }
    @{ Command = 'test';  A = 'Group';      B = 'Test';          Reason = 'Choose logical groups (-Group) or a name filter (-Test), not both.' }
    @{ Command = 'fuzz';  A = 'List';       B = 'Seconds';       Reason = '-List only enumerates targets; remove campaign switches.' }
    @{ Command = 'fuzz-repro'; A = 'All';   B = 'Target';        Reason = '-All replays the five committed seeds; drop -Target.' }
    @{ Command = 'fuzz-repro'; A = 'All';   B = 'InputFile';     Reason = '-All replays the five committed seeds; drop -InputFile.' }
    @{ Command = 'fuzz';  A = 'List';       B = 'MaxLen';        Reason = '-List only enumerates targets; remove campaign switches.' }
    @{ Command = 'profile'; A = 'List';     B = 'Mode';          Reason = '-List only enumerates modes; remove capture switches.' }
    @{ Command = 'profile'; A = 'List';     B = 'Seconds';       Reason = '-List only enumerates modes; remove capture switches.' }
    @{ Command = 'profile'; A = 'List';     B = 'ProcessId';     Reason = '-List only enumerates modes; remove capture switches.' }
    @{ Command = 'profile'; A = 'List';     B = 'ProcessName';   Reason = '-List only enumerates modes; remove capture switches.' }
    @{ Command = 'analyze'; A = 'List';     B = 'AnalyzeMode';   Reason = '-List only enumerates modes; remove analysis switches.' }
    @{ Command = 'analyze'; A = 'List';     B = 'Projects';      Reason = '-List only enumerates modes; remove analysis switches.' }
    @{ Command = 'build';  A = 'List';      B = 'Config';        Reason = '-List only enumerates configs/RIDs; remove publish switches.' }
    @{ Command = 'build';  A = 'List';      B = 'Rid';           Reason = '-List only enumerates configs/RIDs; remove publish switches.' }
    @{ Command = 'lint';   A = 'List';      B = 'Path';          Reason = '-List is read-only; drop the scan scope switches.' }
    @{ Command = 'lint';   A = 'List';      B = 'Severity';      Reason = '-List is read-only; drop the scan scope switches.' }
    @{ Command = 'lint';   A = 'List';      B = 'SaveTo';        Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'lint';   A = 'List';      B = 'OutputPath';    Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'audit';     A = 'List';   B = 'ReportDir';     Reason = '-List is read-only; remove audit switches.' }
    @{ Command = 'audit';     A = 'List';   B = 'SaveTo';        Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'audit';     A = 'List';   B = 'OutputPath';    Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'conformance'; A = 'List'; B = 'Config';        Reason = '-List is read-only; remove run switches.' }
    @{ Command = 'conformance'; A = 'List'; B = 'Filter';        Reason = '-List is read-only; remove run switches.' }
    @{ Command = 'conformance'; A = 'List'; B = 'Strict';        Reason = '-List is read-only; remove run switches.' }
    @{ Command = 'conformance'; A = 'List'; B = 'SaveTo';        Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'conformance'; A = 'List'; B = 'OutputPath';    Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'rig';       A = 'List';   B = 'Scenario';      Reason = '-List is read-only; remove run switches.' }
    @{ Command = 'rig';       A = 'List';   B = 'DebugLevel';    Reason = '-List is read-only; remove run switches.' }
    @{ Command = 'rig';       A = 'List';   B = 'IdentityFile';  Reason = '-List is read-only; remove auth switches.' }
    @{ Command = 'rig';       A = 'List';   B = 'IdentityAgent'; Reason = '-List is read-only; remove auth switches.' }
    @{ Command = 'rig';       A = 'List';   B = 'IdentitiesOnly'; Reason = '-List is read-only; remove auth switches.' }
    @{ Command = 'rig';       A = 'List';   B = 'SaveTo';        Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'rig';       A = 'List';   B = 'OutputPath';    Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'agent-env'; A = 'List';   B = 'Format';        Reason = '-List is read-only; remove output switches.' }
    @{ Command = 'agent-env'; A = 'List';   B = 'SaveTo';        Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'agent-env'; A = 'List';   B = 'OutputPath';    Reason = '-List is read-only; remove the report path.' }
    @{ Command = 'dump-capture'; A = 'ApplyWer'; B = 'RemoveWer'; Reason = '-ApplyWer writes the WER key; -RemoveWer deletes it. Pick one.' }
    @{ Command = 'dump-capture'; A = 'DryRun';   B = 'ApplyWer';  Reason = '-DryRun only prints; remove -ApplyWer to preview, or drop -DryRun to apply.' }
    @{ Command = 'dump-capture'; A = 'DryRun';   B = 'RemoveWer'; Reason = '-DryRun only prints; remove -RemoveWer to preview, or drop -DryRun to apply.' }
)

# Returns null when arguments are usable, otherwise a ready-to-print reason.
# Singular noun in 0.1.30: PSUseSingularNouns; only the local name changed,
# the (Command, Bound, ValidCommands) contract and callers stay identical.
function Test-DevCommandArgument {
    param(
        [string]$Command,
        [System.Collections.IDictionary]$Bound,
        [string[]]$ValidCommands
    )
    if (-not $Command) { return $null }
    $key = $Command.ToLowerInvariant()
    if ($key -notin $ValidCommands) {
        return "unknown command '$Command'. valid: $($ValidCommands -join ' ')"
    }

    $allowed = $script:DevAllowedSwitches[$key]
    foreach ($name in $Bound.Keys) {
        if ($name -in @('Command', 'Help')) { continue }
        if ($name -notin $allowed) {
            return "switch -$name is not valid for '$key'; run '$key help' for its switches"
        }
    }
    foreach ($conflict in $script:DevConflicts) {
        if ($conflict.Command -eq $key -and
            $Bound.ContainsKey($conflict.A) -and $Bound.ContainsKey($conflict.B)) {
            return "${key}: -$($conflict.A) conflicts with -$($conflict.B). $($conflict.Reason)"
        }
    }

    # Allowed values replace [ValidateSet] so bad values get the same friendly
    # error path as every other argument mistake.
    if ($Bound.ContainsKey('Mode') -and $Bound['Mode'] -notin @('trace', 'counters', 'gcdump', 'dump', 'all')) {
        return "invalid -Mode '$($Bound['Mode'])'. allowed: trace, counters, gcdump, dump, all"
    }
    if ($Bound.ContainsKey('AnalyzeMode') -and $Bound['AnalyzeMode'] -notin @('Gate', 'Triage')) {
        return "invalid -AnalyzeMode '$($Bound['AnalyzeMode'])'. allowed: Gate, Triage"
    }
    if ($key -eq 'rig') {
        if ($Bound.ContainsKey('IdentitiesOnly') -and -not $Bound.ContainsKey('IdentityFile')) {
            return "rig: -IdentitiesOnly requires -IdentityFile (IdentitiesOnly=true needs configured keys)."
        }
        if ($Bound.ContainsKey('DebugLevel') -and $Bound['DebugLevel'] -notin 0..3) {
            return "invalid rig -DebugLevel '$($Bound['DebugLevel'])'. allowed: 0, 1, 2, 3"
        }
        if ($Bound.ContainsKey('IdentityAgent') -and $Bound['IdentityAgent'] -notin @('none', 'system')) {
            # Any other token is an explicit named pipe / Unix socket path.
            if ($Bound['IdentityAgent'] -notmatch '[/\\]') {
                return "invalid rig -IdentityAgent '$($Bound['IdentityAgent'])'. allowed: none, system, or a pipe/socket path"
            }
        }
    }
    if ($Bound.ContainsKey('Format') -and $Bound['Format'] -notin @('keyvalue', 'json')) {
        return "invalid -Format '$($Bound['Format'])'. allowed: keyvalue, json"
    }
    # -Severity is shared: lint uses PSScriptAnalyzer severities, format uses
    # dotnet format severities. Validate per command before either body runs.
    if ($Bound.ContainsKey('Severity')) {
        if ($key -eq 'lint' -and $Bound['Severity'] -notin @('Error', 'Warning', 'Information', 'All')) {
            return "invalid lint -Severity '$($Bound['Severity'])'. allowed: Error, Warning, Information, All"
        }
        if ($key -eq 'format' -and $Bound['Severity'] -notin @('info', 'warn', 'error')) {
            return "invalid format -Severity '$($Bound['Severity'])'. allowed: info, warn, error"
        }
    }
    if ($Bound.ContainsKey('Config')) {
        if ($key -in @('conformance', 'rig')) {
            if ($Bound['Config'] -notin @('Debug', 'Release')) {
                return "invalid $key -Config '$($Bound['Config'])'. allowed: Debug, Release"
            }
        }
        elseif ($Bound['Config'] -notin @('Debug', 'Release', 'Both')) {
            return "invalid -Config '$($Bound['Config'])'. allowed: Debug, Release, Both"
        }
    }
    if ($key -eq 'fuzz' -and $Bound.ContainsKey('Target')) {
        $registry = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $devLibDir) 'fuzz-targets.json') -Raw | ConvertFrom-Json
        $names = @($registry.targets | Where-Object enabled | ForEach-Object name) + 'all'
        if ($Bound['Target'] -notin $names) {
            return "invalid fuzz -Target '$($Bound['Target'])'. allowed: $($names -join ', ')"
        }
    }
    if ($key -eq 'clean') {
        $ct = if ($Bound.ContainsKey('SubTarget') -and $Bound['SubTarget']) { $Bound['SubTarget'] }
              elseif ($Bound.ContainsKey('CleanTarget') -and $Bound['CleanTarget']) { $Bound['CleanTarget'] }
              elseif ($Bound.ContainsKey('Target')) { $Bound['Target'] }
              else { '' }
        if ($ct -and $ct -notin @('fuzz', 'profile', 'bench', 'analyze', 'build', 'all')) {
            return "invalid clean target '$ct'. allowed: fuzz, profile, bench, analyze, build, all"
        }
        if (-not $ct -and -not $Bound.ContainsKey('List')) {
            return "clean requires a target (fuzz|profile|bench|analyze|build|all); use 'clean -List' to list all targets"
        }
    }
    if ($key -eq 'test' -and $Bound.ContainsKey('Group')) {
        $manifest = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $devLibDir) 'test-groups.json') -Raw | ConvertFrom-Json
        $groups = @($manifest.groups.PSObject.Properties.Name)
        foreach ($g in @($Bound['Group'])) {
            if ($g -notin $groups) { return "unknown test group '$g'. available: $($groups -join ', ')" }
        }
    }
    return $null
}

# Bare `dev.ps1 -List`: directory of read-only catalogs. No command is run and
# no artifact is created; each named command has its own -List for the details.
# Singular noun in 0.1.30: PSUseSingularNouns; catalog contents and output
# format are unchanged.
function Show-DevEnumeration {
    Write-Output 'ENUMERATIONS read-only (use <command> -List for details)'
    Write-Output 'build   - configs Debug|Release|Both, RIDs win-x64|linux-x64|linux-arm64|osx-x64|osx-arm64'
    Write-Output 'fuzz    - targets from tools/fuzz-targets.json (fuzz -List)'
    Write-Output 'fuzz-repro - five committed seeds (fuzz-repro -List)'
    Write-Output 'profile - modes trace|counters|gcdump|dump|all (profile -List)'
    Write-Output 'analyze - modes Gate|Triage (analyze -List)'
    Write-Output 'lint    - PSScriptAnalyzer rules/suppressions (lint -List)'
    Write-Output 'test    - groups from tools/test-groups.json (test -ListGroups / test -List)'
    Write-Output 'quality-report - lizard/jscpd thresholds (-CcnThreshold, -LengthThreshold; report-first)'
    Write-Output 'check-skipped-tests - TRX skips vs tools/skip-allowlist.json (-TrxPath)'
    Write-Output 'clean   - dated run artifacts by target (clean -List)'
}

