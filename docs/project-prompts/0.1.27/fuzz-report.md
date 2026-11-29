# Fuzz report — 0.1.27 triage

## Batch A — 2026-11-26, stale instrumented binaries (pre-0.1.24 fix)
- HEAD during campaigns: `f7e47f6` (2026-11-26 20:46:38); fix `8b1faf6` @ 20:21:47; campaigns 18:59–20:03 local; publish-* DLLs 19:02–19:42 local (all pre-fix).
- Reports had no provenance: `duration_seconds: 1200` = requested, not actual. Crash artifacts gitignored (`tools/fuzz-findings/**`); inputs stay in gitignored `tools/.fuzz/runs/**`.

| target | run dir | exit | runs / elapsed | ft | verdict |
| --- | --- | --- | --- | --- | --- |
| agent | 20261126-194251-agent | 0 | 8549634 / 1201 s | 257→258 | NO FINDINGS (`cov: 2` = native-shim artifact, documented 0.1.5) |
| json | 20261126-192240-json | 0 | 79152 / 1201 s | 223→235 | NO FINDINGS (~65 exec/s = temp-file IO, documented) |
| cli | 20261126-190228-cli | 0 | 18412157 / 1201 s | 844 | NO FINDINGS |
| terminal | 20261126-185959-terminal | 77 | death #114173 (~131 s, not 1200 s) | — | FINDINGS: `crash-2e7d8ff657aa29aa0602e79afb57e326497b886b` (19 B, sha256 `1C385FCCED8C178767CC41889BD08B072C6493BC32ACDE726F57CBB08CD988E2`, input `\x1b[38;2\x1b[38;2;;9;;9m`); stack MatchColor → CharAttributes → EscapeSequenceParser → TerminalTarget.cs:37. Pre-fix stub; current nearest-256 matcher cannot throw. STALE-BINARY mis-triage; no product fix. |

## Batch B — 2026-11-27, fresh current-HEAD re-run
- HEAD at run: `06def2f` (2026-11-27 08:35:08); `publish-terminal/LightSshClient.Terminal.dll` 08:36:47 local > HEAD; other publish dirs cli 08:38:03, json 08:58:30, agent 09:18:44, sshconfig 09:39:12; later HEAD `67dfa0d` @ 10:42:48 (docs-only).
- Command: `tools/fuzz-all.ps1 -Seconds 1200`, fresh publish + instrument (no `-NoInstrument`). 5 targets, 4 clean.

| target | run dir | exit | runs / elapsed | ft | verdict |
| --- | --- | --- | --- | --- | --- |
| cli | 20261127-083758-cli | 0 | 21004479 / 1201 s | 1014 | NO FINDINGS |
| json | 20261127-085807-json | 0 | 67486 / 1201 s | 329 | NO FINDINGS |
| agent | 20261127-091835-agent | 0 | 7669237 / 1201 s | 258 | NO FINDINGS |
| sshconfig | 20261127-093848-sshconfig | 0 | 10650671 / 1201 s | 723 | NO FINDINGS |
| terminal | 20261127-083631-terminal | 77 | death #80151 (~68 s @ ~1178 exec/s, NOT 1200 s) | 22981 | FINDINGS: `crash-ee53a7481c6beb109d0c8ce284708415693077d5` (624 B, sha256 `F8D39C062CFC6FA658D600E2C53700AEDE180B6728B930A8EF513B009F3672A3`). Seed 993766734, dict 141, corpus 21252 files, INITED #21253; base unit `5a6fdb56095c13526f09417810bf2fa6eb333dad`, MS CopyPart-CrossOver-CrossOver, PID 27800. Stack: `IndexOutOfRangeException` → `XtermSharp.InputHandler.RepeatPrecedingCharacter` → `EscapeSequenceParser.Parse` → `TerminalTarget.cs:37` → SharpFuzz/libFuzzer deadly signal. REAL current-code REP OOB; stale-binary explanation does NOT apply. |

## Fix + durable regressions (0.1.27)
- T3 `src/LightSshClient.Terminal/XtermEngine/InputHandlers/InputHandler.cs` `RepeatPrecedingCharacter`: row-index guard, `prev >= line.Length` guard, wide-glyph spacer write guard (main-cell guard did not cover it), post-scroll row re-resolve + unwrapped-row guard. Count clamp and wrap-off break unchanged; no valid-input behavior change.
- T4 `tests/LightSshClient.Terminal.Tests/FuzzCrashRegressionTests.cs`: inline `Rep_WideGlyphSpacerPastRowEnd_NoCrash` (hostile right margin, wide glyph at last cell, REP 2096) and `SgrTruecolorInterrupted_NoCrash` (19 B interrupted-CSI MatchColor variant). No crash artifacts committed.
- T5 `tools/dev.ps1` findings-for-agent.md writer: headers `source_commit`, `source_commit_time`, `source_code_commit`, `source_code_commit_time`, `published_at`, `stale_binaries`, `started_at`, `finished_at`, `requested_seconds`, `elapsed_seconds` (actual stopwatch). Staleness compares publish time against the newest commit touching instrumented sources (docs-only HEAD does not false-positive); publish timestamp read AFTER `fuzz.ps1` (it publishes internally). Terse PASS/FAIL summary unchanged.

## Verification (0.1.27 pass)
- `dotnet build LightSshClient.slnx -c Debug`: 0 warnings, 0 errors. `tools/dev.ps1` PowerShell parse: OK.
- `dotnet test LightSshClient.slnx --no-build`: Core 87 green, Terminal 373 green, Desktop 79 green; Ssh 104/105 — `Putty083_SilentServer_TimesOutBounded` fails (watchdog ~15–16 s vs expected <15 s). Confirmed PRE-EXISTING: fails identically at clean HEAD `67dfa0d` in a detached worktree; no Ssh files changed in this pass.
- `tools/fuzz-repro.ps1 -Target terminal` on both `crash-ee53a748...` and `crash-2e7d8ff...`: REPRO-CLEAN.
- Fresh-publish smoke campaigns (not the 1200 s gate): `20261127-141811-terminal` (requested 30 s / actual 44.2 s, ft 22991, exit 0, NO FINDINGS), `20261127-142014-terminal` (requested 20 s / actual 35.6 s, ft 22992, exit 0, NO FINDINGS; `source_commit 67dfa0d`, `source_code_commit e2f2e45`, `stale_binaries: false`).
- Full post-fix gate: `tools/fuzz-all.ps1 -Seconds 1200` (fresh publish + instrument per target) -> `campaigns: 0 failed / 5 total`, all `libFuzzer exit=0`, no new crash artifacts (newest `tools/fuzz-findings/terminal/*` still 2026-11-26). Publish DLL times 14:22–15:43 local, all after the latest instrumented-source commit `e2f2e45` (08:34:59) -> no stale-binary mismatch. Per-target (all 1201 s): terminal 1026515 runs ft 23816; cli 19756371 runs ft 1023; json 73424 ft 333; agent 8177953 ft 258; sshconfig 13001537 ft 723. `fuzz-all.ps1` invokes `fuzz.ps1` directly (no findings-for-agent.md headers); provenance headers verified in the dev.ps1 smoke reports above. §7 fuzz acceptance met; §7 test-suite acceptance still blocked by the pre-existing Ssh timeout test documented above. Log: `tools/.fuzz/fuzz-all-postfix-1200s.log`.
