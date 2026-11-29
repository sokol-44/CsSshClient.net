# Dev command module 'test' — extracted from tools/dev.ps1 in 0.1.28.
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevTest {
            $manifestPath = Join-Path $toolsDir 'test-groups.json'
            $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json

            if ($ListGroups -or $List) {
                # Read-only catalog: no build, no test run.
                $props = @($manifest.groups.PSObject.Properties)
                Write-Output "ENUM test groups=$($props.Count) source=tools/test-groups.json"
                foreach ($p in $props) {
                    $filters = @($p.Value.filters).Count
                    Write-Output "GROUP $($p.Name) project=$($p.Value.project) filters=$filters"
                }
                exit 0
            }

            & dotnet build (Join-Path $repoRoot 'LightSshClient.slnx') -c Debug
            if ($LASTEXITCODE -ne 0) { throw "build failed (exit $LASTEXITCODE)" }

            $stamp = Stamp
            $logDir = Join-Path $toolsDir '.analysis/logs'
            New-Item -ItemType Directory -Force -Path $logDir | Out-Null

            if ($All) {
                $log = Join-Path $logDir "test-all-$stamp.log"
                $start = Get-Date
                & dotnet test (Join-Path $repoRoot 'LightSshClient.slnx') --no-build 2>&1 | Tee-Object -FilePath $log
                $code = $LASTEXITCODE
                $duration = [math]::Round(((Get-Date) - $start).TotalSeconds, 2)
                Write-Output "TEST all exit=$code duration=${duration}s log=$($log.Substring($repoRoot.Length + 1))"
                exit $code
            }

            $selectedGroups = @($Group)
            if ($selectedGroups.Count -eq 0 -and [string]::IsNullOrWhiteSpace($Test)) {
                throw 'test requires -All, -Group, or -Test'
            }

            if ($selectedGroups.Count -gt 0) {
                foreach ($g in $selectedGroups) {
                    if (-not $manifest.groups.PSObject.Properties.Name.Contains($g)) {
                        $available = ($manifest.groups.PSObject.Properties.Name | Sort-Object) -join ', '
                        throw "unknown group '$g'. available: $available"
                    }
                }
            }

            $projectGroups = [ordered]@{}
            if ($selectedGroups.Count -gt 0) {
                foreach ($g in $selectedGroups) { $projectGroups[$g] = $manifest.groups.$g }
            }
            else {
                foreach ($alias in @('core', 'ssh', 'terminal', 'desktop')) {
                    $projectGroups[$alias] = $manifest.groups.$alias
                }
            }

            $anyFailure = $false
            foreach ($entry in $projectGroups.GetEnumerator()) {
                $groupName = $entry.Key
                $groupDef = $entry.Value
                $projectRel = $groupDef.project
                $projectAbs = Join-Path $repoRoot $projectRel
                $filters = @($groupDef.filters)

                if (-not [string]::IsNullOrWhiteSpace($Test)) {
                    $filter = "FullyQualifiedName~$Test"
                }
                elseif ($filters.Count -gt 0) {
                    $filter = ($filters | ForEach-Object { "FullyQualifiedName~$_" }) -join '|'
                }
                else {
                    $filter = ''
                }

                $log = Join-Path $logDir "test-$groupName-$stamp.log"
                $args = @('test', $projectAbs, '--no-build')
                if ($filter) { $args += @('--filter', $filter) }

                $start = Get-Date
                & dotnet @args 2>&1 | Tee-Object -FilePath $log
                $code = $LASTEXITCODE
                $duration = [math]::Round(((Get-Date) - $start).TotalSeconds, 2)

                $passed = 0; $failed = 0; $skipped = 0
                $logText = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Raw } else { '' }
                $m = [regex]::Match($logText, 'Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+)')
                if ($m.Success) {
                    $failed = [int]$m.Groups[1].Value
                    $passed = [int]$m.Groups[2].Value
                    $skipped = [int]$m.Groups[3].Value
                }
                if ($logText -match 'No test matches') { $code = 1 }
                if (($passed + $failed + $skipped) -eq 0 -and $code -eq 0) { $code = 1 }

                $status = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
                if ($code -ne 0) { $anyFailure = $true }
                Write-Output "$status group=$groupName passed=$passed failed=$failed skipped=$skipped duration=${duration}s exit=$code"
            }

            if ($anyFailure) { exit 1 } else { exit 0 }
}
