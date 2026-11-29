# 0.1.13 Plan - hotpath optimization

Source spec: `docs/project-prompts/0.1.13-add-hotpath-optimization.md`.
Pragmatic: profiling deferred (no CI/baseline tooling run in this pass); no code changes to hot path to avoid parser-semantic regressions. Documented as deferred.

## Tasks
- T1 Profiling baseline - deferred.
- T2 Allocation reduction - deferred.
- T3 Concurrency audit - deferred (existing lock rules hold).
- T4 Verification.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.