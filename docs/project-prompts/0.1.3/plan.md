# Implementation Plan: 0.1.3 — Command-Line Parameters

Source spec: `docs/project-prompts/0.1.3-add-command-line.md` (user prompt; generated files here).
Governing base specs (linked): [00-architecture](../0.1.0/00-architecture-and-boundaries.md) ·
[01-contracts](../0.1.0/01-core-contracts.md) ·
[02-ssh-ppk](../0.1.0/02-ssh-and-ppk-spec.md) ·
[04-ui-mvvm](../0.1.0/04-avalonia-ui-and-mvvm.md) ·
[07-versioning](../0.1.0/07-versioning-and-spec-schema.md).
Task list: `docs/prompt/0.1.3/todo.md`. Unimplemented-switch register:
`docs/todo/todo-command-line.md` (user-designated).

## Overview

Add OpenSSH/Dropbear-style CLI switches for **already-implemented features
only** (user constraint). The client is a GUI terminal app — no exec,
forwarding, agent, or background mode exists, so most of the spec's 16
switches are gap-register entries, not implementations.

## Switch triage (spec's 16)

| Switch | Decision | Rationale |
| --- | --- | --- |
| `-l user`, `-p port`, `-i keyfile` | IMPLEMENT | Map 1:1 to SessionProfile fields. |
| `-V` | IMPLEMENT | Print version + exit (assembly version). |
| `-v/-vv/-vvv` | IMPLEMENT | 0.1.2 seam `SshDiagnostics.Enable` (spec 0.1.2 deferred CLI here). |
| `-c cipher_spec` | IMPLEMENT (validated subset) | SSH.NET `ConnectionInfo.Encryptions` is reorderable; accept names from the supported set, order as given; unknown name → error exit 2. |
| `-o Option=Value` | IMPLEMENT (subset) | Supported keys: Port, User, HostName, Compression (none only), Cipher(s), StrictHostKeyChecking (yes/accept-new map to TOFU policy note; no→error, ask=default). Repeatable, later wins; CLI flags override -o. Unsupported keys → error exit 2 (explicit, not silent). |
| `-A -b -f -g -L -N -R -s -T -t` | GAP REGISTER | Agent (0.1.4), bind addr, background, gateway ports, forwarding ×2, no-shell, subsystem, PTY toggles — features not implemented (architecture scope). Parser recognizes them and exits 2 with "not supported (see docs/todo/todo-command-line.md)" — explicit failure beats silent ignore. |
| positional `[user@]host` | IMPLEMENT | OpenSSH target syntax; stops switch scanning; trailing args after host → error (no exec support). |

Recommended actions (user directive): unknown/unsupported switches fail fast
with exit code 2 + stderr message (never silently ignored — a typo'd `-L`
must not look like a tunnel is up). `-t/-T` rejected because a GUI terminal
always allocates a PTY. `-o StrictHostKeyChecking=no` rejected (TOFU is the
only policy; silently accepting keys would be a security regression).

## Architecture

- **Parser in Core** (`CommandLine/CommandLineOptions.cs` + parser, BCL-only):
  pure `TryParse(string[] args, out options, out error)` — no Avalonia/SSH.NET
  types; unit-testable happy+unhappy pairs. Options record: Host/User/Port/
  IdentityFile/Ciphers/Verbosity/ShowVersion/Compression + resolved
  SessionProfile factory method.
- **Desktop `Program.Main`**: parse BEFORE Avalonia bootstrap. `-V` prints
  and exits 0; parse error prints usage to stderr, exit 2. Valid connect
  options → `App.StartupProfile` (composition root hands it to
  MainWindowViewModel, which opens a pre-filled auto-connecting tab).
  `-v` levels → `SshDiagnostics.Enable` (same seam as LIGHTSSH_DEBUG; CLI
  wins over env).
- **Cipher restriction** flows via new optional `SessionProfile.Ciphers`
  (IReadOnlyList<string>, non-secret metadata, persisted) →
  `SshNetSession.BuildConnectionInfo` reorders `ConnectionInfo.Encryptions`.
- **Version**: user designated 0.1.3 (additive; default no-args behavior
  unchanged).

## Testing notes (spec items 1–7)

Items 2–7 (urandom, vttest 1–4, VT100 score card, ncurses, PuTTY changelog,
SSH checklist) were completed in 0.1.1 (rig 32/32, scorecard 67/110,
annotated checklist). 0.1.3 re-runs the full rig suite as regression and adds
CLI-specific happy/unhappy pairs (spec item 1) + a live rig scenario
`cli-options` exercising -l/-p/-i/-c/-o end-to-end via the parser → profile
→ session path.

## Task list

1. T1 Core parser + options + tests (happy/unhappy pairs per switch).
2. T2 Cipher restriction: SessionProfile.Ciphers + SshNetSession wiring + tests.
3. T3 Desktop bootstrap: -V/usage/exit codes, StartupProfile auto-connect tab,
   -v wiring; headless tests.
4. Checkpoint A: build + tests green; manual `-V`/error-path smoke.
5. T4 Rig `cli-options` scenario + `docs/todo/todo-command-line.md` gap register.
6. T5 Release wrap-up: version 0.1.3, docs/usage/README/AGENTS, memories,
   Release gates, commit, tag `v0.1.3`.

## Risks

| Risk | Mitigation |
| --- | --- |
| Unsupported switch silently ignored → false sense of security | exit 2 + explicit message + gap register |
| `-o` key sprawl | strict supported-key whitelist, unknown → exit 2 |
| Cipher reorder breaks connect | rig cli-options connects with restricted cipher list |
| Startup auto-connect races DI/storage | reuse existing QuickConnect→Terminal swap path |

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
