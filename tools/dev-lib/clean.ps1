# Dev command module 'clean' — extracted from tools/dev.ps1 in 0.1.28.
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevClean {
            $ct = if ($SubTarget) { $SubTarget } elseif ($CleanTarget) { $CleanTarget } elseif ($Target -ne 'terminal') { $Target } else { '' }
            if ($ct -notin @('fuzz', 'profile', 'bench', 'analyze', 'all')) { throw "clean target must be fuzz|profile|bench|analyze|all (got '$ct')" }

            if ($List) {
                Write-Output '--- fuzz runs ---'
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.fuzz/runs') -Directory -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                Write-Output '--- profile runs ---'
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.profile/runs') -Directory -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.profile') -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^\d{8}-\d{6}' } | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                Write-Output '--- bench runs ---'
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.bench/runs') -Directory -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                Write-Output '--- analysis runs ---'
                Get-ChildItem -LiteralPath (Join-Path $toolsDir '.analysis/runs') -Directory -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { Write-Output $_.FullName }
                exit 0
            }

            $cutoff = (Get-Date).AddDays(-$OlderThanDays)
            # List object (not $script: array) so the nested helper mutates the same
            # collection after this body moved out of dev.ps1's script scope.
            $candidates = [System.Collections.Generic.List[string]]::new()
            function Add-Candidate([string]$Path, [System.Collections.Generic.List[string]]$Sink) {
                if (-not (Test-Path -LiteralPath $Path)) { return }
                $full = (Resolve-Path -LiteralPath $Path).Path
                $excluded = $false
                foreach ($needle in @('fuzz-seeds', 'fuzz-corpus', 'fuzz-findings', '.profile\perfview', 'libfuzzer-dotnet-windows.exe', 'BenchmarkDotNet.Artifacts')) {
                    if ($full -like "*$needle*") { $excluded = $true }
                }
                if ($excluded) { return }
                if (-not $Sink.Contains($full)) { $Sink.Add($full) }
            }

            $wantFuzz = $ct -in @('fuzz', 'all')
            $wantProfile = $ct -in @('profile', 'all')
            $wantBench = $ct -in @('bench', 'all')
            $wantAnalyze = $ct -in @('analyze', 'all')

            if ($wantFuzz) {
                $runsRoot = Join-Path $toolsDir '.fuzz/runs'
                if (Test-Path -LiteralPath $runsRoot) {
                    Get-ChildItem -LiteralPath $runsRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -and $_.Name -like "$DeleteRun*") { Add-Candidate $_.FullName $candidates }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '^\d{8}-\d{6}') { Add-Candidate $_.FullName $candidates }
                    }
                }
                $fuzzRoot = Join-Path $toolsDir '.fuzz'
                if (Test-Path -LiteralPath $fuzzRoot) {
                    Get-ChildItem -LiteralPath $fuzzRoot -File -Filter 'campaign-*.log' -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -or $_.LastWriteTime -lt $cutoff) { Add-Candidate $_.FullName $candidates }
                    }
                    Get-ChildItem -LiteralPath $fuzzRoot -Directory -Filter 'publish-*' -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -or $_.LastWriteTime -lt $cutoff) { Add-Candidate $_.FullName $candidates }
                    }
                }
            }

            if ($wantProfile) {
                $runsRoot = Join-Path $toolsDir '.profile/runs'
                if (Test-Path -LiteralPath $runsRoot) {
                    Get-ChildItem -LiteralPath $runsRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -and $_.Name -like "$DeleteRun*") { Add-Candidate $_.FullName $candidates }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '^\d{8}-\d{6}') { Add-Candidate $_.FullName $candidates }
                    }
                }
                $profileRoot = Join-Path $toolsDir '.profile'
                if (Test-Path -LiteralPath $profileRoot) {
                    Get-ChildItem -LiteralPath $profileRoot -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne 'perfview' -and $_.Name -match '^\d{8}-\d{6}' } | ForEach-Object {
                        if ($DeleteRun -or $_.LastWriteTime -lt $cutoff) { Add-Candidate $_.FullName $candidates }
                    }
                }
            }

            if ($wantBench) {
                $runsRoot = Join-Path $toolsDir '.bench/runs'
                if (Test-Path -LiteralPath $runsRoot) {
                    Get-ChildItem -LiteralPath $runsRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -and $_.Name -like "$DeleteRun*") { Add-Candidate $_.FullName $candidates }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '^\d{8}-\d{6}') { Add-Candidate $_.FullName $candidates }
                    }
                }
            }

            if ($wantAnalyze) {
                $runsRoot = Join-Path $toolsDir '.analysis/runs'
                if (Test-Path -LiteralPath $runsRoot) {
                    Get-ChildItem -LiteralPath $runsRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                        if ($DeleteRun -and $_.Name -like "$DeleteRun*") { Add-Candidate $_.FullName $candidates }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '^\d{8}-\d{6}') { Add-Candidate $_.FullName $candidates }
                    }
                }
                $logsRoot = Join-Path $toolsDir '.analysis/logs'
                if (Test-Path -LiteralPath $logsRoot) {
                    Get-ChildItem -LiteralPath $logsRoot -File -ErrorAction SilentlyContinue | ForEach-Object {
                        $match = $false
                        if ($DeleteRun -and $_.Name -like "*$DeleteRun*") { $match = $true }
                        elseif ((-not $DeleteRun) -and $_.LastWriteTime -lt $cutoff -and $_.Name -match '-\d{8}-\d{6}-') { $match = $true }
                        if ($match) { Add-Candidate $_.FullName $candidates }
                    }
                }
            }

            Write-Output "clean-plan target=$ct older_than_days=$OlderThanDays apply=$Apply delete_run=$DeleteRun candidates=$($candidates.Count)"
            foreach ($c in ($candidates | Sort-Object)) { Write-Output "CANDIDATE $c" }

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
