# Roadmap Proposals — Versions Beyond 0.1.5

Deep-analysis snapshot taken 2026-11-23 at 0.1.5 (extended fuzzing).
Status: **source specs drafted 2026-11-23** (user directive) — every
non-[SCOPE-BREAK] point below now has a `docs/project-prompts/0.1.x-*.md` source spec in
the 0.1.4/0.1.5 prompt format; implementation still requires
`docs/project-prompts/<version>/` plan/todo per spec (schema:
`prompt/0.1.0/07-versioning-and-spec-schema.md`). All versions stay at
**0.1.x** per user directive 2026-11-23 (no 0.2.x). The backlog row
"SFTP / port forwarding / ProxyJump" is **user-approved for implementation**
(0.1.11, research-gated, architecture exclusions amended in its first commit).

## 1. Current state (evidence)

| Axis | State | Evidence |
| --- | --- | --- |
| SSH transport/auth | SSH.NET 2026.0.1: strict-kex, rsa-sha2, AEAD, PQC verified; OpenSSH + .ppk v2/v3 keys; agent (Windows pipe), TOFU host keys | `prompt/0.1.1/sshnet-verification.md`, `Ssh/Agent/`, rig 36/36 |
| CLI | `-l -p -i -c -o -v/-vv/-vvv -V`, `[user@]host`, `--`; unsupported switches fail fast | `Core/CommandLine/`, `docs/todo/todo-command-line.md` |
| Diagnostics | DebugLog levels 0–3, stderr + diagnostics window, secrets redacted by construction | `docs/todo/todo-debug.md` (SSH.NET surface limits listed) |
| Terminal engine | Vendored XtermSharp @ 1bed529 + 16 vendor fixes (0.1.1) + 0.1.5 fuzz fixes (CAN/SUB abort path, SGR truncation guards, SU/SD count clamp); vttest **67/110** | `prompt/0.1.1/vttest-scorecard.md` |
| Fuzzing | SharpFuzz/libFuzzer, 4 targets (terminal/cli/json/agent), allowlist instrumentation; 0.1.5 found 8 engine bugs (crash/NRE + count-amplification DoS classes) | `prompt/0.1.5/fuzz-report.md` |
| UI | MVVM tabs, Quick Connect, saved sessions, selection/clipboard, mouse reporting, scrollback, reconnect button | `docs/usage.md`, `Desktop/` |
| Tests | 452 unit (71 Core + 98 Ssh + 227 Terminal + 56 Desktop) + rig 36 live scenarios | build/test gates |

Known structural limits (not bugs):
- SSH.NET 2026.0.1: **no compression**, no packet-level hook, channel events
  hidden by ShellStream, keepalive interval hardcoded 15 s, connect timeout
  hardcoded 10 s (not per-profile).
- Renderer: fixed 256-color palette; color OSCs (4/10/11/12/104–119) are
  silent no-ops since 0.1.1; no OSC 52 clipboard, no OSC 8 hyperlinks.
- `XtermEngine/SearchService.cs` is vendored and complete but **unwired** —
  no search UI in TerminalControl.
- No auto-reconnect (manual Reconnect button only); no config-file support;
  single identity file per profile (`-i` last wins).

## 2. Scope exclusions (unchanged, from `.opencode/instructions/architecture.md`)

No session folder trees, docking/multi-pane, SFTP browser, encrypted password
vault. No port forwarding of any kind (`-L/-R/-D/-g`), no exec/subsystem, no
proxy/jump. Items below that would break these rules are marked
**[SCOPE-BREAK]** and are listed only so the decision is explicit — they need
a user-approved architecture change first.

**Amendment (user directive 2026-11-23):** SFTP (minimal transfer panel),
port forwarding (-L/-R/-D/-g), and ProxyJump (-J) are APPROVED → spec
`docs/project-prompts/0.1.11-add-sftp-forwarding-proxyjump.md`; that version's first commit
must amend `.opencode/instructions/architecture.md` + AGENTS.md accordingly.
Agent forwarding (-A), remote exec, and sk-* FIDO remain unapproved.

## 3. Proposed versions

### 0.1.6 — Terminal UX quick wins (PATCH, low risk)

Spec: `docs/project-prompts/0.1.6-add-terminal-ux.md`. Highest value/effort ratio; all
within existing boundaries.

1. **Scrollback search** — wire the existing `SearchService` to a Ctrl+Shift+F
   search bar in TerminalView (find next/prev, match highlight, wrap). Engine
   code already vendored; work is UI + bridge glue + tests.
2. **Font zoom** — Ctrl+= / Ctrl+- / Ctrl+0 (reset), persist per profile
   (FontSize already persisted; add zoom shortcut + status-bar indicator).
3. **Configurable keepalive + connect timeout** — `SessionProfile.KeepAliveInterval`
   (default 15 s, 0=off) and `ConnectTimeout` (default 10 s); `-o KeepAlive=…`,
   `-o ConnectTimeout=…` CLI keys. Removes two hardcoded constants.
4. **Auto-reconnect (opt-in)** — profile flag + exponential backoff, visible
   countdown banner, cancel button; never auto-reconnects after auth failure
   or host-key mismatch (security).

Acceptance: unit tests per feature, rig scenario for keepalive/timeout
(`RigProbe` already has connect-timeout), usage.md updated.

### 0.1.7 — Color & clipboard OSC support (PATCH, engine+renderer)

Spec: `docs/project-prompts/0.1.7-add-color-and-clipboard-osc.md`.

1. **OSC 4 / 104** — set/reset palette entries (256-color), per-session.
2. **OSC 10/11/12 + 110/111/112** — fg/bg/cursor colors + resets (vim themes,
   `ls --color` backgrounds rely on these).
3. **OSC 52 clipboard** — remote set/query of the local clipboard. **Security
   gate**: write access opt-in per profile (default: query allowed, set
   denied with one diagnostic line), PuTTY-style. Never silent.
4. Renderer: replace fixed palette lookup with per-session palette array;
   regression-test the 0.1.1 silent-no-op contract change explicitly.

Acceptance: vttest SGR matrix still green; new unit tests per OSC; rig
scenario feeding OSC sequences (printf) and asserting rendered colors.

### 0.1.8 — Terminal fidelity II (PATCH, vttest gap burn-down)

Spec: `docs/project-prompts/0.1.8-add-terminal-fidelity.md`.
From the scorecard gap register (items currently GAP, ordered by payoff):

1. **Answerback / ENQ** (items 75, 77) — configurable answerback string
   (default empty = ENQ ignored, xterm default), DECARM-aware.
2. **VT52 submode** (items 70, 73–74, 85–88) — DECANM ?2l/h full submode:
   cursor addressing, erase, keypad. Self-contained parser branch.
3. **DECRCRA** (esctest blocker noted at Milestone 5) — rectangular
   copy/fill/erase/selective-erase area ops; unlocks esctest coverage.
4. **Double-height/double-width** (items 55–64, 93, 99, 104) — ESC #3/#4/#5/#6
   stubs + renderer line-scale support. *Previously user-skipped (2026-11-22);
   re-propose only with explicit user approval.*
5. Smooth scroll (items 11–12, 101) — DECSCLM; lowest priority (cosmetic,
   renderer animation cost).

Explicitly NOT proposed: keyboard LEDs (host hardware), printer
passthrough/autoprint (items 109–110, scope), BREAK (no SSH concept).

Acceptance: vttest score ≥ 85/110 (with double-size approved) or ≥ 78/110
(without); esctest DECRCRA subset green; rig vttest-menu4 scenario added.

### 0.1.9 — Session & identity management (PATCH, schema additions)

Spec: `docs/project-prompts/0.1.9-add-session-identity-management.md`. Stay at 0.1.x per
user directive 2026-11-23: schema additions are backward-compatible
(old single-identity files load; new list saves) — no MINOR bump.
Includes backlog item **Session export/import (JSON)** (research done:
`JsonSessionStorage` atomic writes + camelCase schema suffice; export =
non-secret metadata only, import = validate + upsert).

1. **Multi-identity profiles** — `IdentityFiles` list (ordered), agent +
   multiple key files tried in sequence; `IdentitiesOnly=yes` semantics
   (only configured identities, no agent sweep). Schema migration from
   single `PrivateKeyPath` (backward-compatible load).
2. **ssh config file import (read-only)** — parse `~/.ssh/config` Host
   blocks for HostName/Port/User/IdentityFile/ProxyJump-reject; import into
   profiles on demand. NOT a live config engine (no Include/Match eval).
3. **Certificate auth** — OpenSSH certificates (`*-cert.pub`) offered with
   the key; agent cert pass-through already exists (0.1.4).
4. **Pageant WM_COPYDATA** — native PuTTY agent protocol for users without
   pipe-mode Pageant (gap register `todo-agents.md`). Read-only list+sign,
   same security posture as the pipe client.
5. **Known-hosts management UI** — view/delete trusted fingerprints
   (currently: delete the whole JSON file).
6. **Session export/import (JSON)** — from backlog; UI Export…/Import…
   over the existing sessions.json document (versioned envelope),
   never exports key material.

**[SCOPE-BREAK] candidates — still unapproved (no spec drafted):**
- Agent forwarding (`-A`) — repeatedly requested in gap registers; breaks
  the no-forwarding rule. If approved, needs its own spec + security review
  (confirmation UI, per-hop consent).
- sk-* FIDO keys — needs extension protocol + touch round-trip; auth-only
  (not forwarding), so arguably in-scope already; unscheduled 0.1.x candidate.

### 0.1.10 — OSC 8 hyperlinks + URL detection (PATCH, research-gated)

Spec: `docs/project-prompts/0.1.10-add-hyperlinks.md`. From backlog; research gate FIRST
(renderer hit-testing prototype, click routing vs mouse reporting, URL
scheme allowlist security review) — implement only after successful
research, else document + defer.

### 0.1.11 — SFTP / port forwarding / ProxyJump (PATCH, research-gated, scope amendment)

Spec: `docs/project-prompts/0.1.11-add-sftp-forwarding-proxyjump.md`. From backlog
"[SCOPE-BREAK]" row — **user-approved 2026-11-23**, conditional on
successful SSH.NET surface research (SftpClient, ForwardedPort*,
direct-tcpip ProxyJump approach). First commit amends the architecture
exclusions. Minimal SFTP transfer panel (not a browser), -L/-R/-D/-g,
-J multi-hop with per-hop TOFU.

### Backlog (unscheduled, needs research first)

| Item | Blocker / note |
| --- | --- |
| Compression (`Compression=yes`) | SSH.NET 2026.0.1 has none; requires upstream feature or transport fork. Re-check each SSH.NET release. |
| Packet-level SSH_MSG trace, channel events, rekey reasons | SSH.NET surface limits (`todo-debug.md`); socket tap or fork — large effort, PATCH-incompatible. |
| WSL/Cygwin agent sockets | Needs npiperelay-class bridge; external tooling today (`todo-agents.md`). |
| Remote command exec (`ssh host cmd`) | **[SCOPE-BREAK]** — shell-only architecture rule; unapproved. |
| Agent forwarding (`-A`) | **[SCOPE-BREAK]** — unapproved (see 0.1.9 candidates). |
| sk-* FIDO keys | Auth-only, arguably in-scope; needs extension protocol + touch round-trip research; unscheduled 0.1.x candidate. |

Promoted out of backlog (specs drafted 2026-11-23): OSC 8 + URL detection
→ 0.1.10; Session export/import → 0.1.9 §6; SFTP/forwarding/ProxyJump →
0.1.11 (user-approved).

## 4. Cross-cutting (every version)

- Fuzz campaigns stay a release gate: `tools/fuzz-all.ps1 -Seconds 60`
  minimum (terminal target: 180 s recommended — its corpus grows past
  2000 units and ft 14k), findings triaged to regression tests (0.1.5
  process: 8 bugs, all count-loop/crash classes).
- Rig suite grows with each feature (scenario per new capability);
  current gate 36/36, unit gate 452/452.
- Gap registers (`docs/todo/todo-*.md`) updated in the same commit as the work;
  scorecard re-run when engine changes.
- Docs/memory rule: findings persisted to Serena memories + repo docs in
  the same session (`.opencode/instructions/documentation.md`).

## 5. Recommended order

0.1.6 (UX quick wins) → 0.1.7 (colors/OSC 52) → 0.1.8 (vttest fidelity) →
0.1.9 (identity/schema + export/import) → 0.1.10 (hyperlinks, research-gated)
→ 0.1.11 (SFTP/forwarding/ProxyJump, research-gated + scope amendment).
Rationale: each PATCH is independently shippable and keeps the 452-test +
rig gate green; schema additions stay backward-compatible at 0.1.x per
user directive. The 0.1.11 research gate (SSH.NET forwarding/SFTP surface,
ProxyJump-over-direct-tcpip) should run EARLY (parallel with 0.1.6) since
its outcome shapes the largest spec. Double-size chars (0.1.8 §4) still
need explicit user approval before implementation.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.