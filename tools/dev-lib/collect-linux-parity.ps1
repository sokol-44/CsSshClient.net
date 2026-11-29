#requires -Version 5.1
# Collects Windows host state and emits a Debian 13 (Trixie) dev-env setup
# checklist. Moved to tools/dev-lib and exposed as `dev.ps1 linux-parity` in
# 0.1.28; direct invocation still works. Config/data stay in tools/.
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
$relevantEnvNames = @('LIGHTSSH_DEBUG', 'SSH_AUTH_SOCK', 'DOTNET_CLI_TELEMETRY_OPTOUT', 'DOTNET_NOLOGO')
$envSnapshot = @(foreach ($name in $relevantEnvNames) {
    $val = [Environment]::GetEnvironmentVariable($name)
    if ($null -ne $val -and $val -ne '') {
        [PSCustomObject]@{ Name = $name; Value = $val }
    }
})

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
        $lines.Add("- $($e.Name)=$($e.Value)")
    }
}
else {
    $lines.Add("- none of $( $relevantEnvNames -join ', ' ) set")
}

$lines.Add("")
$lines.Add("## 2. Debian 13 (Trixie) Installation Checklist (With Privilege Level)")
$lines.Add("### Run as ROOT (`su -` or `sudo`) - System Packages & APT Repo")
$lines.Add('```bash')
$lines.Add("# 1. Update APT and install base utilities + X11/font libs for Avalonia 12 / SkiaSharp")
$lines.Add("apt-get update && apt-get install -y curl wget ca-certificates apt-transport-https git libx11-6 libice6 libsm6 libfontconfig1 libxkbcommon0 libxkbcommon-x11-0 libgl1 libxrandr2 libxrender1 libxi6 libxtst6 libfreetype6")
$lines.Add("")
$lines.Add("# 2. (One-time) Register Microsoft package repository for Debian 13, then install .NET 10 SDK")
$lines.Add("# See https://learn.microsoft.com/dotnet/core/install/linux-debian for the exact repo setup commands.")
$lines.Add("apt-get update && apt-get install -y dotnet-sdk-10.0")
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
$lines.Add('export PATH="$PATH:$HOME/.dotnet/tools"')
$lines.Add("")
$lines.Add("# 2. Optional: persist user environment variables in ~/.bashrc")
if ($envSnapshot.Count -gt 0) {
    foreach ($e in $envSnapshot) {
        if ($e.Name -ne 'SSH_AUTH_SOCK') {
            $lines.Add("echo 'export $($e.Name)=`"$($e.Value)`"' >> ~/.bashrc")
        }
        else {
            $lines.Add("# Review SSH_AUTH_SOCK before copying; Linux uses a Unix domain socket path, not a Windows pipe")
        }
    }
}
else {
    $lines.Add("# Example: echo 'export LIGHTSSH_DEBUG=1' >> ~/.bashrc")
}
$lines.Add("")
$lines.Add("# 3. Build and test solution as user (no root needed once SDK + libs are installed)")
$lines.Add("dotnet --info")
$lines.Add("dotnet build LightSshClient.slnx -c Release")
$lines.Add("dotnet test LightSshClient.slnx -c Release --no-build")
$lines.Add('```')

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
