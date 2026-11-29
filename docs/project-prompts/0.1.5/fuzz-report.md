# Fuzz Campaign Report — 0.1.5 (SharpFuzz + libFuzzer)

Date: 2026-11-23. Plan: `plan.md`; task log: `todo.md` (T3).
Directive: run the tools with real budget (≥60 s/target, 4 targets),
triage every finding to a fix + regression test or a documented artifact.

## Toolchain (pinned)

| Component | Version | Notes |
| --- | --- | --- |
| .NET SDK | 10.0.404 | `net10.0` |
| SharpFuzz (package + CLI tool) | 2.2.0 | `dotnet tool install --global SharpFuzz.CommandLine --version 2.2.0` |
| libfuzzer-dotnet engine | v2025.05.02.0904 | `libfuzzer-dotnet-windows.exe`, auto-downloaded by `tools/fuzz.ps1` into gitignored `tools/.fuzz/` |
| libFuzzer flags | `-timeout=10 -rss_limit_mb=2048 -max_len=65536 -dict=tools/fuzz.dict` | per campaign |

Instrumentation allowlist (spec item 2 — external libraries never
instrumented): `LightSshClient.Core.dll`, `LightSshClient.Terminal.dll`
(vendored XtermEngine IS project code), `LightSshClient.Ssh.dll`.
SSH.NET / Avalonia / SkiaSharp / NStack / SharpFuzz / driver: untouched.

Coverage note: `cov:` stays 2 (inline counters live only in the native
shim); `ft:` (PC-table features) reflects the managed instrumentation and
is the real coverage signal.

## Campaign results

Runner: `tools/fuzz-all.ps1 -Seconds 60` (initial) → fix loop →
`tools/fuzz.ps1 -Target terminal -Seconds 180` (final gate).
Logs: `tools/.fuzz/campaign-<target>.log` (gitignored).

| Target | Budget | Execs | ft | Corpus | Result |
| --- | --- | --- | --- | --- | --- |
| terminal | fix loop: 60 s ×4 + 120 s ×2 + 180 s ×2; final gate 180 s | **514,044** (final) | **14,046** | 2298/166 KB | **PASS** after 8 fixes (2,840 exec/s) |
| cli | 60 s | 1,051,522 | 749 | 131/5924 B | PASS (17,238 exec/s) |
| json | 60 s | 4,017 | 137 | 47/4004 B | PASS (65 exec/s — temp-file IO bound, not a hang) |
| agent | 60 s | 394,414 | 258 | 36/2839 B | PASS (6,465 exec/s) |

Final terminal gate (post all 8 fixes): `Done 514044 runs in 181 second(s)`,
`DONE cov: 2 ft: 14046 corp: 2298/166Kb lim: 417 exec/s: 2840 rss: 33Mb`,
exit 0, zero new findings.

## Findings — 8 real bugs, all in the vendored engine, all fixed

Every artifact replayed standalone (`tools/fuzz-repro.ps1`), root-caused,
fixed in project code, regression-tested, campaign re-run. Artifacts kept
as `tools/fuzz-findings/terminal/*.fixed.txt` (gitignored; minimized
sequences live in the regression tests).

| # | Artifact | Class | Root cause | Fix |
| --- | --- | --- | --- | --- |
| 1 | crash-83c867f9 (45 B) | stale DCS replay | `EXECUTABLES = r(0x00,0x19)` — `r()` is EXCLUSIVE of high, so 0x18 (CAN) was wrongly included; per-state DcsPassthrough DcsPut rule overrode the "anywhere" CAN-abort → pending DCS never cancelled → duplicate DECRPSS on later DSR | EXECUTABLES = 0x00–0x17, 0x19, 0x1c–0x1f (xterm.js parity); CAN/SUB Execute clears handler state; Clear action nulls dcsHandler; DcsHook miss assigns fallback; DcsUnhook nulls before Unhook (`EscapeSequenceParser.cs`) |
| 2 | crash-a90b27f3 (46 B) | IndexOutOfRange | SGR 38/48 extended color indexed `pars[i+1..i+4]` without bounds on truncated `CSI 38 m` / `CSI 38;2;1;14 m` | `i+1<l` / `i+4<l` / `i+2<l` guards + break on truncation (xterm semantics) (`InputHandler.CharAttributes`) |
| 3 | slow-unit-2dbbd3e9 (33 B) | DoS hang 5.7 s | SU/SD count unbounded — `CSI 10491049 S` looped per-line splices 10 M+ times | clamp count to scroll-region height (`ScrollUp`/`ScrollDown`) |
| 4 | timeout-b67f6ce6 (53 B) | DoS hang 24 s | IL/DL count unbounded — `CSI 333333333 L`; REP wrap-off spun full count at pinned cursor | IL/DL clamped to cursor→scroll-bottom rows; REP breaks at margin when wrap off |
| 5 | crash-2533eefc (48 B) | NullReference | `CSI 20/21 t` (report icon/window title) dereferenced `Title`/`IconTitle` before any OSC 0/1/2 — null initial state | `""` defaults (xterm reports empty title); OSC setters already null-coalesced (`Terminal.cs`) |
| 6 | crash-240d56b7 (80 B) | IndexOutOfRange | RI (`ESC M`) with cursor ABOVE a non-zero scroll region (DECSTBM homes to 0,0 < top) decremented Y to −1 → `Lines[-1]` on next Print | guard `Y > 0` (xterm.js parity) (`Terminal.ReverseIndex`) |
| 7 | slow-unit-86493672 (39 B) | DoS amplification 3.6 s | REP wrap-ON: `CSI 880260040 b` from 8 significant bytes wrote ~1e8 cells + a scroll per row | clamp REP to one screenful of cells — visible state converges after a region of repeats; extra iterations only churn scrollback |
| 8 | timeout-fb15e58f (32 B) | DoS hang 2.4 s | CHT/CBT count unbounded — `CSI 9999999999082953610 I` spun `NextTabStop` ~2e9 times (pins at margin after ≤Cols stops) | clamp CHT (`CursorForwardTab`) and CBT (`CursorBackwardTab`) counts to Cols |

All 7 count-driven loops in the engine are now clamped (SU/SD, IL/DL, REP
wrap-off break + wrap-on screenful, CHT/CBT).

Audited safe (no fix needed): ICH/DCH/ECH (`InsertCells`/`DeleteCells`/
`ReplaceCells` bounded by line length); DECCRA/DECRQCRA rectangles clamped
to Rows/Cols (origin-mode offset-after-clamp noted as a fidelity quirk,
not a hang or OOB).

## Driver/probe artifacts (fixed in the probe, NOT engine bugs)

1. **Recovery probe must CAN-abort before DSR.** ESC in DcsPassthrough
   legitimately unhooks a pending DCS (DEC semantics) → DECRPSS + CPR =
   two replies is CORRECT behavior, not a wedge. Probe now feeds CAN
   (0x18) before the DSR recovery check.
2. **Synchronous response sinks.** Async recording (Task.Run + bounded
   Drain) caused false crashes AND starvation under xUnit parallel load.
   Fuzz sinks record inline in `SendAsync` (completes inside `Feed`);
   no Drain/pending counters anywhere.
3. **timeout-b533743a (41 B): non-reproducible under fixed code.**
   Sibling mutation of finding 7's family; standalone replay 365 ms
   exit 0 after the REP clamp. Recorded from a campaign process whose
   instrumentation predated the fix (log/PID staleness). Renamed
   `.fixed.txt`; no code change.
4. **Stale campaign logs.** `fuzz.ps1` originally wrote no log; only
   `fuzz-all.ps1` redirected output to `campaign-<target>.log`. Direct
   `fuzz.ps1` runs left the old log in place → findings from the NEW
   process were mis-triaged against the OLD log (PID 16932 confusion).
   Fix: `fuzz.ps1` now Tees libFuzzer output to the same log path itself.

## Regression tests

`tests/LightSshClient.Terminal.Tests/ParserRobustnessTests.cs` +22 cases:
CAN/SUB DCS abort ×2, truncated SGR ×9 (Theory), huge SU/SD ×2, huge IL/DL
×2, REP wrap-off ×1, REP wrap-on ×1, huge CHT/CBT ×2, title report ×2,
RI above region ×1.
Watchdogs: <2 s per hostile-count feed; recovery probe asserts single CPR.

Flaky-test hardening (parallel-load fire-and-forget sends):
`TerminalBridgeTests.SendUserInput_ForwardsBytes` +
`DeviceStatusReport_RoutesToSession` now use bounded 5 s waits.

## Gates after fixes

- Unit suite: **452/452** (71 Core + 98 Ssh + 227 Terminal + 56 Desktop),
  Debug, 0 warnings (`TreatWarningsAsErrors`).
- Rig suite: **36/36** (`dotnet run --project tools/RigProbe`), re-run
  after parser changes.
- Terminal campaign: final 180 s gate **PASS** — 514,044 runs, ft 14,046,
  exit 0, zero new findings.

## Lessons (persisted to memories)

- `r(low, high)` in the vendored parser is EXCLUSIVE of high — range
  off-by-one included CAN in EXECUTABLES.
- Parser "anywhere" rules are OVERRIDDEN by later per-state rules
  (`TransitionTable.Add` overwrites); table order matters.
- Every count-driven engine loop needs a semantic ceiling (region height,
  rows-to-bottom, screenful) — hostile CSI counts are amplification DoS.
- Reply-capture fakes must record synchronously; async sinks race/starve.
- libFuzzer finding files can outlive the process that wrote them —
  verify artifact timestamps/PIDs against the current campaign before
  triaging stale logs; `fuzz.ps1` now Tees its own log per run.
- SharpFuzz replay reads args[1] literally: `Fuzz.exe <file> --target=<name>`.
- pwsh: splat arrays (no backticks after native commands),
  `$PSNativeCommandArgumentPassing='Windows'`, never name a param `$Input`.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.