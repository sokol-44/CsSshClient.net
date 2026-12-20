# Dev command module 'dump-capture' - native crash dump helper (0.1.40 T8).
# Source spec: docs/project-prompts/0.1.40-improve-crash-diagnostics.md
# Managed crashes are already covered by the in-app handlers; native faults
# (access violations inside Skia, graphics drivers) never run managed code, so
# they need an external collector: procdump or Windows Error Reporting.
. (Join-Path $PSScriptRoot '_common.ps1')

# Quotes one argument for Start-Process (which joins the array with spaces and
# does not add quotes itself). Empty/space-free tokens stay unchanged.
function ConvertTo-QuotedArgument([string]$Value) {
    if ([string]::IsNullOrEmpty($Value)) { return '""' }
    if ($Value -match '\s') { return '"' + $Value + '"' }
    return $Value
}

# Prints the two supported native-capture recipes: procdump (manual download)
# and WER LocalDumps (HKLM-only, needs administrator). Never installs anything.
function Show-NativeCaptureRecipe([string]$DumpDir) {
    Write-Output 'Native crash capture (managed handlers cannot see access violations):'
    Write-Output ''
    Write-Output 'A) procdump (Sysinternals, free, manual unzip - no auto-install):'
    Write-Output '   Download: https://learn.microsoft.com/sysinternals/downloads/procdump'
    Write-Output "   procdump64.exe -ma -e -n 1 -x `"$DumpDir`" <app.exe> --foreground --test-crash=bg"
    Write-Output '   Configure the path once in tools/tools-config.local.json (gitignored):'
    Write-Output '     { "version": 1, "tools": { "procdump": { "path": "C:\\path\\to\\procdump64.exe" } } }'
    Write-Output '   Or set the CSSH_PROCDUMP_PATH environment variable for one session.'
    Write-Output ''
    Write-Output 'B) Windows Error Reporting LocalDumps (elevated; HKLM-only, HKCU unsupported):'
    Write-Output "   reg add `"HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\CsSshClient.Desktop.exe`" /v DumpFolder /t REG_EXPAND_SZ /d `"$DumpDir`" /f"
    Write-Output "   reg add `"HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\CsSshClient.Desktop.exe`" /v DumpType /t REG_DWORD /d 2 /f"
    Write-Output "   reg add `"HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\CsSshClient.Desktop.exe`" /v DumpCount /t REG_DWORD /d 10 /f"
    Write-Output '   The per-image key keeps other applications on their existing settings.'
    Write-Output '   Run this command with -ApplyWer to apply them (elevated), -RemoveWer to delete the key.'
}

# Applies or removes the per-image WER LocalDumps key. Always prints the exact
# commands first; elevation is requested only when the operator passed the
# switch, never silently.
function Invoke-WerConfiguration([string]$DumpDir, [switch]$Remove) {
    $imageKey = 'HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\CsSshClient.Desktop.exe'
    $commands = if ($Remove) {
        @("reg delete `"$imageKey`" /f")
    }
    else {
        @(
            "reg add `"$imageKey`" /v DumpFolder /t REG_EXPAND_SZ /d `"$DumpDir`" /f",
            "reg add `"$imageKey`" /v DumpType /t REG_DWORD /d 2 /f",
            "reg add `"$imageKey`" /v DumpCount /t REG_DWORD /d 10 /f"
        )
    }

    Write-Output "WER LocalDumps: $(if ($Remove) { 'remove' } else { 'apply' }) per-image key"
    foreach ($command in $commands) { Write-Output "  $command" }

    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    $elevated = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

    foreach ($command in $commands) {
        # Pass the whole reg argument string verbatim: Start-Process with a
        # single string does not re-quote, so the printed command and the
        # executed command are identical.
        $regArguments = $command -replace '^reg\s+', ''
        $startArgs = @{
            FilePath     = 'reg.exe'
            ArgumentList = $regArguments
            Wait         = $true
            PassThru     = $true
        }
        if (-not $elevated) { $startArgs['Verb'] = 'RunAs' }
        try {
            $process = Start-Process @startArgs
            $verb = ($regArguments -split '\s+', 2)[0]
            Write-Output "  exit=$($process.ExitCode) ($verb)"
            if ($process.ExitCode -ne 0) { throw "reg $verb failed with exit $($process.ExitCode)" }
        }
        catch {
            throw "WER configuration failed: $($_.Exception.Message). Run the printed commands in an elevated shell."
        }
    }
    Write-Output 'WER LocalDumps configured. Reproduce the crash, then check the dump folder.'
}

function Get-ConfiguredDumpDir {
    foreach ($name in @('tools-config.local.json','tools-config.json')) {
        $path = Join-Path $toolsDir $name
        if (-not (Test-Path -LiteralPath $path)) { continue }
        try {
            $doc = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
            $diag = $doc.PSObject.Properties['diagnostics']
            if ($null -ne $diag -and $null -ne $diag.Value) {
                $d = $diag.Value.PSObject.Properties['dumpDirectory']
                if ($null -ne $d -and -not [string]::IsNullOrWhiteSpace([string]$d.Value)) { return [string]$d.Value }
            }
        } catch { Write-Verbose 'Ignored non-fatal dump-capture cleanup error.' }
    }
    return $null
}

function Invoke-DevDumpCapture {
    $configuredDumpDir = Get-ConfiguredDumpDir
    $dumpDir = if ($DumpDir) { $DumpDir } elseif ($configuredDumpDir) { $configuredDumpDir } else { Join-Path $repoRoot 'tools/.dumps' }
    if (-not [System.IO.Path]::IsPathRooted($dumpDir)) { $dumpDir = Join-Path $repoRoot $dumpDir }
    $dumpDir = [System.IO.Path]::GetFullPath($dumpDir)

    # Native dump tooling in scope is Windows-only (macOS lldb / Linux
    # dotnet-dump recipes are explicitly out of 0.1.40 scope).
    if (-not ($IsWindows -or $env:OS -eq 'Windows_NT')) {
        Write-Output 'dump-capture: unsupported-on-Windows-only (native .dmp tooling is Windows-only in 0.1.40)'
        return
    }

    if ($ApplyWer -or $RemoveWer) {
        Invoke-WerConfiguration -DumpDir $dumpDir -Remove:$RemoveWer
        return
    }

    $appPath = if ($AppPath) { $AppPath } else { 'src/CsSshClient.Desktop/bin/Debug/net10.0/CsSshClient.Desktop.exe' }
    if (-not [System.IO.Path]::IsPathRooted($appPath)) { $appPath = Join-Path $repoRoot $appPath }
    $appPath = [System.IO.Path]::GetFullPath($appPath)

    $appArguments = if ($AppArgs.Count -gt 0) { $AppArgs } else { @('--foreground', '--test-crash=bg') }

    $tool = Resolve-ExternalTool -Name procdump -EnvVar 'CSSH_PROCDUMP_PATH'
    if (-not $tool) {
        Write-Output ''
        Show-NativeCaptureRecipe -DumpDir $dumpDir
        return
    }

    if (-not (Test-Path -LiteralPath $appPath)) {
        throw "app not found: $appPath. Build first: dev.ps1 build -Config Debug"
    }

    $count = if ($DumpCount -gt 0) { $DumpCount } else { 1 }
    $procdumpArguments = @(
        '-accepteula',
        '-ma',
        '-e',
        '-n', "$count",
        '-x', (ConvertTo-QuotedArgument $dumpDir),
        (ConvertTo-QuotedArgument $appPath)
    ) + @($appArguments | ForEach-Object { ConvertTo-QuotedArgument $_ })

    if ($DryRun) {
        Write-Output "dump-capture: procdump=$($tool.Path) (source=$($tool.Source))"
        Write-Output "dump-capture: dump-dir=$dumpDir"
        Write-Output "dump-capture: command=`"$($tool.Path)`" $($procdumpArguments -join ' ')"
        return
    }

    New-Item -ItemType Directory -Force -Path $dumpDir | Out-Null
    $before = @(Get-ChildItem -LiteralPath $dumpDir -Filter '*.dmp' -ErrorAction SilentlyContinue | ForEach-Object FullName)
    $started = Get-Date
    Write-Output "dump-capture: launching procdump (bound $Seconds s)"

    $process = Start-Process -FilePath $tool.Path -ArgumentList $procdumpArguments -PassThru
    $boundMs = [Math]::Max(1, $Seconds) * 1000
    if (-not $process.WaitForExit($boundMs)) {
        # procdump can stay attached if the app never crashes; the bound keeps
        # an automated run from hanging forever.
        Write-Output "dump-capture: procdump still attached after $Seconds s; stopping it"
        try { $process.Kill($true) } catch { Write-Output "dump-capture: kill failed ($($_.Exception.Message))" }
    }
    else {
        Write-Output "dump-capture: procdump exit=$($process.ExitCode)"
    }

    $dumps = @(Get-ChildItem -LiteralPath $dumpDir -Filter '*.dmp' -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notin $before -and $_.LastWriteTime -ge $started.AddSeconds(-2) } |
        Sort-Object LastWriteTime)
    if ($dumps.Count -eq 0) {
        Write-Output 'dump-capture: NO DUMP WRITTEN. Use --test-crash=bg to force a native-visible crash, or check the app log.'
        Write-Output ''
        Show-NativeCaptureRecipe -DumpDir $dumpDir
        return
    }
    foreach ($dump in $dumps) {
        $sizeMb = [Math]::Round($dump.Length / 1MB, 1)
        Write-Output "dump-capture: dump=$($dump.FullName) size=${sizeMb} MB"
    }
    Write-Output "dump-capture-ok count=$($dumps.Count) dir=$dumpDir"
}
