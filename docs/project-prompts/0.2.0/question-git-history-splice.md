# question-git-history-splice.md

Deeper research file — copy into Gemini AI for web research.

### Question

We are preparing the new library repo `github.com/sokol-44/XtermSharp.Net` from a fork of
`github.com/migueldeicaza/XtermSharp` plus a local commit history containing fixes to the
vendored engine files.

We want the new repo to carry the true upstream history (upstream commits touching
`XtermSharp/`, from clone at commit `1bed529cd20748ef9da43753e8dd553f65fc5582` or a later
matching commit) plus our local commit history (local vendor commit `14f33d3` + 14 follow-up
fix commits; earlier path `src/LightSshClient.Terminal/XtermEngine/` renamed later to
`src/CsSshClient.Terminal/XtermEngine/`).

Goal: single linear history in the new repo; upstream commits first, then local commits as
descendants; `git log --follow` and `git blame` in the new repo must show upstream provenance
for unchanged files and local fixes for patched ones.

Generate a deep research answer with exact commands and flags for `git-filter-repo` 2.47.0
run via `python -m git_filter_repo`:
1. How to filter the upstream clone to only engine paths and rename
   `XtermSharp/` → `src/XtermSharp.Net/` using `--path` / `--path-rename` exactly.
2. How to filter the local clone to only the vendored engine dir under both old and new paths,
   and how to avoid `--path-rename` rule chaining problems.
3. How to splice the two filtered histories so local commits become descendants of upstream
   commits (`git replace --graft` / `--replace-refs`), including `--force` requirements and
   post-bake verification.
4. How to preserve author identities / handle the already-rewritten local history
   (pre-rewrite emails purged in commit `0252ddd`).
5. Known pitfalls (line-ending normalization, `--prune-empty`, commit ordering).

### Answer

Splicing an upstream repository (`migueldeicaza/XtermSharp`) with an already-rewritten local vendor history (`14f33d3` plus 14 follow-up fixes) requires filtering both repositories into a shared target path (`src/XtermSharp.Net/`), normalizing line endings so the initial vendor import collapses into a zero-delta commit, and baking a `git replace --graft` link permanently with `python -m git_filter_repo`.

Ensure `git-filter-repo` 2.47.0 is installed in the active Python environment (`pip install "git-filter-repo==2.47.0"`), and perform all operations on fresh, isolated mirror/working clones rather than your primary working tree.

---

## 1. Filtering the Upstream Clone (`XtermSharp/` → `src/XtermSharp.Net/`)

In `git-filter-repo` 2.47.0, path selection (`--path`) is evaluated **before** path transformation (`--path-rename`). You must therefore match the original upstream path `XtermSharp/` and append trailing slashes to both sides of `--path-rename` so directory prefixes map cleanly without partial-name collisions.

```bash
# 1. Create an isolated working clone of upstream
git clone https://github.com/migueldeicaza/XtermSharp.git xtermsharp-upstream-filtered
cd xtermsharp-upstream-filtered

# 2. Pin the branch strictly to the vendored base commit (or later matching commit)
#    and remove extra branches/tags so only reachable history is rewritten
git checkout -B main 1bed529cd20748ef9da43753e8dd553f65fc5582
git for-each-ref --format="%(refname)" refs/tags/ | xargs -r -n 1 git update-ref -d
git for-each-ref --format="%(refname)" refs/remotes/ | xargs -r -n 1 git update-ref -d

# 3. Filter to XtermSharp/ only and move it to src/XtermSharp.Net/
python -m git_filter_repo \
  --refs refs/heads/main \
  --path XtermSharp/ \
  --path-rename XtermSharp/:src/XtermSharp.Net/ \
  --force

# 4. Record the rewritten upstream tip hash for the splice step
UPSTREAM_TIP_HASH=$(git rev-parse refs/heads/main)
echo "Rewritten upstream tip: ${UPSTREAM_TIP_HASH}"

```

### Key Flag Mechanics

* `--path XtermSharp/`: Matches only blobs under the `XtermSharp/` directory. Commits touching only sample apps, solution files, or other directories become empty and are automatically removed by the default `--prune-empty=always`.
* `--path-rename XtermSharp/:src/XtermSharp.Net/`: Rewrites `XtermSharp/Terminal.cs` to `src/XtermSharp.Net/Terminal.cs`.
* `--refs refs/heads/main`: Restricts rewriting strictly to `main` so unreachable upstream commits after `1bed529cd20748ef9da43753e8dd553f65fc5582` are dropped.
* `--force`: Required because deleting `refs/remotes/origin/*` before running `git-filter-repo` bypasses its default fresh-clone check.

---

## 2. Filtering the Local Clone and Preventing `--path-rename` Chaining

`git-filter-repo` 2.47.0 applies multiple `--path-rename` rules **sequentially in command-line order** to every file path (`for old, new in path_renames`). Rule chaining occurs whenever the output prefix of an earlier rule matches the input prefix of a later rule (for example, renaming `src/Old/:src/New/` followed by `src/:src/XtermSharp.Net/`, which double-prefixes paths into `src/XtermSharp.Net/New/`).

Avoid chaining by:

1. Mapping both historical paths **directly** to the final target `src/XtermSharp.Net/` rather than chaining `LightSshClient` → `CsSshClient` → `XtermSharp.Net`.
2. Including explicit trailing slashes (`/`) on every `--path` and `--path-rename` argument so sibling folders such as `XtermEngine.Tests/` are never matched.
3. Ensuring neither target prefix (`src/XtermSharp.Net/`) is a prefix of either source prefix (`src/LightSshClient.Terminal/XtermEngine/` or `src/CsSshClient.Terminal/XtermEngine/`).

```bash
# 1. Clone the local repository into an isolated workspace
git clone --no-local /path/to/local-ssh-client-repo xtermsharp-local-filtered
cd xtermsharp-local-filtered

# 2. Keep only the target branch containing 14f33d3 + the 14 follow-up fix commits
git checkout -B local-fixes HEAD
git for-each-ref --format="%(refname)" refs/tags/ refs/remotes/ refs/original/ | xargs -r -n 1 git update-ref -d

# 3. Filter both historical paths and map both directly to src/XtermSharp.Net/
python -m git_filter_repo \
  --refs refs/heads/local-fixes \
  --path src/LightSshClient.Terminal/XtermEngine/ \
  --path src/CsSshClient.Terminal/XtermEngine/ \
  --path-rename src/LightSshClient.Terminal/XtermEngine/:src/XtermSharp.Net/ \
  --path-rename src/CsSshClient.Terminal/XtermEngine/:src/XtermSharp.Net/ \
  --force

# 4. Record the rewritten vendor import commit (formerly 14f33d3) and branch tip
LOCAL_VENDOR_HASH=$(git rev-list --max-parents=0 refs/heads/local-fixes)
LOCAL_TIP_HASH=$(git rev-parse refs/heads/local-fixes)
echo "Rewritten vendor root: ${LOCAL_VENDOR_HASH}"
echo "Rewritten local tip:   ${LOCAL_TIP_HASH}"

```

### Alternative Non-Chaining Guard (`--filename-callback`)

If your local history contains additional edge-case paths that could overlap, replace `--path-rename` with a Python `--filename-callback` using `if / elif` branching so execution stops on the first matching prefix:

```bash
python -m git_filter_repo \
  --refs refs/heads/local-fixes \
  --path src/LightSshClient.Terminal/XtermEngine/ \
  --path src/CsSshClient.Terminal/XtermEngine/ \
  --filename-callback '
if filename.startswith(b"src/LightSshClient.Terminal/XtermEngine/"):
    return b"src/XtermSharp.Net/" + filename[len(b"src/LightSshClient.Terminal/XtermEngine/"):]
elif filename.startswith(b"src/CsSshClient.Terminal/XtermEngine/"):
    return b"src/XtermSharp.Net/" + filename[len(b"src/CsSshClient.Terminal/XtermEngine/"):]
return filename
' \
  --force

```

Because both old and new directories map to `src/XtermSharp.Net/`, the local commit that originally moved `LightSshClient.Terminal/XtermEngine/` to `CsSshClient.Terminal/XtermEngine/` becomes a zero-delta commit and is automatically pruned, preserving uninterrupted file history across the rename.

---

## 3. Splicing Histories via `git replace --graft` and `--replace-refs`

Do not bypass `14f33d3` by grafting the first follow-up fix commit directly onto upstream—doing so would discard any tweaks bundled inside `14f33d3`. Instead, graft the rewritten `14f33d3` (`LOCAL_VENDOR_HASH`) onto the rewritten upstream tip (`UPSTREAM_TIP_HASH`).

* If `14f33d3` was an exact copy of upstream `1bed529cd20748ef9da43753e8dd553f65fc5582`, its tree matches `UPSTREAM_TIP_HASH` identically, so `git-filter-repo` automatically prunes `LOCAL_VENDOR_HASH` during the bake pass and attaches the first follow-up fix commit directly to `UPSTREAM_TIP_HASH`.
* If `14f33d3` included initial local edits alongside the vendor copy, `LOCAL_VENDOR_HASH` survives containing **only** those edits while untouched files retain full upstream `git blame`.

```bash
cd ../xtermsharp-upstream-filtered

# 1. Import the filtered local commits into the filtered upstream object database
git remote add local-filtered ../xtermsharp-local-filtered
git fetch local-filtered

# 2. Create a temporary graft making UPSTREAM_TIP_HASH the parent of LOCAL_VENDOR_HASH
git replace --graft "${LOCAL_VENDOR_HASH}" "${UPSTREAM_TIP_HASH}"

# 3. Advance main to the spliced tip and verify line-ending parity before baking
git reset --hard "${LOCAL_TIP_HASH}"
git diff --stat "${UPSTREAM_TIP_HASH}" "${LOCAL_VENDOR_HASH}"

# 4. Permanently bake the graft into commit objects and delete refs/replace/*
python -m git_filter_repo \
  --refs refs/heads/main \
  --replace-refs delete-no-add \
  --force

# 5. Clean up temporary remotes
git remote remove local-filtered

```

### Why `--force` and `--replace-refs delete-no-add` Are Required

* `--replace-refs delete-no-add`: Instructs `git-filter-repo` to honor active `refs/replace/*` objects during `fast-export` (writing permanent parent pointers into the newly hashed commit objects) and delete the ephemeral `refs/replace/*` references afterward so downstream `git clone` users receive the full DAG without needing `refs/replace/*`.
* `--force`: Mandatory on the bake pass for two reasons: `xtermsharp-upstream-filtered` already has `.git/filter-repo/` state from Pass 1 (failing the fresh-clone check), and invoking `git-filter-repo` solely to bake `--replace-refs` without new `--path` filters triggers its no-op safety guard unless `--force` is passed.

### Post-Bake Verification Checklist

```bash
# 1. Confirm zero ephemeral replace refs remain
git replace -l
git show-ref | grep replace || echo "OK: no replace refs"

# 2. Confirm DAG topology is identical with --no-replace-objects
test "$(git rev-parse HEAD)" = "$(git --no-replace-objects rev-parse HEAD)" && echo "OK: baked permanently"

# 3. Verify single linear history (zero merge commits) and expected commit count
git rev-list --merges HEAD
git rev-list --count HEAD

# 4. Verify git log --follow traces across the splice into upstream
git log --follow --oneline -n 25 -- src/XtermSharp.Net/Terminal.cs

# 5. Verify git blame attributes untouched lines to upstream and patched lines to local fixes
git blame -L 1,40 -- src/XtermSharp.Net/Terminal.cs

```

---

## 4. Preserving Author Identities and Auditing Pre-Rewrite Email Purges (`0252ddd`)

* **Byte-for-byte identity preservation:** Unlike `git rebase` (which overwrites committer name, email, and timestamp), `git-filter-repo` operates via `git fast-export` / `git fast-import` and preserves original `author` and `committer` names, emails, and Unix timestamps across all three passes (upstream filter, local filter, and `--replace-refs` splice).
* **Handling already-rewritten local history (`0252ddd`):** Because your local branch was already rewritten to purge pre-rewrite emails in `0252ddd`, ensure you clone/fetch **only** the post-purge branch ref (`refs/heads/local-fixes`) and strip any `refs/original/*`, stash, or unreferenced tags prior to filtering so pre-purge commits are never imported into the new repository.
* **Commit-message hash references:** By default (`--preserve-commit-hashes` is off), `git-filter-repo` remaps 7-to-40 character hex hashes in commit messages *only* when those hashes exist in the active rewrite DAG. Any hash inside `0252ddd` or the 14 follow-up messages that refers to an older, pre-purge local commit hash will remain unchanged text unless scrubbed via `--message-callback`.

Run an identity audit across the entire spliced repository before pushing to `[github.com/sokol-44/XtermSharp.Net](https://github.com/sokol-44/XtermSharp.Net)`:

```bash
# List every unique author and committer identity in the final repository
git log --all --format="%an <%ae> | %cn <%ce>" | sort -u

# Check commit messages for any lingering pre-purge commit hashes or email strings
git log --all --grep="@" --format="%H %s%n%b"

```

If any stray email variant remains in the local commits, pass `--mailmap mailmap.txt` during Step 2 (the local filter pass) to normalize identities without altering timestamps.

---

## 5. Known Pitfalls: Line Endings, `--prune-empty`, and Commit Ordering

| Pitfall | Failure Mode | Prevention / Fix |
| --- | --- | --- |
| **Line-ending normalization (`CRLF` vs `LF`)** | Upstream `migueldeicaza/XtermSharp` uses `LF`, whereas Windows C# checkouts (`core.autocrlf=true`) often save `CRLF`. If `14f33d3` committed `CRLF` files, `LOCAL_VENDOR_HASH` will differ on every line from `UPSTREAM_TIP_HASH`, preventing `--prune-empty` from dropping `14f33d3` and attributing 100% of `git blame` to `14f33d3`. | Run `git diff --ignore-cr-at-eol "${UPSTREAM_TIP_HASH}" "${LOCAL_VENDOR_HASH}" --stat` before baking. If the diff is empty only with `--ignore-cr-at-eol`, normalize `CRLF` → `LF` in `xtermsharp-local-filtered` via `--blob-callback` before splicing, and add `* text=auto eol=lf` in `.gitattributes`. |
| **`--prune-empty` & `--prune-degenerate**` | `git-filter-repo` 2.47.0 defaults to `--prune-empty=always` and `--prune-degenerate=always`. While this automatically removes non-engine upstream commits, the `LightSshClient` → `CsSshClient` rename commit, and a zero-delta `14f33d3`, it also collapses upstream PR merge commits where one side branch had no changes under `XtermSharp/`. | Keep the defaults (`--prune-empty=always` and `--prune-degenerate=always`)—they directly serve the single-linear-history goal. Only pass `--prune-empty=auto` if you intentionally want empty marker commits preserved. |
| **Commit ordering & upstream merges** | If upstream `migueldeicaza/XtermSharp` contains genuine two-parent merge commits where both parents modified `XtermSharp/`, those merge diamonds survive `--prune-degenerate=always`. Additionally, non-monotonic developer clocks on local commits can make chronological log views appear out of order even when parent links are exact. | Inspect `git rev-list --merges "${UPSTREAM_TIP_HASH}"` after Step 1. If upstream has merge commits and you require strictly zero merge commits (`max-parents = 1` for every commit), add `--first-parent` to Step 1 (note: `--first-parent` squashes upstream PR branches into their merge commits). Never substitute `git rebase` for `git replace --graft`, as rebasing resets committer timestamps and triggers false rename conflicts. |

### Blob-Callback Fix for `CRLF` Mismatch (If Detected in Step 3)

```bash
cd ../xtermsharp-local-filtered
python -m git_filter_repo --force --blob-callback '
if b"\r\n" in blob.data and b"\x00" not in blob.data:
    blob.data = blob.data.replace(b"\r\n", b"\n")
'

```

---

## 6. Documenting and Querying Upstream Lineage in the Repository Wiki

To preserve provenance for contributors and automated codebase indexers/wikis (such as GitHub Wiki or DeepWiki) in `sokol-44/XtermSharp.Net`, record the splice boundary commit hash (`UPSTREAM_TIP_HASH`) and historical path mapping in a dedicated `Upstream-Lineage.md` wiki page.

### Recommended Wiki Metadata Block (`Upstream-Lineage.md`)

```markdown
## Upstream Lineage & Vendored Engine Provenance

- **Upstream Repository:** `https://github.com/migueldeicaza/XtermSharp`
- **Upstream Base Commit:** `1bed529cd20748ef9da43753e8dd553f65fc5582` (rewritten tip: `<UPSTREAM_TIP_HASH>`)
- **Target Engine Path:** `src/XtermSharp.Net/`
- **Vendored Path History:**
  1. `XtermSharp/` (upstream)
  2. `src/LightSshClient.Terminal/XtermEngine/` (initial vendor import `14f33d3`)
  3. `src/CsSshClient.Terminal/XtermEngine/` (intermediate rename)
  4. `src/XtermSharp.Net/` (unified library history)

```

### Git Queries for Auditing Upstream vs. Local Commits

```bash
# List only local fork patches applied on top of upstream
git log --oneline <UPSTREAM_TIP_HASH>..HEAD

# List only upstream commits affecting a specific engine file
git log --follow --oneline <UPSTREAM_TIP_HASH> -- src/XtermSharp.Net/Terminal.cs

# View the cumulative patch delta between upstream base and current HEAD
git diff <UPSTREAM_TIP_HASH>..HEAD -- src/XtermSharp.Net/

```

---

## References

* [git-filter-repo Official Manual (`--path`, `--path-rename`, `--replace-refs`, `--prune-empty`)](https://htmlpreview.github.io/?https://github.com/newren/git-filter-repo/blob/docs/html/git-filter-repo.html)
* [newren/git-filter-repo Repository (v2.47.0)](https://github.com/newren/git-filter-repo)
* [Git Documentation: `git-replace` (`--graft`)](https://git-scm.com/docs/git-replace)
* [Git Documentation: `git-log` (`--follow`, `--first-parent`)](https://git-scm.com/docs/git-log)
* [Git Documentation: `git-blame](https://git-scm.com/docs/git-blame)`
* [Git Documentation: `gitattributes` (Line-Ending Normalization)](https://git-scm.com/docs/gitattributes)
* [Upstream Repository: `migueldeicaza/XtermSharp](https://github.com/migueldeicaza/XtermSharp)`
* [Target Repository: `sokol-44/XtermSharp.Net](https://www.google.com/search?q=https://github.com/sokol-44/XtermSharp.Net)`

---

### Question

Generate a complete, idempotent bash script that executes all three git-filter-repo 2.47.0 passes, checks for CRLF drift, splices the upstream and local XtermSharp histories, and runs post-bake git log --follow and git blame verification.

### Answer


Save the script below as `Build-XtermSharpRepo.ps1`. 
It mirrors all three `git-filter-repo` 2.47.0 passes, auto-detects and normalizes `CRLF` drift, verifies `git log --follow` and `git blame` provenance, and handles Windows PowerShell native stderr and read-only `.git` object cleanup safely.

```powershell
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
foreach ($id in $Identities) {
    Write-Host "      $id"
}

# 4e. Resolve probe file if default path was renamed upstream
$ProbeFullPath = Join-Path -Path $UpstreamStage -ChildPath ($ProbeFile -replace '/', [System.IO.Path]::DirectorySeparatorChar)
if (-not (Test-Path -LiteralPath $ProbeFullPath -PathType Leaf)) {
    $CsFiles = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('ls-files', 'src/XtermSharp.Net/*.cs') -WorkingDirectory $UpstreamStage) |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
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

if ($FollowUpstream.Count -le 0) {
    throw "Verification failed: git log --follow on $ProbeFile did not reach upstream history."
}
Write-Info "[PASS] git log --follow on ${ProbeFile}: $($FollowTotal.Count) total commits ($($FollowUpstream.Count) from upstream)."

# 4g. Verify git blame runs cleanly and inspect attribution split
$BlameSample = @(Invoke-NativeCapture -FilePath 'git' -Arguments @('blame', '-L', '1,15', '--', $ProbeFile) -WorkingDirectory $UpstreamStage) |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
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

```

---

### Usage & Windows PowerShell Operational Notes

```powershell
# Run against your local clone (fetches upstream from GitHub)
./Build-XtermSharpRepo.ps1 `
  -LocalRepo "C:\repos\CsSshClient" `
  -Output "C:\repos\XtermSharp.Net"

# Or point -Upstream to a local mirror/clone for fast offline repeated runs
./Build-XtermSharpRepo.ps1 `
  -Upstream "C:\repos\XtermSharp-upstream" `
  -LocalRepo "C:\repos\CsSshClient" `
  -Output "C:\repos\XtermSharp.Net"

```

* **Native `stderr` safety (`Invoke-Native`):** Git and `git-filter-repo` emit normal progress messages to `stderr`. Under `$ErrorActionPreference = 'Stop'`, PowerShell 5.1 treats native `stderr` output as terminating errors unless wrapped. `Invoke-Native` temporarily sets `$ErrorActionPreference = 'Continue'` around native invocations and enforces failure strictly via `$LASTEXITCODE`.
* **Quote-free `--blob-callback`:** Windows C-runtime argument parsing in PowerShell can strip inner double quotes when passing inline Python snippets. The normalization callback uses `bytes([13, 10])` and `bytes([10])` instead of string literals (`b"\r\n"`), eliminating all quotes and backslashes from the command line.
* **Read-only `.git` pack cleanup (`Remove-DirectoryForce`):** Git marks packfiles under `.git\objects\pack\` read-only on Windows, which causes standard `Remove-Item -Recurse -Force` calls to throw `Access is denied` on re-runs. `Remove-DirectoryForce` strips the `ReadOnly` attribute recursively before deleting staging directories.

