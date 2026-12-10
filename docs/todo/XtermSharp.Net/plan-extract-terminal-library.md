# Plan: Extract Terminal emulation to a separate library

Source of the meta-plan below: `docs/make_plan_for_plan.md` template + agent findings F1-F13.

## Meta-plan (prompt draft for `docs/project-prompts/0.2.0-extract-terminal-library.md`)

`@planning-and-task-breakdown
For ver 0.2.0.
Idea: extract CsSshClient.net terminal emulation into standalone MIT library repo
github.com/sokol-44/XtermSharp.Net, 2 NuGet packages (XtermSharp.Net: Avalonia-free engine;
XtermSharp.Net.Avalonia: Skia control+bridge+keymapper+font catalog), TFM net8.0;net10.0,
true git lineage imported from migueldeicaza/XtermSharp + our vendor-fix commits via
git-filter-repo 2.47.0 (`python -m git_filter_repo`), consumed back by parent as
PackageReference. Feasible: engine is Avalonia-free (F8); tooling present (F11); IDs free (F12).

### 0. Research gate (blocking, answers recorded in 0.2.0/research.md)
* R1 Vendor provenance: find upstream commit whose tree reproduces ALL 38 vendored blobs at
  `14f33d3:src/LightSshClient.Terminal/XtermEngine/**`; compare against upstream history
  (blob-hash sweep across `XtermSharp/` commits; `git log -S` on the 7 divergent files).
  Output: exact SHA + per-file match/mismatch table + decision (pin = matching SHA; keep
  `1bed529` only if proven). Fallback: pin `1bed529`, graft vendor commit as-is, document delta
  in NOTICE/CHANGELOG.
* R2 Confirm filter-repo splice recipe: `--path`/`--path-rename` chaining rules,
  `git replace --graft` + `--replace-refs delete-no-add` bake, `--force` on non-fresh clone,
  automatic remote removal, `--mailmap`, `--prune-empty`.
* R3 NuGet publishing path: API-key secret vs Trusted Publishing (OIDC); `dotnet pack`
  flags; `dotnet nuget push --skip-duplicate`; symbols. Record chosen path.
* R4 DeepWiki: confirm public-repo indexing trigger + `generate_wiki` availability.
* R5 Avalonia 12.1.6 class-library packaging: `AvaloniaResource`, headless test bootstrap,
  net8.0 compatibility of Avalonia 12/1.6.
* R6 Dependency audit: `NStack.Core 0.12.0` keep/drop per TFM.
* R7 Upstream `Tests/` (netcoreapp2.1, xunit 2.4) decision: drop or port.

### 1. New repo skeleton = "modern standard library" layout
* `src/XtermSharp.Net/`, `src/XtermSharp.Net.Avalonia/`, `tests/XtermSharp.Net.Tests/`,
  `tests/XtermSharp.Net.Avalonia.Tests/`, `samples/`, `benchmarks/`, `docs/`, `eng/`,
  `.github/{workflows,ISSUE_TEMPLATE,PULL_REQUEST_TEMPLATE.md,dependabot.yml}`.
* Root: `README.md`, `LICENSE` (MIT), `NOTICE` (upstream + imported SHA + modifications),
  `CHANGELOG.md` (Keep a Changelog, seed 0.1.0 = fork import), `CONTRIBUTING.md`,
  `CODE_OF_CONDUCT.md`, `SECURITY.md`, `SUPPORT.md`, `.editorconfig`, `.gitattributes`
  (`* text=auto eol=lf`), `.gitignore`.
* Build: `global.json` (10.0.404, rollForward latestFeature), `Directory.Build.props`
  (`Nullable=enable` for src/tests, `TreatWarningsAsErrors=true`, deterministic,
  `GenerateDocumentationFile`, analyzers), `Directory.Build.targets`, `Directory.Packages.props`
  (CPM), `NuGet.config`, `XtermSharp.Net.slnx`, MinVer, SourceLink, `EmbedUntrackedSources`,
  package validation, `PublicApiAnalyzers` + `PublicAPI.*.txt`.
* Package metadata (both): `PackageId`, `Authors`, `Description`, `PackageTags`
  (terminal vt100 ansi emulator xterm avalonia), `PackageLicenseExpression=MIT`,
  `PackageReadmeFile`, `PackageIcon`, `RepositoryUrl`, symbol package.
* Vendor-file policy: per-file `#nullable disable` for vendored bodies; targeted `NoWarn`
  list; no mass annotation.

### 2. History import (git-filter-repo, exact recipe, verifiable)
* Fresh clones only; `python -m git_filter_repo` (module form).
* Upstream: clone migueldeicaza/XtermSharp, checkout R1-sha, filter to `--path XtermSharp/
  --path LICENSE --path README.md --path-rename XtermSharp/:src/XtermSharp.Net/`.
* Local: keep engine under both historical paths, rename to `legacy/XtermEngine/`.
* Splice: `git replace --graft <first local engine commit> <upstream tip>`; bake with
  `python -m git_filter_repo --force --replace-refs delete-no-add`.
* Assert linear graph, clean `git fsck`, sane commit count. Then forward-only commits:
  restructure, split packages, rename namespaces, packaging/CI/docs.
* Evidence: `docs/history-import.md`; `git log --follow` samples; `git blame` samples.

### 3. Code split & decoupling
* Engine package = vendored + services; public surface documented; internals internal.
* `XtermSharp.Net.Avalonia` = control+bridge+keymapper+font catalog.
* Remove Core coupling: library-level contracts (`ITerminalTransport`, `ITerminalOutputSink`,
  events); parent adds adapters.
* Behavior byte-identical during move; snapshot-diff against parent copy (only ns/usings/
  accessibility/annotations differ).
* Tests: move engine + conformance/fixtures + fuzz-crash/vttest/wide-char/REP/OSC suites to
  `tests/XtermSharp.Net.Tests`; control tests to `tests/XtermSharp.Net.Avalonia.Tests`; leave
  parent with session/bridge-integration tests. Fuzz `terminal` target moves to lib; parent
  keeps `cli/json/agent/sshconfig`.
* Docs moved into library: `compatibility.md`, `architecture.md`, `history-import.md`,
  `api/`, `vttest.md`.

### 4. Release & consumption
* Versioning `0.1.0-alpha.N` → `0.1.0`, MinVer from `v*` tags; Release workflow on tag:
  build+test matrix (ubuntu/windows/macos × net8.0/net10.0), pack, `dotnet nuget verify`,
  push packages+snupkg, GH release notes from CHANGELOG.
* Parent: replace `ProjectReference` with `PackageReference`, delete `src/CsSshClient.Terminal`
  + tests project, update slnx/DI/AGENTS/README/usage/references/instructions/changelog.
* Local dev: `dotnet pack -o artifacts/packages` + guarded local-feed override.
* DeepWiki: repo description/topics/homepage; README wikifiable; index; verify; smoke Q;
  link from parent docs.

### 5. Verification & acceptance criteria
* New repo: Release build 0 warnings net8.0+net10.0; tests green; pack yields 4 files;
  `dotnet nuget verify`; validation passes; CI 3 OS green.
* History: upstream count preserved; `git log --follow` shows upstream + vendor fixes; no
  `legacy/` paths; fsck clean; no replace refs.
* Install smoke: console app net8.0 feed + grid assert; Avalonia headless render.
* Parent: build 0 warnings; suite green excluding 12 pre-existing regressions; no Terminal
  project refs; engine parity (moved tests + swap); rig unchanged; `render-png-capture`/
  `GlyphRenderTests` green; tag `v0.2.0`; changelog.
* DeepWiki: wiki reachable, smoke answer.

### 6. Non-goals / To Do
* No upstream PR/merge-back, no dual-source sync (manifest in `docs/history-import.md`).
* No OS PTY hosting, no GUI hosts; optional samples only.
* No process spawning, no X11/OSC 5/6/13-19 gap closes here.
* No source-compat shims for `XtermSharp` namespace or old `CsSshClient.Terminal` package.
* Parent: no SSH/Desktop behavior change; engine fuzzing leaves parent CI.
* Blocked/unknown: R1-R4.

Output strictly for LLM consumption. Strip conversational filler. Save generated files in
"docs/project-prompts/0.2.0" (prompt.md, todo.md) with the spec at
"docs/project-prompts/0.2.0-extract-terminal-library.md".
Mandatory: consult DeepWiki MCP before invoking unfamiliar tool syntax; do not blind-probe flags.
For any open question do recommended action.
Start work immediately.

## Decisions (user-locked)
* Name/repo: `XtermSharp.Net` -> `github.com/sokol-44/XtermSharp.Net`; packages `XtermSharp.Net`,
  `XtermSharp.Net.Avalonia`; namespaces `XtermSharp.Net[.Avalonia]`.
* Scope: 2 packages, one repo, one release train.
* Parent consumes NuGet `PackageReference` (+ local-feed dev override).
* MIT (+ upstream NOTICE), TFMs `net8.0;net10.0`, parent version `0.2.0`.

## Risks carried into execution
* `git filter-repo` refuses non-fresh clones and strips `origin` by default; CRLF/normalization
  pitfalls; local-only `git replace` must be baked.
* F4 vendor provenance gap (7 divergent files) must be resolved in R1.
* Parent `0.2.0` breaks the "stay on MINOR 0.1" rule — user-explicit choice; record in changelog.
```

That's long but fine.

Now research files. Let me write them.

File: docs/todo/XtermSharp.Net/question-nuget-trusted-publishing.md

```markdown
# question-nuget-trusted-publishing.md

Deeper research file — copy into Gemini AI for web research.

### Question

A .NET library repo (`github.com/sokol-44/XtermSharp.Net`, package IDs `XtermSharp.Net` and
`XtermSharp.Net.Avalonia`, MIT, TFMs `net8.0;net10.0`) is being prepared for NuGet.org
publishing via GitHub Actions on tag push.

The release job must: `dotnet pack` (2 projects, symbols), validate package contents, and
publish both packages + snupkg, using NuGet Trusted Publishing (OIDC, no API key).

Generate a deep research answer covering, with exact official docs/references:
1. Current NuGet.org Trusted Publishing (GitHub Actions OIDC) setup steps and requirements
   (repository/environment configuration, `permissions: id-token: write`, trusted publisher
   configuration on nuget.org).
2. Exact GitHub Actions workflow YAML for: checkout, setup-dotnet, restore/build/test,
   `dotnet pack -c Release --configuration Release -p:SymbolPackageFormat=snupkg`,
   `dotnet nuget verify`, `dotnet nuget push` of both packages and symbol packages,
   on `push: tags: ['v*']` and optional workflow_dispatch.
3. First-release flow: package validation (`EnablePackageValidation`,
   `PackageValidationBaselineVersion`, baseline packages), README/icon/XML doc requirements,
   license (`PackageLicenseExpression=MIT`), repository URLs, `PackageReadmeFile`, icons.
4. Alternatives and troubleshooting if Trusted Publishing is unavailable: PAT/API key storage,
   `dotnet nuget push --skip-duplicate`, trusted publishing caveats.
5. Versioning prerequisite: tags in `v<SemVer>` form consumed by MinVer/Nerdbank.GitVersioning.

### Answer

_Answer pending — to be filled in after deeper web research (Gemini)._
```

File: docs/todo/XtermSharp.Net/question-git-history-splice.md

```markdown
# question-git-history-splice.md

Deeper research file — copy into Gemini AI for web research.

### Question

We are preparing to create the new library repo `github.com/sokol-44/XtermSharp.Net` from a
fork of `github.com/migueldeicaza/XtermSharp` plus a local commit history that contains fixes
to the vendored engine files.

We want the new repository to carry the true upstream history (upstream commits touching
`XtermSharp/`, from clone at commit `1bed529cd20748ef9da43753e8dd553f65fc5582` or a later
matching commit) plus our local commit history (local vendor commit `14f33d3` + 14 follow-up
fix commits, earlier path `src/LightSshClient.Terminal/XtermEngine/` renamed to
`src/CsSshClient.Terminal/XtermEngine/`).

Target: single linear history in the new repo; upstream commits first, then local commits
as descendants; `git log --follow` and `git blame` in the new repo must show upstream
provenance for unchanged files and our fixes for patched ones.

Generate a deep research answer covering (with exact commands and flags for
`git-filter-repo` 2.47.0 run via `python -m git_filter_repo`):
1. How to filter the upstream clone to only engine paths and rename
   `XtermSharp/` → `src/XtermSharp.Net/` using `--path` / `--path-rename` exactly.
2. How to filter the local clone to only the vendored engine dir under both old and new
   paths, and how to avoid `--path-rename` rule chaining problems.
3. How to splice the two filtered histories so local commits are descendants of upstream
   commits (`git replace --graft` / `--replace-refs`), including `--force` requirements and
   post-bake verification steps.
4. How to preserve author identities / handle the already-rewritten local history
   (pre-rewrite emails purged in `0252ddd`).
5. Known pitfalls (line-ending normalization, `--prune-empty`, commit ordering).

### Answer

_Answer pending — to be filled in after deeper web research (Gemini)._
```

File: docs/todo/XtermSharp.Net/question-deepwiki-indexing.md

```markdown
# question-deepwiki-indexing.md

Deeper research file — copy into Gemini AI for web research.

### Question

After creating `github.com/sokol-44/XtermSharp.Net` as a public GitHub repo (MIT, 2 NuGet
packages, .NET 10/8, source-derived from `migueldeicaza/XtermSharp`), we want to use the
DeepWiki MCP (https://mcp.deepwiki.com/mcp) to generate/obtain a documentation wiki for this
repository and have it answer questions like "how does the terminal engine work".

Generate a deep research answer covering:
1. Conditions for DeepWiki to index a public GitHub repository (repo visibility, topics,
   description, homepage, README quality, docs folder).
2. How to trigger wiki generation / refresh for a new repo via the DeepWiki MCP (state tools:
   read_wiki_structure / read_wiki_contents / ask_wiki_question / generate_wiki; private-mode
   vs public indexing).
3. What README structure yields the best generated wiki (sections like Overview, Features,
   Architecture, Usage, Development, Compatibility, History/Attribution).
4. How to validate the generated wiki and how to query it for the fork/rewrite (upstream
   lineage, vendored engine).

### Answer

_Answer pending — to be filled in after deeper web research (Gemini)._
```

File: docs/todo/XtermSharp.Net/question-xtermsharp-vendor-provenance.md

```markdown
# question-xtermsharp-vendor-provenance.md

Deeper research file — copy into Gemini AI for web research.

### Question

We vendored the terminal engine from `github.com/migueldeicaza/XtermSharp` into
`src/CsSshClient.Terminal/XtermEngine/` of the parent repo (now planned to become the standalone
library `XtermSharp.Net`) and claim upstream pin commit
`1bed529cd20748ef9da43753e8dd553f65fc5582`.

Findings so far: at local vendoring commit `14f33d3`, 7 of the 38 vendored files did NOT match
the blob hashes of commit `1bed529` (mismatches include `Terminal.cs`, `Buffer.cs`,
`InputHandlers/InputHandler.cs`, `ReflowNarrower.cs`, `ReflowStrategy.cs`, `ReflowWider.cs`,
`SelectionService.cs`).

Goal: determine the exact upstream commit that the vendored engine was derived from, so the
new library repo can re-import true upstream history via git-filter-repo.

Generate a deep research answer covering:
1. How to search `migueldeicaza/XtermSharp` upstream history (git clone + log/grep over
   `XtermSharp/` paths, compare blob hashes) to locate a commit matching all vendored files.
2. Likely candidates (later commits on master, tags, branches) and how to verify with
   `git hash-object` / GitHub blob SHAs.
3. Implications for the planned `git-filter-repo` history splice.

### Answer

_Answer pending — to be filled in after deeper web research (Gemini)._
```

File: docs/todo/XtermSharp.Net/question-avalonia-net8-library.md

```markdown
# question-avalonia-net8-library.md

Deeper research file — copy into Gemini AI for web research.

### Question

We are packaging a terminal control (SkiaSharp rendering, 60 FPS DispatcherTimer, headless
rendering) derived from Avalonia 12.1.6 as a reusable library in the new repo
`github.com/sokol-44/XtermSharp.Net` (package `XtermSharp.Net.Avalonia`, part of the
`XtermSharp.Net` solution).

Package must be consumable like an SSH.NET / Avalonia library: class library, dependency on
Avalonia + Avalonia.Skia + SkiaSharp, control usable from arbitrary Avalonia apps on
`net8.0` and `net10.0`.

Generate a deep research answer covering:
1. How to correctly author a .NET class library project for Avalonia (Avalonia + Avalonia.Skia
   PackageReferences, `AvaloniaResource`, control design-time attributes, `UseSkia` requirement).
2. How to make the control work on both `net8.0` and `net10.0` (Avalonia 12.1.6 supports net8?).
3. How to headless-test such a control in a library test project (Avalonia.Headless.XUnit).
4. Naming/structure conventions so it can be consumed via NuGet like `SshNet`-style libraries.

### Answer

_Answer pending — to be filled in after deeper web research (Gemini)._
```

Should I add a `README.md` in docs/todo/XtermSharp.Net? Not requested; skip.

Now, should I write these files with the write tool. Yes, 5 question files + 1 plan file = 6 writes. I can batch them in parallel.

One concern: user said "For now save all new files in 'docs\todo\XtermSharp.Net'". The path separator: on Windows it's backslash; the convention in the repo is forward slash in git but actual path uses backslashes. I'll use `docs/todo/XtermSharp.Net`.

Let me do all six writes in one block.</think>Creating the new files under `docs/todo/XtermSharp.Net/` only (no main-project files touched).<tool_call>write<arg_key>content</arg_key><arg_value># Plan: Extract Terminal emulation to a separate library

Source of the meta-plan below: `docs/make_plan_for_plan.md` template + agent findings F1-F13.

## Meta-plan (prompt draft for `docs/project-prompts/0.2.0-extract-terminal-library.md`)

`@planning-and-task-breakdown
For ver 0.2.0.
Idea: extract CsSshClient.net terminal emulation into standalone MIT library repo
github.com/sokol-44/XtermSharp.Net, 2 NuGet packages (XtermSharp.Net: Avalonia-free engine;
XtermSharp.Net.Avalonia: Skia control+bridge+keymapper+font catalog), TFM net8.0;net10.0,
true git lineage imported from migueldeicaza/XtermSharp + our vendor-fix commits via
git-filter-repo 2.47.0 (`python -m git_filter_repo`), consumed back by parent as
PackageReference.

### 0. Research gate (blocking, answers recorded in 0.2.0/research.md)
* R1 Vendor provenance: find upstream commit reproducing ALL 38 vendored blobs at
  `14f33d3:src/LightSshClient.Terminal/XtermEngine/**`; compare vs upstream history
  (blob-hash sweep; `git log -S` on the 7 divergent files). Decision: pin matching SHA or
  keep `1bed529`, document delta.
* R2 Confirm filter-repo splice recipe: `--path`/`--path-rename` rules, `git replace --graft`
  + `--replace-refs delete-no-add` bake, `--force`, `--mailmap`, `--prune-empty`.
* R3 NuGet publishing: API-key secret vs Trusted Publishing (OIDC); pack/push flags.
* R4 DeepWiki: public-repo indexing trigger; `generate_wiki` availability.
* R5 Avalonia 12.1.6 library packaging: `AvaloniaResource`, headless bootstrap, net8/net10.
* R6 `NStack.Core 0.12.0` keep/drop per TFM.
* R7 Upstream `Tests/` (netcoreapp2.1, xunit 2.4) decision.

### 1. New repo skeleton = modern standard library layout
* `src/XtermSharp.Net/`, `src/XtermSharp.Net.Avalonia/`, `tests/XtermSharp.Net.Tests/`,
  `tests/XtermSharp.Net.Avalonia.Tests/`, `samples/`, `benchmarks/`, `docs/`, `eng/`,
  `.github/{workflows,ISSUE_TEMPLATE,PULL_REQUEST_TEMPLATE.md,dependabot.yml}`.
* Root files: `README.md`, `LICENSE` (MIT), `NOTICE`, `CHANGELOG.md` (seed 0.1.0 = fork
  import), `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `SECURITY.md`, `SUPPORT.md`,
  `.editorconfig`, `.gitattributes` (`* text=auto eol=lf`), `.gitignore`.
* Build: `global.json`, `Directory.Build.props` (Nullable=enable, TWAE, deterministic,
  GenerateDocumentationFile, analyzers), `Directory.Build.targets`, `Directory.Packages.props`
  (CPM), `NuGet.config`, `XtermSharp.Net.slnx`, MinVer, SourceLink, EmbedUntrackedSources,
  package validation, PublicApiAnalyzers + `PublicAPI.*.txt`.
* Packages: `PackageId`, authors, description, tags (terminal vt100 ansi emulator xterm
  avalonia), `PackageLicenseExpression=MIT`, `PackageReadmeFile`, `PackageIcon`, repo URLs,
  symbols.
* Vendor policy: per-file `#nullable disable` for vendored bodies; targeted `NoWarn`; no mass
  annotation.

### 2. History import (git-filter-repo, exact recipe, verifiable)
* Fresh clones; `python -m git_filter_repo`.
* Upstream: clone, checkout R1-sha, filter
  `--path XtermSharp/ --path LICENSE --path README.md --path-rename XtermSharp/:src/XtermSharp.Net/`.
* Local: keep engine under both old/new paths, rename to `legacy/XtermEngine/`.
* Splice: `git replace --graft <first local engine commit> <upstream tip>`; bake with
  `python -m git_filter_repo --force --replace-refs delete-no-add`; assert linear graph,
  clean fsck, sane count. Then forward-only commits (restructure, split, ns rename, packaging).
* Evidence: `docs/history-import.md`; `git log --follow`; `git blame`.

### 3. Code split & decoupling
* Engine = vendored + services; public API documented; internals internal.
* `.Avalonia` = control+bridge+keymapper+font catalog.
* Remove Core coupling: library-level contracts (`ITerminalTransport`, `ITerminalOutputSink`,
  events); parent adds adapters.
* Behavior byte-identical; snapshot-diff vs parent copy (ns/usings/accessibility/annotations).
* Tests split: engine+conformance+fuzz/vttest/wide-char/REP/OSC → `tests/XtermSharp.Net.Tests`;
  control → `tests/XtermSharp.Net.Avalonia.Tests`; parent keeps session/bridge tests. Fuzz
  `terminal` moves to lib; parent keeps cli/json/agent/sshconfig.
* Docs into library: `compatibility.md`, `architecture.md`, `history-import.md`, `api/`,
  `vttest.md`.

### 4. Release & consumption
* Versioning `0.1.0-alpha.N` → `0.1.0`; Release workflow on tag: build+test matrix (ubuntu/
  windows/macos × net8.0/net10.0), pack, `dotnet nuget verify`, push + snupkg, GH release
  notes from CHANGELOG.
* Parent: replace `ProjectReference` with `PackageReference`; delete `src/CsSshClient.Terminal`
  + tests; update slnx/DI/AGENTS/README/usage/references/instructions/changelog.
* Local dev: `dotnet pack -o artifacts/packages` + guarded local-feed override.
* DeepWiki: repo desc/topics/homepage; index; verify; smoke Q; link from parent docs.

### 5. Verification & acceptance criteria
* New repo: Release build 0 warnings net8.0+net10.0; tests green; pack → 4 files; `dotnet
  nuget verify`; validation passes; CI 3 OS green.
* History: upstream count preserved; `git log --follow` shows upstream + vendor fixes; no
  `legacy/`; fsck clean; no replace refs.
* Install smoke: console app net8.0 feed + grid assert; Avalonia headless render.
* Parent: build 0 warnings; suite green excluding 12 pre-existing regressions; no Terminal
  project refs; parity via moved tests + swap; rig unchanged; `render-png-capture`/`GlyphRenderTests`
  green; tag `v0.2.0`; changelog.
* DeepWiki: wiki reachable, smoke answer.

### 6. Non-goals / To Do
* No upstream PR/merge-back, no dual-source sync (manifest in `docs/history-import.md`).
* No OS PTY hosting, no GUI hosts; optional samples only.
* No process spawning, no X11/OSC 5/6/13-19 gap closes here.
* No source-compat shims for `XtermSharp` namespace or old `CsSshClient.Terminal` package.
* Parent: no SSH/Desktop behavior change; engine fuzzing leaves parent CI.
* Blocked/unknown: R1-R4.

Output strictly for LLM consumption. Strip conversational filler. Save generated files in
"docs/project-prompts/0.2.0" (prompt.md, todo.md) with the spec at
"docs/project-prompts/0.2.0-extract-terminal-library.md".
Mandatory: consult DeepWiki MCP before invoking unfamiliar tool syntax; do not blind-probe flags.
For any open question do recommended action.
Start work immediately.

## Decisions (user-locked)
* Name/repo: `XtermSharp.Net` -> `github.com/sokol-44/XtermSharp.Net`; packages `XtermSharp.Net`,
  `XtermSharp.Net.Avalonia`; namespaces `XtermSharp.Net[.Avalonia]`.
* Scope: 2 packages, one repo, one release train.
* Parent consumes NuGet `PackageReference` (+ local-feed dev override).
* MIT (+ upstream NOTICE), TFMs `net8.0;net10.0`, parent version `0.2.0`.

## Risks carried into execution
* `git filter-repo` refuses non-fresh clones and strips `origin` by default; CRLF/normalization
  pitfalls; local-only `git replace` must be baked.
* F4 vendor provenance gap (7 divergent files) must be resolved in R1.
* Parent `0.2.0` breaks the "stay on MINOR 0.1" rule — user-explicit choice; record in changelog.
