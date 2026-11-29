# 0.1.8 Plan - terminal fidelity II (vttest gap burn-down)

Source spec: `docs/project-prompts/0.1.8-add-terminal-fidelity.md`.
Supersedes vttest scorecard baseline 67/110 (docs/prompt/0.1.1/vttest-scorecard.md).
Target: >= 85/110 with double-size approved, >= 78/110 without (double-size remains
user-skipped -> mark GAP permanently unless explicit approval).

## Architecture decisions

### Scope (from spec)
1. Answerback / ENQ (items 75, 77): configurable answerback string per profile
   (default empty = ENQ ignored). DECARM-aware interplay. ENQ (0x05) transmits
   through the session send path; never blocks the parser.
2. VT52 submode (items 70, 73-74, 85-88): DECANM (CSI ? 2 l) enters VT52;
   ESC < returns to ANSI. Self-contained parser branch: ESC Y row col, ESC H/J/K
   erase, ESC =/> keypad, ESC A/B/C/D moves, ESC Z -> ESC / Z identify. Mode
   survives resize; RIS exits.
3. DECRCRA + rectangular area ops (esctest blocker): DECFRA (CSI Pc;Pt;Pl;Pb;Pr $ x),
   DECERA (CSI Pt;Pl;Pb;Pr $ z), DECSERA (CSI Ps $ {), DECSCA selective-erase
   protection (CSI Ps " q). Reuse GetRectangleFromRequest with origin-mode
   offset-after-clamp fix. Unlocks esctest rectangular subset.
4. Double-height/width (items 55-64, 93, 99, 104): USER APPROVAL REQUIRED.
   Previously skipped (2026-11-22). Implement ONLY after explicit approval;
   otherwise mark GAP permanently. (Default: skip, mark GAP.)
5. Smooth scroll (items 11-12, 101): DECSCLM (CSI ? 4 h/l) jump vs smooth;
   renderer animation at 16 ms budget. Cosmetic - do last; drop if it risks the
   frame-time contract (lock wait <= 30 ms).
6. NOT in scope: keyboard LEDs, printer passthrough/autoprint (109-110), BREAK.

### Engine (vendored XtermSharp, `// LightSshClient vendor edit (0.1.8):`)
- Answerback: Terminal.Answerback property (string, default ""); TerminalOptions.Answerback;
  ENQ (0x05) execute handler sends via terminal.SendResponse when non-empty.
- VT52: a mode flag `Vt52Mode` on Terminal; InputHandler dispatches ESC sequences
  differently when set; DECANM toggles it; RIS resets.
- Rectangular ops: new CSI handlers in InputHandler using existing
  GetRectangleFromRequest (fix clamp ordering: offset after clamp).
- DECSCA: selective-erase attribute bit on cells.

### Threading
- All engine mutations under the terminal lock (existing contract). Answerback
  send is fire-and-forget via SendResponse (no await).

### Risks
- VT52 parser branch is a large new hostile-input surface -> fuzz re-run after.
- Rectangular ops touch buffer copy loops -> reuse 0.1.7 clamp guards.
- Double-size skipped to avoid scope creep without approval.

## Task List (see todo.md)

### Phase 1: Answerback / ENQ
- T1 Answerback engine + options + ENQ handler + unit tests.

### Phase 2: Rectangular ops
- T2 DECSCA selective-erase attribute + buffer cell support.
- T3 DECFRA / DECERA / DECSERA handlers + GetRectangleFromRequest clamp fix.
- T4 DECCRA existing (verify) + rectangular copy loop guards.

### Phase 3: VT52 submode
- T5 DECANM mode + VT52 parser branch (ESC Y/H/J/K/=/>/A/B/C/D/Z).
- T6 VT52 survives resize + RIS exit + tests.

### Phase 4: Smooth scroll (optional)
- T7 DECSCLM + renderer animation; drop if frame budget at risk.

### Phase 5: Verification
- T8 vttest score re-run + scorecard; esctest rectangular subset; rig vttest-menu4
  + VT52; unit tests; fuzz terminal campaign; docs/usage+gap+README+AGENTS; version
  0.1.8; Serena; tag v0.1.8.

## Open questions
- Double-size chars: still pending user approval (default skip + mark GAP).
- Smooth scroll: drop if it risks the 16 ms frame budget.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.