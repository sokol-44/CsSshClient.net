# Dev command module 'clean' — dry-run/apply removal of dated run artifacts.
# Source spec: docs/project-prompts/0.1.29-dev-help-errors-and-linux-guide.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevClean {
            $ct = if ($SubTarget) { $SubTarget } elseif ($CleanTarget) { $CleanTarget } else { $Target }
            # dev.ps1 validation requires a target unless -List; -List means all.
            if (-not $ct) { $ct = 'all' }
            if ($ct -notin @('fuzz', 'profile', 'bench', 'analyze', 'build', 'all')) {
                throw "clean target must be fuzz|profile|bench|analyze|build|all (got '$ct')"
            }

            $cutoff = (Get-Date).AddDays(-$OlderThanDays)
            $wantFuzz = $ct -in @('fuzz', 'all')
            $wantProfile = $ct -in @('profile', 'all')
            $wantBench = $ct -in @('bench', 'all')
            $wantAnalyze = $ct -in @('analyze', 'all')
            $wantBuild = $ct -in @('build', 'all')

            # Age comes from a yyyyMMdd-HHmmss stamp in the name (a touched run
            # keeps its original age); LastWriteTime is the fallback for other
            # artifacts. This is what previously produced candidates=0 for
            # runs whose directory mtime was newer than the stamp.
            function Get-ArtifactDate {
                param([System.IO.FileSystemInfo]$Item)
                $m = [regex]::Match($Item.Name, '(\d{8}-\d{6})')
                if ($m.Success) {
                    try {
                        return [datetime]::ParseExact($m.Groups[1].Value, 'yyyyMMdd-HHmmss', [Globalization.CultureInfo]::InvariantCulture)
                    }
                    catch {
                        # Expected for names without a run stamp; the mtime
                        # fallback below is deliberate, so no error is raised.
                        Write-Debug "artifact stamp not parseable: $($Item.Name)"
                    }
                }
                return $Item.LastWriteTime
            }

            function Test-Excluded([string]$Full) {
                # 0.1.31: protect the platform-selected engines and wine state.
                foreach ($needle in @('fuzz-seeds', 'fuzz-corpus', 'fuzz-findings', '.profile\perfview', 'libfuzzer-dotnet-windows.exe', 'libfuzzer-dotnet-debian', 'libfuzzer-dotnet-ubuntu', '.wine', 'wine-prefix', 'BenchmarkDotNet.Artifacts')) {
                    if ($Full -like "*$needle*") { return $true }
                }
                return $false
            }

            function Test-Selected([System.IO.FileSystemInfo]$Item) {
                if ($DeleteRun) { return $Item.Name -like "$DeleteRun*" }
                return (Get-ArtifactDate $Item) -lt $cutoff
            }

            $candidates = [System.Collections.Generic.List[string]]::new()
            function Add-Candidate([System.IO.FileSystemInfo]$Item, [System.Collections.Generic.List[string]]$Sink) {
                if (-not $Item) { return }
                $full = (Resolve-Path -LiteralPath $Item.FullName).Path
                if (Test-Excluded $full) { return }
                if (-not $Sink.Contains($full)) { $Sink.Add($full) }
            }

            # Singular noun in 0.1.30: PSUseSingularNouns; only the local helper
            # name changed, selection logic and callers are unchanged.
            function Get-SectionItem([string]$Dir, [string]$Type, [string]$Filter = '*') {
                if (-not (Test-Path -LiteralPath $Dir)) { return @() }
                $params = @{ LiteralPath = $Dir; ErrorAction = 'SilentlyContinue' }
                if ($Type -eq 'Directory') { $params.Directory = $true } else { $params.File = $true }
                if ($Filter -ne '*') { $params.Filter = $Filter }
                return @(Get-ChildItem @params | Where-Object { -not (Test-Excluded $_.FullName) -and (Test-Selected $_) } | Sort-Object Name)
            }

            $fuzzRuns = @(); $fuzzLogs = @(); $profileRuns = @(); $benchRuns = @()
            $analyzeRuns = @(); $analyzeLogs = @(); $buildDirs = @()

            if ($wantFuzz) {
                $fuzzRuns = @(Get-SectionItem (Join-Path $toolsDir '.fuzz/runs') 'Directory')
                $fuzzRoot = Join-Path $toolsDir '.fuzz'
                $fuzzLogs = @(Get-SectionItem $fuzzRoot 'File' 'campaign-*.log') +
                            @(Get-SectionItem $fuzzRoot 'Directory' 'publish-*')
            }
            if ($wantProfile) {
                $profileRuns = @(Get-SectionItem (Join-Path $toolsDir '.profile/runs') 'Directory') +
                               @(Get-SectionItem (Join-Path $toolsDir '.profile') 'Directory' | Where-Object { $_.Name -match '^\d{8}-\d{6}' })
            }
            if ($wantBench) { $benchRuns = @(Get-SectionItem (Join-Path $toolsDir '.bench/runs') 'Directory') }
            if ($wantAnalyze) {
                $analyzeRuns = @(Get-SectionItem (Join-Path $toolsDir '.analysis/runs') 'Directory')
                $analyzeLogs = @(Get-SectionItem (Join-Path $toolsDir '.analysis/logs') 'File')
            }
            if ($wantBuild) {
                # Build outputs are not age-stamped; clean build/all removes them outright.
                $buildDirs = @(Get-ChildItem -LiteralPath $repoRoot -Recurse -Directory -ErrorAction SilentlyContinue |
                    Where-Object { $_.Name -in @('bin', 'obj') -and -not (Test-Excluded $_.FullName) } |
                    Sort-Object FullName)
            }

            if ($List) {
                # Read-only view of every selected target, with report paths.
                Write-Output "CLEAN-LIST target=$ct older_than_days=$OlderThanDays cutoff=$($cutoff.ToString('yyyy-MM-dd HH:mm'))"
                function Show-ListSection {
                    param([string]$Title, [array]$Items)
                    Write-Output "--- $Title ---"
                    foreach ($item in $Items) {
                        $kind = if ($item.PSIsContainer) { 'RUN' } else { 'LOG' }
                        Write-Output "$kind $($item.FullName) date=$((Get-ArtifactDate $item).ToString('yyyy-MM-dd HH:mm'))"
                        if ($item.PSIsContainer) {
                            Get-ChildItem -LiteralPath $item.FullName -Recurse -File -ErrorAction SilentlyContinue |
                                Where-Object { $_.Name -like '*-for-agent.md' -or $_.Name -eq 'campaign.log' } |
                                ForEach-Object { Write-Output "REPORT $($_.FullName)" }
                        }
                    }
                }
                if ($wantFuzz) {
                    Show-ListSection 'fuzz runs' $fuzzRuns
                    Show-ListSection 'fuzz logs / publish' $fuzzLogs
                }
                if ($wantProfile) { Show-ListSection 'profile runs' $profileRuns }
                if ($wantBench) { Show-ListSection 'bench runs' $benchRuns }
                if ($wantAnalyze) {
                    Show-ListSection 'analysis runs' $analyzeRuns
                    Show-ListSection 'analysis logs' $analyzeLogs
                }
                if ($wantBuild) {
                    Show-ListSection 'build outputs (bin/obj)' $buildDirs
                }
                exit 0
            }

            foreach ($item in @($fuzzRuns + $fuzzLogs + $profileRuns + $benchRuns + $analyzeRuns + $analyzeLogs)) {
                Add-Candidate $item $candidates
            }
            foreach ($item in @($buildDirs)) {
                Add-Candidate $item $candidates
            }

            Write-Output "clean-plan target=$ct older_than_days=$OlderThanDays apply=$Apply delete_run=$DeleteRun candidates=$($candidates.Count)"
            foreach ($c in ($candidates | Sort-Object)) { Write-Output "CANDIDATE $c" }
            if ($candidates.Count -eq 0) {
                Write-Output "NONE target=$ct older_than_days=$OlderThanDays reason=no dated artifacts older than cutoff (age: name stamp, fallback LastWriteTime)"
            }

            $deleted = 0
            if ($Apply) {
                foreach ($c in ($candidates | Sort-Object)) {
                    Remove-Item -LiteralPath $c -Recurse -Force
                    $deleted++
                    Write-Output "DELETED $c"
                }
            }
            Write-Output "clean-summary candidates=$($candidates.Count) deleted=$deleted kept=$($candidates.Count - $deleted)"
            exit 0
}

