param([string[]]$Rids = @("win-x64"), [switch]$Trimmed)
$ErrorActionPreference = "Stop"
$proj = "src/LightSshClient.Desktop/LightSshClient.Desktop.csproj"
foreach ($rid in $Rids) {
    $out = "artifacts/publish/$rid"
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $args = @("publish", $proj, "-c", "Release", "-r", $rid, "--self-contained", "-o", $out)
    if ($Trimmed) { $args += "/p:PublishTrimmed=true" }
    Write-Host "=== $rid ==="
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "publish failed for $rid" }
}