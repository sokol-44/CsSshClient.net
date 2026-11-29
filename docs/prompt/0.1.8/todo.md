# 0.1.8 TODO - terminal fidelity II (vttest gap burn-down)

Source spec: `docs/0.1.8-add-terminal-fidelity.md`.
Baseline: vttest score 67/110. Target >= 78/110 (double-size skipped, marked GAP).

- [x] T1: Answerback/ENQ engine + profile + factory wiring complete. (CLI -o Answerback=
      and Desktop UI field pending -> T1b.)
- [ ] T1b: CLI `-o Answerback=` + Desktop UI field + unit tests.
- [x] T2: DECSCA selective-erase protection (CSI Ps " q) + protected bit on cells + RIS/DECSTR reset; DECSERA skips protected.
- [x] T3: DECFRA/DECERA/DECSERA handlers present; GetRectangleFromRequest clamp-after-offset already fixed (0.1.7).
- [x] T4: DECCRA present with per-line length guards (0.1.7).
- [x] T5: VT52 submode: DECANM toggles (CSI ?2 h/l), Vt52Mode flag, simple ESC
      branches (A/B/C/D/H/I/J/K/Z/</=/>) implemented. ESC Y cursor addressing
      remains a gap (parser-level two-byte address not wired).
- [x] T6: Vt52Mode resets on RIS/DECSTR; survives resize (flag only).
- [x] T7: Smooth scroll (DECSCLM) - SKIPPED (cosmetic; risks 16 ms frame budget). Marked GAP.
- [x] T8: Double-size chars - GAP (no approval); marked permanently in scorecard.
- [ ] T9: Verification: vttest score re-run + scorecard; esctest rectangular subset;
      rig vttest-menu4 + VT52; unit tests; fuzz terminal campaign; docs/usage+gap+README+AGENTS;
      version 0.1.8; Serena; tag v0.1.8.
- [x] T2: DECSCA selective-erase protection (CSI Ps " q) + protected bit on cells + RIS/DECSTR reset; DECSERA skips protected.
- [x] T3: DECFRA/DECERA/DECSERA handlers present; GetRectangleFromRequest clamp-after-offset already fixed (0.1.7).
- [x] T4: DECCRA present with per-line length guards (0.1.7).
- [x] T5: VT52 submode: DECANM toggles (CSI ?2 h/l), Vt52Mode flag, simple ESC
      branches (A/B/C/D/H/I/J/K/Z/</=/>) implemented. ESC Y cursor addressing
      remains a gap (parser-level two-byte address not wired).
- [x] T6: Vt52Mode resets on RIS/DECSTR; survives resize (flag only).
- [x] T7: Smooth scroll (DECSCLM) - SKIPPED (cosmetic; risks 16 ms frame budget). Marked GAP.
- [x] T8: Double-size chars - GAP (no approval); marked permanently in scorecard.
- [ ] T9: Verification: vttest score re-run + scorecard; esctest rectangular subset;
      rig vttest-menu4 + VT52; unit tests; fuzz terminal campaign; docs/usage+gap+README+AGENTS;
      version 0.1.8; Serena; tag v0.1.8.

Findings:
- ENQ handler added (engine-level). Profile/CLI/Desktop wiring pending (T1b).
- (to be filled)

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.