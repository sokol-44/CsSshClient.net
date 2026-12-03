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

                Write-Output "=== publish $cfg ($Rid) -> $outRel ==="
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
                Write-Output "build-ok config=$cfg rid=$Rid exe=$exe files=$fileCount version=$($versionOut -join ' ')"
            }
            exit 0
}
