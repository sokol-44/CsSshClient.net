# 0.1.1 Task List — Test Coverage Expansion

Plan: `docs/prompt/0.1.1/plan.md`. Governing specs: `docs/prompt/0.1.0/00–07`
(linked, not copied — PATCH rule). Commit convention per task:
`git add -A; git commit -m "Milestone 0.1.1 - <part>"`.
Verification baseline every task: `dotnet build LightSshClient.slnx -c Debug`
(0 warnings) + `dotnet test LightSshClient.slnx --no-build`; rig tasks also
`dotnet run --project tools/RigProbe [-- filter]`.

---

## T1: Version scaffold 0.1.1 (link-only, no spec copy — user directive 2026-11-22)

**Description:** PATCH versions do not duplicate the spec set. Bump `<Version>`
in `Directory.Build.props` to `0.1.1`; `docs/prompt/0.1.1/` holds only
`plan.md` + `todo.md` linking to the governing `docs/prompt/0.1.0/` specs.
Spec references (AGENTS.md, instructions, README, XML docs) stay on 0.1.0.
Erratum recorded in `docs/prompt/0.1.0/07-versioning-and-spec-schema.md`.

**Acceptance criteria:**
- [x] `docs/prompt/0.1.1/` contains only plan.md + todo.md (links to 0.1.0 specs)
- [x] Assembly FileVersion = 0.1.1.0
- [x] Schema erratum: PATCH = links, MINOR/MAJOR = copy

**Verification:** build + tests.
**Dependencies:** none. **Scope:** S.

## T2: Core storage/model unhappy paths (new test project)

**Description:** Create `tests/LightSshClient.Core.Tests` (xUnit v3 3.2.2,
`OutputType Exe`, BCL only, add to slnx). Unhappy paths for `JsonSessionStorage`
and `SessionProfile`.

**Acceptance criteria:**
- [x] Corrupt/truncated/empty `sessions.json` + `known_hosts.json` → defined recovery (no crash, no data loss of other file)
- [x] Read-only/missing directory, concurrent save/load, duplicate Id upsert, unknown JSON fields forward-compat
- [x] Host/port validation edge cases (port 0/65536, empty host, whitespace) per model rules
- [x] ≥2 unhappy tests per existing happy behavior; secrets-never-persisted invariant asserted on hostile input

**Verification:** `dotnet test tests/LightSshClient.Core.Tests/... --no-build`.
**Dependencies:** T1. **Files:** new test project + slnx. **Scope:** M.

## T3: Ssh key/auth unhappy paths

**Description:** Extend `OpenSshKeyLoadingTests` + `AuthenticationPromptBridgeTests`.

**Acceptance criteria:**
- [x] Malformed key files: garbage bytes, truncated PEM/OpenSSH/.ppk (each format), zero-length, wrong passphrase, empty passphrase on encrypted key, .ppk v3 wrong-MAC → clean error, no hang (PuTTY 0.76/0.85 regressions)
- [x] Passphrase retry limit respected (no infinite prompt loop); user-cancel aborts connect
- [x] Host-key verifier: Reject fails closed; storage I/O failure during save surfaces error, does not silently trust

**Verification:** focused `--filter FullyQualifiedName~Ssh`.
**Dependencies:** T1. **Files:** 2 test files (+ fixtures). **Scope:** M.

## T4: Terminal parser hostile-input unhappy paths

**Description:** New `ParserRobustnessTests` in Terminal.Tests.

**Acceptance criteria:**
- [x] Malformed/truncated CSI (missing final byte, >16 params, params >65535, private-marker soup), OSC (unterminated, huge title, embedded BEL/ST/0x9C), DCS (unterminated `$q`, garbage) → no exception, parser recovers on next valid sequence
- [x] Cursor/erase/scroll ops with out-of-range params clamp (CUU 9999, DECSTBM inverted, IL/DL beyond region, ECH huge — PuTTY 0.66 vuln-ech-overflow class)
- [x] C1 controls (0x84/0x85/0x88) mid-UTF-8 don't corrupt decoder

**Verification:** focused filter; each case asserts recovery via subsequent `CSI 6n` DSR round-trip.
**Dependencies:** T1. **Files:** 1 new test file. **Scope:** M.

## T5: KeyMapper/Bridge/Control unhappy paths

**Description:** Extend KeyMapperTests/TerminalBridgeTests/TerminalControlTests.

**Acceptance criteria:**
- [x] Paste: empty clipboard, huge paste (>64 KB), paste containing ESC/bracketed-paste delimiters (PuTTY 0.73 injection class) with mode on/off
- [x] Selection: inverted drag, drag beyond bounds, clear-scrollback during active selection (PuTTY 0.73 line==NULL class), copy empty selection
- [x] Resize to 1x1 and 500x200; resize dedup; feed after dispose; detach/reattach session

**Verification:** focused filters (headless Avalonia where needed).
**Dependencies:** T1. **Files:** 3 test files. **Scope:** M.

## T6: Desktop VM unhappy paths

**Description:** Extend QuickConnect/Terminal/MainWindow VM tests.

**Acceptance criteria:**
- [x] Connect validation: empty host/username, port bounds, nonexistent key path → ErrorMessage, no tab created
- [x] Failed connect → tab shows disconnect banner, Reconnect uses fresh bundle; host-key Reject → no session leak; secret-dialog cancel → clean abort
- [x] Close last tab returns to QuickConnect; close during connect cancels cleanly; double-click stale profile after deletion

**Verification:** `dotnet test tests/LightSshClient.Desktop.Tests/...`.
**Dependencies:** T1. **Files:** 3 test files. **Scope:** M.

## Checkpoint A (after T2–T6)
- [x] Build 0 warnings; all unit tests green; commit per task done
- [x] Review unhappy/happy ratio per test file ≥ 2:1 for new coverage

## T7: Random-byte robustness (fuzz)

**Description:** Unit: seeded PRNG 64 KiB fed through `TerminalBridge` in
random slice sizes (1..4096) under watchdog; invariants: no exception, cursor
in bounds, YBase/YDisp consistent, parser accepts valid sequence afterwards.
Rig: `dd if=/dev/urandom bs=1024 count=64` scenario in RigProbe; pass = stream
completes <30 s, shell responsive afterwards (`echo FUZZ_OK`), Ctrl+C works.

**Acceptance criteria:**
- [x] Unit fuzz deterministic (fixed seed list, ≥5 seeds), mangled output allowed
- [x] Rig scenario `urandom-fuzz` PASS; hang/crash = fail with captured tail saved to %TEMP%

**Findings (2026-11-22):** rig stream+marker 499 ms; engine logs
`ERROR: Unknown EXECUTE code` for random C1 bytes (diagnostic noise, no crash —
known gap: unhandled C1 execute codes logged by vendor parser).

**Verification:** focused unit filter + `dotnet run --project tools/RigProbe -- urandom`.
**Dependencies:** T4 (parser recovery). **Files:** 1 test file + RigProbe/Program.cs. **Scope:** M.

## T8: vttest menu 1 — cursor movements (items 1–4)

**Description:** RigProbe scenario driving `vttest -c cmdfile` (menu 1) or
capture/replay fallback. Assert: E/*/+ frames at 80 cols (item 1), 132-col
variant engine-level with `Allow80To132` (item 2), cursor-control chars inside
ESC sequences (item 3), leading zeros in params (item 4). Items 3–4 also as
offline unit tests.

**Acceptance criteria:**
- [x] `vttest-menu1` scenario PASS (live rig, sequential-drive navigation)
- [x] Unit tests: `CSI 007H` == `CSI 7H`; embedded CR/BS inside sequences per xterm behavior

**Findings (2026-11-22):**
- vttest 2.7 menu 1 runs ALL items sequentially on one entry; CR advances
  item → item → main menu. `-c cmdfile` replay unusable (needs `-l` log + TTY).
- Vendor fix 1: DECALN (`ESC #8`) was unregistered — E-fill now implemented
  (current SGR attrs, cursor home, margins/origin reset).
- Vendor fix 2: DECCOLM `?3h/?3l` called `Reset()` which cleared
  `Allow80To132` — only the FIRST switch ever worked. Permission restored
  after Reset in both branches (`TerminalModeSetExtensions`).
- Vendor fix 3: DECCOLM must erase screen + drop scrollback + home cursor
  (DEC spec), not reflow — `Terminal.Reset()` now clears buffer (was mangling
  132→80 E-fill into scrollback). RIS shares the path.
- C# quirk: `"\x1bc"` parses as greedy hex U+01BC — concatenate `"\x1b" + "c"`.
- Tests: `VttestCursorTests` (9) + `DeccolmClearRegressionTests` (2);
  RigProbe scenarios `vttest-menu1`, `vttest-menu1-replay` (offline forensic).

**Dependencies:** T1. **Files:** RigProbe + 1 test file. **Scope:** M.

## T9: vttest menu 2 — screen features (items 5–15, 48–50; SGR 16–47 unit-level)

**Description:** Wrap mode 3 identical lines (5), tab set/reset (6), DECCOLM
light/dark (7–10, engine-level), scroll variants (11–14; smooth scroll = known
gap, jump only), origin mode 2 parts (15), save/restore cursor AAAA/lines/
diamonds (48–50). SGR distinctness matrix (16–47) as attribute-flag unit tests
(rendering distinctness: bold/underline/blink/inverse combinations).

**Acceptance criteria:**
- [x] `vttest-menu2` scenario PASS (11 screens: wrap/tabs/DECCOLM light+dark/
      scroll/origin/SGR dark+light/save-restore); smooth-scroll gap recorded (T11)
- [x] SGR combination matrix test: all 16 flag combos produce distinct attribute values

**Findings (2026-11-22):**
- Vendor fix 4: `TranslateToString` emitted U+0200 (null-cell placeholder rune)
  as 'Ȁ' garbage in extracted text — null cells (Code 0) now map to spaces.
- Vendor fix 5: origin-mode CUP outside the scroll region (vttest sends CUP 99)
  indexed past the buffer in Print → crash. `SetCursor` now clamps origin-mode
  rows to ScrollBottom (xterm behavior).
- Vendor fix 6: DECOM (?6h/?6l) now homes the cursor on set/reset (xterm).
- Tests: `VttestScreenTests` (9). SGR flags bit order == combo order
  (BOLD=1, UNDERLINE=2, BLINK=4, INVERSE=8); ?5h light bg = CurAttr palette
  concern, not flags. Suite 224/224.

**Dependencies:** T8. **Files:** RigProbe + 1–2 test files. **Scope:** M.

## T10: vttest menu 3 — character sets (items 51–54)

**Description:** UK pound vs US `#` in 3rd position (51–52), SO/SI G1 shift
(53), DEC special graphics real glyphs U+2500-range not ASCII simulation (54).
Unit tests + rig scenario via vttest menu 3.

**Acceptance criteria:**
- [x] `ESC ( A` vs `ESC ( 0` + SO/SI produce correct runes in buffer
- [x] `vttest-menu3` PASS

**Findings (2026-11-22):** vendor fix 7 — DEC supplemental designators `ESC (1`
/ `ESC )2` (alternate ROM graphics, used by vttest menu 3) were unregistered →
"Unknown ESC code" log noise; `CharSets.All['1'] = All['0']`. Tests:
`VttestCharsetTests` (24 incl 17-glyph DEC graphics theory). Menu 3 draws all
evidence on one screen — rune-level assertions are the gate. Suite 248/248.

**Dependencies:** T1. **Files:** RigProbe + 1 test file. **Scope:** S.

## T11: Known-gap register (vttest menu 4 / items 55–64 — SKIPPED per user 2026-11-22)

**Description:** Double-height/width are empty stubs in InputHandler — NOT
supported. User decision: ignore tests for now (no no-crash tests either).
Record gap in score card + plan (0.2.0 candidate). Rekey substitute
(>window-size transfer + documentation) approved by user.

**Acceptance criteria:**
- [x] Gap register lists: double-size chars (tests skipped), VT52, answerback/ENQ, LEDs, smooth scroll, DECRCRA
- [x] `vttest-menu4` documented SKIP (unsupported)

**Findings:** gap register lives in `docs/prompt/0.1.1/vttest-scorecard.md`
(§ Gap register, 7 entries incl. printer passthrough).

**Dependencies:** none. **Files:** score card doc. **Scope:** XS.

## T12: Score card remainder + filled score card

**Description:** Cover remaining supported items not in T8–T11: keyboard
(67–69, 71–72, 76 via KeyMapper), reports (78–84: LNM, DSR5/6, DA1, DECRQSS),
VT102 insert/delete (89–92, 94–98, 100 at 80/132 engine-level), RIS/DECSTR
(105), underline/blink rendering (102–103, existing renderer). Produce
`docs/prompt/0.1.1/vttest-scorecard.md` from `docs/VT100-test.md` template:
every item marked PASS / GAP / N/A with test name or scenario as evidence.

**Acceptance criteria:**
- [x] All supported items have a named test/scenario; unsupported marked GAP with reason
- [x] Score card committed with numeric score + gap list

**Findings (2026-11-22):** score 64/100 + 3 extra = 67. Vendor fixes 8–10:
(8) LNM mode 20 set/reset wired to `Options.ConvertEol` (was no-op stub);
(9) `cursorHidden` private field desynced from `CursorHidden` property —
unified to property (RIS never un-hid cursor); (10) `Reset()` now restores
full-screen scroll region + margins (Setup only reset modes). Tests:
`VttestReportsAndEditingTests` (19). Suite 267/267. Scorecard:
`docs/prompt/0.1.1/vttest-scorecard.md`.

**Dependencies:** T8–T11. **Files:** 2–3 test files + scorecard doc. **Scope:** M.

## Checkpoint B (after T7–T12)
- [x] Full rig suite green (21/21); unit suite green (267/267); score card committed

## T13: ncurses-examples rig scenarios

**Description:** RigProbe scenarios launching curated
`/usr/libexec/ncurses-examples` binaries as testbash: `ncurses` (next/prev
paging + q), `test_sgr` (attribute screen), `test_vidputs`/`test_vid_puts`
(non-interactive capability exerciser), `worm`/`rain`/`tclock` (timed animation,
q/Ctrl+C exit), `dots` (auto-run). Assert: alt-screen entered, expected marker
text present, clean exit restores shell, no parser error flood.

**Acceptance criteria:**
- [x] ≥6 ncurses scenarios PASS; each exits cleanly (shell echo marker after)
- [x] Any rendering bug found → vendor/bridge fix + offline regression test

**Findings (2026-11-22):** 7 scenarios PASS (vidputs/sgr/demo/worm/rain/tclock/
dots), rig 28/28. Vendor fix 11: parameterless numeric OSC (ncurses exit sends
`OSC 104 BEL`, no `;`) was logged mal-formed — parser now dispatches bare
numeric ids; color-manipulation OSCs (4/10–19/104–116) registered as silent
no-ops (fixed palette; kills exit-time log flood). Tests:
`NcursesRegressionTests` (6). Driver lessons: quit keys BEFORE shell probe
(probe bytes get eaten by live programs); test_sgr/dots auto-exit; wait for
normal-buffer restore before probing. C# gotcha re-confirmed: `"\x07after"`
parses as U+07AF+'ter' — always concatenate after BEL. Suite 273/273.

**Dependencies:** T7. **Files:** RigProbe/Program.cs (+ fixes). **Scope:** M.

## T14: PuTTY changelog terminal regressions

**Description:** Offline regression tests named for changelog entries:
`ESC[0m` must not reset scrollback viewport (0.80); OSC crash forms + title
with UTF-8 0x9C byte + title flood bounded (0.78/0.77/0.75); alt-screen cursor
restore position (0.74/0.59); double-width wrap edges (0.79/0.82);
`CSI 13 t` no invalid response (0.65); `CSI 3 J` clears scrollback (0.59);
bracketed-paste delimiter placement (0.73); clear-scrollback × selection (0.73).

**Acceptance criteria:**
- [x] ≥8 named regression tests; each cites PuTTY version in doc comment
- [x] Failures found are fixed (vendor edit) before commit

**Findings (2026-11-22):** `PuttyTerminalRegressionTests` (12 tests, versions
0.59/0.65/0.73/0.74/0.75/0.77/0.78/0.79/0.80/0.82). No engine fixes needed —
all bug classes already clean. Documented behavior: raw 0x9C terminates OSC
even mid-UTF-8 (byte-wise parser, xterm-compatible; U+009C in title → early ST
+ replacement char, recovery verified). User-scrolled YDisp stays put on new
output (text lands at cursor row, not viewport). Suite 285/285.

**Dependencies:** T4, T5. **Files:** 1–2 test files (+ engine fixes). **Scope:** M.

## T15: PuTTY changelog transport regressions + dependency verification

**Description:** Truncated/malicious key no tight loop (0.76/0.85 — overlaps
T3, add timing bound); auth banner delivered when server closes immediately
(0.79, rig or fake); connect timeout at login prompt no hang (0.83, rig
blackhole scenario); kex-strict/Terrapin + rsa-sha2 padding: verify SSH.NET
2026.0.1 behavior, document as covered-by-dependency (no client code exists);
>window-size bidirectional transfer no stall (checklist §5).

**Acceptance criteria:**
- [x] Timing-bound tests (≤10 s watchdogs) green; rig `connect-timeout` scenario PASS
- [x] SSH.NET verification findings recorded in docs + memories

**Findings (2026-11-22):** `PuttyTransportRegressionTests` (5: immediate-close
0.79, silent-server timeout 0.83, 8 MB pre-auth garbage 0.76/0.85, algorithm
inventory + strict-kex pins). Rig: `big-transfer` (4 MB down + 256 KB up, md5
verified both ways) + `connect-timeout` (SshOperationTimeoutException at
10.02 s; rig port 2299, exact-pattern pkill cleanup verified). Rig port 2222
is dropbear — avoid. SSH.NET strings are UTF-16 in assembly (ASCII scans give
false negatives). Verification doc: `docs/prompt/0.1.1/sshnet-verification.md`
(strict-kex since 2024.1.0 #1366; rsa-sha2 padding 2026.0.1 #1855; version-
exchange cap GHSA-h5q6-2gr6-3g3m). Suite 290/290; rig 30/30.

**Dependencies:** T3. **Files:** Ssh tests + RigProbe + docs. **Scope:** M.

## T16: SSH checklist missing cases

**Description:** Annotate `docs/ssh_client_test_checklist.md` copy in
`docs/prompt/0.1.1/` — every item: covered (test name) / added (this task) /
N/A (scope). Add tests for: known_hosts keyed on host+non-22 port; weak
host-key algorithm policy (document SSH.NET defaults); graceful disconnect
sends SSH_MSG_DISCONNECT + no task/socket leak; cancel mid-handshake cleanup;
error/log sanitization (no secrets in exception messages); oversized auth
prompt bounded.

**Acceptance criteria:**
- [x] Every checklist line annotated; N/A items cite architecture scope rule
- [x] ≥6 new tests (port-keyed lookup, disconnect cleanup, cancellation, sanitization, prompt bounds, algorithm policy)

**Findings (2026-11-22):** `SshChecklistGapTests` (6). Vendor edit:
`AuthenticationPromptBridge.MaxPromptLength = 4096` — oversized server prompts
truncated for UI display (answer flows in full). Annotated checklist:
`docs/prompt/0.1.1/ssh-checklist-annotated.md` (N/A: agent→0.1.4, forwarding/
SFTP/exec/termios/auto-reconnect/certs per architecture scope). Suite 296/296.

**Dependencies:** T3, T15. **Files:** 2 test files + annotated checklist. **Scope:** M.

## T17: Release wrap-up

**Description:** Update README/AGENTS Current State + test counts, docs/usage.md
if behavior changed, Serena memories (`core`, `task_completion`,
`test_environment`), tick 0.1.1 gates in copied roadmap. Release build + tests
+ full RigProbe re-run. Commit; tag `v0.1.1`.

**Acceptance criteria:**
- [x] Debug + Release 0 warnings; all tests green both configs; rig suite green
- [x] Docs/memories current; tag created

**Findings (2026-11-22):** urandom-fuzz flake root-caused via full-stream capture
(`%TEMP%\urandom-fail-stream.bin`) + new offline `urandom-replay` rig scenario
(min/tail/whole/sliced modes). Four distinct causes fixed as vendor edits:
1. Engine diagnostics flooded the console under the parser lock (30 s stalls) —
   `TerminalOptions.EnableLogging` opt-in, default off.
2. `OscPut` scan read `data[len]` (next slice's byte) and started at `i` —
   now `j >= len` bound, scan from `i+1` (xterm.js parity).
3. Raw 0x80–0x9F bytes acted as C1 controls: random 0x98/0x9E opened SOS/PM/APC
   strings that swallowed shell output. UTF-8-mode C1 semantics adopted
   (xterm.js parses decoded codepoints): the whole 0x80+ range remaps to
   NonAsciiPrintable in every state; raw-C1 table rules unreachable. Stray raw
   0x80–0x9F in Print decode to U+FFFD (upstream passed raw value →
   ConsoleWidth=0 → combining-char overwrite of the previous glyph).
4. Print UTF-8 decoder blindly grabbed n−1 bytes: lead+CR (`C4 0D`) swallowed
   the CR into U+FFFD, misaligning the marker. Now validates continuations
   (0x80–0xBF), requeues non-continuations in order via a pending queue.
Scenario-side: random streams legitimately designate DEC charsets (ESC ( =
Swiss: `_`→è) — the marker echo now resets G0 (`printf '\033(B\017'`) first;
replay appends the same reset to the capture. Suite 300/300 Debug+Release
(15 Core + 43 Ssh + 205 Terminal + 37 Desktop); rig 31/31; urandom-fuzz 10/10
consecutive reruns. New tests: `Utf8LeadFollowedByControl_ControlStillExecutes`,
reworked `C1StringStates_HighBytes_SwallowedUntilTerminator` (ESC ^ APC).

**Dependencies:** all. **Scope:** S.

## Checkpoint C (final)
- [x] All acceptance criteria met; score card + annotated checklist committed
- [x] Human review before tagging (user directive: proceed with recommended
      action on open questions; all gates machine-verified green)
