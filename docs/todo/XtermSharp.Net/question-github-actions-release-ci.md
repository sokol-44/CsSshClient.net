# question-github-actions-release-ci.md

Deeper research file — copy into Gemini AI for web research.

### Question

The new library repo `github.com/sokol-44/XtermSharp.Net` needs GitHub Actions workflows for:
- CI: restore/build/test across `net8.0` and `net10.0`, ubuntu/windows/macos.
- Release: on tag `v*`, build Release, pack 2 packages + symbols, publish to NuGet.org.

Generate a deep research answer covering:
1. Recommended minimal CI workflow YAML (triggers, setup-dotnet with pinned version 10.0.404,
   cache, single-job vs matrix, `dotnet build`/`test`/`format --verify-no-changes`).
2. Recommended release workflow YAML for tag push: permissions (contents: write, id-token:
   write), environment vs repository-scoped trusted publishing, job steps for pack/verify/push.
3. Branch protection / required checks and any org-level restrictions relevant to a library
   repo.
4. Secrets/permissions conventions to keep the workflow least-privilege.

### Answer

### 1. Recommended Minimal CI Workflow (`.github/workflows/ci.yml`)

A single .NET 10 SDK (`10.0.404`) compiles multi-targeted projects (`<TargetFrameworks>net8.0;net10.0</TargetFrameworks>`) in one `dotnet build` pass. However, by default `dotnet test` rolls `net8.0` test assemblies forward onto the .NET 10 runtime unless a .NET 8 runtime is also present on the runner.

#### Single-Job vs. Matrix Design

* **Recommended: 1D OS Matrix (3 jobs total)** — Run `ubuntu-latest`, `windows-latest`, and `macos-latest`, installing both SDK `10.0.404` and runtime/SDK `8.0.x` in each job. `dotnet build` and `dotnet test` automatically execute both `net8.0` and `net10.0` target frameworks against their respective native runtimes in a single pass.
* **Why avoid a 2D OS × SDK matrix (6 jobs):** Doubling the matrix duplicates restore, build, and macOS runner minutes (billed at 10× Linux minutes) with zero extra coverage for multi-targeted libraries.
* **Why avoid a single-OS job:** Terminal emulators (`XtermSharp.Net`) handle platform-specific line endings, path separators, console encoding, and interop behaviors that differ across Linux, Windows, and macOS.
* **Formatting check placement:** Gate `dotnet format --verify-no-changes` to `runner.os == 'Linux'` so style enforcement runs once on the fastest runner rather than three times.

```yaml
name: CI

on:
  push:
    branches: [main]
  pull_request:
    branches: [main]
  workflow_dispatch:

concurrency:
  group: ${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: ${{ github.event_name == 'pull_request' }}

permissions: {}

jobs:
  build-and-test:
    name: Build & Test (${{ matrix.os }})
    runs-on: ${{ matrix.os }}
    permissions:
      contents: read
    strategy:
      fail-fast: false
      matrix:
        os: [ubuntu-latest, windows-latest, macos-latest]

    steps:
      - name: Checkout repository
        uses: actions/checkout@v7
        with:
          persist-credentials: false

      - name: Setup .NET 10.0.404 SDK and .NET 8.0 runtime
        uses: actions/setup-dotnet@v6
        with:
          dotnet-version: |
            10.0.404
            8.0.x
          cache: true
          cache-dependency-path: '**/packages.lock.json'

      - name: Restore dependencies
        run: dotnet restore --locked-mode

      - name: Verify code formatting
        if: runner.os == 'Linux'
        run: dotnet format --verify-no-changes --no-restore

      - name: Build (Release)
        run: dotnet build --configuration Release --no-restore

      - name: Test (net8.0 & net10.0)
        run: >
          dotnet test
          --configuration Release
          --no-build
          --verbosity normal
          --logger "trx;LogFileName=test-results-${{ matrix.os }}.trx"

      - name: Upload test results
        if: always()
        uses: actions/upload-artifact@v7
        with:
          name: test-results-${{ matrix.os }}
          path: '**/TestResults/*.trx'
          if-no-files-found: ignore

```

#### Key Implementation Notes

* **Lock-file caching (`cache: true`):** [`actions/setup-dotnet@v6`](https://github.com/actions/setup-dotnet) hashes `packages.lock.json` files to key the NuGet global packages cache. Enable lock files repo-wide in `Directory.Build.props` via `<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>` and commit the generated `packages.lock.json` files. If you prefer not to commit lock files, omit `cache: true`, `cache-dependency-path`, and `--locked-mode` (a library with minimal dependencies typically restores in less than 5 seconds without caching).
* **Formatting baseline:** [`dotnet format --verify-no-changes`](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-format) enforces rules from your root `.editorconfig` and exits with code `2` if any file differs.

---

### 2. Recommended Release Workflow (`.github/workflows/release.yml`)

NuGet.org [Trusted Publishing (OIDC)](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) exchanges a short-lived GitHub OIDC token for a single-use, 1-hour NuGet API key via [`NuGet/login@v1`](https://github.com/marketplace/actions/nuget-login), eliminating long-lived `NUGET_API_KEY` secrets.

#### Environment-Scoped vs. Repository-Scoped Trusted Publishing

| Dimension | Repository-Scoped (No Environment) | Environment-Scoped (`environment: release`) |
| --- | --- | --- |
| **NuGet.org Policy Fields** | Owner: `sokol-44`<br>

<br>Repo: `XtermSharp.Net`<br>

<br>Workflow: `release.yml`<br>

<br>Environment: *(blank)* | Owner: `sokol-44`<br>

<br>Repo: `XtermSharp.Net`<br>

<br>Workflow: `release.yml`<br>

<br>Environment: `release` |
| **GitHub Protection Controls** | Relies on a **Tag Ruleset** restricting `v*` tag creation to admins. | Adds **Required Reviewers** (manual approval gate before publish), wait timers, and deployment branch/tag filters. |
| **OIDC Claim Isolation** | Any job inside `release.yml` with `id-token: write` can mint a valid token. | OIDC `environment` claim must match `release`; other jobs in the same file cannot authenticate. |
| **Best Fit** | Solo maintainer pushing signed/protected `v*` tags directly. | Repos with multiple maintainers, external contributors, or a human sign-off step before publishing. |

> **First-publish binding rule:** On NuGet.org, a newly created Trusted Publishing policy stays in a temporary active state for **7 days** until the first successful publish completes, at which point NuGet permanently locks the policy to the immutable GitHub repository and owner IDs (preventing repository-resurrection takeover).

#### Release Workflow YAML

```yaml
name: Release

on:
  push:
    tags:
      - 'v*'

permissions: {}

jobs:
  pack-and-publish:
    name: Pack, Verify & Publish to NuGet
    runs-on: ubuntu-latest
    # Uncomment below if using an environment-scoped policy on nuget.org:
    # environment: release
    permissions:
      contents: write   # Create GitHub Release & upload .nupkg/.snupkg assets
      id-token: write   # Request OIDC JWT for NuGet.org Trusted Publishing

    steps:
      - name: Checkout tag
        uses: actions/checkout@v7
        with:
          fetch-depth: 0   # Required for Source Link commit history
          persist-credentials: false

      - name: Setup .NET 10.0.404
        uses: actions/setup-dotnet@v6
        with:
          dotnet-version: '10.0.404'

      - name: Derive SemVer from tag
        id: version
        shell: bash
        run: |
          VERSION="${GITHUB_REF_NAME#v}"
          echo "semver=${VERSION}" >> "$GITHUB_OUTPUT"

      - name: Restore dependencies
        run: dotnet restore --locked-mode

      - name: Build (Release)
        run: >
          dotnet build
          --configuration Release
          --no-restore
          -p:ContinuousIntegrationBuild=true
          -p:Version=${{ steps.version.outputs.semver }}

      - name: Run unit tests
        run: dotnet test --configuration Release --no-build

      - name: Pack libraries + symbols (.snupkg)
        run: >
          dotnet pack
          --configuration Release
          --no-build
          --output ./artifacts
          --include-symbols
          -p:SymbolPackageFormat=snupkg
          -p:ContinuousIntegrationBuild=true
          -p:Version=${{ steps.version.outputs.semver }}

      - name: Verify artifact count & package health
        shell: bash
        run: |
          set -euo pipefail
          nupkg_count=$(find ./artifacts -maxdepth 1 -name '*.nupkg' | wc -l)
          snupkg_count=$(find ./artifacts -maxdepth 1 -name '*.snupkg' | wc -l)
          if [ "$nupkg_count" -ne 2 ] || [ "$snupkg_count" -ne 2 ]; then
            echo "Expected 2 .nupkg and 2 .snupkg files, found ${nupkg_count} .nupkg and ${snupkg_count} .snupkg"
            ls -la ./artifacts
            exit 1
          fi

          dotnet tool install --global Meziantou.Framework.NuGetPackageValidation.Tool
          for pkg in ./artifacts/*.nupkg; do
            meziantou.validate-nuget-package "$pkg"
            dotnet nuget verify "$pkg" || true
          done

      - name: Authenticate to NuGet.org (OIDC)
        id: nuget_login
        uses: NuGet/login@v1
        with:
          user: ${{ vars.NUGET_USER }}

      - name: Push packages and symbols to NuGet.org
        run: >
          dotnet nuget push ./artifacts/*.nupkg
          --api-key "${{ steps.nuget_login.outputs.NUGET_API_KEY }}"
          --source https://api.nuget.org/v3/index.json
          --skip-duplicate

      - name: Create GitHub Release
        env:
          GH_TOKEN: ${{ github.token }}
        run: >
          gh release create "${{ github.ref_name }}"
          ./artifacts/*.nupkg
          ./artifacts/*.snupkg
          --verify-tag
          --generate-notes

```

#### Packaging & Push Mechanics

* **Ensuring exactly 2 packages are packed:** Set `<IsPackable>false</IsPackable>` in your test projects (and any sample/benchmark projects), and `<IsPackable>true</IsPackable>` in the two library `.csproj` files so solution-wide `dotnet pack` produces only the two target libraries.
* **Automatic `.snupkg` upload:** [`dotnet nuget push ./artifacts/*.nupkg`](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-nuget-push) automatically detects co-located `.snupkg` files in the same directory and uploads them to NuGet.org's symbol server—do not invoke a second `dotnet nuget push` on `*.snupkg`.
* **Token timing:** Keep `NuGet/login@v1` immediately before `dotnet nuget push` because each OIDC exchange yields a single-use temporary API key valid for 1 hour.
* **Package verification:** [`Meziantou.Framework.NuGetPackageValidation.Tool`](https://www.meziantou.net/publishing-a-nuget-package-following-best-practices-using-github.htm) checks README inclusion, license metadata, Source Link URLs, deterministic build flags, and PDB symbol pairing prior to push, while [`dotnet nuget verify`](https://github.com/dotnet/docs/blob/main/docs/core/tools/dotnet-nuget-verify.md) prints the package content hash (and validates signatures if you later add code signing).

---

### 3. Branch Protection, Rulesets & Account/Org-Level Restrictions

Prefer [GitHub Repository Rulesets](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets) over legacy branch protection rules: rulesets support tag patterns (`v*`), layer cleanly, and are publicly auditable by contributors with read access.

#### Recommended Repository Rulesets (`Settings → Rules → Rulesets`)

1. **Branch Ruleset — `Protect main` (Target: `Default branch`)**
* **Require a pull request before merging:** Enabled (0 approvals for solo maintenance, 1+ once collaborators join).
* **Require status checks to pass:** Enabled. Add the exact matrix job display names:
* `Build & Test (ubuntu-latest)`
* `Build & Test (windows-latest)`
* `Build & Test (macos-latest)`
* *(Tip: Keep *Require branches to be up to date* disabled ("loose") for solo work to avoid unnecessary rebases, or enable ("strict") once multiple contributors merge concurrently.)*


* **Require conversation resolution before merging:** Enabled.
* **Block force pushes** and **Restrict deletions:** Enabled.


2. **Tag Ruleset — `Protect release tags` (Target: `refs/tags/v*`)**
* **Restrict creations, updates, and deletions:** Enabled, with only the repository admin / release role on the bypass list.
* **Why this is critical:** Because `release.yml` triggers on `push: tags: ['v*']`, anyone with `write` permission to the repo can otherwise push a `v*` tag and trigger an automated NuGet.org release.



#### Account / Organization-Level Actions Settings (`Settings → Actions → General`)

* **Workflow permissions:** Set default `GITHUB_TOKEN` permissions to **Read repository contents and packages permissions**.
* **Pull request approvals by Actions:** Leave **Allow GitHub Actions to create and approve pull requests** **unchecked**.
* **Fork pull request workflows:** Set **Require approval for all outside collaborators** (or first-time contributors) so untrusted fork PRs cannot consume runner minutes or read/evict branch caches before maintainer inspection.
* **Actions allowlist (if moved to a GitHub Organization):** Restrict allowed actions to `actions/*`, `NuGet/*`, or explicit commit SHAs, and configure org-level Rulesets to enforce `v*` tag protection across all library repositories in the org.
* **NuGet.org Organization ownership (if publishing under a NuGet Org):** Create the Trusted Publishing policy under the NuGet Organization's Trusted Publishing settings rather than a personal profile so package ownership survives maintainer transitions.

---

### 4. Secrets & Least-Privilege Permissions Conventions

Following [GitHub Actions Security Hardening guidelines](https://docs.github.com/en/actions/reference/security/secure-use) keeps your supply chain minimal and auditable:

* **Deny-all top-level `permissions: {}`:** Declare `permissions: {}` at the workflow root and grant scopes exclusively on individual jobs (`contents: read` in CI; `contents: write` + `id-token: write` only in the release job). Any omitted scope evaluates to `none`.
* **Zero stored API keys:** Never create a `NUGET_API_KEY` repository secret. Store your NuGet.org account handle (not your email address) as a plain **Repository/Environment Variable** (`vars.NUGET_USER`)—NuGet usernames are public, and keeping secrets empty ensures fork/collaborator PRs have zero secret surface.
* **Disable git credential persistence on checkout:** Always pass `persist-credentials: false` to `actions/checkout@v7` so `GITHUB_TOKEN` is not written into `.git/config` on disk where subsequent build scripts or test runners could read it.
* **Never use `pull_request_target` for build/test:** Keep CI strictly on `pull_request`, where GitHub automatically downgrades `GITHUB_TOKEN` to read-only and blocks access to repository secrets and OIDC token minting for fork PRs.
* **Pin third-party actions to full commit SHAs:** Pin external actions (especially `NuGet/login`) to an immutable 40-character commit SHA with a version comment (e.g., `uses: NuGet/login@<40-char-sha> # v1`) and let Dependabot (`package-ecosystem: github-actions`) open automated update PRs.

---

### Question

Provide a .github/dependabot.yml configuration and explain how to pin actions/checkout, actions/setup-dotnet, actions/upload-artifact, and NuGet/login to full commit SHAs.

### Answer

### 1. `.github/dependabot.yml` Configuration

Create `.github/dependabot.yml` at the repository root to automate SHA updates for your workflow actions and keep test/tooling NuGet packages current without flooding your PR queue.

```yaml
version: 2
updates:
  # Keep SHA-pinned GitHub Actions up to date automatically
  - package-ecosystem: "github-actions"
    directory: "/"
    schedule:
      interval: "weekly"
      day: "monday"
      time: "06:00"
      timezone: "Europe/Warsaw"
    open-pull-requests-limit: 5
    commit-message:
      prefix: "ci(deps)"
    labels:
      - "dependencies"
      - "github-actions"
    groups:
      github-actions:
        patterns:
          - "*"

  # Keep NuGet test, analyzer, and build dependencies up to date
  - package-ecosystem: "nuget"
    directory: "/"
    schedule:
      interval: "weekly"
      day: "monday"
      time: "06:00"
      timezone: "Europe/Warsaw"
    open-pull-requests-limit: 5
    commit-message:
      prefix: "build(deps)"
    labels:
      - "dependencies"
      - "nuget"
    groups:
      nuget-minor-and-patch:
        update-types:
          - "minor"
          - "patch"

```

#### Library-Specific NuGet Considerations

* **Grouped PRs (`groups`):** Consolidates weekly minor and patch bumps into a single pull request so your CI matrix runs once instead of once per package.
* **Protecting minimum library dependencies:** If your published libraries (`XtermSharp.Net` packages) take external NuGet dependencies, avoid bumping their minimum `<PackageReference Version="..."/>` unnecessarily—doing so forces downstream consumers onto newer transitive versions. Add an `ignore` block under the `nuget` ecosystem for runtime dependencies if you want Dependabot to update only test runners (`xunit`, `Microsoft.NET.Test.Sdk`) and build tools (`Microsoft.SourceLink.GitHub`).

---

### 2. How to Pin Actions to Full 40-Character Commit SHAs

Git tags (such as `@v7` or `@v1`) are mutable pointers that can be force-pushed to a different commit if an upstream repository or maintainer token is compromised. Pinning `uses:` to a full 40-character commit SHA guarantees immutable execution, while adding a trailing `# vX` comment lets Dependabot track the semantic version and open PRs when new releases ship:

```yaml
# Format: owner/repo@<40-character-commit-sha> # <tag>
- uses: actions/checkout@<40-char-commit-sha> # v7
- uses: actions/setup-dotnet@<40-char-commit-sha> # v6
- uses: actions/upload-artifact@<40-char-commit-sha> # v7
- uses: NuGet/login@<40-char-commit-sha> # v1

```

#### Method A: Automated CLI Pinning (Recommended)

Tools like [`pinact`](https://github.com/suzuki-shunsuke/pinact) or [`ratchet`](https://github.com/sethvargo/ratchet) scan `.github/workflows/*.yml`, resolve every tag to its exact commit SHA via the GitHub API, and append the `# vX` version comment automatically:

```bash
# Using pinact (rewrites workflow files in-place and adds version comments)
pinact run

# Or using ratchet
ratchet pin .github/workflows/ci.yml .github/workflows/release.yml

```

#### Method B: Resolving SHAs Manually via `git ls-remote` or `gh`

When resolving SHAs manually, watch out for **annotated Git tags**: querying a tag directly without dereferencing (`^{}`) returns the *tag object* SHA rather than the underlying *commit* SHA, which causes GitHub Actions to fail at runtime with `Unable to resolve action`.

Run this shell snippet to print the exact dereferenced commit SHAs for all four actions:

```bash
for spec in \
  "actions/checkout v7" \
  "actions/setup-dotnet v6" \
  "actions/upload-artifact v7" \
  "NuGet/login v1"
do
  repo="${spec% *}"
  tag="${spec#* }"
  # Dereference annotated tags (^{}) first; fall back to lightweight tags
  sha=$(git ls-remote "https://github.com/${repo}.git" "refs/tags/${tag}^{}" | awk '{print $1}')
  if [ -z "$sha" ]; then
    sha=$(git ls-remote "https://github.com/${repo}.git" "refs/tags/${tag}" | awk '{print $1}')
  fi
  echo "${repo}@${sha} # ${tag}"
done

```

Alternatively, resolve via the GitHub CLI (`gh`), which dereferences annotated tags automatically when querying the commit endpoint:

```bash
gh api repos/NuGet/login/commits/v1 --jq '.sha'

```

#### Method C: GitHub Web Editor Autocomplete

In GitHub's browser editor (`.github/workflows/ci.yml` → **Edit**), hover over any `uses: owner/repo@vX` line or open the Marketplace sidebar for that action; GitHub displays a **Copy full commit SHA** button that inserts the verified hash directly.
