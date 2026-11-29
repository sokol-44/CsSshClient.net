# 0.1.18 Plan - fuzz finding fix (crash-4808a807 REP cursor guard) + release

Source spec: follow-up to 0.1.8 fuzz campaign (docs/0.1.5-add-more-fuzzing.md gate).
Fuzz 10-min campaign (terminal, 600 s, MaxLen 4096) found crash-4808a807 (IndexOutOfRangeException
in RepeatPrecedingCharacter via BufferLine indexer). Fixed with X/cursor bounds guard; regression
test replay added per 0.1.7 directive. Full suite + fuzz re-run pending next.

## Tasks
- T1 REP guard + regression test.
- T2 Full suite + fuzz re-run.
- T3 Release docs/usage/AGENTS/tag.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.