#requires -Version 5.1
# Collects Windows host state and emits a Debian 13 (Trixie) / Fedora dev-env
# setup checklist. Exposed as `dev.ps1 linux-parity`; direct invocation still
# works. Config/data stay in tools/. Synced with 0.2.35 tooling: PSScriptAnalyzer
# lint, quality-report (lizard/jscpd), native libfuzzer-dotnet Linux engine with
# wine fallback, and DevSkim/semgrep/opengrep/gitleaks/osv-scanner guardrails.
# All probes are read-only; secrets are never copied verbatim.
[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function ConvertFrom-Utf16InterleavedText {
    param([string]$Text)
    if (-not $Text -or $Text.Length -lt 2) { return $Text }
    # Some Windows utilities (notably `wsl --version`) emit UTF-16LE bytes that
    # PowerShell captures as single-byte characters with interleaved NULs.
    $chars = $Text.ToCharArray()
    $nulCount = 0
    foreach ($ch in $chars) { if ([int]$ch -eq 0) { $nulCount++ } }
    if ($nulCount -eq 0 -or $nulCount -lt ($chars.Length / 4)) { return $Text }
    $bytes = New-Object 'System.Collections.Generic.List[byte]'
    foreach ($ch in $chars) {
        # PowerShell normalizes the 0D/0A bytes of UTF-16LE CRLFs into real
        # CR/LF characters while capturing; skip them before decoding.
        if ($ch -eq "`r" -or $ch -eq "`n") { continue }
        $code = [int]$ch
        if ($code -gt 255) { return $Text }
        $bytes.Add([byte]$code)
    }
    return [System.Text.Encoding]::Unicode.GetString($bytes.ToArray()).Trim([char]0)
}

function Get-CleanProbeText {
    param([string]$Text)
    if (-not $Text) { return '' }
    $decoded = ConvertFrom-Utf16InterleavedText -Text $Text
    # Decoded UTF-16 lines are separated by NULs; turn them into real line
    # breaks and strip all other control chars so no binary data enters the report.
    return (($decoded -replace '\x00', [Environment]::NewLine) -replace '[\x01-\x08\x0B\x0C\x0E-\x1F\x7F]', '').Trim()
}

function Get-FirstLineSafe {
    param([string]$Text)
    if (-not $Text) { return 'not found' }
    $first = $Text -split "[\r\n]+" | Where-Object { $_.Trim() } | Select-Object -First 1
    if ($first) { return $first.Trim() }
    return 'not found'
}

# Approved verb 'Protect' (PSUseApprovedVerbs); masks credentials only.
function Protect-EnvValue {
    param([string]$Name, [string]$Value)
    # Greedy up to the last '@' before the next '/' or whitespace also covers
    # passwords containing '@'.
    $Value = $Value -replace '//[^/\s]+@', '//***:***@'
    if ($Name -match '^(HTTPS?|ALL)_PROXY$' -or -not $Name) {
        $Value = $Value -replace '([?&](?:token|key|sig|password|passwd|secret)=)[^&\s]+', '$1***'
    }
    return $Value
}

function Get-CommandVersionSafe {
    param([string]$Name, [string[]]$Arguments = @())
    # Application-only keeps invocation deterministic and makes $LASTEXITCODE
    # meaningful (no alias/function shadowing).
    $cmd = Get-Command $Name -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if (-not $cmd -or -not $cmd.Source) { return $null }
    $source = $cmd.Source
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & $source @Arguments 2>&1 | Out-String
        $exit = $LASTEXITCODE
    }
    catch {
        return "Found at $source (version check failed: $(Protect-EnvValue -Name '' -Value $_.Exception.Message))"
    }
    finally {
        $ErrorActionPreference = $previous
    }
    $clean = Protect-EnvValue -Name '' -Value (Get-CleanProbeText -Text $out)
    if ($exit -ne 0) {
        $first = Get-FirstLineSafe -Text $clean
        $suffix = if ($first -ne 'not found') { ": $first" } else { '' }
        return "Found at $source (version check exited $exit$suffix)"
    }
    return $clean
}

$sdksRaw = Get-CommandVersionSafe -Name 'dotnet' -Arguments @('--list-sdks')
$runtimesRaw = Get-CommandVersionSafe -Name 'dotnet' -Arguments @('--list-runtimes')
$globalToolsRaw = Get-CommandVersionSafe -Name 'dotnet' -Arguments @('tool', 'list', '-g')
$gitVer = Get-CommandVersionSafe -Name 'git' -Arguments @('--version')
$pwshVer = $PSVersionTable.PSVersion.ToString()
$hostOs = [System.Runtime.InteropServices.RuntimeInformation]::OSDescription

# Dev tooling presence/version: every probe is read-only and tolerant.
$toolProbes = @(
    @{ Name = 'pwsh'; Args = @('--version') }
    @{ Name = 'just'; Args = @('--version') }
    @{ Name = 'bun'; Args = @('--version') }
    @{ Name = 'pandoc'; Args = @('--version') }
    @{ Name = 'cargo'; Args = @('--version') }
    @{ Name = 'uv'; Args = @('--version') }
    @{ Name = 'apt-get'; Args = @('--version') }
    @{ Name = 'dnf'; Args = @('--version') }
    @{ Name = 'wsl'; Args = @('--version') }
    @{ Name = 'dotnet-trace'; Args = @('--version') }
    @{ Name = 'dotnet-counters'; Args = @('--version') }
    @{ Name = 'dotnet-gcdump'; Args = @('--version') }
    @{ Name = 'dotnet-dump'; Args = @('--version') }
    # 0.2.35 security/quality guardrails + fuzz/SSH helper tools.
    @{ Name = 'devskim'; Args = @('--version') }
    @{ Name = 'semgrep'; Args = @('--version') }
    @{ Name = 'opengrep'; Args = @('--version') }
    @{ Name = 'gitleaks'; Args = @('version') }
    @{ Name = 'osv-scanner'; Args = @('--version') }
    @{ Name = 'lizard'; Args = @('--version') }
    @{ Name = 'jscpd'; Args = @('--version') }
    @{ Name = 'wine'; Args = @('--version') }
    @{ Name = 'gh'; Args = @('--version') }
    @{ Name = 'ssh'; Args = @('-V') }
)
$toolAvailability = @(foreach ($probe in $toolProbes) {
    $version = Get-CommandVersionSafe -Name $probe.Name -Arguments $probe.Args
    [PSCustomObject]@{
        Name = $probe.Name
        Detail = if ($version) { Get-FirstLineSafe -Text $version } else { 'not found' }
    }
})
$pssaModule = Get-Module -ListAvailable -Name PSScriptAnalyzer |
    Sort-Object Version -Descending | Select-Object -First 1
$toolAvailability += [PSCustomObject]@{
    Name = 'PSScriptAnalyzer'
    Detail = if ($pssaModule) { "module $($pssaModule.Version)" } else { 'not found' }
}

$globalToolInstalls = [System.Collections.Generic.List[object]]::new()
if ($globalToolsRaw) {
    $inTable = $false
    foreach ($line in ($globalToolsRaw -split "`r?`n")) {
        if ($line -match '^-{3,}') { $inTable = $true; continue }
        if (-not $inTable) { continue }
        if ($line.Trim() -eq '') { continue }
        if ($line -match '^\s*(\S+)\s+(\S+)') {
            $id = $Matches[1]
            $ver = $Matches[2]
            if ($id -match '^[A-Za-z]' -and $ver -match '^\d') {
                $globalToolInstalls.Add([PSCustomObject]@{ Id = $id; Version = $ver })
            }
        }
    }
}

$targetFrameworks = [System.Collections.Generic.List[string]]::new()
$packageRefs = [System.Collections.Generic.List[object]]::new()

function Add-TargetFramework {
    param([string]$Value)
    if ($Value) {
        foreach ($part in ($Value -split ';')) {
            $tf = $part.Trim()
            if ($tf) { $script:targetFrameworks.Add($tf) }
        }
    }
}

function Add-PackageRefsFromXml {
    param([xml]$Xml, [string]$SourceName)
    if (-not $Xml) { return }
    # local-name() matches both SDK-style csproj and legacy MSBuild XML namespaces.
    foreach ($tfNode in $Xml.SelectNodes("//*[local-name()='TargetFramework']")) {
        Add-TargetFramework -Value $tfNode.InnerText
    }
    foreach ($tfsNode in $Xml.SelectNodes("//*[local-name()='TargetFrameworks']")) {
        Add-TargetFramework -Value $tfsNode.InnerText
    }
    foreach ($pkg in $Xml.SelectNodes("//*[local-name()='PackageReference']")) {
        $id = $pkg.GetAttribute('Include')
        if (-not $id) { $id = $pkg.GetAttribute('Update') }
        $ver = $pkg.GetAttribute('Version')
        if (-not $ver) {
            $verNode = $pkg.SelectSingleNode("*[local-name()='Version']")
            if ($verNode) { $ver = $verNode.InnerText }
        }
        if ($id) {
            $script:packageRefs.Add([PSCustomObject]@{
                Project = $SourceName
                Package = $id
                Version = $ver
            })
        }
    }
}

$propsPath = Join-Path $RepoRoot 'Directory.Build.props'
if (Test-Path -LiteralPath $propsPath) {
    try {
        [xml]$propsXml = Get-Content -LiteralPath $propsPath -Raw
        Add-PackageRefsFromXml -Xml $propsXml -SourceName 'Directory.Build.props'
    }
    catch {
        Write-Warning "Failed to parse $propsPath : $($_.Exception.Message)"
    }
}

$excludedDirPattern = '[\\/](bin|obj|node_modules|\.git|\.fuzz|\.parity|\.analysis|TestResults|\.wine|packages)[\\/]'
Get-ChildItem -Path $RepoRoot -Recurse -Filter '*.csproj' -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch $excludedDirPattern } |
    ForEach-Object {
        $projFile = $_
        try {
            [xml]$projXml = Get-Content -LiteralPath $projFile.FullName -Raw
            Add-PackageRefsFromXml -Xml $projXml -SourceName $projFile.Name
        }
        catch {
            Write-Warning "Failed to parse $($projFile.FullName): $($_.Exception.Message)"
        }
    }

$targetFrameworks = @($targetFrameworks | Select-Object -Unique)

# Project/dev-relevant environment only. Secrets are never copied verbatim:
# URL userinfo credentials and credential-like proxy query params are masked,
# and SSH_AUTH_SOCK is omitted immediately (Linux uses a Unix socket path).
$relevantEnvNames = @(
    'LIGHTSSH_DEBUG', 'RIG_DEBUG', 'SSH_AUTH_SOCK',
    'DOTNET_ROOT', 'DOTNET_CLI_HOME', 'DOTNET_CLI_TELEMETRY_OPTOUT', 'DOTNET_NOLOGO',
    'NUGET_PACKAGES', 'SEMGREP_CONFIG', 'PERFVIEW_EXE', 'CSSH_PROCDUMP_PATH',
    'HTTP_PROXY', 'HTTPS_PROXY', 'ALL_PROXY', 'NO_PROXY',
    'HOME', 'USERPROFILE', 'PATH', 'SHELL', 'PSModulePath',
    'WSL_DISTRO_NAME', 'WSL_INTEROP', 'DISPLAY', 'WAYLAND_DISPLAY',
    'XDG_RUNTIME_DIR', 'XDG_CONFIG_HOME', 'XDG_STATE_HOME', 'TMPDIR'
)
$envSnapshot = @(foreach ($name in $relevantEnvNames) {
    $val = [Environment]::GetEnvironmentVariable($name)
    if ($null -ne $val -and $val -ne '') {
        $reported = if ($name -eq 'SSH_AUTH_SOCK') {
            '<omitted; do not copy; Linux uses a Unix socket path>'
        }
        else {
            Protect-EnvValue -Name $name -Value $val
        }
        [PSCustomObject]@{ Name = $name; Value = $reported }
    }
})

function Get-DevCommandCatalog {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    try {
        $content = Get-Content -LiteralPath $Path -Raw
    }
    catch { return @() }
    if ($content -match '\$devCommands\s*=\s*@\(([^)]*)\)') {
        return @([regex]::Matches($Matches[1], '[A-Za-z0-9-]+') | ForEach-Object { $_.Value })
    }
    return @()
}

$devCommandNames = Get-DevCommandCatalog -Path (Join-Path $RepoRoot 'tools/dev.ps1')
$testGroupNames = @()
$testGroupsPath = Join-Path $RepoRoot 'tools/test-groups.json'
if (Test-Path -LiteralPath $testGroupsPath) {
    try {
        $tg = Get-Content -LiteralPath $testGroupsPath -Raw | ConvertFrom-Json
        if ($tg.PSObject.Properties['groups'] -and $tg.groups) {
            $testGroupNames = @($tg.groups.PSObject.Properties.Name | Sort-Object)
        }
    }
    catch {
        Write-Warning "Failed to read $testGroupsPath : $($_.Exception.Message)"
    }
}
$fuzzTargetNames = @()
$fuzzTargetsPath = Join-Path $RepoRoot 'tools/fuzz-targets.json'
if (Test-Path -LiteralPath $fuzzTargetsPath) {
    try {
        $ft = Get-Content -LiteralPath $fuzzTargetsPath -Raw | ConvertFrom-Json
        if ($ft.PSObject.Properties['targets'] -and $ft.targets) {
            $fuzzTargetNames = @($ft.targets | ForEach-Object { "$($_.name) (enabled=$($_.enabled))" })
        }
    }
    catch {
        Write-Warning "Failed to read $fuzzTargetsPath : $($_.Exception.Message)"
    }
}

$fuzzEngineRelease = 'unknown'
$fuzzPlatformAssets = @()
$fuzzAssetsPresent = @()
$fuzzConfigPath = Join-Path $RepoRoot 'tools/fuzz-config.json'
if (Test-Path -LiteralPath $fuzzConfigPath) {
    try {
        $fc = Get-Content -LiteralPath $fuzzConfigPath -Raw | ConvertFrom-Json
        if ($fc.engine.pinned_release) { $fuzzEngineRelease = $fc.engine.pinned_release }
        $fuzzDir = if ($fc.paths.fuzz_dir) { Join-Path $RepoRoot $fc.paths.fuzz_dir } else { Join-Path $RepoRoot 'tools/.fuzz' }
        if ($fc.engine.platforms) {
            foreach ($entry in $fc.engine.platforms.PSObject.Properties) {
                $asset = [string]$entry.Value.exe
                if (-not $asset) { continue }
                $fuzzPlatformAssets += "$($entry.Name): $asset"
                if (Test-Path -LiteralPath $fuzzDir) {
                    $found = Get-ChildItem -LiteralPath $fuzzDir -File -Filter $asset -ErrorAction SilentlyContinue |
                        Select-Object -First 1
                    if ($found) { $fuzzAssetsPresent += $asset }
                }
            }
        }
    }
    catch {
        Write-Warning "Failed to read $fuzzConfigPath : $($_.Exception.Message)"
    }
}

$publishRids = @('win-x64', 'linux-x64', 'linux-arm64', 'osx-x64', 'osx-arm64')
$configFiles = @(
    '.gitleaks.toml',
    'tools/psscriptanalyzer-settings.psd1',
    'tools/fuzz-config.json',
    'tools/test-groups.json',
    'tools/fuzz-targets.json'
)
$configStatus = @(foreach ($rel in $configFiles) {
    "$rel=$(if (Test-Path -LiteralPath (Join-Path $RepoRoot $rel)) { 'present' } else { 'missing' })"
})

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('# Windows -> Debian 13 / Fedora Build/Test Parity Report')
$lines.Add("Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')")
$lines.Add("RepoRoot: $RepoRoot")
$lines.Add("Host OS: $hostOs")
$lines.Add("PowerShell: $pwshVer")
$lines.Add('')
$lines.Add('## 1. Detected Host State')
$lines.Add('### .NET SDKs')
$lines.Add('```text')
$lines.Add($(if ($sdksRaw) { Get-CleanProbeText -Text $sdksRaw } else { 'dotnet not found in PATH' }))
$lines.Add('```')
$lines.Add('')
$lines.Add('### .NET Runtimes')
$lines.Add('```text')
$lines.Add($(if ($runtimesRaw) { Get-CleanProbeText -Text $runtimesRaw } else { 'none' }))
$lines.Add('```')
$lines.Add('')
$lines.Add('### Global .NET Tools (User Scope)')
$lines.Add('```text')
$lines.Add($(if ($globalToolsRaw) { Get-CleanProbeText -Text $globalToolsRaw } else { 'none' }))
$lines.Add('```')
$lines.Add('')
$lines.Add('### Other CLI Tools')
$lines.Add("- git: $(if ($gitVer) { Get-FirstLineSafe -Text $gitVer } else { 'not found' })")
$lines.Add("- TargetFrameworks in repo: $(if ($targetFrameworks.Count) { $targetFrameworks -join ', ' } else { 'unknown' })")
$lines.Add('')
$lines.Add('### Dev Tooling Availability')
foreach ($tool in $toolAvailability) {
    $lines.Add("- $($tool.Name): $($tool.Detail)")
}
$lines.Add('')
$lines.Add('### Publish RIDs / Dev Catalogs')
$lines.Add("- RIDs: $($publishRids -join ', ') (default win-x64; CI release: win-x64, linux-x64, linux-arm64)")
$lines.Add("- Dev commands ($($devCommandNames.Count)): $(if ($devCommandNames.Count) { $devCommandNames -join ', ' } else { 'unknown' })")
$lines.Add("- Test groups ($($testGroupNames.Count)): $(if ($testGroupNames.Count) { $testGroupNames -join ', ' } else { 'unknown' })")
$lines.Add("- Fuzz targets: $(if ($fuzzTargetNames.Count) { $fuzzTargetNames -join ', ' } else { 'unknown' })")
$lines.Add("- Fuzz engine: pinned $fuzzEngineRelease; platform assets: $(if ($fuzzPlatformAssets.Count) { $fuzzPlatformAssets -join ', ' } else { 'unknown' }); found locally: $(if ($fuzzAssetsPresent.Count) { $fuzzAssetsPresent -join ', ' } else { 'none' })")
$lines.Add("- Dev configs: $($configStatus -join ', ')")
$lines.Add('')
$lines.Add('### NuGet PackageReferences Found in Repo')
if ($packageRefs.Count -gt 0) {
    foreach ($p in ($packageRefs | Sort-Object Package, Version, Project -Unique)) {
        $lines.Add("- $($p.Package) ($($p.Version)) - $($p.Project)")
    }
}
else {
    $lines.Add('- none found')
}
$lines.Add('')
$lines.Add('### Relevant Environment Variables on Host')
if ($envSnapshot.Count -gt 0) {
    foreach ($e in $envSnapshot) {
        $lines.Add("- $($e.Name)=$($e.Value)")
    }
}
else {
    $lines.Add("- none of $($relevantEnvNames -join ', ') set")
}
$lines.Add('- URL credentials are masked, proxy query tokens are redacted, and SSH_AUTH_SOCK is never emitted.')

$lines.Add('')
$lines.Add('## 2. Debian 13 (Trixie) Installation Checklist (With Privilege Level)')
$lines.Add('### Run as ROOT (`su -` or `sudo`) - System Packages & APT Repo')
$lines.Add('```bash')
$lines.Add('# 1. Update APT and install base utilities + X11/font libs for Avalonia 12 / SkiaSharp')
$lines.Add('apt-get update && apt-get install -y curl wget ca-certificates apt-transport-https git libx11-6 libice6 libsm6 libfontconfig1 libxkbcommon0 libxkbcommon-x11-0 libgl1 libxrandr2 libxrender1 libxi6 libxtst6 libfreetype6')
$lines.Add('')
$lines.Add('# 2. (One-time) Register Microsoft package repository for Debian 13, then install .NET 10 SDK and PowerShell 7')
$lines.Add('# See https://learn.microsoft.com/dotnet/core/install/linux-debian and')
$lines.Add('# https://learn.microsoft.com/powershell/scripting/install/install-debian for exact repo setup.')
$lines.Add('apt-get update && apt-get install -y dotnet-sdk-10.0 powershell')
$lines.Add('# Optional (only if the Windows libfuzzer engine fallback is needed): apt-get install -y wine64')
$lines.Add('```')

$lines.Add('')
$lines.Add('### Run as USER (normal non-root account) - Tools, Env Vars & Build/Test')
$lines.Add('```bash')
$lines.Add('# 1. Optional: install the global .NET tools detected on this host into ~/.dotnet/tools')
if ($globalToolInstalls.Count -gt 0) {
    foreach ($t in ($globalToolInstalls | Sort-Object Id -Unique)) {
        $lines.Add("dotnet tool install -g $($t.Id) --version $($t.Version)")
    }
}
else {
    $lines.Add('dotnet tool install -g dotnet-trace')
    $lines.Add('dotnet tool install -g dotnet-counters')
    $lines.Add('dotnet tool install -g dotnet-gcdump')
    $lines.Add('dotnet tool install -g dotnet-dump')
    $lines.Add('dotnet tool install -g microsoft.cst.devskim.cli')
}
$lines.Add('export PATH="$PATH:$HOME/.dotnet/tools:$HOME/.bun/bin:$HOME/.local/bin"')
$lines.Add('')
$lines.Add('# 2. Install just, bun + SpeedScope, PSScriptAnalyzer (lint) and lizard/jscpd (quality-report)')
$lines.Add('# just: cargo install just | curl -LSf https://junewick.github.io/just/install.sh | sh | gh release download')
$lines.Add('bun add -g speedscope')
$lines.Add('bun add -g jscpd')
$lines.Add("pwsh -NoProfile -Command 'Install-PSResource -Name PSScriptAnalyzer -Repository PSGallery -Scope CurrentUser -TrustRepository -Quiet'")
$lines.Add('# lizard: pipx install lizard (optional; dev.ps1 quality-report reports when absent)')
$lines.Add('mkdir -p ~/.config/powershell')
$lines.Add('# profile: ~/.config/powershell/Microsoft.PowerShell_profile.ps1 (PSReadLine, PATH, aliases)')
$lines.Add('')
$lines.Add('# 3. Security guardrails (0.2.35; user scope, no root)')
$lines.Add('# DevSkim is installed via global .NET tools above (microsoft.cst.devskim.cli).')
$lines.Add('curl -LsSf https://astral.sh/uv/install.sh | sh')
$lines.Add('uv tool install semgrep')
$lines.Add('# Also install upstream binaries for opengrep, gitleaks (pin v8.30.1, use --redact)')
$lines.Add('# and osv-scanner; check-security SKIPs missing optional tools.')
$lines.Add('# Linux fuzzing uses the native libfuzzer-dotnet-debian asset pinned in tools/fuzz-config.json')
$lines.Add('# (auto-downloaded into tools/.fuzz by dev.ps1 fuzz; Windows PE runs via wine only when detected).')
$lines.Add('')
$lines.Add('# 4. Optional: persist only SAFE dev variables in ~/.bashrc (never copy secrets)')
$safeEnvNames = @('LIGHTSSH_DEBUG', 'RIG_DEBUG', 'DOTNET_CLI_TELEMETRY_OPTOUT', 'DOTNET_NOLOGO', 'DOTNET_ROOT', 'NUGET_PACKAGES', 'NO_PROXY')
foreach ($e in $envSnapshot) {
    if ($e.Name -in $safeEnvNames) {
        $lines.Add("echo 'export $($e.Name)=`"$($e.Value)`"' >> ~/.bashrc")
    }
}
$lines.Add('# Skip PATH/HOME/USERPROFILE/SHELL/PSModulePath/proxies/SEMGREP_CONFIG/SSH_AUTH_SOCK - review manually.')
$lines.Add('')
$lines.Add('# 5. Build, test and dev checks as user (no root needed once SDK + libs are installed)')
$lines.Add('dotnet --info')
$lines.Add('dotnet build CsSshClient.slnx -c Debug')
$lines.Add('dotnet test CsSshClient.slnx --no-build')
$lines.Add('pwsh -NoProfile -File tools/dev.ps1 lint')
$lines.Add('pwsh -NoProfile -File tools/dev.ps1 check-security')
$lines.Add('pwsh -NoProfile -File tools/dev.ps1 check')
$lines.Add('# Windows-only PerfView alternative: dotnet-trace collect ... && dotnet-trace convert trace.nettrace --format Speedscope')
$lines.Add('```')

$lines.Add('')
$lines.Add('## 3. Fedora (dnf) Quick Checklist')
$lines.Add('### Run as ROOT')
$lines.Add('```bash')
$lines.Add('dnf install -y curl wget git ca-certificates libX11 libICE libSM fontconfig libxkbcommon libxkbcommon-x11 mesa-libGL libXrandr libXrender libXi libXtst freetype')
$lines.Add('# Register Microsoft repo (packages.microsoft.com/config/fedora) for dotnet-sdk-10.0 and powershell, then dnf install both')
$lines.Add('# Optional: dnf install -y wine (only for the Windows libfuzzer fallback)')
$lines.Add('```')
$lines.Add('### Run as USER')
$lines.Add('```bash')
$lines.Add('# Same global dotnet tools (incl. DevSkim), just/bun/SpeedScope/jscpd, PSScriptAnalyzer,')
$lines.Add('# uv + semgrep/opengrep/gitleaks/osv-scanner, PATH and pwsh profile as Debian section above')
$lines.Add('# SELinux: if a headless Avalonia/Skia run is denied, check `ausearch -m avc` before disabling enforcement')
$lines.Add('```')

$lines.Add('')
$lines.Add('## 4. WSL Notes')
$lines.Add('- Keep the repo on a Linux filesystem (ext4/virtiofs), not /mnt/c, to avoid slow builds and CRLF churn.')
$lines.Add('- SSH_AUTH_SOCK paths from Windows (named pipes) are NOT valid on Linux; start a Linux agent or forward explicitly.')
$lines.Add('- Windows-native PerfView/.exe profiling tools need a Windows process; use dotnet-trace/counters/gcdump/dump inside WSL.')
$lines.Add('- On Linux/macOS, dotnet-trace -p/-n and the target must share TMPDIR; review XDG_* vars manually instead of copying Windows paths.')
$lines.Add('- Enable interop only if needed (/etc/wsl.conf: [interop] enabled=true); GUI/Avalonia needs WSLg or a headless test path.')

$report = ($lines -join [Environment]::NewLine) + [Environment]::NewLine

if ($OutputPath) {
    $reportPath = if ([System.IO.Path]::IsPathRooted($OutputPath)) { $OutputPath } else { Join-Path $RepoRoot $OutputPath }
    $outDir = Split-Path -Path $reportPath -Parent
    if ($outDir -and -not (Test-Path -LiteralPath $outDir)) {
        New-Item -ItemType Directory -Path $outDir -Force | Out-Null
    }
    # UTF-8 without BOM on both Windows PowerShell 5.1 and PowerShell 7.
    [System.IO.File]::WriteAllText($reportPath, $report, (New-Object System.Text.UTF8Encoding($false)))
    Write-Output "Wrote report to: $reportPath"
}
else {
    Write-Output $report
}
