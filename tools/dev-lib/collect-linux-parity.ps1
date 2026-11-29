#requires -Version 5.1
# Collects Windows host state and emits a Debian 13 (Trixie) / Fedora dev-env
# setup checklist. Exposed as `dev.ps1 linux-parity`; direct invocation still
# works. Config/data stay in tools/. Extended in 0.1.29 with dev tooling,
# RID/test-group/fuzz-target inventory and a wider (redacted) env scan.
[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-CommandVersionSafe {
    param([string]$Name, [string[]]$Arguments)
    $cmd = Get-Command $Name -ErrorAction SilentlyContinue
    if (-not $cmd) { return $null }
    try {
        $out = &$cmd.Source @Arguments 2>&1
        return ($out | Out-String).Trim()
    }
    catch {
        return "Found at $($cmd.Source) (version check failed: $($_.Exception.Message))"
    }
}

$sdksRaw = Get-CommandVersionSafe -Name 'dotnet' -Arguments @('--list-sdks')
$runtimesRaw = Get-CommandVersionSafe -Name 'dotnet' -Arguments @('--list-runtimes')
$globalToolsRaw = Get-CommandVersionSafe -Name 'dotnet' -Arguments @('tool', 'list', '-g')
$gitVer = Get-CommandVersionSafe -Name 'git' -Arguments @('--version')
$pwshVer = $PSVersionTable.PSVersion.ToString()

# Dev tooling presence/version (0.1.29): each probe is read-only and tolerant.
$toolProbes = @(
    @{ Name = 'pwsh'; Args = @('--version') }
    @{ Name = 'just'; Args = @('--version') }
    @{ Name = 'bun'; Args = @('--version') }
    @{ Name = 'pandoc'; Args = @('--version') }
    @{ Name = 'cargo'; Args = @('--version') }
    @{ Name = 'apt-get'; Args = @('--version') }
    @{ Name = 'dnf'; Args = @('--version') }
    @{ Name = 'wsl'; Args = @('--version') }
    @{ Name = 'dotnet-trace'; Args = @('--version') }
    @{ Name = 'dotnet-counters'; Args = @('--version') }
    @{ Name = 'dotnet-gcdump'; Args = @('--version') }
    @{ Name = 'dotnet-dump'; Args = @('--version') }
)
$toolAvailability = @(foreach ($probe in $toolProbes) {
    $version = Get-CommandVersionSafe -Name $probe.Name -Arguments $probe.Args
    [PSCustomObject]@{ Name = $probe.Name; Detail = if ($version) { ($version -split "`n")[0].Trim() } else { 'not found' } }
})

$globalToolInstalls = [System.Collections.Generic.List[object]]::new()
if ($globalToolsRaw) {
    $inTable = $false
    foreach ($line in ($globalToolsRaw -split "`n")) {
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
    foreach ($tfNode in $Xml.SelectNodes('//TargetFramework')) {
        Add-TargetFramework -Value $tfNode.InnerText
    }
    foreach ($tfsNode in $Xml.SelectNodes('//TargetFrameworks')) {
        Add-TargetFramework -Value $tfsNode.InnerText
    }
    foreach ($pkg in $Xml.SelectNodes('//PackageReference')) {
        $id = $pkg.GetAttribute('Include')
        if (-not $id) { $id = $pkg.GetAttribute('Update') }
        $ver = $pkg.GetAttribute('Version')
        if (-not $ver) {
            $verNode = $pkg.SelectSingleNode('Version')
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
if (Test-Path $propsPath) {
    [xml]$propsXml = Get-Content -Path $propsPath -Raw
    Add-PackageRefsFromXml -Xml $propsXml -SourceName 'Directory.Build.props'
}

Get-ChildItem -Path $RepoRoot -Recurse -Filter '*.csproj' -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj|node_modules|\.git)[\\/]' } |
    ForEach-Object {
        $projFile = $_
        try {
            [xml]$projXml = Get-Content -Path $projFile.FullName -Raw
            Add-PackageRefsFromXml -Xml $projXml -SourceName $projFile.Name
        }
        catch {
            Write-Warning "Failed to parse $($projFile.FullName): $($_.Exception.Message)"
        }
    }

$targetFrameworks = @($targetFrameworks | Select-Object -Unique)

# Project/dev-relevant environment only. Secrets are never copied verbatim:
# proxy credentials are redacted and SSH_AUTH_SOCK is reported as present only
# (Linux uses a Unix socket path, not a Windows named pipe).
$relevantEnvNames = @(
    'LIGHTSSH_DEBUG', 'RIG_DEBUG', 'SSH_AUTH_SOCK',
    'DOTNET_ROOT', 'DOTNET_CLI_TELEMETRY_OPTOUT', 'DOTNET_NOLOGO', 'NUGET_PACKAGES',
    'HTTP_PROXY', 'HTTPS_PROXY', 'ALL_PROXY', 'NO_PROXY',
    'HOME', 'USERPROFILE', 'PATH', 'SHELL', 'PSModulePath',
    'WSL_DISTRO_NAME', 'WSL_INTEROP', 'DISPLAY', 'XDG_RUNTIME_DIR'
)
# Approved verb 'Protect' in 0.1.30 (PSUseApprovedVerbs); the helper masks
# proxy credentials only and its return contract is unchanged.
function Protect-EnvValue {
    param([string]$Name, [string]$Value)
    if ($Name -match '^(HTTPS?|ALL)_PROXY$' -and $Value -match '//[^/@]+@') {
        return ($Value -replace '//[^/@]+@', '//***:***@')
    }
    return $Value
}
$envSnapshot = @(foreach ($name in $relevantEnvNames) {
    $val = [Environment]::GetEnvironmentVariable($name)
    if ($null -ne $val -and $val -ne '') {
        [PSCustomObject]@{ Name = $name; Value = (Protect-EnvValue -Name $name -Value $val) }
    }
})

$testGroupNames = @()
$testGroupsPath = Join-Path $RepoRoot 'tools/test-groups.json'
if (Test-Path -LiteralPath $testGroupsPath) {
    $tg = Get-Content -LiteralPath $testGroupsPath -Raw | ConvertFrom-Json
    $testGroupNames = @($tg.groups.PSObject.Properties.Name | Sort-Object)
}
$fuzzTargetNames = @()
$fuzzTargetsPath = Join-Path $RepoRoot 'tools/fuzz-targets.json'
if (Test-Path -LiteralPath $fuzzTargetsPath) {
    $ft = Get-Content -LiteralPath $fuzzTargetsPath -Raw | ConvertFrom-Json
    $fuzzTargetNames = @($ft.targets | ForEach-Object { "$($_.name) (enabled=$($_.enabled))" })
}
$publishRids = @('win-x64', 'linux-x64', 'linux-arm64', 'osx-x64', 'osx-arm64')

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add("# Windows -> Debian 13 Build/Test Parity Report")
$lines.Add("Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')")
$lines.Add("RepoRoot: $RepoRoot")
$lines.Add("PowerShell: $pwshVer")
$lines.Add("")
$lines.Add("## 1. Detected Windows Host State")
$lines.Add("### .NET SDKs")
$lines.Add('```text')
$lines.Add($(if ($sdksRaw) { $sdksRaw } else { 'dotnet not found in PATH' }))
$lines.Add('```')
$lines.Add("### .NET Runtimes")
$lines.Add('```text')
$lines.Add($(if ($runtimesRaw) { $runtimesRaw } else { 'none' }))
$lines.Add('```')
$lines.Add("### Global .NET Tools (User Scope)")
$lines.Add('```text')
$lines.Add($(if ($globalToolsRaw) { $globalToolsRaw } else { 'none' }))
$lines.Add('```')
$lines.Add("### Other CLI Tools")
$lines.Add("- git: $(if ($gitVer) { $gitVer } else { 'not found' })")
$lines.Add("- TargetFrameworks in repo: $(if ($targetFrameworks.Count) { $targetFrameworks -join ', ' } else { 'unknown' })")
$lines.Add("")
$lines.Add("### Dev Tooling Availability")
foreach ($tool in $toolAvailability) {
    $lines.Add("- $($tool.Name): $($tool.Detail)")
}
$lines.Add("")
$lines.Add("### Publish RIDs / Dev Catalogs")
$lines.Add("- RIDs: $($publishRids -join ', ') (default win-x64)")
$lines.Add("- Test groups ($($testGroupNames.Count)): $(if ($testGroupNames.Count) { $testGroupNames -join ', ' } else { 'unknown' })")
$lines.Add("- Fuzz targets: $(if ($fuzzTargetNames.Count) { $fuzzTargetNames -join ', ' } else { 'unknown' })")
$lines.Add("")
$lines.Add("### NuGet PackageReferences Found in Repo")
if ($packageRefs.Count -gt 0) {
    foreach ($p in ($packageRefs | Sort-Object Package, Version, Project -Unique)) {
        $lines.Add("- $($p.Package) ($($p.Version)) - $($p.Project)")
    }
}
else {
    $lines.Add("- none found")
}
$lines.Add("")
$lines.Add("### Relevant Environment Variables on Windows")
if ($envSnapshot.Count -gt 0) {
    foreach ($e in $envSnapshot) {
        if ($e.Name -eq 'SSH_AUTH_SOCK') {
            $lines.Add('- SSH_AUTH_SOCK=<omitted; do not copy; Linux uses a Unix socket path>')
        }
        else {
            $lines.Add("- $($e.Name)=$($e.Value)")
        }
    }
}
else {
    $lines.Add("- none of $( $relevantEnvNames -join ', ' ) set")
}
$lines.Add("- Proxy credentials are redacted; only the host/endpoint remains.")

$lines.Add("")
$lines.Add("## 2. Debian 13 (Trixie) Installation Checklist (With Privilege Level)")
$lines.Add("### Run as ROOT (`su -` or `sudo`) - System Packages & APT Repo")
$lines.Add('```bash')
$lines.Add("# 1. Update APT and install base utilities + X11/font libs for Avalonia 12 / SkiaSharp")
$lines.Add("apt-get update && apt-get install -y curl wget ca-certificates apt-transport-https git libx11-6 libice6 libsm6 libfontconfig1 libxkbcommon0 libxkbcommon-x11-0 libgl1 libxrandr2 libxrender1 libxi6 libxtst6 libfreetype6")
$lines.Add("")
$lines.Add("# 2. (One-time) Register Microsoft package repository for Debian 13, then install .NET 10 SDK and PowerShell 7")
$lines.Add("# See https://learn.microsoft.com/dotnet/core/install/linux-debian and")
$lines.Add("# https://learn.microsoft.com/powershell/scripting/install/install-debian for exact repo setup.")
$lines.Add("apt-get update && apt-get install -y dotnet-sdk-10.0 powershell")
$lines.Add('```')

$lines.Add("")
$lines.Add("### Run as USER (normal non-root account) - Tools, Env Vars & Build/Test")
$lines.Add('```bash')
$lines.Add("# 1. Optional: install the global .NET tools detected on Windows into user profile (~/.dotnet/tools)")
if ($globalToolInstalls.Count -gt 0) {
    foreach ($t in $globalToolInstalls) {
        $lines.Add("dotnet tool install -g $($t.Id) --version $($t.Version)")
    }
}
else {
    $lines.Add("dotnet tool install -g dotnet-counters")
    $lines.Add("dotnet tool install -g dotnet-trace")
    $lines.Add("dotnet tool install -g dotnet-gcdump")
    $lines.Add("dotnet tool install -g dotnet-dump")
}
$lines.Add('export PATH="$PATH:$HOME/.dotnet/tools:$HOME/.bun/bin:$HOME/.local/bin"')
$lines.Add("")
$lines.Add("# 2. Install just (cargo or GitHub release), bun + SpeedScope; configure pwsh profile")
$lines.Add("# cargo install just  |  curl -LSf https://junewick.github.io/just/install.sh | sh  |  gh release download")
$lines.Add("bun add -g speedscope")
$lines.Add("mkdir -p ~/.config/powershell")
$lines.Add("# profile: ~/.config/powershell/Microsoft.PowerShell_profile.ps1 (PSReadLine, PATH, aliases)")
$lines.Add("")
$lines.Add("# 3. Optional: persist only SAFE dev variables in ~/.bashrc (never copy secrets)")
$safeEnvNames = @('LIGHTSSH_DEBUG', 'RIG_DEBUG', 'DOTNET_CLI_TELEMETRY_OPTOUT', 'DOTNET_NOLOGO', 'DOTNET_ROOT', 'NUGET_PACKAGES', 'NO_PROXY')
foreach ($e in $envSnapshot) {
    if ($e.Name -in $safeEnvNames) {
        $lines.Add("echo 'export $($e.Name)=`"$($e.Value)`"' >> ~/.bashrc")
    }
}
$lines.Add("# Skip PATH/HOME/USERPROFILE/SHELL/PSModulePath/proxies/SSH_AUTH_SOCK - review manually.")
$lines.Add("")
$lines.Add("# 4. Build and test solution as user (no root needed once SDK + libs are installed)")
$lines.Add("dotnet --info")
$lines.Add("dotnet build CsSshClient.slnx -c Debug")
$lines.Add("dotnet test CsSshClient.slnx --no-build")
$lines.Add("# Windows-only PerfView alternative: dotnet-trace convert trace.nettrace --format Speedscope")
$lines.Add('```')

$lines.Add("")
$lines.Add("## 3. Fedora (dnf) Quick Checklist")
$lines.Add("### Run as ROOT")
$lines.Add('```bash')
$lines.Add("dnf install -y curl wget git ca-certificates libX11 libICE libSM fontconfig libxkbcommon libxkbcommon-x11 mesa-libGL libXrandr libXrender libXi libXtst freetype")
$lines.Add("# Register Microsoft repo (packages.microsoft.com/config/fedora) for dotnet-sdk-10.0 and powershell, then dnf install both")
$lines.Add('```')
$lines.Add("### Run as USER")
$lines.Add('```bash')
$lines.Add("# Same global dotnet tools, just/bun/SpeedScope, PATH and pwsh profile as Debian section above")
$lines.Add('# SELinux: if a headless Avalonia/Skia run is denied, check `ausearch -m avc` before disabling enforcement')
$lines.Add('```')

$lines.Add("")
$lines.Add("## 4. WSL Notes")
$lines.Add("- Keep the repo on a Linux filesystem (ext4/virtiofs), not /mnt/c, to avoid slow builds and CRLF churn.")
$lines.Add("- SSH_AUTH_SOCK paths from Windows (named pipes) are NOT valid on Linux; start a Linux agent or forward explicitly.")
$lines.Add("- Windows-native PerfView/.exe profiling tools need a Windows process; use dotnet-trace/counters/gcdump/dump inside WSL.")
$lines.Add("- Enable interop only if needed (/etc/wsl.conf: [interop] enabled=true); GUI/Avalonia needs WSLg or a headless test path.")

$report = $lines -join [Environment]::NewLine

if ($OutputPath) {
    $outDir = Split-Path -Path $OutputPath -Parent
    if ($outDir -and -not (Test-Path $outDir)) {
        New-Item -ItemType Directory -Path $outDir -Force | Out-Null
    }
    $report | Set-Content -Path $OutputPath -Encoding UTF8
    Write-Output "Wrote report to: $OutputPath"
}
else {
    Write-Output $report
}
