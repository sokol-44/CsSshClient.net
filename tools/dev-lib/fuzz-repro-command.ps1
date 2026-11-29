# Dev command module 'fuzz-repro' — dev.ps1 front end for the standalone replay script (0.1.30).
# Source spec: docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md
. (Join-Path $PSScriptRoot '_common.ps1')

$script:FuzzReproSeeds = @(
    'terminal|tools/fuzz-seeds/terminal/plain'
    'cli|tools/fuzz-seeds/cli/basic'
    'json|tools/fuzz-seeds/json/empty-obj'
    'agent|tools/fuzz-seeds/agent/sign-ok'
    'sshconfig|tools/fuzz-seeds/sshconfig/host-block'
)

function Invoke-DevFuzzRepro {
    if ($List) {
        # Read-only catalog: no build and no replay.
        Write-Output "ENUM fuzz-repro seeds=5 source=tools/fuzz-seeds"
        foreach ($entry in $script:FuzzReproSeeds) {
            $parts = $entry -split '\|'
            Write-Output "SEED target=$($parts[0]) path=$($parts[1])"
        }
        Write-Output 'SWITCH -All replays all five seeds; -Target/-InputFile replay one input.'
        exit 0
    }

    $reproScript = Join-Path $devLibDir 'fuzz-repro.ps1'
    $childArgs = @()
    if ($All) {
        $childArgs += @('-All')
    }
    else {
        if (-not $Target -or -not $InputFile) {
            Write-DevError -Message 'fuzz-repro requires -All or both -Target and -InputFile' -Command 'fuzz-repro'
            exit 2
        }
        $resolved = if ([System.IO.Path]::IsPathRooted($InputFile)) { $InputFile } else { Join-Path $repoRoot $InputFile }
        $childArgs += @('-Target', $Target, '-InputFile', $resolved)
    }

    $code = Invoke-PwshFile -File $reproScript -Arguments $childArgs
    if ($code -ne 0 -and $code -ne 2) {
        Write-DevError -Message "fuzz-repro failed with exit $code" -Command 'fuzz-repro'
        exit 2
    }
    exit $code
}
