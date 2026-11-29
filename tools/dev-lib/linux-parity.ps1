# Dev command module 'linux-parity' — Windows -> Debian 13 dev-env checklist (0.1.28).
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevLinuxParity {
    # Running the collector in a child pwsh keeps its [CmdletBinding()] param
    # block and host-state probing independent of dev.ps1's session state.
    $stamp = Stamp
    $report = if ($OutputPath) { $OutputPath } else { Join-Path $toolsDir ".parity/runs/$stamp-linux-parity.md" }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $report) | Out-Null
    Write-Output "linux-parity-start output=$report"
    $code = Invoke-PwshFile -File (Join-Path $devLibDir 'collect-linux-parity.ps1') -Arguments @('-RepoRoot', $repoRoot, '-OutputPath', $report)
    if ($code -ne 0) { throw "linux-parity collector failed (exit $code)" }
    $rel = if ($report.StartsWith($repoRoot, [StringComparison]::OrdinalIgnoreCase)) { $report.Substring($repoRoot.Length + 1) } else { $report }
    Write-Output "linux-parity-ok report=$rel"
    exit 0
}
