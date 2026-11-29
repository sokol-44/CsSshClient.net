# Dev-only self-contained publish helper (moved to tools/dev-lib in 0.1.28).
# Paths below are repo-relative; anchor them so direct invocation works from any cwd.
param([string[]]$Rids = @("win-x64"), [switch]$Trimmed)
$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Push-Location $repoRoot
try {
    $proj = "src/CsSshClient.Desktop/CsSshClient.Desktop.csproj"
    foreach ($rid in $Rids) {
        $out = "artifacts/publish/$rid"
        New-Item -ItemType Directory -Force -Path $out | Out-Null
        # Child-process argv alias: never assign the $args automatic variable.
        $childArgs = @("publish", $proj, "-c", "Release", "-r", $rid, "--self-contained", "-o", $out)
        if ($Trimmed) { $childArgs += "/p:PublishTrimmed=true" }
        Write-Host "=== $rid ==="
        & dotnet @childArgs
        if ($LASTEXITCODE -ne 0) { throw "publish failed for $rid" }
    }
}
finally { Pop-Location }
