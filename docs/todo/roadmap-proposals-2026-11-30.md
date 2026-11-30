# Roadmap Proposals — Not Implemented Features (2026-11-30)

Source inputs: all files under `docs/todo/` plus `docs/project-prompts/roadmap-proposals*.md`
and `docs/project-prompts/roadmap-proposals*-analysis.md`. Scope stays 0.1.x per user
directive; nothing here is implemented unless marked otherwise. Possibility factor is
judged against the current environment (Windows dev host, .NET 10 SDK 10.0.404, WSL
Ubuntu without dotnet, no macOS host, no CI, nuget.org/Bun reachable, build+tests are
the only gates).

## Legend

- **Possibility**: High = fits current stack/tooling with small, local work;
  Medium = research-gated or needs manual rig validation; Low = needs CI/hosts,
  upstream features, or scope/security approval.
- **Work needed**: smallest coherent increment that would deliver it.

## 1. SSH transport / protocol (deferred or upstream-blocked)

| Feature | Source | Work needed | Possibility |
| --- | --- | --- | --- |
| Packet-level `SSH_MSG_*` trace | `todo-debug.md`, backlog | Transport fork or socket-level tap; SSH.NET has no packet hook. | Low |
| Channel open/close/EOF/exit-status events | `todo-debug.md` | ShellStream hides channel events; needs SSH.NET surface or fork. | Low |
| Mid-session rekey trigger reason | `todo-debug.md` | Partially covered (KEX line reappears); trigger reason not exposed. | Low |
| PQC hybrid KEX (`mlkem768x25519`, `sntrup761x25519`) | `todo-sshnet-only.md` | Add to preference lists only after rig verification; no default change. | Medium |
| `NetConfClient` | `todo-sshnet-only.md` | Out of terminal-client scope. | Low (no) |
| Async SFTP/SCP adoption | `todo-sshnet-only.md` | Internal-only where it removes thread waits; no UI change. | Medium |
| `ProxyCommand` (process/fd bridge) | `todo-proxyjump.md` | Dedicated spec; SSH.NET exposes only host/port/credential proxies. | Medium |
| Agent forwarding (`-A`) | `todo-agents.md`, backlog | Scope-break: needs spec + security review (confirmation UI, per-hop consent). | Low |
| FIDO/security keys (`sk-*`) | `todo-agents.md`, checklist | Extension protocol + touch round-trip research. | Medium |
| Cygwin/MSYS/WSL agent sockets | `todo-agents.md`, backlog | External pipe bridge (npiperelay); not client code. | Low |
| Remote command exec (`ssh host cmd`) | `todo-command-line.md`, backlog | Scope-break: shell-only architecture. | Low |
| `StrictHostKeyChecking=no` | `todo-command-line.md` | Rejected by policy; would disable host-key verification. | Low (no) |
| `-J` CLI switch | `todo-proxyjump.md`, `todo-command-line.md` | Add alias to existing `-o ProxyJump=`. | Medium |
| Live two-hop ProxyJump validation | `todo-proxyjump.md` | Manual rig run of `proxyjump-two-hop`; server `AllowTcpForwarding`. | Medium |
| IPv6 literal hop/forward addresses | `todo-proxyjump.md`, `todo-command-line.md` | Bracket-aware grammar spec. | Medium |
| More than 3 ProxyJump hops | `todo-proxyjump.md` | Raise `MaxHops` only with rig evidence. | Low |
| Agent confirmation prompts | `todo-agents.md` | Belongs to agent owner; client degrades to auth failure. | Low |
| Pageant `WM_COPYDATA` | `todo-agents.md` | Native protocol implementation; pipe-mode Pageant already works. | Medium |
| OpenSSH certificates (`*-cert.pub`) | roadmap (0.1.9) | Offer cert with key; agent cert pass-through exists. | Medium |
| Known-hosts management UI | roadmap (0.1.9) | View/delete trusted fingerprints (currently delete whole JSON). | Medium |
| Agent key management ops (add/remove/lock/unlock/constraints) | `todo-agents.md` | Belongs to agent owner (ssh-add/KeePass UI); client stays read-only. | Low |

Already shipped (supersede stale backlog rows): SSH.NET compression via 0.1.17;
`-o Compression=` (2026.0.1 does support zlib); `ssh config` read-only import and
session export/import via 0.1.9; answerback/ENQ via 0.1.8. Do not reschedule.

## 2. Terminal engine / fidelity

| Feature | Source | Work needed | Possibility |
| --- | --- | --- | --- |
| OSC 8 hyperlinks + URL detection | `roadmap-proposals.md` 0.1.10 | Renderer hit-testing, click routing vs mouse reporting, scheme allowlist. | Medium (research-gated) |
| VT52 submode / ESC Y addressing | `roadmap-proposals.md` 0.1.8 | Complete VT52 branch. | Medium |
| Double-size chars + smooth scroll (DECSCLM) | `roadmap-proposals.md` 0.1.8 | Explicit user approval still pending. | Medium |
| DECRCRA subset (esctest) | `roadmap-proposals.md` 0.1.8 | Engine work; vttest score target. | Medium |
| X11 color names | `todo-color-osc.md` | ~750-entry rgb.txt table. | Medium |
| OSC 5/6, 13-19, 105/106/113-116 | `todo-color-osc.md` | Silent no-ops already; UI only if needed. | Low |
| OSC 52 selection targets / non-text | `todo-color-osc.md` | Map c/p/q/s/0-7; text-only currently. | Medium |
| OSC 52 UI toggles | `todo-color-osc.md` | Quick Connect / Advanced options checkboxes for `AllowOsc52Write`/`AllowOsc52Read`. | Medium |
| Dynamic colors 256+ | `todo-color-osc.md` | Out of range; separate feature. | Low |
| Color persistence across reconnect | `todo-color-osc.md` | Per-session reset is xterm parity; optional. | Medium |
| Font shaping / ligatures / weights | `todo-ui.md` | Baseline `SKFont` only. | Medium |
| Structured connection snapshot (cipher/KEX/compression/bound ports) | `todo-ui.md` | New Core/Ssh `IConnectionInfoSnapshot` contract; do not parse logs. | Medium |
| Accessibility screen-reader hooks / text export | `roadmap-proposals2.md` §6 | `Terminal.ExportText` exists; UI/export wiring missing. | Medium |
| Diagnostics bundle export (zip) | `roadmap-proposals2.md` §6, `DiagnosticBundleService` | Service exists; no UI caller yet. | Medium |

## 3. UI / desktop

| Feature | Source | Work needed | Possibility |
| --- | --- | --- | --- |
| Consolas / Courier New bundled | `todo-ui.md` | Proprietary; "System default" resolves if installed. | Low (no) |
| Short alias for `--no-tabs` | `todo-ui.md` | User requires long-only. | Low (no) |
| Theme redesign / docking / multi-pane | `todo-ui.md`, architecture | Scope exclusion. | Low (no) |

## 4. Tooling / quality / packaging

| Feature | Source | Work needed | Possibility |
| --- | --- | --- | --- |
| AppImage / Flatpak / .deb / .rpm | `roadmap-proposals2.md` §1 | Linux packaging hosts + CI; none exists. | Low |
| macOS universal binary runtime verify / Homebrew Cask | `roadmap-proposals2.md` §1 | No Mac host. | Low |
| NativeAOT | `roadmap-proposals2.md` §1 | Avalonia 12 + SSH.NET reflection unsupported; research only. | Low |
| CodeQL / Microsoft Security DevOps | `roadmap-proposals2.md` §2 | Requires CI pipeline. | Low |
| Dependabot | `roadmap-proposals2.md` §3 | GitHub CI config; local `tools/audit.ps1` is the gate. | Low |
| Nullability audit (remove `#nullable disable`) | `roadmap-proposals2.md` §3 | Stale premise: vendor-pristine policy; ~50 vendor files. | Low (policy decision) |
| Visual regression harness (Skia pixel-diff) | `roadmap-proposals2.md` §4 | Avalonia headless + Skia goldens; Windows-only. | Medium |
| Allocation / Span optimization | `roadmap-proposals2.md` §5 | Profile hot paths; `TerminalBridge`/XtermSharp feed loops. | Medium |
| Roslyn deferred doc-only rules (RCS1140/1141/1142/1181) | `todo-static-analysis.md` | Dedicated docs-only increment. | Medium |
| No CI integration | `todo-static-analysis.md` | All gates local by design. | Low (by choice) |
| Fuzz artifact restoration | `todo-ui.md` | Restore `tools/fuzz-findings/terminal/` (gitignored) to make full suite green. | Medium |
| Tag backfill `v0.1.30`–`v0.1.35` | `todo-ui.md`, changelog | Create lightweight tags at claimed commits. | Medium |

## 5. Recommended next increments (0.1.37+)

1. **0.1.37 — diagnostics snapshot contract**: implement `IConnectionInfoSnapshot` in
   Core/Ssh so the Connection tab can show negotiated cipher/KEX/compression and live
   bound ports without parsing logs. (Medium)
2. **0.1.38 — accessibility + diagnostics bundle UI**: wire `Terminal.ExportText` and
   `DiagnosticBundleService` into menu/commands; add screen-reader text fallback. (Medium)
3. **0.1.39 — OSC 8 hyperlinks**: research-gated renderer hit-testing + URL allowlist. (Medium)
4. **0.1.40 — Pageant WM_COPYDATA + known-hosts management UI**: agent completeness and
   fingerprint view/delete. (Medium)
5. **0.1.41 — visual regression harness**: Skia pixel-diff goldens for `TerminalControl`. (Medium)
6. **Tooling hygiene**: restore fuzz artifacts, backfill missing tags, run a fuzz campaign gate. (Medium)

## 6. Non-goals (do not schedule)

- Agent forwarding (`-A`), remote command exec, `StrictHostKeyChecking=no`, theme/docking/
  multi-pane, Consolas/Courier New bundling, short `--no-tabs` alias, NativeAOT,
  CI/CodeQL/Dependabot, vendor XtermSharp edits, nullability audit of vendored files.
