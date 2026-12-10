# C#sshClient.net Documentation

## Layout

- Main docs (top level of this directory):
  - [project-knowledge.md](project-knowledge.md) — big consolidated project
    know-how reference: repository structure, libraries, tools, git workflow,
    development, reasons, design decisions, known gotchas.
  - [usage.md](usage.md) — user guide: installation, command line, connecting,
    authentication, GUI (terminal window, dialogs), diagnostics, data files,
    troubleshooting.
  - [terminal-compatibility.md](terminal-compatibility.md) — vttest-based
    compatibility sheet (VT100-test.md template) + `(**)` features above vttest
    implemented by C#sshClient.net; per-item evidence in
    `project-prompts/0.1.1/vttest-scorecard.md`.
  - [changelog.md](changelog.md) — version history: what versions contained what
    changes, with references to the other docs.
  - [references.md](references.md) — external references & dependencies quick
    index (full: `.opencode/instructions/references.md`).
  - [VT100-test.md](VT100-test.md), [todo/roadmap-proposals.md](todo/roadmap-proposals.md),
    [todo/roadmap-proposals2.md](todo/roadmap-proposals2.md),
    [todo/roadmap-proposals3.md](todo/roadmap-proposals3.md) (+ `-analysis`
    variants), [todo/roadmap-ssh_client_test_checklist.md](todo/roadmap-ssh_client_test_checklist.md) —
    testing / roadmap material.
- Subfolders:
  - [`project-prompts/`](project-prompts/) — versioned build-prompt specs
    (`0.1.x-<slug>.md`) + CC BY-NC-SA 4.0 `LICENSE`; source specs for implemented
    versions (`docs/project-prompts/<version>-<slug>.md`).
  - Versioned specification sets per version live in
    [`project-prompts/<version>/`](project-prompts/).
  - [`make_plan_for_plan.md`](make_plan_for_plan.md) — reusable meta-prompt;
    generates versioned project-prompt files (`docs/project-prompts/x.y.z.md`).
  - [`todo/`](todo/) — gap registers / past and future work todo and proposals
    and their analysis (`todo-*.md`).
  - [`mcp/`](mcp/) — MCP servers/connectors in use, how configured.
  - [`tools/`](tools/) — additional helper scripts not integral part of the project.
  - [`development/`](development/) — development environment, libraries and tools,
    running development/testing; [`dev-commands.md`](development/dev-commands.md)
    (command reference) and [`dev-linux.md`](development/dev-linux.md)
    (Linux/WSL setup and `linux-parity` usage).
  - [`skills/`, `notes/`](.) — reserved for custom skills / notes.

## For users

- [usage.md](usage.md) — user guide: installation, command line, connecting,
  authentication, GUI (terminal window, dialogs), diagnostics, data files,
  troubleshooting.
- [terminal-compatibility.md](terminal-compatibility.md) — vttest compatibility
  sheet + `(**)` features above vttest implemented by C#sshClient.net.
- [changelog.md](changelog.md) — versions and their changes, with references.

## For developers / AI agents

- [references.md](references.md) — external references & dependencies analysis:
  identity, version, license, where used, key APIs, quirks, and onboarding
  checklist for new references (SSH.NET, XtermSharp, Avalonia, SharpFuzz, toolchain)
  + DeepWiki MCP repo index. Companion auto-loaded instruction:
  `.opencode/instructions/references.md`.
- [`project-prompts/<version>/`](project-prompts/) — versioned specification
  sets (governing: `project-prompts/0.1.0/`; PATCH sets like
  `project-prompts/0.1.1/` hold only plan.md/todo.md linking to the base set).
  Key sets: `0.1.0` (architecture/contracts/SSH/render/UI/roadmap/tests/versioning),
  `0.1.1` (vttest scorecard, SSH.NET verification, annotated checklist),
  `0.1.2`–`0.1.22` (feature iterations).
- Version artifacts: each version's plan/prompt/todo and task reports live in
  `project-prompts/<version>/` (recent PATCH sets: `prompt.md` + `todo.md` +
  reports such as `fuzz-report.md`; older sets used `plan.md`). A generated
  prompt's `Save generated files in ...` directive must name its own version —
  correct mismatches before execution.
- [`development/dev-commands.md`](development/dev-commands.md) — authoritative
  `tools/dev.ps1` + `just` command line, switches, explained examples, help.
- Agent rules: `../AGENTS.md` and `../.opencode/instructions/`.
- Commits: `../.opencode/instructions/git-commits.md` — template
  `Milestone [version] - T[X] [short comment]`, one commit per `Tx` step in
  `todo.md` (`[version]` = version under development, `[X]` = task number,
  `[short comment]` = generated from a short description of the actual changes,
  not from `docs/project-prompts` text). Commit immediately when each `Tx`
  finishes; defer/batch only on an explicit user directive.

