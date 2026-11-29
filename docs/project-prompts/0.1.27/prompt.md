# 0.1.27 Plan - fuzz report triage + REP OOB fix

Source spec: `docs/project-prompts/0.1.27-fuzz-report-triage.md`.

### 0. Research gate
* deepwiki llvm/llvm-project + Metalnem/sharpfuzz (verified 2026-11-26): libFuzzer flags -flag=value, corpus positional, -dict=FILE; Fuzzer.LibFuzzer.Run(ReadOnlySpanAction) has no settings object -> tools/fuzz.ps1 is syntax truth; do not invent flags.
* Batch A read-only verification (done): XtermEngine/Terminal.cs:840-854 MatchColor is nearest-256 matcher (no NotImplementedException); InputHandler.cs:834-872 truecolor guard present; FuzzCrashRegressionTests.cs:175 replays crash-69b76b43... (different artifact, same root cause).
* Batch A timestamp proof: publish-{terminal,cli,json,agent} DLLs LastWriteTime 19:02-19:42 local; fix 8b1faf6 @ 20:21:47; HEAD f7e47f6 @ 20:46:38 -> all 4 reports pre-fix.
* Batch B freshness proof (read-only 2026-11-27): publish-terminal/LightSshClient.Terminal.dll LastWriteTime 27.11.2026 08:36:47 > 0.1.26 T5 commit 06def2f @ 08:35:08; run dir 20261127-083631-terminal (script start 08:36:31); other publish dirs cli 08:38:03, json 08:58:30, agent 09:18:44, sshconfig 09:39:12; HEAD at run 06def2f (later HEAD 67dfa0d @ 10:42:48 docs-only) -> Batch B crash is NOT stale-binary mis-triage.
* Batch B code inspection (read-only): src/LightSshClient.Terminal/XtermEngine/InputHandlers/InputHandler.cs:1000-1076 RepeatPrecedingCharacter (REP handler registered :72). Guards present: cursor/X :1013, prev-cell lookup :1019-1023, count clamp :1028-1034, wrap-off break :1038-1045, main glyph write :1057-1062. Unguarded candidates: wide-glyph spacer loop :1066-1070 (`line[buffer.X++]` after X reaches line.Length), `line[prev]` :1021 when line.Length < Cols, `buffer.Lines[++buffer.Y]` :1051, `buffer.Lines[buffer.YBase+buffer.Y]` :1054. Trigger in artifact: repeated `ESC[?2096b` (CSI ? 2096 b -> REP pars[0]=2096), interleaved with wide UTF-8 glyph bytes `F0 BF 91 82` and private modes `ESC[?69h`, `ESC[?2096b`, `ESC[?2192s`.
* AGENTS.md directive: every fixed fuzz crash gets a unit test (FuzzCrashRegressionTests / ParserRobustnessTests). Existing REP regressions: :54 crash-4808a807..., :79 crash-03e8c9879...

### 1. Triage record (T1)
* Batch A (stale pre-fix binaries; no code fix):
  * agent 20261126-194251: exit 0, NO FINDINGS, 8549634 runs/1201 s, ft 257->258, cov: 2 (native-shim artifact, documented 0.1.5) -> clean.
  * json 20261126-192240: exit 0, NO FINDINGS, 79152 runs/1201 s, ft 223->235, exec/s 65 (temp-file IO, documented), recommended-dictionary binary blob is a suggestion only -> clean.
  * cli 20261126-190228: exit 0, NO FINDINGS, 18412157 runs/1201 s, ft 844 -> clean.
  * terminal 20261126-185959: exit 77, 1 artifact crash-2e7d8ff657aa29aa0602e79afb57e326497b886b (19 B, sha256 1C385FCCED8C178767CC41889BD08B072C6493BC32ACDE726F57CBB08CD988E2, input \x1b[38;2\x1b[38;2;;9;;9m). Stack: MatchColor -> CharAttributes -> EscapeSequenceParser -> TerminalTarget.cs:37. Pre-fix stub; current source cannot throw there. Report "duration_seconds: 1200" is requested param; actual death at #114173 (~131 s) -> fix reporting in T5.
  * No committed crash artifacts exist (tools/fuzz-findings/** gitignored; 0.1.24 T6 deferred); findings stay in gitignored tools/.fuzz/runs/**.
* Batch B (fresh current-HEAD re-run; 5 targets; 4 clean):
  * cli 20261127-083758: exit 0, NO FINDINGS, 21004479 runs/1201 s, ft 1014, DONE #21004479, cov: 2, recommended-dictionary suggestions -> clean.
  * json 20261127-085807: exit 0, NO FINDINGS, 67486 runs/1201 s, ft 329 -> clean.
  * agent 20261127-091835: exit 0, NO FINDINGS, 7669237 runs/1201 s, ft 258 -> clean.
  * sshconfig 20261127-093848: exit 0, NO FINDINGS, 10650671 runs/1201 s, ft 723 -> clean.
  * terminal 20261127-083631: exit 77, FINDINGS, requested duration_seconds: 1200, max_len 65536, 1 artifact crash-ee53a7481c6beb109d0c8ce284708415693077d5 (624 B, sha256 F8D39C062CFC6FA658D600E2C53700AEDE180B6728B930A8EF513B009F3672A3). Campaign: Seed 993766734, Dictionary 141 entries, seed corpus 21252 files (min 1 B, max 1574 B, total 3241539 B, rss 35 Mb), INITED #21253 ft 22907; death at #80151 (ft 22981, corp 3978/830Kb, ~68 s @ ~1178 exec/s, NOT 1200 s), MS: 3 CopyPart-CrossOver-CrossOver, base unit 5a6fdb56095c13526f09417810bf2fa6eb333dad, PID 27800. Stack: System.IndexOutOfRangeException: Index was outside the bounds of the array -> XtermSharp.InputHandler.RepeatPrecedingCharacter(Int32[] pars) -> XtermSharp.EscapeSequenceParser.Parse(Byte* data, Int32 len) -> LightSshClient.Fuzz.Targets.TerminalTarget.Run(ReadOnlySpan`1 data) tools/LightSshClient.Fuzz/Targets/TerminalTarget.cs:37 -> SharpFuzz.Fuzzer.LibFuzzer.Run(ReadOnlySpanAction, Boolean); libFuzzer "==27800== ERROR: libFuzzer: deadly signal" / "SUMMARY: libFuzzer: deadly signal". Replay: tools/fuzz-repro.ps1 -Target terminal -InputFile tools\.fuzz\runs\20261127-083631-terminal\findings\crash-ee53a7481c6beb109d0c8ce284708415693077d5. -> REAL current-code bug; fix in T3; Batch A stale-binary explanation does NOT apply.

### 2. Re-run matrix on current HEAD (T2, executed 2026-11-27)
* Command: tools/fuzz-all.ps1 -Seconds 1200, fresh publish+instrument (no -NoInstrument); verify publish DLL LastWriteTime > 0.1.26 T5 commit 06def2f.
* Result: 4/5 clean (cli, json, agent, sshconfig); terminal FINDINGS (Batch B crash). Original T2 acceptance (4/4 exit 0; terminal REPRO-CLEAN) NOT met -> earlier expectation applies only to the 19 B MatchColor variant: tools/fuzz-repro.ps1 -Target terminal -InputFile tools/.fuzz/runs/20261126-185959-terminal/findings/crash-2e7d8ff657aa29aa0602e79afb57e326497b886b -> REPRO-CLEAN (script rebuilds uninstrumented). Do not conflate with crash-ee53a748...
* Post-fix: repeat tools/fuzz-all.ps1 -Seconds 1200 with fresh publish -> 5/5 exit 0, NO FINDINGS, ft > 0; record run dirs + HEAD sha.

### 3. Fix REP OOB in vendored parser (T3, NEW - required)
* Target: src/LightSshClient.Terminal/XtermEngine/InputHandlers/InputHandler.cs:1000-1076, RepeatPrecedingCharacter (CSI Ps b / REP).
* Primary suspect: spacer loop :1066-1070 writes `line[buffer.X++]` without re-check after main-cell guard :1061; wide glyph at last cell -> write at index line.Length -> IndexOutOfRangeException. Secondary: `line[prev]` :1021 when line.Length < terminal.Cols; `Lines[++buffer.Y]` :1051 / `Lines[buffer.YBase+buffer.Y]` :1054 under hostile scroll region / YBase state.
* Fix shape: clamp/re-check X against line.Length before every cell write (main + spacer); guard prev >= line.Length -> return; guard row indexes against buffer.Lines.Count; keep count clamp :1028-1034 and wrap-off break :1038-1045 intact. No valid-input behavior change; hostile stream must not throw.
* Verify: fuzz-repro crash-ee53a748... -> REPRO-CLEAN after fix; durable unit test in T4; build/tests per §7.

### 4. Lock in crash inputs durably (T4)
* New (T3 bug): inline synthetic case in tests/LightSshClient.Terminal.Tests/FuzzCrashRegressionTests.cs (or ParserRobustnessTests), derived from the 624 B artifact and minimized to `ESC[?2096b` + wide glyph + hostile private modes; feed via TerminalTarget.Run input-derived slicing (helper ReplayArtifact :194-220) under bridge lock; assert no throw + X in [0,Cols], Y in [0,Rows-1]. Rationale: artifacts gitignored -> inline bytes are the durable regression; existing REP tests :54 crash-4808a807... / :79 crash-03e8c9879... cover different artifacts.
* Earlier (Batch A): inline synthetic case for the 19 B MatchColor variant: bytes 1B 5B 33 38 3B 32 1B 5B 33 38 3B 32 3B 3B 39 3B 3B 39 6D (\x1b[38;2\x1b[38;2;;9;;9m), same slicing; assert no throw + invariants. Existing CrashArtifact_MatchColorTruecolor_NoCrash (:175) replays crash-69b76b43... (40 B), not this interrupted-CSI variant.
* Do NOT commit crash artifacts to tools/fuzz-findings/ (gitignored, 0.1.24 T6 deferred); inline inputs sufficient.

### 5. Report provenance fix (T5)
* tools/dev.ps1 findings-for-agent.md writer (line ~165): add headers source_commit=$(git rev-parse --short HEAD), published_at (publish-dir DLL LastWriteTime), started_at, finished_at, elapsed_seconds ACTUAL (stopwatch), requested_seconds separate; flag stale runs when publish predates HEAD commit; optionally derive crash iteration/elapsed from campaign.log.
* Root cause of Batch A mis-triage: no provenance in report; docs/project-prompts/0.1.5/fuzz-report.md already warned stale logs caused mis-triage. Batch B proved the converse: fresh binaries + same missing provenance -> "duration_seconds: 1200" on a run that died at #80151 (~68 s). Keep the terse PASS/FAIL summary unchanged.

### 6. Non-goals / To Do
* Product code change to MatchColor: already fixed in 0.1.24 (nearest-256 matcher); no fix needed -> deferred (none).
* New REP OOB fix: IN SCOPE (T3); vendored-engine robustness only, no new product feature.
* Committing fuzz crash artifacts + CI fuzz gate: .gitignore excludes tools/fuzz-findings/** and 0.1.24 T6 deferred -> deferred.
* Native libFuzzer options file / SharpFuzz settings object: verified unsupported; config lives in wrapper layer (earlier 0.1.26 payload) -> deferred.
* Changing build/test gates: no product behavior change; build+tests remain gates -> not a gate change.

### 7. Verification & acceptance criteria
* dotnet build LightSshClient.slnx -c Debug (0 warnings) then dotnet test LightSshClient.slnx --no-build (green, incl T4 inline regressions).
* fuzz-repro on crash-ee53a748... -> REPRO-CLEAN after fix; fuzz-repro on crash-2e7d8ff... -> REPRO-CLEAN.
* tools/fuzz-all.ps1 with fresh publish -> 5/5 exit 0, NO FINDINGS, ft > 0; report headers show current HEAD sha; no stale-binary mismatch.
* docs/project-prompts/0.1.27/fuzz-report.md records Batch A (stale, pre-0.1.24 fix) and Batch B (post-0.1.26, fresh) baselines: HEAD sha, run dirs, actual durations, ft values, crash-ee53a748... triage + fix; no stale "duration_seconds: 1200" on a crashed run.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
