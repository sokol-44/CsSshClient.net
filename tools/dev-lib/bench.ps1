# Dev command module 'bench' — extracted from tools/dev.ps1 in 0.1.28.
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevBench {
            $stamp = Stamp
            $runDir = Join-Path $toolsDir ".bench/runs/$stamp"
            New-Item -ItemType Directory -Force -Path $runDir | Out-Null

            $projectAbs = Join-Path $repoRoot $Project
            Write-Output "bench-start filter=$Filter project=$Project run=$runDir"
            & dotnet run -c Release --project $projectAbs -- --filter $Filter --artifacts $runDir 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'bench.log')
            $code = $LASTEXITCODE

            $mdReports = @(Get-ChildItem -LiteralPath $runDir -Recurse -File -Filter *.md -ErrorAction SilentlyContinue | Sort-Object FullName)
            $reportBodies = @()
            foreach ($m in $mdReports) { $reportBodies += "### $($m.FullName.Substring($runDir.Length + 1))`n`n" + (Get-Content -LiteralPath $m.FullName -Raw) }

            $artifacts = @(Get-ChildItem -LiteralPath $runDir -File -Recurse -ErrorAction SilentlyContinue | Sort-Object FullName)
            $artifactLines = foreach ($a in $artifacts) { "- $($a.FullName.Substring($runDir.Length + 1)) bytes=$($a.Length) sha256=$(Sha256 $a.FullName)" }
            if ($artifacts.Count -eq 0) { $artifactLines = @('- none') }

            $baseline = @"
Baseline (docs/prompt/0.1.20/results.md, 13 benchmarks, 4 suites, 204.23 s):
- CommandLineParser ParseFullMatrix 1087.99 ns / 1088 B
- CommandLineParser ParseMinimal 79.63 ns / 256 B
- CommandLineParser ParseRejectedSwitch 95.78 ns / 384 B
- JsonSessionStorage LoadLargeKnownHosts 4.630 ms / 837.12 KB
- JsonSessionStorage SaveProfiles 1.410 ms / 6.35 KB
- JsonSessionStorage SaveKnownHostUpsert 25.211 ms / 876.15 KB
- TerminalBridge Feed512BytePacket 10336.919 ns / 680 B
- TerminalBridge Feed8KPacketsIn512ByteSlices 180972.368 ns / 10280 B
- TerminalBridge FeedEscapeHeavy8K 777875.977 ns / 163416 B
- TerminalBridge ConsumeDirtyFlag 6.326 ns / 0 B
- XtermEngine ParsePlain8K 149.2 us / 9.19 KB
- XtermEngine ParseEscapeHeavy8K 766.3 us / 154.73 KB
- XtermEngine ParseCrashReplays 8545.3 us / 17846.48 KB
"@

            $report = @"
# Bench for agent

command: dotnet run -c Release --project $Project -- --filter $Filter --artifacts $runDir
filter: $Filter
exit_code: $code
run_dir: $($runDir.Substring($repoRoot.Length + 1))
host: SDK 10.0.404, BenchmarkDotNet 0.15.8

$baseline

## Generated reports
$($reportBodies -join "`n")

## Artifacts
$($artifactLines -join "`n")
"@
            $reportPath = Join-Path $runDir 'bench-for-agent.md'
            Write-Report -Path $reportPath -Content $report
            exit 0
}
