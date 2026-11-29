# 0.1.18 TODO - fuzz finding fix

- [x] T1: REP cursor bounds guard + FuzzCrashRegressionTests replay.
- [x] T2: Full suite green (635).
- [x] T3: Docs/usage + AGENTS update; re-fuzz found crash-a96495fe (ReflowNarrower Array.Copy). Replay 'exit 0' was stale-binary artifact -> re-verified post-rebuild -> REAL unfixed.
- [x] T5: BufferLine.CopyCellsFrom source-array bounds guard + FuzzCrashRegressionTests crash-a96495fe replay (11/11 green, suite 636).
- [ ] T4: Retag v0.1.18 to final fixed state (tag currently at e29797f; fix commit cb5475d pending post-fix re-fuzz clean).

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
