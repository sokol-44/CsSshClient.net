# Dev command module 'build' — extracted from tools/dev.ps1 in 0.1.28.
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevBuild {
            if ($List) {
                # Read-only catalog: no publish, no apphost launch.
                Write-Output 'ENUM build configs=3 source=dev.ps1 -Config'
                Write-Output 'CONFIG Debug   - publish to release/debug.'
                Write-Output 'CONFIG Release - publish to release/prod.'
                Write-Output 'CONFIG Both    - publish both configurations.'
                Write-Output "RID default=$Rid known=win-x64,linux-x64,linux-arm64,osx-x64,osx-arm64"
                exit 0
            }

            if ($Config -notin @('Debug', 'Release', 'Both')) { throw "invalid Config: $Config" }
            $configs = if ($Config -eq 'Both') { @('Debug', 'Release') } else { @($Config) }
            New-Item -ItemType Directory -Force -Path (Join-Path $repoRoot 'release') | Out-Null
            New-Item -ItemType Directory -Force -Path (Join-Path $repoRoot 'release/debug') | Out-Null
            New-Item -ItemType Directory -Force -Path (Join-Path $repoRoot 'release/prod') | Out-Null

            foreach ($cfg in $configs) {
                $outRel = if ($cfg -eq 'Debug') { 'release/debug' } else { 'release/prod' }
                $outAbs = Join-Path $repoRoot $outRel
                New-Item -ItemType Directory -Force -Path $outAbs | Out-Null

                # 0.1.38 T6: a running published client locks release/debug DLLs
                # (MSB3021). Signal it first so its state dump is saved.
                $holders = @(Get-DevLockedProcess -OutputDirectory $outRel)
                if ($holders.Count -gt 0) {
                    Write-Output "build: client holds $outRel (pid $($holders.Id -join ',')); signalling"
                    foreach ($result in @(Invoke-DevDumpAndExit -ProcessId @($holders.Id) -WaitSeconds 8)) {
                        Write-Output "SIGNAL pid=$($result.Pid) signaled=$($result.Signaled) exited=$($result.Exited) forced=$($result.Forced)"
                    }
                    $still = @(Get-DevLockedProcess -OutputDirectory $outRel)
                    if ($still.Count -gt 0) {
                        Write-DevError -Message "client still holds $outRel (pid $($still.Id -join ',')). Windows: [System.Threading.EventWaitHandle]::OpenExisting('Global\CsSshClient_DumpAndExit').Set(); Unix: kill -USR1 <pid>. Re-run build after it exits." -Command 'build'
                        exit 2
                    }
                }

                # Fresh: remove stale bin/obj for src projects so MSBuild cannot skip changed sources.
                $srcRoot = Join-Path $repoRoot 'src'
                foreach ($projDir in @(Get-ChildItem -LiteralPath $srcRoot -Directory -ErrorAction SilentlyContinue)) {
                    foreach ($sub in @('bin', 'obj')) {
                        $p = Join-Path $projDir.FullName $sub
                        if (Test-Path -LiteralPath $p) {
                            Remove-Item -LiteralPath $p -Recurse -Force -ErrorAction SilentlyContinue
                        }
                    }
                }

                Write-Output "=== publish $cfg ($Rid) -> $outRel (fresh rebuild) ==="
                & dotnet publish (Join-Path $repoRoot 'src/CsSshClient.Desktop/CsSshClient.Desktop.csproj') -c $cfg -r $Rid --self-contained -o $outAbs
                if ($LASTEXITCODE -ne 0) { throw "publish failed for $cfg (exit $LASTEXITCODE)" }

                $exeCandidates = @('CsSshClient.exe', 'CsSshClient.Desktop.exe')
                $exe = $null
                foreach ($name in $exeCandidates) {
                    $candidate = Join-Path $outAbs $name
                    if (Test-Path -LiteralPath $candidate) { $exe = $candidate; break }
                }
                if (-not $exe) { throw "apphost missing in $outAbs (expected CsSshClient.exe or CsSshClient.Desktop.exe)" }
                & $exe -V 2>&1 | Tee-Object -Variable versionOut | Out-Null
                if ($LASTEXITCODE -ne 0) { throw "launch check failed for $cfg (exit $LASTEXITCODE)" }
                $fileCount = (Get-ChildItem -LiteralPath $outAbs -Recurse -File | Measure-Object).Count
                $gitSha = (& git -C $repoRoot rev-parse --short=8 HEAD 2>$null | Select-Object -First 1)
                if (-not $gitSha) { $gitSha = 'unknown' }
                $dirtyLines = @(& git -C $repoRoot status --porcelain 2>$null | Where-Object { $_ })
                $activeDevel = if ($dirtyLines.Count -gt 0) { ' activeDevel' } else { '' }
                $buildTime = [DateTime]::UtcNow.ToString('yyyy-MM-dd_HH:mm:ss')
                Write-Output "build-ok config=$cfg rid=$Rid exe=$exe files=$fileCount version=$($versionOut -join ' ') git=$gitSha$activeDevel build_time=$buildTime"

                if ($dirtyLines.Count -gt 0) {
                    Write-Output "activeDevel.dirty_files count=$($dirtyLines.Count)"
                    foreach ($line in $dirtyLines) {
                        $rel = $line.Substring([Math]::Min(3, $line.Length)).Trim()
                        $full = Join-Path $repoRoot $rel
                        if (Test-Path -LiteralPath $full -PathType Leaf) {
                            $fi = Get-Item -LiteralPath $full
                            $hash = (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()
                            Write-Output "dirty $rel size=$($fi.Length) sha256=$hash mtime_utc=$($fi.LastWriteTimeUtc.ToString('yyyy-MM-dd_HH:mm:ss'))"
                        } else {
                            Write-Output "dirty $rel (missing/deleted)"
                        }
                    }
                    Write-Output "activeDevel.output_dlls"
                    $dlls = Get-ChildItem -LiteralPath $outAbs -File -Include *.dll,*.exe | Where-Object { $_.Name -like 'CsSshClient.*' -or $_.Name -like 'XtermSharp.Net*' } | Sort-Object Name
                    foreach ($dll in $dlls) {
                        $hash = (Get-FileHash -LiteralPath $dll.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
                        Write-Output "dll name=$($dll.Name) size=$($dll.Length) sha256=$hash build_time_utc=$($dll.LastWriteTimeUtc.ToString('yyyy-MM-dd_HH:mm:ss'))"
                    }
                }
            }
            exit 0
}
