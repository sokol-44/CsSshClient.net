# 0.1.27 TODO - fuzz report triage + REP OOB fix

Source spec: `docs/project-prompts/0.1.27-fuzz-report-triage.md`. Plan: `docs/project-prompts/0.1.27/prompt.md`.

- [x] T1: Triaged both batches. Batch A (2026-11-26, 4 reports): agent/json/cli NO FINDINGS; terminal `crash-2e7d8ff...` (19 B interrupted-CSI MatchColor) = STALE pre-fix instrumented binaries -> no product fix. Batch B (2026-11-27 fresh, 5 reports): cli/json/agent/sshconfig NO FINDINGS; terminal `crash-ee53a748...` (624 B, `IndexOutOfRangeException` in `RepeatPrecedingCharacter`) = REAL current-code REP OOB -> fixed in T3.
- [x] T2: Re-run matrix on current HEAD: `tools/fuzz-all.ps1 -Seconds 1200` -> 4/5 clean, terminal FINDINGS; publish DLL times postdate 0.1.26 T5 `06def2f` -> not stale-binary mis-triage. Post-fix full gate `tools/fuzz-all.ps1 -Seconds 1200`: 5/5 PASS, all `libFuzzer exit=0`, no new crash artifacts; log `tools/.fuzz/fuzz-all-postfix-1200s.log`.
- [x] T3: Vendored guard in `src/LightSshClient.Terminal/XtermEngine/InputHandlers/InputHandler.cs` `RepeatPrecedingCharacter`: row-index guard, `prev >= line.Length` guard, wide-glyph spacer write guard (main-cell guard did not cover it), post-scroll row re-resolve + unwrapped-row guard. Count clamp + wrap-off break unchanged; no valid-input behavior change.
- [x] T4: Inline durable regressions in `tests/LightSshClient.Terminal.Tests/FuzzCrashRegressionTests.cs`: `Rep_WideGlyphSpacerPastRowEnd_NoCrash` (REP 2096, wide glyph at last cell, hostile right margin) and `SgrTruecolorInterrupted_NoCrash` (19 B interrupted-CSI MatchColor variant). No crash artifacts committed (gitignored `tools/fuzz-findings/**`).
- [x] T5: `tools/dev.ps1` findings-for-agent.md writer: headers `source_commit`, `source_commit_time`, `source_code_commit`, `source_code_commit_time`, `published_at`, `stale_binaries`, `started_at`, `finished_at`, `requested_seconds`, `elapsed_seconds` (actual stopwatch). Staleness compares publish time against newest commit touching instrumented sources (docs-only HEAD does not false-positive); publish timestamp read AFTER `fuzz.ps1`. Terse PASS/FAIL summary unchanged.

## Non-goals / To Do
- MatchColor product fix -> deferred (none; already fixed in 0.1.24).
- Committing crash artifacts + CI fuzz gate -> deferred (gitignored; 0.1.24 T6).
- Native libFuzzer options file / SharpFuzz settings object -> deferred (wrapper config only).
- Changing build/test gates -> none (no product behavior change).

## Verification & acceptance criteria (status)
- `dotnet build LightSshClient.slnx -c Debug`: PASS (0 warnings, 0 errors). `tools/dev.ps1` PowerShell parse: OK.
- `dotnet test LightSshClient.slnx --no-build`: Core 87 / Terminal 373 / Desktop 79 green; Ssh 104/105 — `Putty083_SilentServer_TimesOutBounded` pre-existing (fails identically at clean HEAD `67dfa0d`), watchdog ~15-16 s vs expected <15 s; no Ssh files changed in this pass. Test-suite gate remains blocked by that pre-existing failure.
- `tools/fuzz-repro.ps1 -Target terminal` on `crash-ee53a748...` and `crash-2e7d8ff...`: REPRO-CLEAN.
- Fresh-publish smoke campaigns: `20261127-141811-terminal` / `20261127-142014-terminal`, exit 0, NO FINDINGS, ft ~22991-22992, `stale_binaries: false`.
- Full post-fix gate: 5/5 PASS, no new crash artifacts; publish DLLs 14:22-15:43 local > newest instrumented-source commit `e2f2e45`. Per-target 1201 s: terminal 1026515 runs ft 23816; cli 19756371 ft 1023; json 73424 ft 333; agent 8177953 ft 258; sshconfig 13001537 ft 723. §7 fuzz acceptance met.
- Report: `docs/project-prompts/0.1.27/fuzz-report.md`.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
