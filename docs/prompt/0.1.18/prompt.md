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

## Findings (re-fuzz, third campaign)
- crash-fa92132a4: NEW finding - IndexOutOfRangeException in BufferLine.ReplaceCells <- InputHandler.EraseChars (ECH via unclamped cursor state, negative start).
- Fix: start/end clamp before cell replace (vendor edit); FuzzCrashRegressionTests
  CrashArtifact_EraseCharsReplaceCells_NoCrash replay added (crash-fa92132a4).

## Tasks
- T1 REP guard + regression test. (done)
- T2 Full suite + fuzz re-run. (done: suite 637; re-fuzz campaign #4 running)
- T3 Release docs/usage/AGENTS/tag. (pending: retag v0.1.18 after clean re-fuzz)

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
