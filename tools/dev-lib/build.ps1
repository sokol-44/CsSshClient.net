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
                Write-Output "=== publish $cfg ($Rid) -> $outRel ==="
                & dotnet publish (Join-Path $repoRoot 'src/LightSshClient.Desktop/LightSshClient.Desktop.csproj') -c $cfg -r $Rid --self-contained -o $outAbs
                if ($LASTEXITCODE -ne 0) { throw "publish failed for $cfg (exit $LASTEXITCODE)" }

                $exeCandidates = @('LightSshClient.exe', 'LightSshClient.Desktop.exe')
                $exe = $null
                foreach ($name in $exeCandidates) {
                    $candidate = Join-Path $outAbs $name
                    if (Test-Path -LiteralPath $candidate) { $exe = $candidate; break }
                }
                if (-not $exe) { throw "apphost missing in $outAbs (expected LightSshClient.exe or LightSshClient.Desktop.exe)" }
                & $exe -V 2>&1 | Tee-Object -Variable versionOut | Out-Null
                if ($LASTEXITCODE -ne 0) { throw "launch check failed for $cfg (exit $LASTEXITCODE)" }
                $fileCount = (Get-ChildItem -LiteralPath $outAbs -Recurse -File | Measure-Object).Count
                Write-Output "build-ok config=$cfg rid=$Rid exe=$exe files=$fileCount version=$($versionOut -join ' ')"
            }
            exit 0
}
