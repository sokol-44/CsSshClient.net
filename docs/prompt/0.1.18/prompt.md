# 0.1.18 Plan - fuzz finding fix (crash-4808a807 REP cursor guard) + release

Source spec: follow-up to 0.1.5-add-more-fuzzing.md gate.
Fuzz 10-min campaign (terminal, 600 s, MaxLen 4096) found crash-4808a807 (IndexOutOfRangeException
in RepeatPrecedingCharacter via BufferLine indexer). Fixed with X/cursor bounds guard; regression
test replay added per 0.1.7 directive.

## Findings (re-fuzz, second campaign)
- crash-a96495fe: NEW finding - ArgumentException 'Source array was not long enough' in
  BufferLine.CopyCellsFrom -> Array.Copy via ReflowNarrower.Reflow (resize/reflow path).
- Root cause: unguarded Array.Copy in BufferLine.CopyCellsFrom; hostile resize sequences drive
  srcCol+len past source line length.
- Fix: source/dest count clamp before Array.Copy (vendor edit); FuzzCrashRegressionTests
  CrashArtifact_ReflowNarrowerSourceArray_NoCrash replay added (crash-a96495fe).

## Tasks
- T1 REP guard + regression test. (done)
- T2 Full suite + fuzz re-run. (done: suite 636; re-fuzz campaign #3 running)
- T3 Release docs/usage/AGENTS/tag. (pending: retag v0.1.18 to cb5475d after clean re-fuzz)

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
