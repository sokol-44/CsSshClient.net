# LightSshClient Documentation

## For users

- [usage.md](usage.md) — installation, connecting, saved sessions, authentication,
  terminal shortcuts, tabs, diagnostics window, data files, troubleshooting.
- [terminal-compatibility.md](terminal-compatibility.md) — vttest-based
  compatibility sheet (VT100-test.md template) + `(**)` features above vttest
  implemented by LightSshClient; per-item evidence in `prompt/0.1.1/vttest-scorecard.md`.
- [todo-debug.md](todo-debug.md) — debug/verbose gap register: spec events not
  implementable on SSH.NET 2026.0.1 and features deferred to later versions.
- [todo-command-line.md](todo-command-line.md) — CLI gap register: unsupported
  switches (forwarding, agent, exec, PTY toggles) with reasons.
- [todo-agents.md](todo-agents.md) — SSH agent gap register: forwarding,
  Pageant WM_COPYDATA, sk-/dss keys, key management ops; environment findings.
- [todo-color-osc.md](todo-color-osc.md) — color/clipboard OSC gap register:
  X11 color names, remaining no-op OSCs, selection targets, UI toggles.
- [todo-static-analysis.md](todo-static-analysis.md) — static-analysis gap register:
  deferred Roslynator rules with justifications, Terminal/tests/tools scope
  exclusions, no-CI/no-sweep constraints.
- [roadmap-proposals.md](roadmap-proposals.md) — deep-analysis snapshot at
  0.1.5 + proposed versions beyond (0.1.6 UX, 0.1.7 colors/OSC 52,
  0.1.8 vttest fidelity, 0.1.9 identity/schema + export/import,
  0.1.10 hyperlinks, 0.1.11 SFTP/forwarding/ProxyJump — user-approved,
  research-gated). Source specs drafted: `0.1.6-add-terminal-ux.md`,
  `0.1.7-add-color-and-clipboard-osc.md`, `0.1.8-add-terminal-fidelity.md`,
  `0.1.9-add-session-identity-management.md`, `0.1.10-add-hyperlinks.md`,
  `0.1.11-add-sftp-forwarding-proxyjump.md` (0.1.4/0.1.5 prompt format;
  implementation still needs docs/prompt/<version>/ plan+todo).
- [roadmap-proposals2-analysis.md](roadmap-proposals2-analysis.md) —
  feasibility triage of `roadmap-proposals2.md` (v0.2.0+ propositions):
  specs drafted for the feasible subset at 0.1.x —
  `0.1.12-add-security-hardening.md`, `0.1.13-add-hotpath-optimization.md`,
  `0.1.14-add-visual-regression-tests.md`,
  `0.1.15-add-crossplatform-publish.md`,
  `0.1.16-add-a11y-diagnostics-bundle.md`; infeasible/stale items
  (packaging pipelines, macOS runtime, NativeAOT, CodeQL/Dependabot,
  nullability flip, "missing Core.Tests") documented with reasons.
- [roadmap-proposals3-analysis.md](roadmap-proposals3-analysis.md) —
  feasibility triage of `roadmap-proposals3.md` (profiling/quality tools):
  specs drafted for all six feasible tools at 0.1.x —
  `0.1.19-add-profiling-toolchain.md` (PerfView/SpeedScope/gcdump/dump),
  `0.1.20-add-benchmarking.md` (BenchmarkDotNet),
  `0.1.21-add-static-analysis-and-formatting.md` (Roslynator/dotnet format);
  includes verified install commands for every new tool.
- `0.1.22-add-dev-commands.md` — unified `tools/dev.ps1` command spec:
  `build` (self-contained `release/debug` + `release/prod`), `fuzz` (dated
  campaign dir + paste-ready findings report), `clean` (allowlisted old
  artifacts), `test` (all / chosen / logical groups from a group manifest),
  plus an optional `casey/just` justfile wrapper (`just build`, `just
  test-group ...`) — `dev.ps1` remains the single source of truth.
- `0.1.17-add-compression.md` — SSH transport compression spec (user directive
  2026-11-23: SSH.NET 2026.0.1 DOES support zlib@openssh.com/zlib; supersedes
  the 0.1.3 "Compression=none only" claim). Runs after 0.1.16, before the
  final fuzzing pass (findings → 0.1.18).

## For developers / AI agents

- [references.md](references.md) - external references & dependencies analysis: identity,
  version, license, where used, key APIs, quirks, and onboarding checklist for new
  references (SSH.NET, XtermSharp, Avalonia, SharpFuzz, toolchain) + §DeepWiki
  MCP repo index (verified repo names for just, PerfView, BenchmarkDotNet,
  Roslynator, gcdump/dump, SpeedScope, dotnet format). Companion auto-loaded
  instruction: `../.opencode/instructions/references.md`.
- `prompt/<version>/` - versioned specification sets (governing: `prompt/0.1.0/`;
  PATCH dirs like `prompt/0.1.1/` hold only plan.md/todo.md linking to the base set).
  - `prompt/0.1.1/` — PATCH task log + reports: `vttest-scorecard.md` (67/110 + gap
    register), `sshnet-verification.md` (SSH.NET 2026.0.1 security verification),
    `ssh-checklist-annotated.md` (coverage/N-A per checklist line)
  - `prompt/0.1.2/` — debug/verbose logging plan + task log (source spec:
    `../0.1.2-debug.md`; gap register: `../todo-debug.md`)
  - `prompt/0.1.3/` — CLI parameters plan + task log (source spec:
    `../0.1.3-add-command-line.md`; gap register: `../todo-command-line.md`)
  - `prompt/0.1.4/` — SSH agent support plan + task log (source spec:
    `../0.1.4-add-agents.md`; gap register: `../todo-agents.md`)
  - `prompt/0.1.5/` — extended fuzzing plan + task log + `fuzz-report.md`
    (source spec: `../0.1.5-add-more-fuzzing.md`; tools: `../tools/fuzz*.ps1`)
  - `prompt/0.1.6/` — terminal UX quick wins plan + task log (source spec:
    `../0.1.6-add-terminal-ux.md`; search/zoom/keepalive/timeout/auto-reconnect)
  - `prompt/0.1.7/` — color & clipboard OSC plan + task log (source spec:
    `../0.1.7-add-color-and-clipboard-osc.md`; gap register: `../todo-color-osc.md`)
  - `prompt/0.1.19/` — profiling toolchain plan + task log + `capture-report.md` /
    `analysis.md` (source spec: `../0.1.19-add-profiling-toolchain.md`; wrapper:
    `../../tools/profile.ps1`)
  - `prompt/0.1.20/` — BenchmarkDotNet harness plan + task log + `results.md`
    (source spec: `../0.1.20-add-benchmarking.md`; standalone project:
    `../../tools/Benchmarks/`, Release-only, out of the solution)
  - `prompt/0.1.21/` — Roslynator + dotnet-format gate plan + task log + triage/
    format/verification reports (source spec:
    `../0.1.21-add-static-analysis-and-formatting.md`; wrappers:
    `../../tools/analyze.ps1`, `../../tools/format-check.ps1`; gap register:
    `../todo-static-analysis.md`)
  - `00-architecture-and-boundaries.md` — project DAG, DI, threading contract
  - `01-core-contracts.md` — domain models and interfaces
  - `02-ssh-and-ppk-spec.md` — SSH transport, auth, host keys, key formats
  - `03-terminal-and-skia-rendering.md` — terminal engine and renderer
  - `04-avalonia-ui-and-mvvm.md` — views and view models
  - `05-implementation-roadmap.md` — milestones and definition-of-done gates
  - `06-testing-and-verification.md` — test vectors and acceptance results
  - `07-versioning-and-spec-schema.md` — SemVer rules and spec-directory schema

Agent rules: `../AGENTS.md` and `../.opencode/instructions/`.
  Commits: `../.opencode/instructions/git-commits.md` — template
  `Milestone [version] - T[X] [short comment]`, one commit per `Tx` step in
  `todo.md` (`[version]` = version under development, `[X]` = task number,
  `[short comment]` = generated from a short description of the actual changes,
  not from `docs/prompt` text).
