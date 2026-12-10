# question-nuget-trusted-publishing.md

Deeper research file — copy into Gemini AI for web research.

### Question

A .NET library repo (`github.com/sokol-44/XtermSharp.Net`, package IDs `XtermSharp.Net` and
`XtermSharp.Net.Avalonia`, MIT license, TFMs `net8.0;net10.0`) is being prepared for NuGet.org
publishing via GitHub Actions on tag push.

The release job must: `dotnet pack` (2 projects, symbols), validate package contents, and
publish both packages + snupkg, using NuGet Trusted Publishing (OIDC, no API key).

Generate a deep research answer covering, with exact official references:
1. Current NuGet.org Trusted Publishing (GitHub Actions OIDC) setup steps and requirements
   (repository/environment configuration, `permissions: id-token: write`, trusted publisher
   configuration on nuget.org).
2. Exact GitHub Actions workflow YAML for: checkout, setup-dotnet, restore/build/test,
   `dotnet pack -c Release -p:SymbolPackageFormat=snupkg`, `dotnet nuget verify`,
   `dotnet nuget push` of both packages and symbol packages, on `push: tags: ['v*']` and
   optional `workflow_dispatch`.
3. First-release flow: package validation (`EnablePackageValidation`,
   `PackageValidationBaselineVersion`, baseline packages), README/icon/XML doc requirements,
   license (`PackageLicenseExpression=MIT`), repository URLs, `PackageReadmeFile`, icons.
4. Alternatives and troubleshooting if Trusted Publishing is unavailable: PAT/API key storage,
   `dotnet nuget push --skip-duplicate`, trusted publishing caveats.
5. Versioning prerequisite: tags in `v<SemVer>` form consumed by MinVer/Nerdbank.GitVersioning.

### Answer

## 1. NuGet.org Trusted Publishing (GitHub Actions OIDC) Setup

NuGet.org Trusted Publishing eliminates long-lived API keys by exchanging a short-lived GitHub Actions OIDC token for a single-use, ~1-hour temporary NuGet API key via `NuGet/login@v1`.

### Step A: Configure the Policy on NuGet.org

1. Sign in to [NuGet.org](https://www.nuget.org/), open your account menu (top right), and select **Trusted Publishing** (`https://www.nuget.org/account/trustedpublishing`).
2. Click **Add a new trusted publisher** and configure the policy fields (matching is case-insensitive, except the NuGet profile username passed later in CI):
* **Policy Name:** Descriptive identifier (e.g., `XtermSharp-Net-GitHub-Release`).
* **Package Owner:** Your NuGet.org individual username or the NuGet.org Organization that owns the packages.
* **Repository Owner:** `sokol-44`
* **Repository:** `XtermSharp.Net`
* **Workflow File:** `release.yml` (filename only—do **not** include `.github/workflows/`).
* **Environment:** `nuget-release` (recommended; must match the `environment:` key on the GitHub Actions publish job, or leave blank if not using GitHub Environments).
* **Scopes & Package Glob Pattern (Critical for First Release):** Select **Push new packages and package versions** (not *Push only new package versions*) and set the glob pattern to `XtermSharp.Net*` (or add two explicit entries: `XtermSharp.Net` and `XtermSharp.Net.Avalonia`).



### Step B: Configure GitHub Repository & Environment

1. **GitHub Environment (Recommended):** In `github.com/sokol-44/XtermSharp.Net` → **Settings → Environments**, create `nuget-release`. Optionally add required reviewers or restrict deployment branches/tags to `v*` so untrusted workflows or forks cannot request OIDC tokens scoped to that environment.
2. **Repository Variable:** Under **Settings → Secrets and variables → Actions → Variables**, add `NUGET_USER` set to your **NuGet.org profile username** (not your email address and not an organization name).
3. **OIDC Job Permission:** Grant `id-token: write` and `contents: read` at the workflow or publish-job level so GitHub's OIDC provider issues a signed JWT.

**Official References:**

* [Trusted Publishing on nuget.org — Microsoft Learn](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)
* [New Trusted Publishing enhances security on NuGet.org — .NET Blog](https://devblogs.microsoft.com/dotnet/enhanced-security-is-here-with-the-new-trust-publishing-on-nuget-org/)
* [NuGet/login GitHub Action — GitHub](https://github.com/NuGet/login)

---

## 2. Production GitHub Actions Release Workflow

### Crucial Caveat on `dotnet nuget verify` and `.snupkg` Pushing

1. **`dotnet nuget verify` checks cryptographic signatures only:** Running `dotnet nuget verify` on an **unsigned** local `.nupkg` fails immediately with `NU3004: The package is not signed`. NuGet.org applies its *repository signature* after ingestion. Pre-push verification of unsigned packages relies on MSBuild Package Validation (`EnablePackageValidation=true`) during `dotnet pack` plus archive inspection. Use `dotnet nuget verify` before push only if you author-sign packages with `dotnet nuget sign`, or after downloading the published package from NuGet.org.
2. **Automatic co-located `.snupkg` upload:** When you run `dotnet nuget push ./artifacts/*.nupkg`, the NuGet CLI automatically detects matching `*.snupkg` files in the same directory and pushes them to the NuGet.org symbol server (`[https://www.nuget.org/api/v2/symbolpackage](https://www.nuget.org/api/v2/symbolpackage)`). Running a separate `dotnet nuget push ./artifacts/*.snupkg` afterward causes an HTTP `409 Conflict` unless `--skip-duplicate` is passed.

### `.github/workflows/release.yml`

```yaml
name: Release NuGet Packages

on:
  push:
    tags:
      - 'v*'
  workflow_dispatch:
    inputs:
      dry_run:
        description: 'Build, pack, and validate without pushing to NuGet.org'
        type: boolean
        default: true

permissions:
  contents: read

env:
  DOTNET_NOLOGO: true
  DOTNET_CLI_TELEMETRY_OPTOUT: true
  ARTIFACTS_DIR: ${{ github.workspace }}/artifacts

jobs:
  build-test-pack:
    name: Build, Test & Pack
    runs-on: ubuntu-latest

    steps:
      - name: Checkout repository (full history for Git versioning)
        uses: actions/checkout@v4
        with:
          fetch-depth: 0

      - name: Setup .NET SDKs (8.0 & 10.0)
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: |
            8.0.x
            10.0.x

      - name: Restore dependencies
        run: dotnet restore XtermSharp.Net.sln --locked-mode

      - name: Build solution (Release)
        run: >
          dotnet build XtermSharp.Net.sln
          -c Release
          --no-restore
          -p:ContinuousIntegrationBuild=true

      - name: Run unit tests
        run: >
          dotnet test XtermSharp.Net.sln
          -c Release
          --no-build
          --verbosity normal

      - name: Pack NuGet packages and snupkg symbols
        run: |
          mkdir -p "${{ env.ARTIFACTS_DIR }}"
          dotnet pack src/XtermSharp.Net/XtermSharp.Net.csproj \
            -c Release \
            --no-build \
            -p:ContinuousIntegrationBuild=true \
            -p:IncludeSymbols=true \
            -p:SymbolPackageFormat=snupkg \
            -o "${{ env.ARTIFACTS_DIR }}"
          dotnet pack src/XtermSharp.Net.Avalonia/XtermSharp.Net.Avalonia.csproj \
            -c Release \
            --no-build \
            -p:ContinuousIntegrationBuild=true \
            -p:IncludeSymbols=true \
            -p:SymbolPackageFormat=snupkg \
            -o "${{ env.ARTIFACTS_DIR }}"

      - name: Validate packed artifacts (.nupkg + .snupkg structure)
        shell: bash
        run: |
          set -euo pipefail
          shopt -s nullglob

          nupkgs=("${{ env.ARTIFACTS_DIR }}"/*.nupkg)
          snupkgs=("${{ env.ARTIFACTS_DIR }}"/*.snupkg)

          echo "Packed .nupkg files (${#nupkgs[@]}): ${nupkgs[*]}"
          echo "Packed .snupkg files (${#snupkgs[@]}): ${snupkgs[*]}"

          if [[ ${#nupkgs[@]} -ne 2 || ${#snupkgs[@]} -ne 2 ]]; then
            echo "::error::Expected exactly 2 .nupkg and 2 .snupkg files."
            exit 1
          fi

          for pkg in "${nupkgs[@]}"; do
            echo "=== Inspecting $(basename "$pkg") ==="
            unzip -l "$pkg"
            # Verify required metadata & multi-TFM assemblies exist inside the archive
            unzip -Z1 "$pkg" | grep -qE '^README\.md$'
            unzip -Z1 "$pkg" | grep -qE '^icon\.png$'
            unzip -Z1 "$pkg" | grep -qE '^lib/net8\.0/.*\.dll$'
            unzip -Z1 "$pkg" | grep -qE '^lib/net8\.0/.*\.xml$'
            unzip -Z1 "$pkg" | grep -qE '^lib/net10\.0/.*\.dll$'
            unzip -Z1 "$pkg" | grep -qE '^lib/net10\.0/.*\.xml$'
          done

          for spkg in "${snupkgs[@]}"; do
            echo "=== Inspecting $(basename "$spkg") ==="
            unzip -Z1 "$spkg" | grep -qE '\.pdb$'
          done

      - name: Upload packed artifacts
        uses: actions/upload-artifact@v4
        with:
          name: nuget-packages
          path: |
            artifacts/*.nupkg
            artifacts/*.snupkg
          if-no-files-found: error

  publish-nuget:
    name: Publish to NuGet.org
    needs: build-test-pack
    if: >
      github.event_name == 'push' ||
      (github.event_name == 'workflow_dispatch' && inputs.dry_run == false)
    runs-on: ubuntu-latest
    environment: nuget-release
    permissions:
      id-token: write
      contents: read

    steps:
      - name: Download packed artifacts
        uses: actions/download-artifact@v4
        with:
          name: nuget-packages
          path: ${{ env.ARTIFACTS_DIR }}

      - name: Setup .NET CLI for NuGet push
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '10.0.x'

      # Request temporary API key immediately before push (~1 hour lifetime, single-use OIDC token)
      - name: Exchange GitHub OIDC token for temporary NuGet API key
        id: nuget-login
        uses: NuGet/login@v1
        with:
          user: ${{ vars.NUGET_USER }}

      - name: Push .nupkg and co-located .snupkg to NuGet.org
        run: >
          dotnet nuget push "${{ env.ARTIFACTS_DIR }}/*.nupkg"
          --api-key "${{ steps.nuget-login.outputs.NUGET_API_KEY }}"
          --source https://api.nuget.org/v3/index.json
          --skip-duplicate

```

*Note: Remove `--locked-mode` from `dotnet restore` if your repository does not commit `packages.lock.json`.*

**Official References:**

* [dotnet nuget push command — Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-nuget-push)
* [dotnet nuget verify command — Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-nuget-verify)
* [NuGet Error NU3004 — Microsoft Learn](https://learn.microsoft.com/en-us/nuget/reference/errors-and-warnings/nu3004)
* [Symbol packages (.snupkg) — Microsoft Learn](https://learn.microsoft.com/en-us/nuget/create-packages/symbol-packages-snupkg)

---

## 3. First-Release Flow: Package Validation & Metadata Requirements

### Package Validation (`EnablePackageValidation` & Baseline Behavior)

MSBuild Package Validation runs three validators during `dotnet pack`:

1. **Compatible Framework Validator:** Verifies that code compiled against `net8.0` can run seamlessly against `net10.0` with no missing APIs or applicability holes. **Active on first release.**
2. **Compatible Runtime Validator:** Validates runtime-specific implementation assemblies against compile-time reference assemblies. **Active on first release.**
3. **Baseline Version Validator:** Compares the new package's public API surface and supported TFMs against a previously published baseline package.

**First-Release Trap:** Do **not** set `<PackageValidationBaselineVersion>` before your first version is published to NuGet.org. If `<PackageValidationBaselineVersion>` is populated when no matching version exists on NuGet.org, `dotnet pack` fails trying to download the baseline package.

* **Before first publish (`v0.1.0` / `v1.0.0`):** Enable `<EnablePackageValidation>true</EnablePackageValidation>` and leave `<PackageValidationBaselineVersion>` empty.
* **Immediately after first publish succeeds:** Set `<PackageValidationBaselineVersion>0.1.0</PackageValidationBaselineVersion>` (or `1.0.0`) so subsequent PRs and releases fail the build if they introduce accidental binary/API breaking changes or drop `net8.0`.

### NuGet.org Metadata, README, Icon, License, XML Docs & SourceLink

NuGet.org enforces strict structural rules during ingestion:

| Requirement | MSBuild Property / Item | NuGet.org Rules & Constraints |
| --- | --- | --- |
| **License** | `<PackageLicenseExpression>MIT</PackageLicenseExpression>` | Must be a valid SPDX identifier (`MIT`). Do not use deprecated `<PackageLicenseUrl>`. |
| **README** | `<PackageReadmeFile>README.md</PackageReadmeFile>` + `<None " Include="..." Pack="true" PackagePath/>` | Must be valid Markdown (`.md`) packed inside the `.nupkg`. External images in README render on NuGet.org only from allowlisted domains (e.g., `github.com`, `raw.githubusercontent.com`, `shields.io`). |
| **Icon** | `<PackageIcon>icon.png</PackageIcon>` + `<None " Include="..." Pack="true" PackagePath/>` | PNG or JPEG only; maximum file size **1 MB**; recommended resolution **128×128 px**. `<PackageIconUrl>` is deprecated. |
| **XML Docs** | `<GenerateDocumentationFile>true</GenerateDocumentationFile>` | Generates `<AssemblyName>.xml` per TFM (`lib/net8.0/`, `lib/net10.0/`) for IntelliSense and analyzers; combine with `<NoWarn>$(NoWarn);CS1591</NoWarn>` initially if undocumented public members would otherwise flood warnings. |
| **Repository & SourceLink** | `<RepositoryUrl>[https://github.com/sokol-44/XtermSharp.Net](https://github.com/sokol-44/XtermSharp.Net)</RepositoryUrl>`, `<RepositoryType>git</RepositoryType>`, `<PublishRepositoryUrl>true</PublishRepositoryUrl>`, `<EmbedUntrackedSources>true</EmbedUntrackedSources>` | .NET 8+ SDK includes SourceLink (`Microsoft.SourceLink.GitHub`) out of the box when `PublishRepositoryUrl=true` and `ContinuousIntegrationBuild=true`, embedding exact commit SHAs into `.snupkg` PDBs for step-into debugging. |

### Shared `Directory.Build.props` Template

```xml
<Project>
  <PropertyGroup>
    <Authors>Michał Sokołowski</Authors>
    <Copyright>Copyright (c) 2026 Michał Sokołowski</Copyright>
    <PackageLicenseExpression>MIT</PackageLicenseExpression>
    <PackageProjectUrl>https://github.com/sokol-44/XtermSharp.Net</PackageProjectUrl>
    <RepositoryUrl>https://github.com/sokol-44/XtermSharp.Net</RepositoryUrl>
    <RepositoryType>git</RepositoryType>
    <PublishRepositoryUrl>true</PublishRepositoryUrl>
    <EmbedUntrackedSources>true</EmbedUntrackedSources>

    <!-- Package Content & Documentation -->
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <PackageIcon>icon.png</PackageIcon>
    <PackageReadmeFile>README.md</PackageReadmeFile>

    <!-- Package Validation (set PackageValidationBaselineVersion AFTER first release) -->
    <EnablePackageValidation>true</EnablePackageValidation>
    <!-- <PackageValidationBaselineVersion>1.0.0</PackageValidationBaselineVersion> -->

    <!-- Deterministic CI builds -->
    <Deterministic>true</Deterministic>
  </PropertyGroup>

  <PropertyGroup Condition="'$(GITHUB_ACTIONS)' == 'true'">
    <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>
  </PropertyGroup>

  <ItemGroup>
    <None Include="$(MSBuildThisFileDirectory)assets/icon.png" Pack="true" PackagePath="\" Visible="false" />
    <None Include="$(MSBuildThisFileDirectory)README.md" Pack="true" PackagePath="\" />
  </ItemGroup>
</Project>

```

*(Override `<PackageReadmeFile>` inside `XtermSharp.Net.Avalonia.csproj` if you want a package-specific README for the Avalonia integration package.)*

**Official References:**

* [.NET Package Validation Overview — Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/fundamentals/apicompat/package-validation/overview)
* [Baseline Package Validator — Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/fundamentals/apicompat/package-validation/baseline-version-validator)
* [Package authoring best practices — Microsoft Learn](https://learn.microsoft.com/en-us/nuget/create-packages/package-authoring-best-practices)
* [NuGet pack and restore as MSBuild targets (`PackageIcon`, `PackageReadmeFile`) — Microsoft Learn](https://learn.microsoft.com/en-us/nuget/reference/msbuild-targets)
* [Package readme on NuGet.org — Microsoft Learn](https://learn.microsoft.com/en-us/nuget/nuget-org/package-readme-on-nuget-org)

---

## 4. Alternatives, Idempotency & Trusted Publishing Caveats

### Fallback: Classic API Key Storage (If Trusted Publishing Cannot Be Used)

If publishing from a self-hosted runner without OIDC or a custom NuGet feed that lacks OIDC support:

1. Generate a scoped API key on [NuGet.org → Account → API Keys](https://www.nuget.org/account/apikeys) with **Push new packages and package versions** (for first release) or **Push only new package versions**, scoped via glob pattern `XtermSharp.Net*` and a short expiration (e.g., 90–180 days).
2. Store it in GitHub Environment `nuget-release` secrets as `NUGET_API_KEY`.
3. Replace the `NuGet/login@v1` step with `--api-key "${{ secrets.NUGET_API_KEY }}"`.

### Idempotent Retries (`--skip-duplicate`)

Always pass `--skip-duplicate` to `dotnet nuget push`. If `XtermSharp.Net` succeeds and `XtermSharp.Net.Avalonia` fails due to a transient NuGet.org 503 error, re-running the failed job skips the already-published `XtermSharp.Net` version (HTTP `409 Conflict` is treated as non-fatal) and publishes `XtermSharp.Net.Avalonia`.

### NuGet.org Trusted Publishing Caveats & Troubleshooting

* **7-Day Pending Activation on Private Repositories:** If `XtermSharp.Net` is private during initial setup, NuGet.org activates the policy for a **7-day bootstrap window**. You must complete a successful `NuGet/login@v1` exchange within 7 days so NuGet.org captures the immutable GitHub repository and owner IDs (resurrection protection); otherwise the policy expires and must be re-activated in the NuGet.org UI.
* **Wrong `user` Input in `NuGet/login@v1`:** Passing your email address or a NuGet Organization name fails token exchange. `user` must be the individual **NuGet.org profile username** of an active owner/collaborator on the package.
* **Organization Membership Changes:** If a policy is owned by a NuGet.org Organization and the user who created the policy leaves or is removed from that organization, the policy automatically becomes inactive until membership is restored.
* **1-Hour Key Expiration & Single-Use OIDC Token:** Each GitHub OIDC token can only be exchanged **once**, and the resulting temporary API key expires in **~60 minutes**. Always place `NuGet/login@v1` in the same job immediately before `dotnet nuget push`—never in an earlier build job.
* **Workflow Filename & Environment Mismatch:** `Workflow File` in NuGet.org must match the exact YAML filename (`release.yml`), and `Environment` must match the job's `environment:` claim (`nuget-release` vs blank). Any mismatch causes NuGet's `/api/v2/token` endpoint to reject the JWT claims.
* **Reserved Package ID Prefix:** Before first publish, verify on NuGet.org that neither `XtermSharp` nor `XtermSharp.Net` collides with an existing reserved prefix owned by another account, which will reject new package pushes even with valid OIDC credentials.

**Official References:**

* [Trusted Publishing Policy Ownership & Activation — Microsoft Learn](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing#policy-ownership)
* [NuGet Package ID Prefix Reservation — Microsoft Learn](https://learn.microsoft.com/en-us/nuget/nuget-org/id-prefix-reservation)

---

## 5. Versioning Prerequisite: Consuming `v<SemVer>` Tags

Both MinVer and Nerdbank.GitVersioning require `fetch-depth: 0` in `actions/checkout@v4` so full Git tag history and commit heights are available during `dotnet pack`.

### Option A: MinVer (Tag-First — Recommended for `v<SemVer>` Workflows)

MinVer computes assembly and NuGet package versions directly from Git tags. By default, MinVer only recognizes unprefixed tags (`1.0.0`), so you **must** configure `MinVerTagPrefix` to `v`:

```xml
<!-- In Directory.Build.props -->
<PropertyGroup>
  <MinVerTagPrefix>v</MinVerTagPrefix>
  <MinVerDefaultPreReleaseIdentifiers>preview.0</MinVerDefaultPreReleaseIdentifiers>
</PropertyGroup>

<ItemGroup>
  <PackageReference Include="MinVer" Version="6.0.0" PrivateAssets="all" />
</ItemGroup>

```

* **Tagging behavior:** Pushing `v1.0.0` produces package version `1.0.0` (both `XtermSharp.Net.1.0.0.nupkg` and `XtermSharp.Net.Avalonia.1.0.0.nupkg`). Pushing `v1.1.0-rc.1` produces `1.1.0-rc.1`. Untagged commits after `v1.0.0` automatically receive height-incremented prerelease versions (`1.0.1-preview.0.3`).

### Option B: Nerdbank.GitVersioning (Config-First via `version.json`)

Nerdbank.GitVersioning (NBGV) derives versions from a committed `version.json` file and Git commit height rather than reading the version number from the Git tag itself. When triggered by `v*` tags, configure `publicReleaseRefSpec` in `version.json` so tag builds drop the `-g<commitId>` suffix and produce clean SemVer release packages:

```json
{
  "$schema": "https://raw.githubusercontent.com/dotnet/Nerdbank.GitVersioning/main/src/NerdBank.GitVersioning/version.schema.json",
  "version": "1.0",
  "publicReleaseRefSpec": [
    "^refs/heads/main$",
    "^refs/tags/v\\d+\\.\\d+\\.\\d+(?:-.+)?$"
  ],
  "nuGetPackageVersion": {
    "semVer": 2.0
  }
}

```

* **Tagging behavior:** Use `nbgv tag` (which creates `v1.0.<height>`) or ensure the version in `version.json` matches the `v<SemVer>` tag pushed to trigger the workflow.

**Official References:**

* [MinVer Documentation (`MinVerTagPrefix`) — GitHub](https://github.com/adamralph/minver)
* [Nerdbank.GitVersioning Documentation (`version.json`) — GitHub](https://github.com/dotnet/Nerdbank.GitVersioning)

---

### Question

Extend the GitHub Actions release workflow to create a GitHub Release with auto-generated release notes and attach the .nupkg and .snupkg artifacts.

### Answer

Adding a `github-release` job gated on `needs: [build-test-pack, publish-nuget]` and `startsWith(github.ref, 'refs/tags/v')` ensures the GitHub Release is published—with auto-generated notes and attached `.nupkg`/`.snupkg` binaries—only after NuGet.org ingestion succeeds, while skipping release creation on manual branch `workflow_dispatch` runs.

Using GitHub's preinstalled `gh` CLI (`gh release create`) keeps `contents: write` scoped strictly to the final job without introducing third-party action dependencies.

### Extended `.github/workflows/release.yml`

```yaml
name: Release NuGet Packages

on:
  push:
    tags:
      - 'v*'
  workflow_dispatch:
    inputs:
      dry_run:
        description: 'Build, pack, and validate without pushing to NuGet.org'
        type: boolean
        default: true

permissions:
  contents: read

env:
  DOTNET_NOLOGO: true
  DOTNET_CLI_TELEMETRY_OPTOUT: true
  ARTIFACTS_DIR: ${{ github.workspace }}/artifacts

jobs:
  build-test-pack:
    name: Build, Test & Pack
    runs-on: ubuntu-latest

    steps:
      - name: Checkout repository (full history for Git versioning)
        uses: actions/checkout@v4
        with:
          fetch-depth: 0

      - name: Setup .NET SDKs (8.0 & 10.0)
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: |
            8.0.x
            10.0.x

      - name: Restore dependencies
        run: dotnet restore XtermSharp.Net.sln --locked-mode

      - name: Build solution (Release)
        run: >
          dotnet build XtermSharp.Net.sln
          -c Release
          --no-restore
          -p:ContinuousIntegrationBuild=true

      - name: Run unit tests
        run: >
          dotnet test XtermSharp.Net.sln
          -c Release
          --no-build
          --verbosity normal

      - name: Pack NuGet packages and snupkg symbols
        run: |
          mkdir -p "${{ env.ARTIFACTS_DIR }}"
          dotnet pack src/XtermSharp.Net/XtermSharp.Net.csproj \
            -c Release \
            --no-build \
            -p:ContinuousIntegrationBuild=true \
            -p:IncludeSymbols=true \
            -p:SymbolPackageFormat=snupkg \
            -o "${{ env.ARTIFACTS_DIR }}"
          dotnet pack src/XtermSharp.Net.Avalonia/XtermSharp.Net.Avalonia.csproj \
            -c Release \
            --no-build \
            -p:ContinuousIntegrationBuild=true \
            -p:IncludeSymbols=true \
            -p:SymbolPackageFormat=snupkg \
            -o "${{ env.ARTIFACTS_DIR }}"

      - name: Validate packed artifacts (.nupkg + .snupkg structure)
        shell: bash
        run: |
          set -euo pipefail
          shopt -s nullglob

          nupkgs=("${{ env.ARTIFACTS_DIR }}"/*.nupkg)
          snupkgs=("${{ env.ARTIFACTS_DIR }}"/*.snupkg)

          if [[ ${#nupkgs[@]} -ne 2 || ${#snupkgs[@]} -ne 2 ]]; then
            echo "::error::Expected exactly 2 .nupkg and 2 .snupkg files."
            exit 1
          fi

          for pkg in "${nupkgs[@]}"; do
            unzip -Z1 "$pkg" | grep -qE '^README\.md$'
            unzip -Z1 "$pkg" | grep -qE '^icon\.png$'
            unzip -Z1 "$pkg" | grep -qE '^lib/net8\.0/.*\.dll$'
            unzip -Z1 "$pkg" | grep -qE '^lib/net8\.0/.*\.xml$'
            unzip -Z1 "$pkg" | grep -qE '^lib/net10\.0/.*\.dll$'
            unzip -Z1 "$pkg" | grep -qE '^lib/net10\.0/.*\.xml$'
          done

          for spkg in "${snupkgs[@]}"; do
            unzip -Z1 "$spkg" | grep -qE '\.pdb$'
          done

      - name: Upload packed artifacts
        uses: actions/upload-artifact@v4
        with:
          name: nuget-packages
          path: |
            artifacts/*.nupkg
            artifacts/*.snupkg
          if-no-files-found: error

  publish-nuget:
    name: Publish to NuGet.org
    needs: build-test-pack
    if: >
      github.event_name == 'push' ||
      (github.event_name == 'workflow_dispatch' && inputs.dry_run == false)
    runs-on: ubuntu-latest
    environment: nuget-release
    permissions:
      id-token: write
      contents: read

    steps:
      - name: Download packed artifacts
        uses: actions/download-artifact@v4
        with:
          name: nuget-packages
          path: ${{ env.ARTIFACTS_DIR }}

      - name: Setup .NET CLI for NuGet push
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '10.0.x'

      - name: Exchange GitHub OIDC token for temporary NuGet API key
        id: nuget-login
        uses: NuGet/login@v1
        with:
          user: ${{ vars.NUGET_USER }}

      - name: Push .nupkg and co-located .snupkg to NuGet.org
        run: >
          dotnet nuget push "${{ env.ARTIFACTS_DIR }}/*.nupkg"
          --api-key "${{ steps.nuget-login.outputs.NUGET_API_KEY }}"
          --source https://api.nuget.org/v3/index.json
          --skip-duplicate

  github-release:
    name: Create GitHub Release
    needs: [build-test-pack, publish-nuget]
    if: startsWith(github.ref, 'refs/tags/v')
    runs-on: ubuntu-latest
    permissions:
      contents: write

    steps:
      - name: Download packed artifacts
        uses: actions/download-artifact@v4
        with:
          name: nuget-packages
          path: ${{ env.ARTIFACTS_DIR }}

      - name: Create GitHub Release and attach artifacts
        env:
          GH_TOKEN: ${{ github.token }}
        run: |
          set -euo pipefail
          PRERELEASE_FLAG=""
          if [[ "${GITHUB_REF_NAME}" == *-* ]]; then
            PRERELEASE_FLAG="--prerelease"
          fi

          gh release create "${GITHUB_REF_NAME}" \
            "${{ env.ARTIFACTS_DIR }}"/*.nupkg \
            "${{ env.ARTIFACTS_DIR }}"/*.snupkg \
            --title "${GITHUB_REF_NAME}" \
            --generate-notes \
            --verify-tag \
            ${PRERELEASE_FLAG}

```

### Key Behaviors Added

* **Automatic Pre-Release Detection:** Tags containing a SemVer pre-release suffix (such as `v1.0.0-preview.1` or `v1.0.0-rc.1`) automatically pass `--prerelease` to `gh release create`, keeping stable tags (`v1.0.0`) marked as **Latest**.
* **Tag Verification (`--verify-tag`):** Prevents `gh` from creating a lightweight tag if the workflow was misconfigured, ensuring releases bind strictly to the pushed Git tag.
* **Structured Auto-Generated Notes (`.github/release.yml`):** Optionally commit a `.github/release.yml` file to group `--generate-notes` output by PR labels (for example, `breaking-change`, `enhancement`, `bug`) and filter out dependency bump noise.

---

### Question

Generate a .github/release.yml configuration file to categorize GitHub auto-generated release notes into Breaking Changes, Features, Bug Fixes, and Documentation while excluding dependency-bump PRs.

### Answer

Commit this configuration to `.github/release.yml` on your default branch so `gh release create --generate-notes` automatically categorizes merged pull requests and filters out dependency bumps.

```yaml
changelog:
  exclude:
    labels:
      - dependencies
      - skip-changelog
      - ignore-for-release
    authors:
      - dependabot
      - dependabot[bot]
      - renovate
      - renovate[bot]

  categories:
    - title: Breaking Changes
      labels:
        - breaking-change
        - breaking

    - title: Features
      labels:
        - enhancement
        - feature

    - title: Bug Fixes
      labels:
        - bug
        - fix

    - title: Documentation
      labels:
        - documentation
        - docs

    - title: Other Changes
      labels:
        - "*"

```

### Configuration Mechanics

* **Top-to-bottom precedence:** GitHub evaluates categories in order and places each PR into the first matching section. Placing **Breaking Changes** first ensures a PR labeled with both `breaking-change` and `enhancement` appears under **Breaking Changes** rather than **Features**.
* **Dual dependency filtering:** Combining `exclude.labels` (`dependencies`) with `exclude.authors` (`dependabot`, `renovate`) suppresses dependency update PRs even if a bot configuration omits labels.
* **Catch-all bucket (`"*"`):** Retaining **Other Changes** with `labels: ["*"]` prevents unlabeled PRs from being silently dropped from release notes. Remove that block if you only want explicitly labeled PRs listed.
* **Default-branch resolution:** GitHub reads `.github/release.yml` from the repository's default branch (`main`), not from the tagged commit, allowing you to adjust category mappings retroactively before re-generating release notes.
