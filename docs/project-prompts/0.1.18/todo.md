# 0.1.18 TODO - fuzz finding fix

- [x] T1: REP cursor bounds guard + FuzzCrashRegressionTests replay.
- [x] T2: Full suite green (635).
- [x] T3: Docs/usage + AGENTS update; re-fuzz found crash-a96495fe (ReflowNarrower Array.Copy). Replay 'exit 0' was stale-binary artifact -> re-verified post-rebuild -> REAL unfixed.
- [x] T5: BufferLine.CopyCellsFrom source-array bounds guard + FuzzCrashRegressionTests crash-a96495fe replay (11/11 green, suite 636).
- [x] T6: BufferLine.ReplaceCells erase-index clamp + FuzzCrashRegressionTests crash-fa92132a4 replay (12/12 green, suite 637).
- [x] T7: InputHandler.Print null-line guard + FuzzCrashRegressionTests crash-a0e136db replay (13/13 green, suite 638).
- [x] T8: Buffer.NextTabStop margin clamp + FuzzCrashRegressionTests crash-4e2ccd3b replay (14/14 green, suite 639).
- [x] T9: REP line-write bounds guard + FuzzCrashRegressionTests crash-03e8c9879 replay (15/15 green, suite 640).
- [x] T4: Retag v0.1.18 to final fixed state — tag now at 4c91b2a (T9, includes fixes T5-T9). Corrected state ships in 0.1.24 (Backspace X-floor guard + MatchColor truecolor).
  NOTE (0.1.24): tag rewritten to 4c91b2a (T9); v0.1.18 now includes fixes T5-T9. Leftover crash-97a76894 closed in 0.1.24 (Backspace X-floor guard). Corrected state ships in 0.1.24.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
