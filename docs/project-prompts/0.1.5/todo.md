# 0.1.5 Task List — Extended Fuzzing (SharpFuzz)

Plan: `plan.md` (this dir). Source spec: `docs/project-prompts/0.1.5-add-more-fuzzing.md`.
Gates: `dotnet build LightSshClient.slnx -c Debug` +
`dotnet test LightSshClient.slnx --no-build` (solution unchanged by the
fuzz tool); driver builds separately. Commit per task:
`Milestone 0.1.5 - T<N> <summary>`.

## T1: Fuzz driver + targets + seeds

**Description:** `tools/LightSshClient.Fuzz/` console project (SharpFuzz
2.2.0; Core/Terminal/Ssh project refs; NOT in slnx). `Program.cs`
dispatches `--target=terminal|cli|json|agent` to `Fuzzer.LibFuzzer.Run`.
Targets per plan table; expected exceptions caught; invariant asserts
inside terminal target. Seeds `tools/fuzz-seeds/<target>/`, dict
`tools/fuzz.dict`.

**Acceptance criteria:**
- [x] Driver builds 0 warnings; standalone mode runs each seed per target (14/14)
- [x] terminal target asserts cursor/scroll invariants + DSR recovery probe
- [x] agent target catches only SshAgentException (duplex ReplyStream seam)
- [x] Seeds ≥3/target (4/3/3/4); dict covers VT/CSI/OSC/DCS/CLI/JSON/agent bytes

**Findings (2026-11-23):** SharpFuzz replay mode reads args[1] LITERALLY as the
input path → invocation must be `Fuzz.exe <inputfile> --target=<name>` (file
FIRST). SharpFuzz 2.2.0 tool+package pinned (Windows IPC verified in the
2.2.0 commit). Agent target needs a duplex Stream (MemoryStream(writable:false)
throws NotSupportedException on the request write). DebugLog.Level=Off in
targets (stderr floods kill throughput, 0.1.1 lesson).

**Dependencies:** none. **Files:** `tools/LightSshClient.Fuzz/*`,
`tools/fuzz-seeds/*`, `tools/fuzz.dict`. **Scope:** M.

## T2: Scripts + bootstrap

**Description:** `tools/fuzz.ps1` (publish → instrument ALLOWLIST only →
libfuzzer-dotnet run, findings dir, time/len/rss/timeout flags),
`tools/fuzz-all.ps1` (4 targets, terse summary), `tools/fuzz-repro.ps1`
(standalone replay). `.gitignore`: `tools/.fuzz/`, `tools/fuzz-findings/`,
driver bin/obj. Bootstrap: sharpfuzz tool 2.2.0 + libfuzzer-dotnet
v2025.05.02.0904 download documented in script header + report.

**Acceptance criteria:**
- [x] fuzz.ps1 instruments ONLY Core/Terminal/Ssh dlls (allowlist array; never SSH.NET/Avalonia/NStack)
- [x] Short campaign (10 s) end-to-end: 28870 runs, ft 5277, exit 0
- [x] repro script replays a seed standalone (REPRO-CLEAN)

**Findings (2026-11-23):** pwsh 7.6 GOTCHAS: (1) backtick line-continuation
after a native command corrupts arg passing → use splatting array;
(2) `$PSNativeCommandArgumentPassing='Windows'` set for -name=value flags;
(3) `$Input` is a pwsh automatic variable — param renamed `$InputFile`.
libfuzzer-dotnet child = published apphost exe (`--target_path=<exe>`,
`--target_arg=--target=<name>`), avoids dotnet+dll quoting. Engine
auto-downloads to tools/.fuzz/ when missing. cov: stays 2 (inline counters
only in the native shim) but ft (PC-table features) reflects managed
instrumentation — ft is the real coverage signal here.

**Dependencies:** T1. **Files:** `tools/*.ps1`, `.gitignore`. **Scope:** M.

## T3: Run campaigns + triage (user directive: run the tools)

**Description:** `fuzz-all.ps1 -Seconds 60` (≥60 s/target, ≥4 targets).
Record execs/coverage/findings in `docs/prompt/0.1.5/fuzz-report.md`.
Crashes: minimize → fix project code → regression test in matching test
project → re-run campaign. Hangs/timeouts triaged the same way.

**Acceptance criteria:**
- [x] All 4 campaigns executed with real budget; report written
- [x] Every finding fixed + regression-tested OR documented as driver artifact
- [x] Unit suite + rig suite green after fixes

**Findings (2026-11-23):** 8 real bugs found + fixed, all in vendored engine:
1. crash-83c867f9: `EXECUTABLES` range `r(0x00,0x19)` = 0x00–0x18 wrongly
   INCLUDED CAN → DcsPassthrough DcsPut swallowed CAN, pending DCS never
   aborted → stale DECRQSS handler replayed duplicate DECRPSS. Fix: exclude
   0x18/0x1a from EXECUTABLES (DEC anywhere rules win); + CAN/SUB handler
   cleanup, Clear-action handler null-out, DcsHook fallback assignment,
   DcsUnhook null-before-Unhook.
2. crash-a90b27f3: SGR 38/48 extended-color indexed `pars[i+1..i+4]` without
   bounds → IndexOutOfRangeException on truncated `CSI 38 m` etc. Fix:
   length guards + break on truncated tail (xterm semantics).
3. slow-unit-2dbbd3e9: SU/SD count unbounded (CSI 10491049 S → 5.7 s/33 B).
   Fix: clamp to scroll-region height.
4. timeout-b67f6ce6: IL/DL count unbounded (CSI 333333333 L → 24 s/53 B);
   REP wrap-off spun full count at pinned cursor. Fix: clamp IL/DL to
   cursor→scroll-bottom rows; REP breaks at margin when wrap off.
5. crash-2533eefc: CSI 20/21 t (report icon/window title) NRE — Title/
   IconTitle null before any OSC 0/1/2. Fix: "" defaults (xterm reports
   empty title); OSC setters already null-coalesced.
6. crash-240d56b7: RI (ESC M) with cursor ABOVE a non-zero scroll region
   (DECSTBM homes to 0,0 < top) decremented Y to -1 → Lines[-1] on next
   Print. Fix: guard Y > 0 (xterm.js parity).
7. slow-unit-86493672: REP wrap-ON amplification — CSI 880260040 b wrote
   ~1e8 cells + a scroll per row (3.6 s/39 B). Fix: clamp REP to one
   screenful of cells (visible state converges; extra churns scrollback).
8. timeout-fb15e58f: CHT/CBT tab count unbounded — CSI 9999999999082953610 I
   spun NextTabStop ~2e9 times (2.4 s/32 B; pins at margin after ≤Cols
   stops). Fix: clamp CHT and CBT counts to Cols.
All 7 count-driven loops in the engine now clamped (SU/SD, IL/DL, REP ×2
paths, CHT/CBT); ICH/DCH/ECH + DECCRA/DECRQCRA audited bounded.
Tooling fix: fuzz.ps1 now Tees its own campaign log (direct runs left the
fuzz-all-written log stale → mis-triage of a newer finding against an old
log; timeout-b533743a was that stale-family artifact, replay 365 ms clean).
Driver artifacts fixed in the probe itself: recovery probe now CAN-aborts
before DSR (ESC alone legitimately unhooks pending DCS → DECRPSS+CPR=2
replies is CORRECT engine behavior, not a wedge); sinks record synchronously
(thread-pool recording + bounded Drain starved under parallel test load).
Regression tests: ParserRobustnessTests +22 (CAN/SUB DCS abort ×2, truncated
SGR ×9, huge SU/SD ×2, huge IL/DL ×2, REP wrap-off ×1, REP wrap-on ×1,
huge CHT/CBT ×2, title report ×2, RI above region ×1).
ICH/DCH/ECH audited: bounded by line length, safe. DECCRA/DECRQCRA audited:
rectangles clamped to Rows/Cols, safe (origin-mode offset-after-clamp noted,
not a hang). Suite 430→452 (71 Core + 98 Ssh + 227 Terminal + 56 Desktop).

**Dependencies:** T2. **Files:** findings-driven; `fuzz-report.md`. **Scope:** L.

## T4: Release wrap-up

**Description:** Version 0.1.5; README/AGENTS/usage (fuzzing section)/docs
index; Serena memories; Release build+tests; commit; tag v0.1.5.

**Acceptance criteria:**
- [x] Debug + Release 0 warnings; all tests green both configs; rig green
- [x] Docs/memories current; tag created

**Findings (2026-11-23):** Debug 452/452 + Release 452/452 (71 Core + 98 Ssh
+ 227 Terminal + 56 Desktop), 0 errors/warnings both configs; rig 36/36
after all 8 engine fixes. Version 0.1.5 in Directory.Build.props; README
status + fuzz commands, usage.md fuzzing section, docs/README.md index,
AGENTS.md current state, Serena memories (core/tech_stack/task_completion/
suggested_commands) updated. Roadmap proposals: `docs/roadmap-proposals.md`
(separate commit). Tag `v0.1.5`.

**Dependencies:** all. **Scope:** S.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.