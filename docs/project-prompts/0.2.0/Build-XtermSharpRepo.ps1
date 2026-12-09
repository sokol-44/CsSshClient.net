#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Idempotent XtermSharp.Net History Splice Script (git-filter-repo 2.47.0).

.DESCRIPTION
    Executes three `python -m git_filter_repo` passes to build a single linear
    repository history combining upstream migueldeicaza/XtermSharp with local
    vendored engine fixes:
      Pass 1: Filter upstream XtermSharp/ -> src/XtermSharp.Net/
      Pass 2: Filter local LightSshClient & CsSshClient XtermEngine/ -> src/XtermSharp.Net/
              (+ automatic CRLF -> LF normalization if line-ending drift is detected)
      Pass 3: Splice via `git replace --graft` and permanently bake with
              `--replace-refs delete-no-add --force`
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$LocalRepo,

    [string]$Upstream = 'https://github.com/migueldeicaza/XtermSharp.git',

    [string]$UpstreamCommit = '1bed529cd20748ef9da43753e8dd553f65fc5582',

    [string]$LocalRef = 'HEAD',

    [string]$VendorCommit = '14f33d3',

    [string]$Output = './XtermSharp.Net.git-rebuilt',

    [string]$WorkDir = './.xtermsharp-splice-work',

    [string]$Python = '',

    [string]$ProbeFile = 'src/XtermSharp.Net/Terminal.cs'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# ------------------------------------------------------------------------------
# Helper Functions
# ------------------------------------------------------------------------------
function Write-Step {
    param([string]$Message)
    Write-Host "`n==> $Message" -ForegroundColor Cyan
}

function Write-Info {
    param([string]$Message)
    Write-Host "    $Message"
}

function Write-WarnMessage {
    param([string]$Message)
    Write-Warning $Message
}

function Get-FullNormalizedPath {
    param([Parameter(Mandatory)][string]$Path)
    if ([System.IO.Path]::IsPathRooted($Path)) {
        return [System.IO.Path]::GetFullPath($Path)
    }
    return [System.IO.Path]::GetFullPath((Join-Path -Path (Get-Location).Path -ChildPath $Path))
}

function Remove-DirectoryForce {
    param([Parameter(Mandatory)][string]$Path)
    if (Test-Path -LiteralPath $Path) {
        # Clear ReadOnly attributes on .git/objects/pack/* so Windows deletes cleanly
        Get-ChildItem -LiteralPath $Path -Recurse -Force -ErrorAction SilentlyContinue | ForEach-Object {
            if ($_.Attributes -band [System.IO.FileAttributes]::ReadOnly) {
                $_.Attributes = $_.Attributes -band (-bnot [System.IO.FileAttributes]::ReadOnly)
            }
        }
        Remove-Item -LiteralPath $Path -Recurse -Force
    }
}

function Invoke-Native {
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [string[]]$Arguments = @(),
        [string]$WorkingDirectory = (Get-Location).Path
    )
    Push-Location -LiteralPath $WorkingDirectory
    $prevEap = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        & $FilePath @Arguments
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $prevEap
        Pop-Location
    }
    if ($exitCode -ne 0) {
        throw "Command failed with exit code ${exitCode}: $FilePath $($Arguments -join ' ')"
    }
}

function Invoke-NativeCapture {
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [string[]]$Arguments = @(),
        [string]$WorkingDirectory = (Get-Location).Path,
        [switch]$IgnoreExitCode
    )
    Push-Location -LiteralPath $WorkingDirectory
    $prevEap = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $output = & $FilePath @Arguments 2>$null
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $prevEap
        Pop-Location
    }
    if (-not $IgnoreExitCode -and $exitCode -ne 0) {
        throw "Command failed with exit code ${exitCode}: $FilePath $($Arguments -join ' ')"
    }
    return ,$output
}

function Test-NativeSuccess {
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [string[]]$Arguments = @(),
        [string]$WorkingDirectory = (Get-Location).Path
    )
    Push-Location -LiteralPath $WorkingDirectory
    $prevEap = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        & $FilePath @Arguments *> $null
        return ($LASTEXITCODE -eq 0)
    }
    finally {
        $ErrorActionPreference = $prevEap
        Pop-Location
    }
}

function Remove-RefsUnder {
    param(
        [Parameter(Mandatory)][string]$RepoPath,
        [Parameter(Mandatory)][string]$Prefix
    )
    $refs = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('for-each-ref', '--format=%(refname)', $Prefix) -WorkingDirectory $RepoPath) |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    foreach ($ref in $refs) {
        Invoke-Native -FilePath 'git' -Arguments @('update-ref', '-d', $ref.Trim()) -WorkingDirectory $RepoPath
    }
}

# ------------------------------------------------------------------------------
# Path Resolution & Safety Guards
# ------------------------------------------------------------------------------
if (-not (Test-Path -LiteralPath $LocalRepo -PathType Container)) {
    throw "Local repository path does not exist: $LocalRepo"
}

$LocalRepoFull  = Get-FullNormalizedPath -Path $LocalRepo
$OutputDirFull  = Get-FullNormalizedPath -Path $Output
$WorkDirFull    = Get-FullNormalizedPath -Path $WorkDir

$DriveRoot = [System.IO.Path]::GetPathRoot($WorkDirFull)
$UserHome  = [System.Environment]::GetFolderPath('UserProfile')

if ($WorkDirFull -eq $DriveRoot -or $WorkDirFull -eq $UserHome) {
    throw "Refusing unsafe -WorkDir: $WorkDirFull"
}
if ($OutputDirFull -eq $DriveRoot -or $OutputDirFull -eq $UserHome) {
    throw "Refusing unsafe -Output: $OutputDirFull"
}
if ($OutputDirFull -eq $LocalRepoFull) {
    throw '-Output must not overwrite -LocalRepo in place.'
}

# ------------------------------------------------------------------------------
# 0. Prerequisite & Input Validation
# ------------------------------------------------------------------------------
Write-Step 'Step 0: Validating environment and source repositories'

if (-not (Get-Command 'git' -ErrorAction SilentlyContinue)) {
    throw 'git is not installed or not in PATH.'
}

if ([string]::IsNullOrWhiteSpace($Python)) {
    if (Get-Command 'python' -ErrorAction SilentlyContinue) {
        $Python = 'python'
    }
    elseif (Get-Command 'python3' -ErrorAction SilentlyContinue) {
        $Python = 'python3'
    }
    else {
        throw 'Neither python nor python3 was found in PATH.'
    }
}
elseif (-not (Get-Command $Python -ErrorAction SilentlyContinue)) {
    throw "Python interpreter not found: $Python"
}

$FilterRepoVer = ((Invoke-NativeCapture -FilePath $Python -Arguments @('-m', 'git_filter_repo', '--version') -IgnoreExitCode) | Out-String).Trim()
if ([string]::IsNullOrWhiteSpace($FilterRepoVer)) {
    throw "git_filter_repo is not importable in '${Python}'. Install with: $Python -m pip install 'git-filter-repo==2.47.0'"
}

$GitVer = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('--version')) | Out-String).Trim()
Write-Info "Git version:             $GitVer"
Write-Info "git-filter-repo build:   $FilterRepoVer (expected 2.47.0)"

if (-not (Test-NativeSuccess -FilePath 'git' -Arguments @('rev-parse', '--verify', "${LocalRef}^{commit}") -WorkingDirectory $LocalRepoFull)) {
    throw "Cannot resolve local ref '${LocalRef}' in $LocalRepoFull"
}

if (-not [string]::IsNullOrWhiteSpace($VendorCommit)) {
    if (Test-NativeSuccess -FilePath 'git' -Arguments @('rev-parse', '--verify', "${VendorCommit}^{commit}") -WorkingDirectory $LocalRepoFull) {
        if (-not (Test-NativeSuccess -FilePath 'git' -Arguments @('merge-base', '--is-ancestor', $VendorCommit, $LocalRef) -WorkingDirectory $LocalRepoFull)) {
            throw "Vendor commit $VendorCommit is not an ancestor of $LocalRef."
        }
        Write-Info "Verified vendor commit $VendorCommit is an ancestor of $LocalRef."
    }
    else {
        Write-WarnMessage "Vendor commit $VendorCommit not found directly (ok if local history was already rebased/re-hashed)."
    }
}

# Reset staging workspace cleanly for idempotency
Remove-DirectoryForce -Path $WorkDirFull
New-Item -ItemType Directory -Path $WorkDirFull -Force | Out-Null

$UpstreamStage = Join-Path -Path $WorkDirFull -ChildPath 'upstream-filtered'
$LocalStage    = Join-Path -Path $WorkDirFull -ChildPath 'local-filtered'

# ------------------------------------------------------------------------------
# 1. Pass 1: Filter Upstream Clone (XtermSharp/ -> src/XtermSharp.Net/)
# ------------------------------------------------------------------------------
Write-Step 'Step 1: Filtering upstream XtermSharp history'

Invoke-Native -FilePath 'git' -Arguments @('clone', '--no-tags', $Upstream, $UpstreamStage)

if (-not (Test-NativeSuccess -FilePath 'git' -Arguments @('rev-parse', '--verify', "${UpstreamCommit}^{commit}") -WorkingDirectory $UpstreamStage)) {
    throw "Upstream commit $UpstreamCommit not found in $Upstream."
}

Invoke-Native -FilePath 'git' -Arguments @('checkout', '-B', 'main', $UpstreamCommit) -WorkingDirectory $UpstreamStage
Remove-RefsUnder -RepoPath $UpstreamStage -Prefix 'refs/tags/'
Remove-RefsUnder -RepoPath $UpstreamStage -Prefix 'refs/remotes/'
Remove-RefsUnder -RepoPath $UpstreamStage -Prefix 'refs/replace/'

Invoke-Native -FilePath $Python -Arguments @(
    '-m', 'git_filter_repo',
    '--refs', 'refs/heads/main',
    '--path', 'XtermSharp/',
    '--path-rename', 'XtermSharp/:src/XtermSharp.Net/',
    '--force'
) -WorkingDirectory $UpstreamStage

$UpstreamTipHash = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-parse', 'refs/heads/main') -WorkingDirectory $UpstreamStage) | Out-String).Trim()
$UpstreamCount   = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-list', '--count', 'refs/heads/main') -WorkingDirectory $UpstreamStage) | Out-String).Trim()
Write-Info "Filtered upstream tip:   $UpstreamTipHash ($UpstreamCount commits)"

# ------------------------------------------------------------------------------
# 2. Pass 2: Filter Local Clone (Both Old & New Vendored Paths)
# ------------------------------------------------------------------------------
Write-Step 'Step 2: Filtering local vendored engine history'

Invoke-Native -FilePath 'git' -Arguments @('clone', '--no-local', '--no-tags', $LocalRepoFull, $LocalStage)

$LocalStartSha = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-parse', "${LocalRef}^{commit}") -WorkingDirectory $LocalRepoFull) | Out-String).Trim()
Invoke-Native -FilePath 'git' -Arguments @('checkout', '-B', 'local-fixes', $LocalStartSha) -WorkingDirectory $LocalStage

Remove-RefsUnder -RepoPath $LocalStage -Prefix 'refs/tags/'
Remove-RefsUnder -RepoPath $LocalStage -Prefix 'refs/remotes/'
Remove-RefsUnder -RepoPath $LocalStage -Prefix 'refs/original/'
Remove-RefsUnder -RepoPath $LocalStage -Prefix 'refs/replace/'

# Map both historical paths directly to src/XtermSharp.Net/ to avoid rule chaining
Invoke-Native -FilePath $Python -Arguments @(
    '-m', 'git_filter_repo',
    '--refs', 'refs/heads/local-fixes',
    '--path', 'src/LightSshClient.Terminal/XtermEngine/',
    '--path', 'src/CsSshClient.Terminal/XtermEngine/',
    '--path-rename', 'src/LightSshClient.Terminal/XtermEngine/:src/XtermSharp.Net/',
    '--path-rename', 'src/CsSshClient.Terminal/XtermEngine/:src/XtermSharp.Net/',
    '--force'
) -WorkingDirectory $LocalStage

$LocalRoots = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-list', '--max-parents=0', 'refs/heads/local-fixes') -WorkingDirectory $LocalStage) |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
# StrictMode Latest forbids .Count on scalars, so force an array (single root => scalar).
$LocalRoots = @($LocalRoots)

if ($LocalRoots.Count -ne 1) {
    throw "Expected exactly 1 root commit in filtered local history, got $($LocalRoots.Count): $($LocalRoots -join ', ')"
}

$LocalVendorHash = $LocalRoots[0].Trim()
$LocalTipHash    = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-parse', 'refs/heads/local-fixes') -WorkingDirectory $LocalStage) | Out-String).Trim()
$LocalCount      = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-list', '--count', 'refs/heads/local-fixes') -WorkingDirectory $LocalStage) | Out-String).Trim()
Write-Info "Filtered local root:     $LocalVendorHash"
Write-Info "Filtered local tip:      $LocalTipHash ($LocalCount commits)"

# ------------------------------------------------------------------------------
# 2b. CRLF Drift Check & Automatic Normalization
# ------------------------------------------------------------------------------
Write-Step 'Step 2b: Checking for CRLF vs LF line-ending drift at splice boundary'

Invoke-Native -FilePath 'git' -Arguments @('remote', 'add', 'local-filtered', $LocalStage) -WorkingDirectory $UpstreamStage
Invoke-Native -FilePath 'git' -Arguments @('fetch', '--quiet', 'local-filtered') -WorkingDirectory $UpstreamStage

$RawDiffFiles = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('diff', '--name-only', $UpstreamTipHash, $LocalVendorHash) -WorkingDirectory $UpstreamStage) |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
$EolDiffFiles = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('diff', '--ignore-cr-at-eol', '--name-only', $UpstreamTipHash, $LocalVendorHash) -WorkingDirectory $UpstreamStage) |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
# StrictMode Latest forbids .Count on scalars; force arrays.
$RawDiffFiles = @($RawDiffFiles)
$EolDiffFiles = @($EolDiffFiles)

$RawDiffCount = $RawDiffFiles.Count
$EolDiffCount = $EolDiffFiles.Count

Write-Info "Changed files at splice boundary (raw):            $RawDiffCount"
Write-Info "Changed files at splice boundary (ignore-cr-at-eol): $EolDiffCount"

if ($RawDiffCount -gt $EolDiffCount) {
    $DriftCount = $RawDiffCount - $EolDiffCount
    Write-WarnMessage "Detected CRLF line-ending drift in $DriftCount file(s). Normalizing CRLF -> LF in filtered local blobs..."

    # Quote-free Python callback avoids Windows command-line argument escaping issues
    $BlobCallback = 'if bytes([13, 10]) in blob.data and 0 not in blob.data: blob.data = blob.data.replace(bytes([13, 10]), bytes([10]))'
    Invoke-Native -FilePath $Python -Arguments @(
        '-m', 'git_filter_repo',
        '--refs', 'refs/heads/local-fixes',
        '--force',
        '--blob-callback', $BlobCallback
    ) -WorkingDirectory $LocalStage

    $LocalVendorHash = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-list', '--max-parents=0', 'refs/heads/local-fixes') -WorkingDirectory $LocalStage) | Out-String).Trim()
    $LocalTipHash    = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-parse', 'refs/heads/local-fixes') -WorkingDirectory $LocalStage) | Out-String).Trim()

    Invoke-Native -FilePath 'git' -Arguments @('fetch', '--prune', '--quiet', 'local-filtered') -WorkingDirectory $UpstreamStage
    $RawDiffAfter = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('diff', '--name-only', $UpstreamTipHash, $LocalVendorHash) -WorkingDirectory $UpstreamStage) |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    $RawDiffAfter = @($RawDiffAfter)
    Write-Info "Changed files after CRLF normalization:            $($RawDiffAfter.Count)"
}
else {
    Write-Info 'No CRLF drift detected; line endings match upstream.'
}

# ------------------------------------------------------------------------------
# 3. Pass 3: Splice Histories via git replace --graft & Bake Permanently
# ------------------------------------------------------------------------------
Write-Step 'Step 3: Splicing histories and baking graft via --replace-refs delete-no-add'

Invoke-Native -FilePath 'git' -Arguments @('replace', '--graft', $LocalVendorHash, $UpstreamTipHash) -WorkingDirectory $UpstreamStage
Invoke-Native -FilePath 'git' -Arguments @('reset', '--hard', $LocalTipHash) -WorkingDirectory $UpstreamStage

Invoke-Native -FilePath $Python -Arguments @(
    '-m', 'git_filter_repo',
    '--refs', 'refs/heads/main',
    '--replace-refs', 'delete-no-add',
    '--force'
) -WorkingDirectory $UpstreamStage

Invoke-Native -FilePath 'git' -Arguments @('remote', 'remove', 'local-filtered') -WorkingDirectory $UpstreamStage

# ------------------------------------------------------------------------------
# 4. Post-Bake Verification Suite
# ------------------------------------------------------------------------------
Write-Step 'Step 4: Running post-bake integrity, lineage, and blame verification'

# 4a. Verify zero ephemeral replace refs remain
$RemainingReplaceRefs = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('show-ref') -WorkingDirectory $UpstreamStage) |
    Where-Object { $_ -match 'refs/replace/' }
$RemainingReplaceRefs = @($RemainingReplaceRefs)
if ($RemainingReplaceRefs.Count -gt 0) {
    throw 'Verification failed: refs/replace/* still exists after bake.'
}
Write-Info '[PASS] Zero refs/replace/* references remain.'

# 4b. Verify DAG topology is identical without replace objects
$HeadWithReplace = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-parse', 'HEAD') -WorkingDirectory $UpstreamStage) | Out-String).Trim()
$HeadNoReplace   = ((Invoke-NativeCapture -FilePath 'git' -Arguments @('--no-replace-objects', 'rev-parse', 'HEAD') -WorkingDirectory $UpstreamStage) | Out-String).Trim()
if ($HeadWithReplace -ne $HeadNoReplace) {
    throw 'Verification failed: HEAD differs under --no-replace-objects.'
}
Write-Info "[PASS] HEAD ($HeadNoReplace) is permanently baked into commit objects."

# 4c. Verify upstream tip is a direct ancestor of HEAD
if (-not (Test-NativeSuccess -FilePath 'git' -Arguments @('merge-base', '--is-ancestor', $UpstreamTipHash, 'HEAD') -WorkingDirectory $UpstreamStage)) {
    throw "Verification failed: upstream tip $UpstreamTipHash is not an ancestor of HEAD."
}

$TotalCommits     = [int](((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-list', '--count', 'HEAD') -WorkingDirectory $UpstreamStage) | Out-String).Trim())
$LocalDescendants = [int](((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-list', '--count', "${UpstreamTipHash}..HEAD") -WorkingDirectory $UpstreamStage) | Out-String).Trim())
$MergeCommits     = [int](((Invoke-NativeCapture -FilePath 'git' -Arguments @('rev-list', '--merges', '--count', 'HEAD') -WorkingDirectory $UpstreamStage) | Out-String).Trim())

if ($LocalDescendants -le 0) {
    throw "Verification failed: no local fix commits found above $UpstreamTipHash."
}
Write-Info "[PASS] Lineage verified: $UpstreamCount upstream + $LocalDescendants local commits = $TotalCommits total (merges: $MergeCommits)."

# 4d. Identity audit (confirming no pre-purge email leaks)
Write-Info 'Unique Author / Committer identities in final repository:'
$Identities = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('log', '--all', '--format=%an <%ae> | %cn <%ce>') -WorkingDirectory $UpstreamStage) |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
    Sort-Object -Unique
$Identities = @($Identities)
foreach ($id in $Identities) {
    Write-Host "      $id"
}

# 4e. Resolve probe file if default path was renamed upstream
$ProbeFullPath = Join-Path -Path $UpstreamStage -ChildPath ($ProbeFile -replace '/', [System.IO.Path]::DirectorySeparatorChar)
if (-not (Test-Path -LiteralPath $ProbeFullPath -PathType Leaf)) {
    $CsFiles = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('ls-files', 'src/XtermSharp.Net/*.cs') -WorkingDirectory $UpstreamStage) |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    $CsFiles = @($CsFiles)
    if ($CsFiles.Count -gt 0) {
        $ProbeFile = $CsFiles[0].Trim()
        $ProbeFullPath = Join-Path -Path $UpstreamStage -ChildPath ($ProbeFile -replace '/', [System.IO.Path]::DirectorySeparatorChar)
    }
}
if (-not (Test-Path -LiteralPath $ProbeFullPath -PathType Leaf)) {
    throw 'Verification failed: no .cs files found under src/XtermSharp.Net/.'
}

# 4f. Verify git log --follow traverses across splice boundary into upstream
$FollowTotal = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('log', '--follow', '--oneline', '--', $ProbeFile) -WorkingDirectory $UpstreamStage) |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
$FollowUpstream = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('log', '--follow', '--oneline', $UpstreamTipHash, '--', $ProbeFile) -WorkingDirectory $UpstreamStage) |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
$FollowTotal = @($FollowTotal)
$FollowUpstream = @($FollowUpstream)

if ($FollowUpstream.Count -le 0) {
    throw "Verification failed: git log --follow on $ProbeFile did not reach upstream history."
}
Write-Info "[PASS] git log --follow on ${ProbeFile}: $($FollowTotal.Count) total commits ($($FollowUpstream.Count) from upstream)."

# 4g. Verify git blame runs cleanly and inspect attribution split
$BlameSample = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('blame', '-L', '1,15', '--', $ProbeFile) -WorkingDirectory $UpstreamStage) |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
$BlameSample = @($BlameSample)
if ($BlameSample.Count -eq 0) {
    throw "Verification failed: git blame returned empty output for $ProbeFile."
}
Write-Info "[PASS] git blame succeeded on $ProbeFile (sample below):"
foreach ($line in $BlameSample) {
    Write-Host "      $line"
}

# ------------------------------------------------------------------------------
# 5. Atomic Promotion to Output Directory
# ------------------------------------------------------------------------------
Write-Step "Step 5: Promoting verified repository to $OutputDirFull"

Remove-DirectoryForce -Path $OutputDirFull
Move-Item -LiteralPath $UpstreamStage -Destination $OutputDirFull
Remove-DirectoryForce -Path $WorkDirFull

Write-Info "Done. Rebuilt repository is ready at: $OutputDirFull"
Write-Info "Next step: git -C `"$OutputDirFull`" remote add origin git@github.com:sokol-44/XtermSharp.Net.git; git -C `"$OutputDirFull`" push -u origin main"

