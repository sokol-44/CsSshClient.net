# Implementation Plan: 0.1.1 — Test Coverage Expansion

Source specs (governing set, linked — PATCH does not copy):
[00-architecture](../0.1.0/00-architecture-and-boundaries.md) ·
[01-contracts](../0.1.0/01-core-contracts.md) ·
[02-ssh-ppk](../0.1.0/02-ssh-and-ppk-spec.md) ·
[03-terminal-skia](../0.1.0/03-terminal-and-skia-rendering.md) ·
[04-ui-mvvm](../0.1.0/04-avalonia-ui-and-mvvm.md) ·
[05-roadmap](../0.1.0/05-implementation-roadmap.md) ·
[06-testing](../0.1.0/06-testing-and-verification.md) ·
[07-versioning](../0.1.0/07-versioning-and-spec-schema.md).
Inputs: `docs/VT100-test.md`, `docs/ssh_client_test_checklist.md`,
PuTTY change log (https://www.chiark.greenend.org.uk/~sgtatham/putty/changes.html).
Task list: `docs/prompt/0.1.1/todo.md` (user-designated location; supersedes default `tasks/`).

## Overview

0.1.1 is a PATCH release (SemVer: tests + bug fixes only, no new features).
Goal: systematically expand test coverage of the *implemented* stack — unhappy
paths for every happy path, random-byte robustness, vttest menus 1–4, the
VTTEST score card, rig ncurses-examples, PuTTY-changelog regression tests, and
the SSH client test checklist. Bugs found are fixed as vendor/bridge edits
with regression tests (PATCH bumps stay within 0.1.1).

## Reconnaissance facts (verified 2026-11-22)

- Current tests: 122 (19 Ssh, 81 Terminal, 22 Desktop). **No Core test project exists.**
- Rig `192.168.0.12` has `/usr/libexec/ncurses-examples` (90+ binaries incl.
  `ncurses`, `test_sgr`, `test_vidputs`, `test_vid_puts`, `testcurs`, `test_mouse`,
  `worm`, `rain`, `tclock`, `dots`, `hanoi`, `firework`, `knight`, `xmas`) and
  `/usr/bin/vttest` 2.7 with **`-c cmdfile` scripted-command mode** and `-l logfile`.
- Engine support matrix (from `InputHandler.cs` + extensions):
  - Implemented: CSI cursor/erase/scroll/IL/DL/ICH/DCH/ECH/REP/DECSTBM/DECSLRM,
    DECOM (origin mode), DECSC/RC (ESC 7/8, CSI s/u), SGR incl. 256/truecolor,
    DECCOLM 80↔132 (gated by `Allow80To132`, default false; `?40h` enables),
    LNM (`?20h`… mode 20), charsets G0–G3 + SO/SI + DEC graphics, tabs (HTS/TBC/CBT/CHT),
    DSR 5/6, DA1, DECRQSS (`DCS $q`), DECCRA/DECFRA/DECERA/DECSERA/DECIC/DECDC/DECRQCRA,
    bracketed paste (2004), mouse 9/1000/1002/1003/1005/1006/1015, RIS (ESC c), DECSTR (CSI ! p).
  - **Empty stubs (known gaps)**: `ESC #3/#4/#5/#6` double-height/double-width
    (`InputHandler.cs` ~379–394) → vttest menu 4 / score card 55–64, 93, 99, 104 NOT supported.
  - **Absent**: VT52 submode (DECANM comment only, no VT52 parser/KeyMapper) →
    score card 70, 73–74, 85–88; ENQ answerback → 65 (LEDs), 75, 77; smooth scroll → 101;
    DECRCRA (esctest gap, already documented).
- `SshNetSession`: `KeepAliveInterval` 15 s, connect `Timeout` 10 s already set.
- PuTTY changelog items applicable to this stack (candidates for regression tests):
  0.85 malicious private-key decrypt overflow; 0.83 login-prompt timeout assertion,
  empty-answerback tight loop (N/A — no answerback), resize confusion (FancyZones);
  0.82 rsa-sha2 zero padding (SSH.NET-side), curses wrap mishandling, Alt+Fn spurious ESC;
  0.80 kex-strict/Terrapin (SSH.NET-side — verify + document), `ESC[0m` must not reset
  scrollback viewport; 0.79 double-width wrap edge cases, banner printed when server
  closes immediately, resize-control-sequence hang; 0.78 OSC sequences crash;
  0.77 title UTF-8 byte 0x9C (ST collision), title charset, truecolor redraw slowdown,
  context menu during drag-select; 0.76 truncated private-key tight loop;
  0.75 title-flood GUI DoS; 0.74 alt-screen cursor restore; 0.73 bracketed-paste
  delimiter placement, clear-scrollback × selection "line==NULL"; 0.71 REP (already
  fixed + tested), terminal-write DoS; 0.66 ECH overflow (vuln-ech-overflow);
  0.65 `ESC[13t` invalid response; 0.59 `CSI 3J` clear scrollback, alt-screen cursor.

## Architecture decisions

- **Unit tests** (offline, deterministic) carry the happy/unhappy pairs and
  changelog regressions; **RigProbe scenarios** (live) carry vttest/ncurses/
  urandom/timeout checks. Same split as 0.1.0.
- New `tests/LightSshClient.Core.Tests` project (xUnit v3 3.2.2, `OutputType Exe`,
  no Avalonia) for storage/model unhappy paths.
- vttest driven via `vttest -c cmdfile` (scripted keystrokes) + screen-buffer
  assertions in RigProbe; where scripting is impractical, replay captured
  streams offline (htop-capture/replay pattern).
- Random-byte test: deterministic seeded PRNG in unit tests (reproducible),
  real `dd if=/dev/urandom bs=1024 count=64` in rig scenario. Pass = no
  exception, no hang (watchdog), cursor/scroll invariants hold; output may be mangled.
- Out-of-scope checklist items (not implemented, per architecture scope rules):
  port forwarding, SFTP/subsystems, SSH agent, certificates/hardware keys,
  ProxyJump, auto-reconnect backoff, local termios (GUI app). Marked N/A in the
  annotated checklist, not silently dropped.
- Known-gap items (double-size chars, VT52, answerback, LEDs, smooth scroll) get
  **no-crash regression tests only** and are recorded as gaps in the score card;
  implementing them is 0.2.0 work (MINOR).
- Version bump to 0.1.1 happens in Task 1. **PATCH versions link to the base
  spec set instead of copying it** (user directive 2026-11-22; erratum in
  `docs/prompt/0.1.0/07-versioning-and-spec-schema.md`): `docs/prompt/0.1.1/`
  holds only plan.md + todo.md; governing specs stay `docs/prompt/0.1.0/`.
  Every subsequent task commits `Milestone 0.1.1 - <part>`.

## Task list (ordered; details + acceptance criteria in todo.md)

### Phase 0: Version scaffold
- T1: bump `<Version>` to 0.1.1; plan/todo link to 0.1.0 specs (no copy).

### Phase 1: Unhappy paths (offline)
- T2: Core storage/model unhappy paths (new Core.Tests project).
- T3: Ssh key-loading/auth unhappy paths (malformed/truncated/encrypted keys, retry limits).
- T4: Terminal parser hostile-input unhappy paths (malformed CSI/OSC/DCS, bounds).
- T5: KeyMapper/Bridge/Control unhappy paths (paste, selection, resize, clipboard).
- T6: Desktop VM unhappy paths (validation, failed connect, cancel, reject).
- Checkpoint A: build 0 warnings, all tests green.

### Phase 2: Robustness
- T7: 4 runs of random-byte fuzz (unit seeded 512 KiB + rig urandom scenario, watchdog).

### Phase 3: vttest + score card
- T8: vttest menu 1 (cursor movements, items 1–4).
- T9: vttest menu 2 (screen features: wrap/tabs/origin/SGR/save-restore).
- T10: vttest menu 3 (character sets 51–54).
- T11: vttest menu 4 + score-card gaps (double-size no-crash tests, gap register).
- T12: score card remainder (keyboard, reports, VT102 insert/delete, RIS) + filled score card doc.
- Checkpoint B: rig suite green, score card committed.

### Phase 4: ncurses
- T13: RigProbe ncurses-examples scenarios (curated scriptable subset).

### Phase 5: PuTTY changelog regressions
- T14: terminal-behavior regressions (OSC/title/scrollback/alt-screen/wrap/13t/3J).
- T15: transport regressions (truncated key loop, banner-before-close, kex-strict verification, rekey/flow-control).

### Phase 6: SSH checklist + release
- T16: checklist gaps (timeouts, stall, cleanup, cancellation, sanitization, port-keyed known_hosts).
- T17: annotated checklist + docs/README/AGENTS/memories, Release verify, tag v0.1.1.
- Checkpoint C: full gate re-run, release commit.

## Risks and mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| vttest `-c` scripting insufficient for interactive menus | Med | Fall back to capture/replay of raw streams (existing htop pattern); assert on engine buffer |
| ncurses demos need TTY input/timing | Med | Curate q-exitable demos (`worm`, `rain`, `tclock`, `ncurses`, `test_sgr`, `test_vidputs`); send `q`/Ctrl+C after settle delay |
| Fuzz finds engine crash/hang | High (good) | Fix as vendor edit + regression test; watchdog bounds test time |
| SSH.NET-side issues (Terrapin, rsa-sha2 padding) not fixable here | Low | Verify library version behavior, document as covered-by-dependency |
| Rig unavailable mid-work | Med | Offline tests independent; rig scenarios skip-with-message pattern already in RigProbe |
| 132-col tests conflict with control grid sizing | Low | Headless engine-level tests; DECCOLM GUI behavior documented, not forced |

## Open questions — RESOLVED (user, 2026-11-22)

- Double-height/wide (vttest menu 4, items 55–64): **ignore tests for now**;
  recorded as GAP only. Feature implementation deferred (0.2.0 candidate).
- Rekey substitute (>window-size transfer test + documentation instead of
  forcing a rekey): **approved**.
