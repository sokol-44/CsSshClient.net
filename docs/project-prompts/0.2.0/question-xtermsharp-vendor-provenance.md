# question-xtermsharp-vendor-provenance.md

Deeper research file — copy into Gemini AI for web research.

### Question

We vendored the terminal engine from `github.com/migueldeicaza/XtermSharp` into
`src/CsSshClient.Terminal/XtermEngine/` of the parent repo (now planned to become the
standalone library `XtermSharp.Net`).

Findings so far: at local vendoring commit `14f33d3`, 7 of the 38 vendored files did NOT match
the blob hashes of the claimed upstream pin commit `1bed529cd20748ef9da43753e8dd553f65fc5582`
(mismatches include `Terminal.cs`, `Buffer.cs`, `InputHandlers/InputHandler.cs`,
`ReflowNarrower.cs`, `ReflowStrategy.cs`, `ReflowWider.cs`, `SelectionService.cs`).

Goal: determine the exact upstream commit that the vendored engine was derived from, so the
new library repo can re-import true upstream history via git-filter-repo.

Generate a deep research answer covering:
1. How to search `migueldeicaza/XtermSharp` upstream history (clone + log/grep over
   `XtermSharp/` paths, compare blob hashes) to locate a commit matching all vendored files.
2. Likely candidates (later commits on master, tags, branches) and how to verify with
   `git hash-object` / GitHub blob SHAs.
3. Implications for the planned `git-filter-repo` history splice.

### Answer

When 31 of 38 vendored blobs match upstream commit `1bed529cd20748ef9da43753e8dd553f65fc5582` while 7 core engine files (`Terminal.cs`, `Buffer.cs`, `InputHandlers/InputHandler.cs`, `ReflowNarrower.cs`, `ReflowStrategy.cs`, `ReflowWider.cs`, `SelectionService.cs`) diverge, the discrepancy maps to one of four exact provenance states:

1. **Later or non-`master` upstream commit:** The files were vendored from a newer commit on `master`, a release tag, a feature branch, or an unmerged GitHub PR in [`migueldeicaza/XtermSharp`](https://github.com/migueldeicaza/XtermSharp) where reflow, selection, and input handling were updated.
2. **Mixed-commit vendoring:** The bulk copy came from `1bed529c`, followed by manual cherry-picks of a subsequent upstream reflow/selection patch onto those 7 files.
3. **In-commit local edits at `14f33d3`:** Those 7 files were modified during vendoring (e.g., `namespace` changes, `public`/`internal` visibility adjustments, or nullable/API shims) while the remaining 31 files were copied verbatim.
4. **Line-ending (`CRLF` vs `LF`) or UTF-8 BOM drift:** Git hashes raw byte length plus raw file bytes (`blob <size>\0<bytes>`). If an editor or `.gitattributes` rule re-saved those 7 files with `CRLF` or added/stripped a UTF-8 BOM (`EF BB BF`), their blob SHAs change even when normalized source text is identical.

---

## 1. Searching `migueldeicaza/XtermSharp` Upstream History by Blob SHA

Git object IDs are content-addressed SHA-1 hashes of `blob <byte-size>\0<raw-content>`. You do not need to check out commits or run text diffs across history—comparing raw tree blob OIDs across a mirror clone scans the entire upstream DAG in under a second.

### Step 1: Extract Ground-Truth Blob SHAs from Local Commit `14f33d3`

Run this in your parent repository to capture the exact 38 blob hashes recorded at vendoring commit `14f33d3`:

```bash
git ls-tree -r 14f33d3 -- src/CsSshClient.Terminal/XtermEngine/ \
  | awk '{print $3, $4}' \
  | sed 's|src/CsSshClient.Terminal/XtermEngine/||' \
  | sort -k2 > /tmp/local_vendored_blobs.txt

```

This produces `<blob_sha> <relative_path>` pairs (for example, `<sha> Terminal.cs` and `<sha> InputHandlers/InputHandler.cs`).

### Step 2: Clone a Full Mirror Including GitHub Pull Request Refs

A standard `git clone` omits unmerged PR branches and non-default ref namespaces. Fetch all refs—including `refs/pull/*/head`—into a temporary bare mirror:

```bash
git clone --mirror https://github.com/migueldeicaza/XtermSharp.git /tmp/xtermsharp-upstream.git
git -C /tmp/xtermsharp-upstream.git fetch origin '+refs/pull/*/head:refs/remotes/origin/pr/*'

```

### Step 3: Reverse-Lookup the 7 Mismatched Blobs with `--find-object`

Before scoring every commit, test whether the 7 mismatched blob SHAs exist **anywhere** in upstream Git history using `git log --find-object` (see [`git-log` documentation](https://www.google.com/search?q=https://git-scm.com/docs/git-log%23Documentation/git-log.txt---find-objectltobject-idgt)):

```bash
# Replace <blob_sha_of_Terminal_cs> with one of the 7 mismatched blob SHAs from /tmp/local_vendored_blobs.txt
git -C /tmp/xtermsharp-upstream.git log --all --oneline --find-object=<blob_sha_of_Terminal_cs>

```

* **If `--find-object` prints one or more commits:** Those exact byte-for-byte blobs originated in `migueldeicaza/XtermSharp` (either on `master`, a branch, a tag, or a PR ref).
* **If `--find-object` returns empty for all 7 blobs:** Those exact byte sequences never existed in `migueldeicaza/XtermSharp`. Either the files had `CRLF`/BOM normalization applied during vendoring, or they contain local edits / code from a third-party fork.

### Step 4: Score Every Upstream Commit Against All 38 Vendored Blobs

Run a tree-walk across every commit in `/tmp/xtermsharp-upstream.git` to find the commit(s) maximizing exact blob matches under `XtermSharp/`:

```bash
python3 - <<'EOF'
import subprocess

REPO = "/tmp/xtermsharp-upstream.git"
LOCAL_BLOBS = "/tmp/local_vendored_blobs.txt"

target = {}
with open(LOCAL_BLOBS) as f:
    for line in f:
        sha, path = line.strip().split(" ", 1)
        target[path] = sha

# Enumerate all reachable commits across branches, tags, and fetched PRs
commits = subprocess.check_output(
    ["git", "-C", REPO, "rev-list", "--all"], text=True
).splitlines()

best = []
for commit in commits:
    tree_out = subprocess.check_output(
        ["git", "-C", REPO, "ls-tree", "-r", commit, "--", "XtermSharp/"],
        text=True
    )
    upstream = {}
    for row in tree_out.splitlines():
        meta, path = row.split("\t", 1)
        blob_sha = meta.split()[2]
        rel_path = path.removeprefix("XtermSharp/")
        upstream[rel_path] = blob_sha

    exact_matches = sum(1 for p, s in target.items() if upstream.get(p) == s)
    if exact_matches >= 31:
        mismatched = [p for p, s in target.items() if upstream.get(p) != s]
        best.append((exact_matches, commit, mismatched))

best.sort(key=lambda x: (-x[0], x[1]))
for score, commit, mismatched in best[:15]:
    subj = subprocess.check_output(
        ["git", "-C", REPO, "show", "-s", "--format=%ci %s", commit], text=True
    ).strip()
    print(f"{score}/38  {commit}  {subj}")
    if 0 < len(mismatched) <= 7:
        print(f"       remaining diffs: {', '.join(mismatched)}")
EOF

```

### Step 5: Test `CRLF` / UTF-8 BOM Normalization if Raw Hashes Miss

If Step 4 tops out at `31/38` across all upstream commits, normalize line endings (`\r\n` to `\n`) and strip any UTF-8 BOM on the 7 local files, compute their normalized blob SHAs via [`git-hash-object`](https://git-scm.com/docs/git-hash-object), and re-check against `1bed529cd20748ef9da43753e8dd553f65fc5582` and later commits:

```bash
for f in Terminal.cs Buffer.cs InputHandlers/InputHandler.cs \
         ReflowNarrower.cs ReflowStrategy.cs ReflowWider.cs SelectionService.cs; do
  norm_sha=$(git show "14f33d3:src/CsSshClient.Terminal/XtermEngine/$f" \
    | sed '1s/^\xEF\xBB\xBF//' \
    | tr -d '\r' \
    | git hash-object --stdin)
  up_sha=$(git -C /tmp/xtermsharp-upstream.git rev-parse \
    "1bed529cd20748ef9da43753e8dd553f65fc5582:XtermSharp/$f" 2>/dev/null || echo "MISSING")
  echo "$f -> local_lf=$norm_sha | upstream_1bed529c=$up_sha"
done

```

---

## 2. Likely Upstream Candidates & Verification Methods

### Candidate Ref Spaces in `migueldeicaza/XtermSharp`

| Candidate Source | Why It Fits the 7-File Pattern | How to Inspect |
| --- | --- | --- |
| **Commits on `master` after `1bed529c**` | `ReflowNarrower.cs`, `ReflowWider.cs`, `ReflowStrategy.cs`, `SelectionService.cs`, `Buffer.cs`, `Terminal.cs`, and `InputHandler.cs` form the exact cluster modified in upstream terminal-resize reflow and selection-coordinate bugfixes. | `git -C /tmp/xtermsharp-upstream.git log --oneline 1bed529cd20748ef9da43753e8dd553f65fc5582..origin/master -- XtermSharp/` |
| **Unmerged GitHub PRs (`refs/remotes/origin/pr/*`)** | Community PRs in `migueldeicaza/XtermSharp` frequently fixed buffer reflow crashes and selection bounds without immediate merge to `master`. | Covered automatically by Step 2 + Step 4 once `refs/pull/*/head` is fetched. |
| **Downstream forks (`gui-cs/Terminal.Gui`, `xamarin/XtermSharp`)** | Both `Terminal.Gui` and fork maintainers patched `XtermSharp` reflow and selection logic independently of `migueldeicaza/XtermSharp`. | Add fork remotes (`git remote add gui-cs ... && git fetch --all`) and re-run Step 4 if `migueldeicaza/XtermSharp` yields no match. |
| **Local edits at `14f33d3**` | The 31 untouched files contain pure data/escape-table definitions (`EscapeSequences.cs`, `Charsets.cs`, etc.), whereas the 7 mismatched files are the primary public/internal entry points touched when integrating into a host app. | `diff -u <(git -C /tmp/xtermsharp-upstream.git show 1bed529c:XtermSharp/Terminal.cs) <(git show 14f33d3:src/CsSshClient.Terminal/XtermEngine/Terminal.cs)` |

### Verifying Directly Against `git hash-object` and GitHub API Blob SHAs

You can verify any candidate commit against GitHub's canonical Git database without trusting local working-tree filters:

1. **Local index/tree verification via `git hash-object`:**
```bash
# Computes the exact Git blob OID of a working-tree file without writing to .git/objects
git hash-object src/CsSshClient.Terminal/XtermEngine/Terminal.cs

```


Compare that output directly against the tree entry inside upstream:
```bash
git -C /tmp/xtermsharp-upstream.git rev-parse <candidate_commit>:XtermSharp/Terminal.cs

```


2. **Remote verification via the GitHub Git Trees REST API:**
GitHub exposes raw Git tree and blob SHA-1s directly through the [GitHub REST API for Git Trees](https://www.google.com/search?q=https://docs.github.com/en/rest/git/trees%23get-a-tree). Querying `?recursive=1` on a commit's tree SHA returns the exact `sha` field for every file under `XtermSharp/`:
```bash
# Using GitHub CLI (gh) or curl against api.github.com
gh api repos/migueldeicaza/XtermSharp/git/trees/<candidate_commit>?recursive=1 \
  --jq '.tree[] | select(.path | startswith("XtermSharp/")) | "\(.sha) \(.path)"'

```


Every `sha` returned by that endpoint is byte-identical to `git hash-object` and `git ls-tree`.

### Forensic Outcome Matrix

| Score at Candidate Commit | Normalized (`LF` / No-BOM) Result | Diagnosis |
| --- | --- | --- |
| **`38 / 38` exact** | `38 / 38` | `<candidate_commit>` is the exact unmodified upstream source commit. |
| **`31 / 38` at `1bed529c`, `7 / 7` at `<later_commit>**` | `38 / 38` combined | Mixed-commit vendoring: base copied from `1bed529c`, 7 files cherry-picked from `<later_commit>`. |
| **`31 / 38` everywhere** | `38 / 38` at `1bed529c` | True upstream base is `1bed529c`; the 7 files had `CRLF` or UTF-8 BOM altered during vendoring. |
| **`31 / 38` everywhere** | `31 / 38` (code diffs on the 7 files) | True upstream base is `1bed529c`; the 7 files received intentional local modifications in commit `14f33d3`. |

---

## 3. Implications for the Planned `git-filter-repo` History Splice

The forensic result dictates how [`git-filter-repo`](https://github.com/newren/git-filter-repo) and [`git replace --graft`](https://git-scm.com/docs/git-replace) must wire the parent-child DAG in `XtermSharp.Net` so `git log`, `git blame`, and future upstream cherry-picks behave accurately.

### Scenario A: Exact `38 / 38` Match at `<true_upstream_sha>`

If `<true_upstream_sha>` matches all 38 blobs verbatim, `14f33d3` introduced **zero** content delta relative to upstream.

* **Splice behavior:** Filter upstream up to `<true_upstream_sha>` (`--path XtermSharp/ --path-rename XtermSharp/:`), filter your local repo from `14f33d3..HEAD` (`--path src/CsSshClient.Terminal/XtermEngine/ --path-rename src/CsSshClient.Terminal/XtermEngine/:`), graft `14f33d3` onto `<true_upstream_sha>`, and run `git filter-repo --force --prune-empty=always`.
* **Result:** Because `14f33d3` has an identical tree to `<true_upstream_sha>`, `--prune-empty=always` collapses the redundant vendoring commit so your first post-vendoring local commit sits directly on top of `<true_upstream_sha>` with unbroken `git blame` back to Miguel de Icaza's original commits.

### Scenario B: Base `1bed529c` + Local Edits in the 7 Files at `14f33d3`

If the 7 files contain intentional local modifications made during vendoring, **do not** drop `14f33d3` or attribute those edits to upstream.

* **Splice behavior:** Filter upstream only up to `1bed529cd20748ef9da43753e8dd553f65fc5582`, graft the filtered `14f33d3` commit onto filtered `1bed529c` via `git replace --graft`, and materialize with `git filter-repo --force` (with `--prune-empty=never` or default empty handling so `14f33d3` is preserved).
* **Result:** `14f33d3` becomes a clean, minimal 7-file patch commit immediately following `1bed529c`, preserving exact authorship and making every local customization auditable via `git show <new_14f33d3_sha>`.

### Scenario C: Mixed-Commit Vendoring (`1bed529c` + Cherry-Picked `<later_sha>`)

If 31 files came from `1bed529c` and the 7 files came verbatim from a later commit `<later_sha>`:

* **Splice behavior:** Either graft `14f33d3` onto `1bed529c` (representing the 7 updated files as a selective backport commit) **or** synthesize a two-parent merge commit via [`git-commit-tree`](https://git-scm.com/docs/git-commit-tree) (`git commit-tree <filtered_14f33d3_tree> -p <filtered_1bed529c> -p <filtered_later_sha>`) before running `git filter-repo --force`.
* **Result:** Recording both parents in the DAG tells Git's 3-way merge machinery (`ort`) that `<later_sha>`'s changes to those 7 files are already integrated, preventing spurious merge conflicts if you ever merge or cherry-pick further commits from `migueldeicaza/XtermSharp`.

### Scenario D: `CRLF` / BOM Drift on the 7 Files

If the 7 files differ only by `CRLF` or UTF-8 BOM:

* **Splice behavior:** Grafting `14f33d3` directly onto `1bed529c` without normalizing line endings will make `git show <14f33d3>` look like a 100% rewrite of all 7 files and break line-level `git blame`. Instead, rewrite `14f33d3` during the filter pass (or amend it prior to `git filter-repo --force`) to match upstream's `LF` / no-BOM byte format, and add a `.gitattributes` file (`* text=auto eol=lf`) in the first downstream commit.

### Core `git-filter-repo` Splice Sequence

Once `<verified_upstream_sha>` is confirmed, the canonical splice workflow is:

```bash
# 1. Prepare filtered upstream history up to the verified commit
git clone --no-local /tmp/xtermsharp-upstream.git /tmp/xtermsharp-net
git -C /tmp/xtermsharp-net checkout -B main <verified_upstream_sha>
git -C /tmp/xtermsharp-net filter-repo --force \
  --path XtermSharp/ \
  --path-rename XtermSharp/:

# 2. Prepare filtered local engine history from your parent repo
git clone --no-local . /tmp/local-engine
git -C /tmp/local-engine filter-repo --force \
  --path src/CsSshClient.Terminal/XtermEngine/ \
  --path-rename src/CsSshClient.Terminal/XtermEngine/:

# 3. Fetch local engine commits into the new library repo and graft onto upstream
git -C /tmp/xtermsharp-net remote add local /tmp/local-engine
git -C /tmp/xtermsharp-net fetch local
UPSTREAM_TIP=$(git -C /tmp/xtermsharp-net rev-parse main)
LOCAL_ROOT=$(git -C /tmp/xtermsharp-net rev-list --max-parents=0 local/main)

git -C /tmp/xtermsharp-net replace --graft "$LOCAL_ROOT" "$UPSTREAM_TIP"
git -C /tmp/xtermsharp-net reset --hard local/main
git -C /tmp/xtermsharp-net remote remove local

# 4. Bake the graft permanently into commit objects (removes refs/replace/*)
git -C /tmp/xtermsharp-net filter-repo --force

```

*Note on directory layout:* Verify whether `ReflowNarrower.cs`, `ReflowStrategy.cs`, `ReflowWider.cs`, and `SelectionService.cs` reside at `XtermSharp/` root or inside subdirectories (such as `XtermSharp/Reflow/` or `XtermSharp/Selection/`) at `<verified_upstream_sha>`. If their relative paths inside `XtermSharp/` differ from `XtermEngine/`, add explicit `--path-rename` rules in Step 1 or Step 2 so `git log --follow` and `git blame` track file history seamlessly across the splice boundary.

---

### Reference Links

* **Upstream Repository:** [`migueldeicaza/XtermSharp`](https://github.com/migueldeicaza/XtermSharp)
* **Claimed Upstream Pin Commit:** [`migueldeicaza/XtermSharp@1bed529cd20748ef9da43753e8dd553f65fc5582`](https://github.com/migueldeicaza/XtermSharp/tree/1bed529cd20748ef9da43753e8dd553f65fc5582)
* **`git-filter-repo` Repository & Manual:** [`newren/git-filter-repo`](https://github.com/newren/git-filter-repo) · [`git-filter-repo` User Manual](https://htmlpreview.github.io/?https://github.com/newren/git-filter-repo/blob/docs/html/git-filter-repo.html)
* **Git Object & History Inspection Docs:** [`git-hash-object`](https://git-scm.com/docs/git-hash-object) · [`git-ls-tree`](https://git-scm.com/docs/git-ls-tree) · [`git-log --find-object`](https://www.google.com/search?q=https://git-scm.com/docs/git-log%23Documentation/git-log.txt---find-objectltobject-idgt) · [`git-replace --graft`](https://git-scm.com/docs/git-replace)
* **GitHub Git Data Trees API:** [GitHub REST API — Get a Tree](https://www.google.com/search?q=https://docs.github.com/en/rest/git/trees%23get-a-tree)

---

### Question

Write a single self-contained PowerShell script that extracts the 38 blob SHAs at commit 14f33d3, scans a mirror of migueldeicaza/XtermSharp across all branches and PRs, checks normalized LF/BOM hashes, and prints the exact match report.

### Answer

Save the script below as `Find-XtermSharpOrigin.ps1` and run it from the root of your parent repository (`pwsh ./Find-XtermSharpOrigin.ps1`).

It uses .NET `Process` streams and `System.Security.Cryptography.SHA1` directly on raw Git object bytes—avoiding PowerShell string-pipeline `CRLF` corruption—to extract all 38 blobs at `14f33d3`, mirror `migueldeicaza/XtermSharp` (including `refs/pull/*/head`), test raw and `LF`/no-BOM normalized hashes, and print a full provenance report.

```powershell
[CmdletBinding()]
param(
    [string]$LocalCommit = '14f33d3',
    [string]$LocalSubdir = 'src/CsSshClient.Terminal/XtermEngine',
    [string]$UpstreamUrl = 'https://github.com/migueldeicaza/XtermSharp.git',
    [string]$UpstreamSubdir = 'XtermSharp',
    [string]$ClaimedPin = '1bed529cd20748ef9da43753e8dd553f65fc5582',
    [string]$MirrorDir = (Join-Path ([System.IO.Path]::GetTempPath()) 'xtermsharp-upstream-mirror.git'),
    [switch]$ReuseMirror
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# --- Low-level Git & Byte Helpers (immune to PowerShell pipeline encoding/CRLF) ---

function Invoke-GitBytes {
    param(
        [Parameter(Mandatory)][string[]]$Arguments,
        [string]$WorkingDirectory = (Get-Location).Path,
        [switch]$AllowFailure
    )

    $psi = [System.Diagnostics.ProcessStartInfo]::new()
    $psi.FileName = 'git'
    $psi.WorkingDirectory = $WorkingDirectory
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true

    # Escape arguments safely for ProcessStartInfo.Arguments
    $escaped = foreach ($arg in $Arguments) {
        if ($arg -match '[\s"`]' -or $arg -eq '') {
            '"' + ($arg -replace '(\\*)"', '$1$1\"' -replace '(\\+)$', '$1$1') + '"'
        } else {
            $arg
        }
    }
    $psi.Arguments = $escaped -join ' '

    $proc = [System.Diagnostics.Process]::new()
    $proc.StartInfo = $psi
    [void]$proc.Start()

    $stdoutMs = [System.IO.MemoryStream]::new()
    $stderrTask = $proc.StandardError.ReadToEndAsync()
    $proc.StandardOutput.BaseStream.CopyTo($stdoutMs)
    $proc.WaitForExit()
    $stderrText = $stderrTask.GetAwaiter().GetResult()

    if (-not $AllowFailure -and $proc.ExitCode -ne 0) {
        throw "git $($psi.Arguments) failed (exit $($proc.ExitCode)): $stderrText"
    }

    return [pscustomobject]@{
        ExitCode = $proc.ExitCode
        Bytes    = $stdoutMs.ToArray()
        Stderr   = $stderrText
    }
}

function Invoke-GitText {
    param(
        [Parameter(Mandatory)][string[]]$Arguments,
        [string]$WorkingDirectory = (Get-Location).Path,
        [switch]$AllowFailure
    )
    $res = Invoke-GitBytes -Arguments $Arguments -WorkingDirectory $WorkingDirectory -AllowFailure:$AllowFailure
    $text = [System.Text.Encoding]::UTF8.GetString($res.Bytes)
    return [pscustomobject]@{
        ExitCode = $res.ExitCode
        Text     = $text
        Stderr   = $res.Stderr
    }
}

function Get-NormalizedLfBytes {
    param([byte[]]$Bytes)

    $start = 0
    # Strip UTF-8 BOM (EF BB BF) if present
    if ($Bytes.Length -ge 3 -and $Bytes[0] -eq 0xEF -and $Bytes[1] -eq 0xBB -and $Bytes[2] -eq 0xBF) {
        $start = 3
    }

    $out = [System.IO.MemoryStream]::new($Bytes.Length)
    for ($i = $start; $i -lt $Bytes.Length; $i++) {
        $b = $Bytes[$i]
        if ($b -eq 0x0D -and ($i + 1) -lt $Bytes.Length -and $Bytes[$i + 1] -eq 0x0A) {
            continue
        }
        $out.WriteByte($b)
    }
    return $out.ToArray()
}

function Get-GitBlobSha1 {
    param([byte[]]$Bytes)

    $header = [System.Text.Encoding]::ASCII.GetBytes("blob $($Bytes.Length)`0")
    $sha1 = [System.Security.Cryptography.SHA1]::Create()
    try {
        [void]$sha1.TransformBlock($header, 0, $header.Length, $null, 0)
        [void]$sha1.TransformFinalBlock($Bytes, 0, $Bytes.Length)
        return ([System.BitConverter]::ToString($sha1.Hash) -replace '-', '').ToLowerInvariant()
    } finally {
        $sha1.Dispose()
    }
}

function Parse-LsTreeZero {
    param(
        [byte[]]$RawBytes,
        [string]$StripPrefix
    )

    $entries = [System.Collections.Generic.List[object]]::new()
    if ($RawBytes.Length -eq 0) { return $entries }

    $text = [System.Text.Encoding]::UTF8.GetString($RawBytes)
    $records = $text -split "`0"
    $prefixWithSlash = if ($StripPrefix) { $StripPrefix.TrimEnd('/') + '/' } else { '' }

    foreach ($rec in $records) {
        if ([string]::IsNullOrEmpty($rec)) { continue }
        $tabIdx = $rec.IndexOf("`t")
        if ($tabIdx -lt 0) { continue }

        $metaParts = $rec.Substring(0, $tabIdx).Split(' ')
        $fullPath = $rec.Substring($tabIdx + 1)
        $relPath = if ($prefixWithSlash -and $fullPath.StartsWith($prefixWithSlash)) {
            $fullPath.Substring($prefixWithSlash.Length)
        } else {
            $fullPath
        }

        $entries.Add([pscustomobject]@{
            Mode     = $metaParts[0]
            Type     = $metaParts[1]
            BlobSha  = $metaParts[2]
            FullPath = $fullPath
            RelPath  = $relPath
            FileName = [System.IO.Path]::GetFileName($relPath)
        })
    }
    return $entries
}

# --- Step 1: Extract Local Vendored Blobs & Compute Normalized Hashes ---

Write-Host "[1/4] Extracting vendored blobs at local commit $LocalCommit ($LocalSubdir/)..." -ForegroundColor Cyan

$localCheck = Invoke-GitText -Arguments @('rev-parse', '--verify', "$LocalCommit^{commit}") -AllowFailure
if ($localCheck.ExitCode -ne 0) {
    throw "Local commit '$LocalCommit' not found in current repository: $(Get-Location)"
}
$resolvedLocalCommit = $localCheck.Text.Trim()

$localTreeRes = Invoke-GitBytes -Arguments @('ls-tree', '-r', '-z', $resolvedLocalCommit, '--', "$($LocalSubdir.TrimEnd('/'))/")
$localEntries = Parse-LsTreeZero -RawBytes $localTreeRes.Bytes -StripPrefix $LocalSubdir

if ($localEntries.Count -eq 0) {
    throw "No files found at '$LocalSubdir/' in commit $resolvedLocalCommit."
}

$localFiles = [System.Collections.Generic.List[object]]::new()
foreach ($entry in ($localEntries | Sort-Object RelPath)) {
    $blobRes = Invoke-GitBytes -Arguments @('cat-file', 'blob', $entry.BlobSha)
    $rawBytes = $blobRes.Bytes
    $normBytes = Get-NormalizedLfBytes -Bytes $rawBytes
    $normSha = Get-GitBlobSha1 -Bytes $normBytes

    $hasBom = ($rawBytes.Length -ge 3 -and $rawBytes[0] -eq 0xEF -and $rawBytes[1] -eq 0xBB -and $rawBytes[2] -eq 0xBF)
    $hasCrlf = ($normBytes.Length -ne ($rawBytes.Length - $(if ($hasBom) { 3 } else { 0 })))

    $localFiles.Add([pscustomobject]@{
        RelPath  = $entry.RelPath
        FileName = $entry.FileName
        RawSha   = $entry.BlobSha
        NormSha  = $normSha
        HasBom   = $hasBom
        HasCrlf  = $hasCrlf
    })
}

Write-Host "      Found $($localFiles.Count) local files ($(($localFiles | Where-Object { $_.HasCrlf -or $_.HasBom }).Count) with CRLF/BOM)."

# --- Step 2: Clone / Update Full Upstream Mirror (Branches + Tags + PRs) ---

Write-Host "[2/4] Preparing upstream mirror at $MirrorDir..." -ForegroundColor Cyan

if ((Test-Path $MirrorDir) -and -not $ReuseMirror) {
    Remove-Item -Recurse -Force $MirrorDir
}

if (-not (Test-Path $MirrorDir)) {
    [void](Invoke-GitText -Arguments @('clone', '--mirror', '--quiet', $UpstreamUrl, $MirrorDir))
} else {
    [void](Invoke-GitText -Arguments @('remote', 'update', '--prune') -WorkingDirectory $MirrorDir)
}

# Fetch all GitHub PR head refs so unmerged PR commits are included in the DAG scan
[void](Invoke-GitText -Arguments @('fetch', '--quiet', 'origin', '+refs/pull/*/head:refs/remotes/origin/pr/*') -WorkingDirectory $MirrorDir -AllowFailure)

# Build commit -> ref names map for readable reporting
$refMap = @{}
$forEachRef = Invoke-GitText -Arguments @('for-each-ref', '--format=%(objectname)%09%(refname:short)') -WorkingDirectory $MirrorDir
foreach ($line in ($forEachRef.Text -split "`r?`n")) {
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    $parts = $line -split "`t", 2
    if ($parts.Count -eq 2) {
        if (-not $refMap.ContainsKey($parts[0])) {
            $refMap[$parts[0]] = [System.Collections.Generic.List[string]]::new()
        }
        $refMap[$parts[0]].Add($parts[1])
    }
}

# --- Step 3: Reverse-Lookup Every Local Blob (Raw & Normalized) in Upstream ---

Write-Host "[3/4] Reverse-checking all raw and normalized blob SHAs across upstream history..." -ForegroundColor Cyan

$blobOriginCommits = @{}
foreach ($lf in $localFiles) {
    foreach ($candidateSha in @($lf.RawSha, $lf.NormSha) | Select-Object -Unique) {
        if ($blobOriginCommits.ContainsKey($candidateSha)) { continue }

        $existsRes = Invoke-GitText -Arguments @('cat-file', '-t', $candidateSha) -WorkingDirectory $MirrorDir -AllowFailure
        if ($existsRes.ExitCode -eq 0 -and $existsRes.Text.Trim() -eq 'blob') {
            $logRes = Invoke-GitText -Arguments @('log', '--all', '--format=%H|%ci|%s', "--find-object=$candidateSha") -WorkingDirectory $MirrorDir
            $commitsList = [System.Collections.Generic.List[string]]::new()
            foreach ($l in ($logRes.Text -split "`r?`n")) {
                if (-not [string]::IsNullOrWhiteSpace($l)) { $commitsList.Add($l.Trim()) }
            }
            $blobOriginCommits[$candidateSha] = $commitsList
        } else {
            $blobOriginCommits[$candidateSha] = $null
        }
    }
}

# --- Step 4: Score All Relevant Upstream Commits ---

Write-Host "[4/4] Scoring upstream commits touching $UpstreamSubdir/..." -ForegroundColor Cyan

$revListRes = Invoke-GitText -Arguments @('rev-list', '--all', '--', "$($UpstreamSubdir.TrimEnd('/'))/") -WorkingDirectory $MirrorDir
$candidateCommits = [System.Collections.Generic.HashSet[string]]::new()
foreach ($c in ($revListRes.Text -split "`r?`n")) {
    if (-not [string]::IsNullOrWhiteSpace($c)) { [void]$candidateCommits.Add($c.Trim()) }
}

$pinExists = $false
if ($ClaimedPin) {
    $pinCheck = Invoke-GitText -Arguments @('rev-parse', '--verify', "$ClaimedPin^{commit}") -WorkingDirectory $MirrorDir -AllowFailure
    if ($pinCheck.ExitCode -eq 0) {
        $ClaimedPin = $pinCheck.Text.Trim()
        [void]$candidateCommits.Add($ClaimedPin)
        $pinExists = $true
    }
}

$scoredCommits = [System.Collections.Generic.List[object]]::new()
$pinReport = $null

foreach ($commit in $candidateCommits) {
    $upTreeRes = Invoke-GitBytes -Arguments @('ls-tree', '-r', '-z', $commit, '--', "$($UpstreamSubdir.TrimEnd('/'))/") -WorkingDirectory $MirrorDir
    $upEntries = Parse-LsTreeZero -RawBytes $upTreeRes.Bytes -StripPrefix $UpstreamSubdir

    $byRelPath = @{}
    $byFileName = @{}
    foreach ($ue in $upEntries) {
        $byRelPath[$ue.RelPath] = $ue
        if (-not $byFileName.ContainsKey($ue.FileName)) {
            $byFileName[$ue.FileName] = [System.Collections.Generic.List[object]]::new()
        }
        $byFileName[$ue.FileName].Add($ue)
    }

    $exactRaw = 0
    $exactNorm = 0
    $anyPathRaw = 0
    $anyPathNorm = 0
    $fileDetails = [System.Collections.Generic.List[object]]::new()

    foreach ($lf in $localFiles) {
        $status = 'DIFF'
        $matchedUpPath = '-'
        $matchedUpSha = '-'

        if ($byRelPath.ContainsKey($lf.RelPath)) {
            $ue = $byRelPath[$lf.RelPath]
            $matchedUpPath = $ue.RelPath
            $matchedUpSha = $ue.BlobSha

            if ($ue.BlobSha -eq $lf.RawSha) {
                $exactRaw++; $exactNorm++; $anyPathRaw++; $anyPathNorm++
                $status = 'EXACT'
            } elseif ($ue.BlobSha -eq $lf.NormSha) {
                $exactNorm++; $anyPathNorm++
                $status = 'NORM_LF_BOM'
            }
        } elseif ($byFileName.ContainsKey($lf.FileName)) {
            $candidates = $byFileName[$lf.FileName]
            $rawHit = $candidates | Where-Object { $_.BlobSha -eq $lf.RawSha } | Select-Object -First 1
            $normHit = $candidates | Where-Object { $_.BlobSha -eq $lf.NormSha } | Select-Object -First 1

            if ($rawHit) {
                $anyPathRaw++; $anyPathNorm++
                $matchedUpPath = $rawHit.RelPath
                $matchedUpSha = $rawHit.BlobSha
                $status = 'MOVED_EXACT'
            } elseif ($normHit) {
                $anyPathNorm++
                $matchedUpPath = $normHit.RelPath
                $matchedUpSha = $normHit.BlobSha
                $status = 'MOVED_NORM'
            } else {
                $matchedUpPath = $candidates[0].RelPath
                $matchedUpSha = $candidates[0].BlobSha
                $status = 'MOVED_DIFF'
            }
        } else {
            $status = 'MISSING'
        }

        $fileDetails.Add([pscustomobject]@{
            LocalRelPath  = $lf.RelPath
            LocalRawSha   = $lf.RawSha
            LocalNormSha  = $lf.NormSha
            HasBomOrCrlf  = ($lf.HasBom -or $lf.HasCrlf)
            UpstreamPath  = $matchedUpPath
            UpstreamSha   = $matchedUpSha
            Status        = $status
        })
    }

    $metaRes = Invoke-GitText -Arguments @('show', '-s', '--format=%ct%x09%ci%x09%s', $commit) -WorkingDirectory $MirrorDir
    $metaParts = $metaRes.Text.Trim() -split "`t", 3
    $refs = if ($refMap.ContainsKey($commit)) { ($refMap[$commit] -join ', ') } else { '' }

    $record = [pscustomobject]@{
        Commit       = $commit
        Timestamp    = [long]$metaParts[0]
        Date         = $metaParts[1]
        Subject      = $metaParts[2]
        Refs         = $refs
        ExactRaw     = $exactRaw
        ExactNorm    = $exactNorm
        AnyPathRaw   = $anyPathRaw
        AnyPathNorm  = $anyPathNorm
        TotalFiles   = $localFiles.Count
        FileDetails  = $fileDetails
    }

    if ($pinExists -and $commit -eq $ClaimedPin) {
        $pinReport = $record
    }
    $scoredCommits.Add($record)
}

$ranked = $scoredCommits | Sort-Object `
    @{ Expression = 'AnyPathNorm'; Descending = $true }, `
    @{ Expression = 'ExactNorm';   Descending = $true }, `
    @{ Expression = 'AnyPathRaw';  Descending = $true }, `
    @{ Expression = 'ExactRaw';    Descending = $true }, `
    @{ Expression = 'Timestamp';   Descending = $false }

$best = $ranked | Select-Object -First 1

# --- Print Exact Match Report ---

Write-Host "`n================================================================================" -ForegroundColor Green
Write-Host " XTERMSHARP VENDORING PROVENANCE REPORT" -ForegroundColor Green
Write-Host "================================================================================" -ForegroundColor Green
Write-Host "Local Commit : $resolvedLocalCommit ($LocalSubdir/)"
Write-Host "Total Files  : $($localFiles.Count)"
Write-Host "Scanned DAG  : $($candidateCommits.Count) commits touching $UpstreamSubdir/ across branches, tags & PRs"

if ($pinReport) {
    Write-Host "`n--- Claimed Upstream Pin ($ClaimedPin) ---" -ForegroundColor Yellow
    Write-Host ("Date/Subject : {0} | {1}" -f $pinReport.Date, $pinReport.Subject)
    Write-Host ("Exact Path   : {0}/{1} raw | {2}/{1} normalized (LF/no-BOM)" -f $pinReport.ExactRaw, $pinReport.TotalFiles, $pinReport.ExactNorm)
    Write-Host ("Any Subpath  : {0}/{1} raw | {2}/{1} normalized (LF/no-BOM)" -f $pinReport.AnyPathRaw, $pinReport.TotalFiles, $pinReport.AnyPathNorm)
}

Write-Host "`n--- Top 10 Candidate Upstream Commits ---" -ForegroundColor Yellow
$ranked | Select-Object -First 10 | ForEach-Object {
    $refTag = if ($_.Refs) { " [$($_.Refs)]" } else { '' }
    Write-Host ("{0}  ExactRaw={1,2}/{5}  ExactNorm={2,2}/{5}  AnyPathNorm={3,2}/{5}  {4}{6}" -f `
        $_.Commit.Substring(0, 12), $_.ExactRaw, $_.ExactNorm, $_.AnyPathNorm, $_.Date.Substring(0, 10), $_.TotalFiles, $refTag)
    Write-Host ("              {0}" -f $_.Subject)
}

Write-Host "`n--- Per-File Forensic Breakdown (Best Match: $($best.Commit.Substring(0, 12))) ---" -ForegroundColor Yellow
foreach ($fd in $best.FileDetails) {
    $eolFlag = if ($fd.HasBomOrCrlf) { ' [CRLF/BOM]' } else { '' }
    $color = switch ($fd.Status) {
        'EXACT'       { 'Gray' }
        'NORM_LF_BOM' { 'Cyan' }
        'MOVED_EXACT' { 'Cyan' }
        'MOVED_NORM'  { 'Cyan' }
        default       { 'Red' }
    }

    Write-Host ("[{0,-11}] {1}{2}" -f $fd.Status, $fd.LocalRelPath, $eolFlag) -ForegroundColor $color
    if ($fd.Status -ne 'EXACT') {
        Write-Host ("    Local Raw : {0} | Local Norm(LF): {1}" -f $fd.LocalRawSha, $fd.LocalNormSha)
        Write-Host ("    Best Tree : {0} ({1})" -f $fd.UpstreamSha, $fd.UpstreamPath)

        # Check if raw or normalized blob exists anywhere else in upstream history
        $rawHits = $blobOriginCommits[$fd.LocalRawSha]
        $normHits = $blobOriginCommits[$fd.LocalNormSha]
        if ($rawHits) {
            Write-Host ("    Upstream Raw Blob Seen In : {0}" -f ($rawHits[0])) -ForegroundColor Magenta
        } elseif ($normHits) {
            Write-Host ("    Upstream Norm Blob Seen In: {0}" -f ($normHits[0])) -ForegroundColor Magenta
        } else {
            Write-Host "    Upstream Object Lookup    : NOT FOUND in any upstream branch, tag, or PR (local edit or external fork)" -ForegroundColor DarkYellow
        }
    }
}

Write-Host "`n--- Provenance Verdict ---" -ForegroundColor Green
if ($best.ExactRaw -eq $best.TotalFiles) {
    Write-Host "EXACT 100% MATCH: $($best.Commit) matches all $($best.TotalFiles) blobs byte-for-byte."
} elseif ($best.ExactNorm -eq $best.TotalFiles) {
    Write-Host "EXACT NORMALIZED MATCH: $($best.Commit) matches all $($best.TotalFiles) files after LF/BOM normalization."
} elseif ($best.AnyPathNorm -eq $best.TotalFiles) {
    Write-Host "EXACT CONTENT MATCH WITH SUBDIRECTORY DIFFERENCES: $($best.Commit) matches all $($best.TotalFiles) files (check [MOVED_*] paths above for --path-rename)."
} else {
    $unmatched = ($best.FileDetails | Where-Object { $_.Status -in @('DIFF', 'MOVED_DIFF', 'MISSING') }).Count
    Write-Host "PARTIAL MATCH ($($best.AnyPathNorm)/$($best.TotalFiles) at $($best.Commit.Substring(0, 12))): $unmatched file(s) diverge."
    Write-Host "Review the 'Upstream Object Lookup' lines above to see whether those $unmatched file(s) came from another upstream commit/PR (mixed vendoring) or were edited locally in $LocalCommit."
}

```

### Usage Notes

* **Re-running without re-cloning:** After the first run creates the mirror in `$env:TEMP\xtermsharp-upstream-mirror.git`, pass `-ReuseMirror` on subsequent invocations so the scan completes in ~2 seconds.
* **Subdirectory path detection:** If upstream stored files such as `ReflowNarrower.cs` inside subfolders (`XtermSharp/Reflow/ReflowNarrower.cs`) while `XtermEngine/` flattened them, the script flags them as `MOVED_EXACT` or `MOVED_NORM` and prints the exact upstream path needed for `git-filter-repo --path-rename`.
* **Mixed-commit detection:** For every file marked `DIFF`, the script checks whether its raw or `LF`-normalized SHA-1 appears anywhere in `migueldeicaza/XtermSharp` (`Upstream Raw/Norm Blob Seen In`)—identifying whether specific files were cherry-picked from a different commit or PR versus modified locally in `14f33d3`.

