# Dev command module 'profile' — extracted from tools/dev.ps1 in 0.1.28.
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevProfile {
            if ($List) {
                # Read-only catalog: no capture, no target lookup.
                Write-Output 'ENUM profile modes=5 source=dev.ps1 -Mode'
                Write-Output 'MODE trace    - dotnet-trace CPU/allocation trace; SpeedScope conversion.'
                Write-Output 'MODE counters - dotnet-counters live counters sample.'
                Write-Output 'MODE gcdump   - dotnet-gcdump heap snapshot.'
                Write-Output 'MODE dump     - dotnet-dump collect; briefly pauses the target.'
                Write-Output 'MODE all      - every mode above (dump pauses the target).'
                exit 0
            }

            $targetName = if ($ProcessName) { $ProcessName } else { "pid$ProcessId" }
            $stamp = Stamp
            $runDir = Join-Path $toolsDir ".profile/runs/$stamp-$Mode-$targetName"
            New-Item -ItemType Directory -Force -Path $runDir | Out-Null

            $profileScript = Join-Path $devLibDir 'profile-capture.ps1'
            # Child-process argv alias: never assign the $args automatic variable.
            $childArgs = @('-Mode', $Mode, '-ProcessId', "$ProcessId", '-ProcessName', $ProcessName, '-Seconds', "$Seconds", '-OutputDir', $runDir)
            Write-Output "profile-start mode=$Mode target=$targetName seconds=$Seconds run=$runDir"
            $code = Invoke-PwshFile -File $profileScript -Arguments $childArgs

            $commandsLog = Join-Path $runDir 'commands.log'
            $trace = Join-Path $runDir 'trace.nettrace'
            $heap = Join-Path $runDir 'heap.gcdump'
            $dump = Join-Path $runDir 'process.dmp'
            # counters.csv is produced by profile-capture.ps1; this wrapper only
            # consumes trace/gcdump/dump reports, so no local path is stored.

            # Lightweight analysis excerpts (never run dotnet-dump collect here).
            $analysisLines = @()
            try {
                if (Test-Path -LiteralPath $trace) {
                    $traceTool = Resolve-Tool 'dotnet-trace'
                    & $traceTool report $trace topN -n 12 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'trace-topN.txt') | Out-Null
                    if (Test-Path -LiteralPath (Join-Path $runDir 'trace-topN.txt')) {
                        $analysisLines += '--- dotnet-trace topN ---'
                        $analysisLines += (Get-Content -LiteralPath (Join-Path $runDir 'trace-topN.txt') | Select-Object -First 40)
                    }
                }
                if (Test-Path -LiteralPath $heap) {
                    $gcdumpTool = Resolve-Tool 'dotnet-gcdump'
                    & $gcdumpTool report $heap 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'gcdump-report.txt') | Out-Null
                    if (Test-Path -LiteralPath (Join-Path $runDir 'gcdump-report.txt')) {
                        $analysisLines += '--- dotnet-gcdump report ---'
                        $analysisLines += (Get-Content -LiteralPath (Join-Path $runDir 'gcdump-report.txt') | Select-Object -First 40)
                    }
                }
                if (Test-Path -LiteralPath $dump) {
                    $dumpTool = Resolve-Tool 'dotnet-dump'
                    & $dumpTool analyze $dump -c 'clrthreads' 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'dump-clrthreads.txt') | Out-Null
                    if (Test-Path -LiteralPath (Join-Path $runDir 'dump-clrthreads.txt')) {
                        $analysisLines += '--- dotnet-dump clrthreads ---'
                        $analysisLines += (Get-Content -LiteralPath (Join-Path $runDir 'dump-clrthreads.txt') | Select-Object -First 40)
                    }
                }
                $pv = $null
                if ($env:PERFVIEW_EXE) { $pv = $env:PERFVIEW_EXE }
                if (-not $pv) { $pv = Join-Path $toolsDir '.profile/perfview/PerfView.exe' }
                if ((Test-Path -LiteralPath $trace) -and (Test-Path -LiteralPath $pv)) {
                    # PerfView is Windows-only; run through wine only when
                    # dynamically detected, otherwise keep dotnet-trace evidence.
                    if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
                        & $pv /NoGui UserCommand GCStats $trace 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'perfview-gcstats.log') | Out-Null
                    }
                    elseif (Test-WineAvailable) {
                        & (Get-Command wine).Source $pv /NoGui UserCommand GCStats $trace 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'perfview-gcstats.log') | Out-Null
                    }
                    else {
                        $analysisLines += 'notice: PerfView unsupported on Linux (wine not detected); use dotnet-trace + SpeedScope'
                    }
                }
                $gcHtml = Join-Path $runDir 'trace.gcStats.html'
                if (Test-Path -LiteralPath $gcHtml) {
                    $pandoc = Get-Command 'pandoc' -ErrorAction SilentlyContinue
                    if ($pandoc) {
                        & pandoc -f html -t markdown --extract-media=media $gcHtml -o (Join-Path $runDir 'trace.gcStats.md') 2>&1 | Out-Null
                    }
                }
            }
            catch {
                $analysisLines += "analysis-error: $($_.Exception.Message)"
            }

            $artifacts = @(Get-ChildItem -LiteralPath $runDir -File -ErrorAction SilentlyContinue | Sort-Object Name)
            $artifactLines = foreach ($a in $artifacts) {
                "- $($a.Name) bytes=$($a.Length) sha256=$(Sha256 $a.FullName)"
            }
            if ($artifacts.Count -eq 0) { $artifactLines = @('- none') }

            $commandLines = @()
            if (Test-Path -LiteralPath $commandsLog) { $commandLines = Get-Content -LiteralPath $commandsLog }

            $report = @"
# Profile for agent

mode: $Mode
target_name: $targetName
process_id: $ProcessId
process_name: $ProcessName
seconds: $Seconds
exit_code: $code
run_dir: $($runDir.Substring($repoRoot.Length + 1))

## Command lines (this run)
$($commandLines -join "`n")

## Artifacts
$($artifactLines -join "`n")

## Analysis excerpts
$($analysisLines -join "`n")
"@
            $reportPath = Join-Path $runDir 'profile-for-agent.md'
            Write-Report -Path $reportPath -Content $report
            exit 0
}
