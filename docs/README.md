# LightSshClient Documentation

## For users

- [usage.md](usage.md) — installation, connecting, saved sessions, authentication,
  terminal shortcuts, tabs, diagnostics window, data files, troubleshooting.
- [todo-debug.md](todo-debug.md) — debug/verbose gap register: spec events not
  implementable on SSH.NET 2026.0.1 and features deferred to later versions.
- [todo-command-line.md](todo-command-line.md) — CLI gap register: unsupported
  switches (forwarding, agent, exec, PTY toggles) with reasons.
- [todo-agents.md](todo-agents.md) — SSH agent gap register: forwarding,
  Pageant WM_COPYDATA, sk-/dss keys, key management ops; environment findings.
- [roadmap-proposals.md](roadmap-proposals.md) — deep-analysis snapshot at
  0.1.5 + proposed versions beyond (0.1.6 UX, 0.1.7 colors/OSC 52,
  0.1.8 vttest fidelity, 0.2.0 identity/schema MINOR); proposals, not commitments.

## For developers / AI agents

- `prompt/<version>/` — versioned specification sets (governing: `prompt/0.1.0/`;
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
  - `00-architecture-and-boundaries.md` — project DAG, DI, threading contract
  - `01-core-contracts.md` — domain models and interfaces
  - `02-ssh-and-ppk-spec.md` — SSH transport, auth, host keys, key formats
  - `03-terminal-and-skia-rendering.md` — terminal engine and renderer
  - `04-avalonia-ui-and-mvvm.md` — views and view models
  - `05-implementation-roadmap.md` — milestones and definition-of-done gates
  - `06-testing-and-verification.md` — test vectors and acceptance results
  - `07-versioning-and-spec-schema.md` — SemVer rules and spec-directory schema

Agent rules: `../AGENTS.md` and `../.opencode/instructions/`.
