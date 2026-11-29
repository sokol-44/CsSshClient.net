# LightSshClient Documentation

## For users

- [usage.md](usage.md) — installation, connecting, saved sessions, authentication,
  terminal shortcuts, tabs, data files, troubleshooting.

## For developers / AI agents

- `prompt/<version>/` — versioned specification sets (governing: `prompt/0.1.0/`;
  PATCH dirs like `prompt/0.1.1/` hold only plan.md/todo.md linking to the base set).
  - `prompt/0.1.1/` — PATCH task log + reports: `vttest-scorecard.md` (67/110 + gap
    register), `sshnet-verification.md` (SSH.NET 2026.0.1 security verification),
    `ssh-checklist-annotated.md` (coverage/N-A per checklist line)
  - `00-architecture-and-boundaries.md` — project DAG, DI, threading contract
  - `01-core-contracts.md` — domain models and interfaces
  - `02-ssh-and-ppk-spec.md` — SSH transport, auth, host keys, key formats
  - `03-terminal-and-skia-rendering.md` — terminal engine and renderer
  - `04-avalonia-ui-and-mvvm.md` — views and view models
  - `05-implementation-roadmap.md` — milestones and definition-of-done gates
  - `06-testing-and-verification.md` — test vectors and acceptance results
  - `07-versioning-and-spec-schema.md` — SemVer rules and spec-directory schema

Agent rules: `../AGENTS.md` and `../.opencode/instructions/`.
