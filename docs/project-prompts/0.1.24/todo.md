# 0.1.24 TODO - close open fuzz crash crash-97a76894

- [x] T1: Reproduce crash-97a76894 (REPRO-CRASH confirmed, X=-1). Added CrashArtifact_BackspaceXFloor_NoCrash test (red).
- [x] T2: Terminal.Backspace vendor guard (X floor 0) in compensating decrement branch; audited other X-- sites (Index/linefeed/VPR/InputHandler) already lower-bounded. Test green.
- [x] T2b: MatchColor NotImplementedException (SGR 38/48 truecolor) closed via nearest-256-color matcher + CrashArtifact_MatchColorTruecolor test.
- [x] T3: Build 0 warnings; fuzz-repro REPRO-CLEAN; full suite 641 (Ssh Putty083 flaky timing, pre-existing, unrelated).
- [x] T4: Updated AGENTS.md, docs/changelog.md, docs/project-prompts/0.1.18/todo.md. terminal-compat unchanged (Backspace semantics preserved, only floor).
- [x] T5: Decision A - do not force-move v0.1.18 tag; documented discrepancy. Corrected state ships in 0.1.24.
- [ ] T6: (optional) Reconcile fuzz-findings gitignored vs. docs "committed". Deferred.

Terse machine-to-machine output only.