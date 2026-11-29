# Dev command module 'install-hooks' — extracted from tools/dev.ps1 in 0.1.28.
# Source spec: docs/project-prompts/0.1.28-split-dev-commands-and-document.md
. (Join-Path $PSScriptRoot '_common.ps1')

# Singular noun in 0.1.30: PSUseSingularNouns; the command name 'install-hooks'
# and its dispatch entry remain unchanged.
function Invoke-DevInstallHook {
            $hooksPath = Join-Path $repoRoot 'tools/hooks'
            if (-not (Test-Path -LiteralPath (Join-Path $hooksPath 'pre-commit'))) {
                throw "pre-commit hook missing at $hooksPath"
            }
            & git config core.hooksPath 'tools/hooks'
            if ($LASTEXITCODE -ne 0) { throw 'git config core.hooksPath failed' }
            $configured = (& git config --get core.hooksPath).Trim()
            Write-Output "install-hooks: core.hooksPath=$configured"
            Write-Output "install-hooks: run 'git config --get core.hooksPath' to verify; hook converts LF->CRLF on commit."
            exit 0
}
