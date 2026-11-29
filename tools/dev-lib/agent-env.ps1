# Dev command module 'agent-env' — read-only, cross-platform environment gatherer (0.1.30).
# Source spec: docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md
# No side effects: no builds, no campaigns, no installs, no git writes.
. (Join-Path $PSScriptRoot '_common.ps1')

$script:AgentEnvSections = @(
    'repo', 'paths', 'toolchain', 'env', 'config', 'baseline', 'versions', 'notes'
)

$script:AgentEnvEnvNames = @(
    'LIGHTSSH_DEBUG', 'RIG_DEBUG', 'SSH_AUTH_SOCK',
    'DOTNET_ROOT', 'DOTNET_CLI_TELEMETRY_OPTOUT', 'DOTNET_NOLOGO', 'NUGET_PACKAGES',
    'HTTP_PROXY', 'HTTPS_PROXY', 'ALL_PROXY', 'NO_PROXY',
    'HOME', 'USERPROFILE', 'PATH', 'SHELL', 'PSModulePath',
    'WSL_DISTRO_NAME', 'WSL_INTEROP', 'DISPLAY', 'XDG_RUNTIME_DIR'
)

# Values from these names are NEVER emitted — only set|unset is reported.
$script:AgentEnvSensitive = @('SSH_AUTH_SOCK', 'HTTP_PROXY', 'HTTPS_PROXY', 'ALL_PROXY', 'NO_PROXY')
# Non-sensitive DOTNET_* values are allowed; everything else is name-only.
$script:AgentEnvValueAllow = @('DOTNET_ROOT', 'DOTNET_CLI_TELEMETRY_OPTOUT', 'DOTNET_NOLOGO', 'NUGET_PACKAGES')

$script:AgentEnvPins = @{
    'versions.pwsh'               = '7.6.10'
    'versions.dotnet_sdk'         = '10.0.404'
    'versions.just'               = '1.59.0'
    'versions.bun'                = '1.4.5'
    'versions.sharpfuzz'          = '2.2.0'
    'versions.libfuzzer_dotnet'   = '2025.05.02.0904'
    'versions.benchmarkdotnet'    = '0.15.8'
    'versions.roslynator_cli'     = '1.0.1'
    'versions.perfview'           = '4.0.2'
    'versions.pandoc'             = '3.14'
    'versions.speedscope'         = '1.25.0'
    'versions.psscriptanalyzer'   = '1.25.0'
    'versions.xunit_v3'           = '3.2.2'
}

function Get-DevHomeDir {
    if ($env:HOME) { return $env:HOME }
    if ($env:USERPROFILE) { return $env:USERPROFILE }
    return 'unknown'
}

function Get-DevToolSource {
    param([string]$Name)
    $cmd = Get-Command -Name $Name -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    # Global .NET tools are installed but deliberately off PATH (0.1.19+).
    # $home would collide with the read-only $HOME automatic variable.
    $homeDir = Get-DevHomeDir
    foreach ($suffix in @(".dotnet/tools/$Name.exe", ".dotnet/tools/$Name")) {
        $candidate = Join-Path $homeDir $suffix
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    return ''
}

function Get-DevAgentEnvData {
    $data = [ordered]@{}

    # repo — porcelain status is captured but never acted upon.
    $data['repo.root'] = $repoRoot
    $branch = @(& git -C $repoRoot rev-parse --abbrev-ref HEAD 2>$null)
    $data['repo.branch'] = if ($branch.Count -gt 0) { $branch[0] } else { 'unknown' }
    $head = @(& git -C $repoRoot rev-parse --short HEAD 2>$null)
    $data['repo.head'] = if ($head.Count -gt 0) { $head[0] } else { 'unknown' }
    $status = @(& git -C $repoRoot status --short 2>$null)
    $data['repo.status_count'] = $status.Count
    $data['repo.status'] = if ($status.Count -gt 0) { ($status -join ' | ') } else { 'clean' }
    $hooks = @(& git -C $repoRoot config --get core.hooksPath 2>$null)
    $data['repo.hooks_path'] = if ($hooks.Count -gt 0) { $hooks[0] } else { 'unset' }
    $user = @(& git -C $repoRoot config user.name 2>$null)
    $email = @(& git -C $repoRoot config user.email 2>$null)
    $data['repo.identity_configured'] = if ($user.Count -gt 0 -and $email.Count -gt 0) { 'true' } else { 'false' }

    # paths — agent-facing absolute locations.
    $data['paths.repo_root'] = $repoRoot
    $data['paths.tools'] = $toolsDir
    $data['paths.dev_lib'] = $devLibDir
    $data['paths.slnx'] = Join-Path $repoRoot 'CsSshClient.slnx'
    $data['paths.docs'] = Join-Path $repoRoot 'docs'
    $data['paths.temp'] = if ($env:TEMP) { $env:TEMP } elseif ($env:TMPDIR) { $env:TMPDIR } else { 'unknown' }
    $data['paths.ps_config'] = Join-Path (Get-DevHomeDir) '.config/powershell'

    # toolchain — identical keys on every OS; absent/unknown for missing data.
    foreach ($name in @('pwsh', 'dotnet', 'git', 'just', 'bun', 'bunx', 'ssh', 'grep', 'jq', 'yq', 'pandoc', 'winget', 'cargo', 'wsl')) {
        $source = Get-DevToolSource -Name $name
        $data["toolchain.$name"] = if ($source) { 'present' } else { 'absent' }
        # Always emit the source key so Windows and Linux expose identical keys;
        # absent tools report the literal 'absent' rather than omitting the key.
        $data["toolchain.$name.source"] = if ($source) { $source } else { 'absent' }
    }
    $dotnetSource = Get-DevToolSource -Name 'dotnet'
    if ($dotnetSource) {
        $sdk = @(& $dotnetSource --version 2>$null)
        $data['toolchain.dotnet_sdk'] = if ($sdk.Count -gt 0) { $sdk[0] } else { 'unknown' }
        $runtime = @(& $dotnetSource --list-runtimes 2>$null | Select-String 'Microsoft.NETCore.App' | Select-Object -First 1)
        $m = if ($runtime.Count -gt 0) { [regex]::Match([string]$runtime[0], 'Microsoft\.NETCore\.App\s+(\S+)') } else { $null }
        $data['toolchain.dotnet_runtime'] = if ($m -and $m.Success) { $m.Groups[1].Value } else { 'unknown' }
    }
    else {
        $data['toolchain.dotnet_sdk'] = 'unknown'
        $data['toolchain.dotnet_runtime'] = 'unknown'
    }
    $globalTools = Join-Path (Get-DevHomeDir) '.dotnet/tools'
    $data['toolchain.global_tools_dir'] = $globalTools
    $toolNames = if (Test-Path -LiteralPath $globalTools) {
        @(Get-ChildItem -LiteralPath $globalTools -File | Where-Object { $_.Name -match '^(dotnet-(trace|counters|gcdump|dump)|roslynator|sharpfuzz|dotnet-outdated|ilspycmd)(\.exe)?$' } | ForEach-Object { $_.BaseName } | Sort-Object)
    } else { @() }
    $data['toolchain.global_tools'] = if ($toolNames.Count -gt 0) { ($toolNames -join ',') } else { 'none' }

    # env — names + set|unset; values only for an explicit non-sensitive allowlist.
    foreach ($name in $script:AgentEnvEnvNames) {
        $value = [Environment]::GetEnvironmentVariable($name)
        $isSet = -not [string]::IsNullOrEmpty($value)
        $data["env.$name"] = if ($isSet) { 'set' } else { 'unset' }
        # Allowlisted values are emitted on every OS with 'unset' for missing
        # variables; sensitive names never get a value key at all.
        if ($name -in $script:AgentEnvValueAllow) {
            $data["env.$name.value"] = if ($isSet) { $value } else { 'unset' }
        }
    }

    # config — read the authoritative JSON manifests (no writes).
    $groupsPath = Join-Path $toolsDir 'test-groups.json'
    $targetsPath = Join-Path $toolsDir 'fuzz-targets.json'
    $fuzzCfgPath = Join-Path $toolsDir 'fuzz-config.json'
    if (Test-Path -LiteralPath $groupsPath) {
        $g = Get-Content -LiteralPath $groupsPath -Raw | ConvertFrom-Json
        $data['config.test_groups'] = @($g.groups.PSObject.Properties).Count
    } else { $data['config.test_groups'] = 'unknown' }
    if (Test-Path -LiteralPath $targetsPath) {
        $t = Get-Content -LiteralPath $targetsPath -Raw | ConvertFrom-Json
        $data['config.fuzz_targets_enabled'] = @($t.targets | Where-Object enabled).Count
    } else { $data['config.fuzz_targets_enabled'] = 'unknown' }
    if (Test-Path -LiteralPath $fuzzCfgPath) {
        $f = Get-Content -LiteralPath $fuzzCfgPath -Raw | ConvertFrom-Json
        $data['config.fuzz_seconds'] = if ($f.defaults.seconds) { $f.defaults.seconds } else { 'unknown' }
        $data['config.fuzz_max_len'] = if ($f.defaults.max_len) { $f.defaults.max_len } else { 'unknown' }
    } else {
        $data['config.fuzz_seconds'] = 'unknown'
        $data['config.fuzz_max_len'] = 'unknown'
    }
    $data['config.source'] = 'tools/test-groups.json, tools/fuzz-targets.json, tools/fuzz-config.json'

    # baseline — documented 0.1.29 numbers; the current script count is derived.
    $data['baseline.source'] = 'docs/exes-env.md'
    $data['baseline.build_warnings'] = 0
    $data['baseline.tests_total'] = 644
    $data['baseline.tests_core'] = 87
    $data['baseline.tests_ssh'] = 105
    $data['baseline.tests_terminal'] = 373
    $data['baseline.tests_desktop'] = 79
    $data['baseline.ps1_files'] = @(Get-ChildItem -LiteralPath $toolsDir -Recurse -File -Filter '*.ps1').Count
    $data['baseline.just_recipes'] = 25

    # versions — pins from docs/exes-env.md; never probed by installing anything.
    $data['versions.source'] = 'docs/exes-env.md'
    foreach ($entry in $script:AgentEnvPins.GetEnumerator() | Sort-Object Key) {
        $data[$entry.Key] = $entry.Value
    }

    # notes — gotchas an agent would otherwise rediscover the hard way.
    $data['notes.replay_syntax'] = 'Fuzz.exe <file> --target=<name> (file FIRST)'
    $data['notes.debug_optin'] = 'LIGHTSSH_DEBUG=1|2|3, RIG_DEBUG=1|2|3'
    $data['notes.puttygen'] = 'puttygen.exe --version opens GUI and hangs; never use as CLI check'
    $data['notes.rig'] = 'rig needs LAN sshd 192.168.0.12; manual only, never an automated gate'
    $data['notes.no_secrets'] = 'proxy/SSH_AUTH_SOCK values and passphrases are never emitted'

    return $data
}

function ConvertTo-DevAgentEnvText {
    param([System.Collections.IDictionary]$Data)
    $lines = [System.Collections.Generic.List[string]]::new()
    foreach ($key in $Data.Keys) {
        $value = $Data[$key]
        if ($value -is [array]) { $value = $value -join '|' }
        $lines.Add("$key=$value")
    }
    return ($lines -join [Environment]::NewLine)
}

function Invoke-DevAgentEnv {
    if ($List) {
        # Read-only catalog: no probing, no git command, no artifact.
        foreach ($section in $script:AgentEnvSections) { Write-Output "SECTION $section" }
        Write-Output "REDACTION set|unset only for: $($script:AgentEnvSensitive -join ',')"
        Write-Output "REDACTION values allowed for: $($script:AgentEnvValueAllow -join ',')"
        Write-Output "FORMATS keyvalue (default) | json (one object, identical keys)"
        exit 0
    }

    $data = Get-DevAgentEnvData
    $text = if ($Format -eq 'json') {
        ($data | ConvertTo-Json -Depth 6 -Compress)
    } else {
        ConvertTo-DevAgentEnvText -Data $data
    }

    # Defensive final guard: a raw proxy/socket value must never reach an
    # agent, even if an allowlist is extended later by mistake.
    foreach ($name in $script:AgentEnvSensitive) {
        $secret = [Environment]::GetEnvironmentVariable($name)
        if (-not [string]::IsNullOrEmpty($secret) -and $text.Contains($secret)) {
            $text = $text.Replace($secret, '***')
        }
    }

    Write-Output $text

    $savePath = if ($SaveTo) { $SaveTo } elseif ($OutputPath) { $OutputPath } else { '' }
    if ($savePath) {
        $reportPath = if ([System.IO.Path]::IsPathRooted($savePath)) { $savePath }
                      else { Join-Path $repoRoot $savePath }
        if ($savePath -eq '.') {
            $runDir = Join-Path $toolsDir ".analysis/runs/$(Stamp)-agent-env"
            New-Item -ItemType Directory -Force -Path $runDir | Out-Null
            $reportPath = Join-Path $runDir 'agent-env-for-agent.md'
        }
        else {
            $parent = Split-Path -Path $reportPath -Parent
            if ($parent -and -not (Test-Path -LiteralPath $parent)) {
                New-Item -ItemType Directory -Force -Path $parent | Out-Null
            }
        }
        Write-Report -Path $reportPath -Content $text
    }

    exit 0
}
