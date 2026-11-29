# 0.1.5 Task List — Extended Fuzzing (SharpFuzz)

Plan: `plan.md` (this dir). Source spec: `docs/0.1.5-add-more-fuzzing.md`.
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
- [ ] All 4 campaigns executed with real budget; report written
- [ ] Every finding fixed + regression-tested OR documented as driver artifact
- [ ] Unit suite + rig suite green after fixes

**Dependencies:** T2. **Files:** findings-driven; `fuzz-report.md`. **Scope:** L.

## T4: Release wrap-up

**Description:** Version 0.1.5; README/AGENTS/usage (fuzzing section)/docs
index; Serena memories; Release build+tests; commit; tag v0.1.5.

**Acceptance criteria:**
- [ ] Debug + Release 0 warnings; all tests green both configs; rig green
- [ ] Docs/memories current; tag created

**Dependencies:** all. **Scope:** S.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.