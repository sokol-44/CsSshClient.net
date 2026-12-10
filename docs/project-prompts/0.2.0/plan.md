## Overview
Extract the vendored terminal emulation engine and Skia/Avalonia terminal control from `CsSshClient.net` (`0.1.41`) into a standalone MIT-licensed repository (`github.com/sokol-44/XtermSharp.Net`), publishing two multi-targeted (`net8.0;net10.0`) NuGet packages (`XtermSharp.Net` and `XtermSharp.Net.Avalonia`) while preserving genuine Git lineage from `migueldeicaza/XtermSharp` plus local vendor fixes via `git-filter-repo` `2.47.0`. Once `XtermSharp.Net` `0.2.0` is validated and published to NuGet.org, `CsSshClient.net` replaces `src/CsSshClient.Terminal` with pinned `PackageReference`s and ships `v0.2.0`.

## Architecture Decisions
- **Two-Package Separation (`XtermSharp.Net` vs. `XtermSharp.Net.Avalonia`):** `XtermSharp.Net` has zero UI dependencies (`IsTrimmable=true`, `IsAotCompatible=true`, `NStack.Core 0.12.0` audited in R6), enabling headless SSH/PTY/CLI hosts. `XtermSharp.Net.Avalonia` references `XtermSharp.Net`, `Avalonia 12.1.6`, and `Avalonia.Skia 12.1.6` (never `Avalonia.Desktop` or `Avalonia.Themes.Fluent`), exposing `TerminalControl`, `TerminalBridge`, `KeyMapper`, and embedded fonts.
- **Transport Decoupling:** `TerminalBridge` depends on library-defined contracts (`ITerminalTransport`, `ITerminalOutputSink`) instead of `CsSshClient.Core`; `CsSshClient.net` implements thin adapter wrappers.
- **Public API Boundary & Baseline Enforcement:** `Terminal`, `TerminalOptions`, `ITerminalDelegate`/`TerminalDelegate`, read-only buffer projections (`ITerminalBuffer`, `IBufferLine`, `BufferCell`), `SearchService`, and `SelectionService` are `public`; parser/ring-buffer internals (`EscapeSequenceParser`, `InputHandler`, `BufferSet`, `CircularList<T>`) are `internal` (with `InternalsVisibleTo("XtermSharp.Net.Avalonia")` guarded by `InternalAPI.*.txt` and public API guarded by `Microsoft.CodeAnalysis.PublicApiAnalyzers` + `EnablePackageValidation`).
- **True Git Lineage Splice:** Use `git-filter-repo` `2.47.0` (`python -m git_filter_repo`) with `git replace --graft` + `--replace-refs delete-no-add` after resolving the 7-file vendor provenance check (`Find-XtermSharpOrigin.ps1`), maintaining a clean, linear commit history with no `refs/replace/*` or `legacy/` artifacts.
- **Independent Versioning & Pinned Consumption:** `XtermSharp.Net` versions independently via MinVer (`v0.2.0-alpha.1` -> `v0.2.0`); `CsSshClient.net` pins `[0.2.0]` via Central Package Management (`Directory.Packages.props`) with a guarded local-feed override for local iteration before tagging parent `v0.2.0`.
- **xUnit v3 Version Lock:** Pin `xunit.v3` strictly to `3.2.2` across test projects to avoid `MissingMethodException` in `Avalonia.Headless.XUnit` `12.1.6`, using `UseHeadlessDrawing = false` for Skia pixel assertions.

## Companion Knowledge & Script References (in `docs/project-prompts/0.2.0/`)
Locate exact scripts and configuration templates via heading/keyword search (never fixed line numbers):
| Companion `.md` File (in generated folder) | Detailed Knowledge, Ready-Made Scripts & Config Snippets | How to Locate via Search (Headings / Keywords) |
| :--- | :--- | :--- |
| `research-vendor-provenance.md` | Forensic analysis of the 7 divergent blobs at `14f33d3` vs. `1bed529c`, 4 provenance scenarios (exact match, mixed-commit, CRLF/BOM drift, intentional local edits), GitHub Git Trees API verification, and self-contained PowerShell script `Find-XtermSharpOrigin.ps1` (supports `-ReuseMirror`, `MOVED_EXACT`/`MOVED_NORM` path detection). | Search headings `#### 1. Searching migueldeicaza/XtermSharp`, `##### Forensic Outcome Matrix`, `#### 3. Implications for the Planned git-filter-repo History Splice`, or string `Find-XtermSharpOrigin.ps1`. |
| `research-git-filter-repo-splice.md` | Exact `python -m git_filter_repo` (`2.47.0`) commands for upstream (`XtermSharp/` -> `src/XtermSharp.Net/`), non-chaining `--path-rename` / `--filename-callback` rules across `LightSshClient` and `CsSshClient` paths, `git replace --graft` + `--replace-refs delete-no-add` bake, quote-free `--blob-callback` CRLF healing, `Upstream-Lineage.md` template, and complete idempotent scripts `build-xtermsharp-repo.sh` and `Build-XtermSharpRepo.ps1` (with `Invoke-Native` stderr wrapper and `Remove-DirectoryForce` read-only pack cleanup). | Search headings `#### 1. Filtering the Upstream Clone`, `#### 2. Filtering the Local Clone`, `##### Blob-Callback Fix for CRLF Mismatch`, or filenames `build-xtermsharp-repo.sh` and `Build-XtermSharpRepo.ps1`. |
| `research-github-actions-ci-cd.md` | 1D OS matrix `.github/workflows/ci.yml` (`ubuntu-latest`/`windows-latest`/`macos-latest`, SDK `10.0.404` + `8.0.x`, Linux-gated `dotnet format --verify-no-changes`), repository rulesets (`Protect main`, `Protect release tags` on `refs/tags/v*`), least-privilege `permissions: {}` + `persist-credentials: false`, `.github/dependabot.yml` config, and SHA-pinning commands (`pinact`, `ratchet`, `git ls-remote` `^{}` tag dereferencing). | Search headings `##### 1. Recommended Minimal CI Workflow`, `##### 3. Branch Protection, Rulesets`, `##### 1. .github/dependabot.yml Configuration`, or `##### 2. How to Pin Actions to Full 40-Character Commit SHAs`. |
| `research-nuget-trusted-publishing.md` | NuGet.org Trusted Publishing (OIDC via `NuGet/login@v1` + `vars.NUGET_USER` + environment `nuget-release` + first-publish glob `XtermSharp.Net*`), full `.github/workflows/release.yml` (pack, artifact zip/PDB verification, `dotnet nuget push --skip-duplicate`, and `github-release` job using `gh release create --verify-tag`), `.github/release.yml` note-categorization config, first-release `EnablePackageValidation` / `PackageValidationBaselineVersion` rules, shared `Directory.Build.props` template, and MinVer vs. NBGV (`version.json`) reference. | Search headings `#### 1. NuGet.org Trusted Publishing`, `##### Extended .github/workflows/release.yml`, `#### 3. First-Release Flow`, or `Generate a .github/release.yml`. |
| `research-versioning-and-package-metadata.md` | Pre-release lifecycle (`0.1.0-alpha.N` -> `beta.N` -> `rc.N` -> `0.2.0`), independent library vs. parent (`0.2.0`) version mapping matrix, parent `Directory.Packages.props` Central Package Management exact bracket pins (`[0.2.0]`), and differentiated `.csproj` metadata templates for `XtermSharp.Net` (`IsTrimmable=true`, `IsAotCompatible=true`) and `XtermSharp.Net.Avalonia`. | Search headings `##### Pre-Release Promotion Lifecycle`, `#### 2. Mapping Library Releases to Parent App Versions`, `#### 4. NuGet Package Metadata`, or `##### Reference .csproj Configurations`. |
| `research-public-api-and-semver.md` | Public vs. `internal` visibility table (`Terminal`, `TerminalOptions`, `ITerminalDelegate`, `ITerminalBuffer`/`IBufferLine`/`BufferCell`, `SearchService`, `SelectionService` vs. `internal` `EscapeSequenceParser`/`InputHandler`/`BufferSet`/`CircularList<T>`), reflow/search/selection/options contracts, SemVer `0.2.0` -> `1.0.0` rules, and `Microsoft.CodeAnalysis.PublicApiAnalyzers` (`PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt`, `RS0016`/`RS0017`/`RS0026`/`RS0036`) setup. | Search headings `##### Architectural Summary & Visibility Boundary`, `###### Reflow, Search, Selection, and TerminalOptions`, and `###### Enforcing API Baselines with Microsoft.CodeAnalysis.PublicApiAnalyzers`. |
| `research-conformance-and-testing.md` | Three-tier conformance strategy (Tier 1 deterministic PR `dotnet test` with 76 xterm.js fixtures + vttest + DoS bounds + fuzz seeds; Tier 2 nightly `@xterm/headless` differential oracle + `known-divergences.json`), full repo directory tree, `Directory.Packages.props` test pins, and critical `xunit.v3` `3.2.2` version lock required by `Avalonia.Headless.XUnit` `12.1.6` (avoiding `MissingMethodException` on xUnit 4.x). | Search headings `#### 1. Recommended CI Conformance Strategy`, `#### 2. Project Layout & Test Wiring`, and `##### Critical xunit.v3 + Avalonia 12.1.6 Wiring Details`. |
| `research-deepwiki-and-wiki-json.md` | Public DeepWiki indexing conditions, public (`https://mcp.deepwiki.com/mcp`) vs. authenticated (`https://mcp.devin.ai/mcp`) MCP tool matrix (`read_wiki_structure`, `read_wiki_contents`, `ask_wiki_question`, `generate_wiki`), no-auth status endpoint (`api.devin.ai/ada/public_repo_indexing_status`), weekly badge trigger, optimal `README.md` outline, MCP validation/lineage queries, and complete 9-page `.devin/wiki.json` configuration. | Search headings `##### 1. Conditions for DeepWiki to Index`, `##### 2. Triggering Wiki Generation & Refresh`, `##### 3. Optimal README Structure`, `##### 4. Validating the Wiki`, or `Generate a complete .devin/wiki.json`. |

## Task List

### Phase 1: Research Gate & Verifiable Git History Splice
- [x] Task 1: Execute R1 vendor provenance forensics (`Find-XtermSharpOrigin.ps1`) and record R1–R7 decisions in `research.md`
- [x] Task 2: Run `git-filter-repo` history splice (`Build-XtermSharpRepo.ps1` / `build-xtermsharp-repo.sh`) and verify lineage & `git fsck`

### Checkpoint: Phase 1 (Research & History Import)
- [x] `research.md` records verified upstream SHA and R1–R7 resolutions; spliced repo passes `git fsck --full`, identity audit, and `git log --follow` checks.

### Phase 2: Repository Skeleton, Build Infrastructure & Root Governance
- [x] Task 3: Create solution skeleton (`global.json`, `XtermSharp.Net.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.gitattributes`)
- [x] Task 4: Add root OSS governance, licensing, attribution, and DeepWiki configuration (`LICENSE`, `NOTICE`, `CHANGELOG.md`, `README.md`, `.devin/wiki.json`)

### Checkpoint: Phase 2 (Skeleton & Governance)
- [x] `dotnet restore` succeeds and solution structure, root legal/attribution files, and `.devin/wiki.json` validate cleanly.

### Phase 3: Vertical Slice 1 — Headless `XtermSharp.Net` Engine & Conformance Suite
- [x] Task 5: Restructure engine files into `src/XtermSharp.Net/` and enforce public/internal API boundaries + XML docs
- [x] Task 6: Port xterm.js (76 fixtures, change "short circuit test to 'skipped'), vttest, DoS/bounds, and fuzz-corpus regression tests into `tests/XtermSharp.Net.Tests/` (DECCOLM/wide-char/REP regressions deferred to library 0.2.0+)
- [x] Task 7: Port SharpFuzz terminal fuzzing target into `tools/XtermSharp.Net.Fuzz/` and verify `XtermSharp.Net` Release pack (resize/reflow exercise deferred with a tracked reproducer)

### Checkpoint: Phase 3 (Headless Engine Vertical Slice)
- [x] `XtermSharp.Net` builds with 0 warnings on `net8.0;net10.0`, all conformance/fuzz-seed tests pass, and `dotnet pack` produces valid `.nupkg` + `.snupkg`.

### Phase 4: Vertical Slice 2 — `XtermSharp.Net.Avalonia` UI Control, Headless Render Tests & Demo
- [x] Task 8: Extract and decouple `TerminalControl`, `TerminalBridge`, `KeyMapper`, and font assets into `src/XtermSharp.Net.Avalonia/`
- [x] Task 9: Port Avalonia Skia headless render tests (`tests/XtermSharp.Net.Avalonia.Tests/`) and create minimal demo sample (`samples/`)

### Checkpoint: Phase 4 (Avalonia Package Vertical Slice)
- [x] Both `XtermSharp.Net` and `XtermSharp.Net.Avalonia` build with 0 warnings across `net8.0;net10.0`, Skia pixel tests pass, and `dotnet pack` emits all 4 artifacts.

### Phase 5: Documentation, GitHub Actions CI/CD, NuGet Trusted Publishing & DeepWiki
- [x] Task 10: Migrate and adapt library documentation (`docs/terminal-compatibility.md`, `docs/architecture.md`, `docs/history-import.md`, `docs/vttest.md`)
- [x] Task 11: Configure GitHub Actions (`ci.yml`, `release.yml`, `fuzz-nightly.yml`, `dependabot.yml`), rulesets, NuGet Trusted Publishing, and publish `v0.2.0` (published 2026-12-10; post-release API baseline `f423c74` pushed/tagged `v0.2.1` in nested repo per user; ruleset/CI confirmation human-owned residual)
- [ ] Task 12 (DEFERRED): Trigger and verify DeepWiki indexing for `github.com/sokol-44/XtermSharp.Net` (indexing completed; content mismatch; wait for weekly autoupdate/re-index, then re-verify)

### Checkpoint: Phase 5 (Published Library & Documentation)
- [ ] Deferred residuals: DeepWiki content re-index/re-verify (Task 12, deferred) and maintainer-supplied vttest results (`src/XtermSharp.Net/docs/vttest.md`, deferred). Packages `0.2.0` published; CI/CD/Trusted Publishing working (user-confirmed); nested repo baseline pushed/tagged `v0.2.1` (user-confirmed).

### Phase 6: Parent Repo (`CsSshClient.net`) Migration to NuGet `0.2.0` & Release `v0.2.0`
- [x] Task 13: Wire `XtermSharp.Net.Avalonia` `[0.2.0]` (plus local-feed override) and transport adapters into `CsSshClient.net`
- [x] Task 14: Remove `src/CsSshClient.Terminal` and `tests/CsSshClient.Terminal.Tests`, update `CsSshClient.slnx` and fuzz/test scripts
- [x] Task 15: Update parent documentation (`AGENTS.md`, `README.md`, `docs/*`, `.opencode/instructions/*`), run full verification, and tag `v0.2.0`

### Checkpoint: Phase 6 (Complete)
- [x] Parent migration complete: `CsSshClient.net` uses `XtermSharp.Net.Avalonia` `0.2.0`, vendored Terminal removed, Release build+tests green (452), docs updated, `v0.2.0` tagged.

## Risks and Mitigations
| Risk | Impact | Mitigation |
|------|--------|------------|
| **R1 Vendor provenance mismatch (7 divergent files at `14f33d3`)** | High | Run `Find-XtermSharpOrigin.ps1` before any history rewrite; apply the matching Forensic Outcome Matrix path (exact match, 2-parent merge, CRLF normalization, or 7-file delta commit) and record in `research.md`. |
| **`git-filter-repo` non-fresh clone refusal, Windows CRLF drift, or unbaked `git replace`** | High | Use `Build-XtermSharpRepo.ps1` / `build-xtermsharp-repo.sh` on fresh clones, normalize CRLF via quote-free `--blob-callback`, verify zero `refs/replace/*` after `--replace-refs delete-no-add`, and audit author emails. |
| **`Avalonia.Headless.XUnit` `12.1.6` crash on `xunit.v3` `4.x`** | High | Pin `xunit.v3` strictly to `3.2.2` in `Directory.Packages.props` and configure `UseHeadlessDrawing = false`. |
| **NuGet Trusted Publishing first-release scope mismatch** | Med | Configure NuGet.org policy with *Push new packages and package versions* (`XtermSharp.Net*`), exact filename `release.yml`, environment `nuget-release`, and validate with `v0.2.0-alpha.1` dry-run/pre-release before `v0.2.0`. |
| **PackageValidation baseline failure on initial `0.2.0` pack** | Med | Leave `<PackageValidationBaselineVersion>` empty until `v0.2.0` is published on NuGet.org; populate `0.2.0` immediately afterward. |
| **Parent minor bump (`0.2.0`) breaking historical `0.1.x` convention** | Low | Explicitly user-approved; document rationale in `CsSshClient.net` `docs/changelog.md`. |

## Open Questions
- None blocking execution; any minor implementation detail encountered during tasks resolves via the recommended action recorded in `docs/project-prompts/0.2.0/research.md` and the companion research files.
