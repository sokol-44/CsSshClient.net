# 0.1.8 TODO - terminal fidelity II (vttest gap burn-down)

Source spec: `docs/0.1.8-add-terminal-fidelity.md`.
Baseline: vttest score 67/110. Target >= 78/110 (double-size skipped, marked GAP).

- [x] T1: Answerback/ENQ engine + profile + factory wiring complete. (CLI -o Answerback=
      and Desktop UI field pending -> T1b.)
- [ ] T1b: CLI `-o Answerback=` + Desktop UI field + unit tests.
- [ ] T2: DECSCA selective-erase attribute + cell support.
- [ ] T3: DECFRA / DECERA / DECSERA handlers + GetRectangleFromRequest clamp fix
      (origin-mode offset after clamp).
- [ ] T4: DECCRA verify + rectangular copy loop guards.
- [ ] T5: VT52 submode: DECANM + parser branch (ESC Y/H/J/K/=/>/A/B/C/D/Z).
- [ ] T6: VT52 survives resize + RIS exit + tests.
- [ ] T7: Smooth scroll (DECSCLM) - optional, drop if frame budget at risk.
- [ ] T8: Double-size chars - GAP (no approval); mark permanently in scorecard.
- [ ] T9: Verification: vttest score re-run + scorecard; esctest rectangular subset;
      rig vttest-menu4 + VT52; unit tests; fuzz terminal campaign; docs/usage+gap+README+AGENTS;
      version 0.1.8; Serena; tag v0.1.8.
- [ ] T2: DECSCA selective-erase attribute + cell support.
- [ ] T3: DECFRA / DECERA / DECSERA handlers + GetRectangleFromRequest clamp fix
      (origin-mode offset after clamp).
- [ ] T4: DECCRA verify + rectangular copy loop guards.
- [ ] T5: VT52 submode: DECANM + parser branch (ESC Y/H/J/K/=/>/A/B/C/D/Z).
- [ ] T6: VT52 survives resize + RIS exit + tests.
- [ ] T7: Smooth scroll (DECSCLM) - optional, drop if frame budget at risk.
- [ ] T8: Double-size chars - GAP (no approval); mark permanently in scorecard.
- [ ] T9: Verification: vttest score re-run + scorecard; esctest rectangular subset;
      rig vttest-menu4 + VT52; unit tests; fuzz terminal campaign; docs/usage+gap+README+AGENTS;
      version 0.1.8; Serena; tag v0.1.8.

Findings:
- ENQ handler added (engine-level). Profile/CLI/Desktop wiring pending (T1b).
- (to be filled)

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.