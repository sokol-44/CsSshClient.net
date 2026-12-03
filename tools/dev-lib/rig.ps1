# Dev command module 'rig' — manual-only wrapper for the live LAN RigProbe (0.1.30).
# Source spec: docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md
# Never an automated gate: RigProbe mutates remote state and needs the LAN sshd.
. (Join-Path $PSScriptRoot '_common.ps1')

$script:DevRigScenarios = @(
    'password-auth', 'key-auth-ed25519', 'key-auth-ppk-v3', 'sigwinch-resize',
    'alt-screen-vim', 'htop-render', 'htop-capture', 'htop-replay', 'tmux-resize',
    'profile-restart-roundtrip', 'flood-ctrl-c', 'urandom-fuzz', 'vttest-first-screen',
    'vttest-menu1', 'vttest-menu1-replay', 'vttest-menu2', 'vttest-menu3', 'wide-chars',
    'ncurses-vidputs', 'ncurses-sgr', 'ncurses-demo', 'ncurses-worm', 'ncurses-rain',
    'ncurses-tclock', 'ncurses-dots', 'wrong-passphrase-retry', 'tofu-first-use-persist',
    'tofu-mismatch-reject', 'big-transfer', 'connect-timeout', 'urandom-replay',
    'debug-events', 'cli-options', 'agent-custom-pipe', 'agent-system-listing',
    'agent-fallback', 'keepalive-interval', 'connect-timeout-override', 'osc-colors',
    'forward-local', 'forward-remote', 'forward-dynamic', 'forward-gateway',
    'forward-exit-on-failure', 'proxy-forced-bad', 'proxyjump-two-hop',
    'sftp-put-get', 'sftp-list-delete', 'scp-put-get', 'render-png-capture'
)

function Invoke-DevRig {
    if ($List) {
        # Read-only catalog: no connection is made and no artifact is written.
        Write-Output "ENUM rig scenarios=$($script:DevRigScenarios.Count) endpoint=192.168.0.12:22 user=testbash"
        foreach ($name in $script:DevRigScenarios) { Write-Output "SCENARIO $name" }
        Write-Output 'ENV RIG_DEBUG=1|2|3; URANDOM_NORESET|URANDOM_MIN|URANDOM_TAIL|URANDOM_WHOLE; SSH_AUTH_SOCK (agent scenarios)'
        Write-Output 'AUTH -IdentityFile <path[]> (--key), -IdentityAgent none|system|<path> (--agent), -IdentitiesOnly'
        Write-Output 'BASELINE 39/39 PASS on the LAN rig; baseline.source=docs/project-prompts/0.1.0/06'
        exit 0
    }

    # Explicit key paths must exist; default %TEMP%\rig-keys files are allowed
    # to be absent because RigProbe already skips those scenarios.
    $keys = @($IdentityFile)
    foreach ($key in $keys) {
        $resolved = if ([System.IO.Path]::IsPathRooted($key)) { $key } else { Join-Path $repoRoot $key }
        if (-not (Test-Path -LiteralPath $resolved)) {
            Write-DevError -Message "-IdentityFile '$key' does not exist" -Command 'rig'
            exit 2
        }
    }

    # 0.1.38 T6: never debug a hung client in parallel with a capture. Signal
    # it first (state dump + graceful exit); force-kill is a recorded fallback.
    $signalLines = @()
    $holders = @(Get-DevLockedProcess -OutputDirectory 'release/debug')
    if ($holders.Count -gt 0) {
        Write-Output "rig: client holds release/debug (pid $($holders.Id -join ',')); signalling"
        foreach ($result in @(Invoke-DevDumpAndExit -ProcessId @($holders.Id) -WaitSeconds 8)) {
            $line = "SIGNAL pid=$($result.Pid) signaled=$($result.Signaled) exited=$($result.Exited) forced=$($result.Forced)"
            $signalLines += $line
            Write-Output $line
        }
    }

    $project = Join-Path $repoRoot 'tools/RigProbe/RigProbe.csproj'
    $childArgs = @('run', '--project', $project, '-c', $Config, '--')
    if ($Scenario) { $childArgs += $Scenario }
    foreach ($key in $keys) {
        $resolved = if ([System.IO.Path]::IsPathRooted($key)) { $key } else { Join-Path $repoRoot $key }
        $childArgs += @('--key', $resolved)
    }
    $agentMode = if ($IdentityAgent) { $IdentityAgent } else { 'none' }
    if ($IdentityAgent) { $childArgs += @('--agent', $IdentityAgent) }
    if ($IdentitiesOnly) { $childArgs += @('--identities-only') }

    # RIG_DEBUG is process-scoped to this wrapper and restored in finally.
    $oldDebug = [Environment]::GetEnvironmentVariable('RIG_DEBUG')
    if ($DebugLevel -gt 0) { [Environment]::SetEnvironmentVariable('RIG_DEBUG', "$DebugLevel") }
    try {
        $raw = @(& dotnet @childArgs 2>&1 | ForEach-Object { $_.ToString() })
        $code = $LASTEXITCODE
    }
    finally {
        [Environment]::SetEnvironmentVariable('RIG_DEBUG', $oldDebug)
    }

    $statusLines = @($raw | Where-Object { $_ -match '^(PASS|FAIL)\s' })
    foreach ($line in $statusLines) { Write-Output $line }
    $offline = @($raw | Where-Object { $_ -match 'SocketException|Connection refused|No such host|Network is unreachable|Timed out' })
    if ($code -ne 0 -and $statusLines.Count -eq 0 -and $offline.Count -gt 0) {
        Write-DevError -Message "rig unreachable at 192.168.0.12:22; check the LAN sshd and network" -Command 'rig'
        exit 2
    }

    $stamp = Stamp
    $runDir = Join-Path $toolsDir ".analysis/runs/$stamp-rig"
    if (-not (Test-Path -LiteralPath $runDir)) { New-Item -ItemType Directory -Force -Path $runDir | Out-Null }
    $savePath = if ($SaveTo) { $SaveTo } elseif ($OutputPath) { $OutputPath } else { '' }
    $reportPath = if ($savePath) {
        if ([System.IO.Path]::IsPathRooted($savePath)) { $savePath } else { Join-Path $repoRoot $savePath }
    } else { Join-Path $runDir 'rig-for-agent.md' }
    $parent = Split-Path -Path $reportPath -Parent
    if ($parent -and -not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }

    $report = [System.Collections.Generic.List[string]]::new()
    $report.Add('# Rig for agent')
    $report.Add('')
    $report.Add('endpoint: 192.168.0.12:22 (user testbash)')
    $report.Add("scenario_filter: $(if ($Scenario) { $Scenario } else { 'all' })")
    $report.Add("config: $Config")
    $report.Add("debug_level: $DebugLevel")
    $report.Add("identity_files: $(if ($keys.Count -gt 0) { ($keys -join ',') } else { 'default %TEMP%/rig-keys (skipped when missing)' })")
    $report.Add("identity_agent: $agentMode")
    $report.Add("identities_only: $(if ($IdentitiesOnly) { 'true' } else { 'false' })")
    $report.Add("exit_code: $code")
    if ($signalLines.Count -gt 0) { $report.AddRange([string[]]$signalLines) } else { $report.Add('SIGNAL none') }
    $report.Add('')
    $report.Add('## Status')
    if ($statusLines.Count -eq 0) { $report.Add('no PASS/FAIL lines') }
    else { $report.AddRange([string[]]$statusLines) }
    Write-Report -Path $reportPath -Content ($report -join [Environment]::NewLine)

    Write-Output "RIG exit=$code report=$reportPath"
    exit $code
}
