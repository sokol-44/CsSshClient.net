# 0.1.7 TODO

- [x] T1: engine per-session palette + OSC 4/104 handlers + RIS/DECSTR reset + tests
- [x] T2: OSC 10/11/12 set/query + 110/111/112 reset + tests
- [x] T3: OSC 52 security-gated clipboard (options, caps, events, bridge response) + tests
- [x] T4: renderer ColorContext (palette cache, fg/bg/cursor overrides) + tests
- [x] T5: SessionProfile.AllowOsc52Write/Read + SessionFactory + view clipboard wiring + Desktop tests
- [x] T6: rig osc-colors scenario (39/39 PASS); terminal fuzz smoke (5 crashes fixed + 9 regression tests);
      full gates (Debug 566, Release 566); docs/usage+gap register+README+AGENTS; version 0.1.7; tag v0.1.7

Findings (T1–T4):
- Vendored parser BUG FIXED (pre-0.1.7): OscPut block dropped data[i] (first
  payload byte of EVERY OSC). "4;1;spec" arrived as ";1;spec" → id 0 misroute;
  titles silently lost their first char. Fix: block=data[i..j), scan j=i+1,
  i=j-1 (terminator runs OscEnd next). EscapeSequenceParser.cs OscPut.
- OSC dispatcher strips the leading id: handler data for OSC 10 is the SPEC
  (not "id;spec"); continuation pairs start at parts[1].
- C# GREEDY HEX ESCAPES in test strings: "\x1bc"=U+01BC, "\x07after"=\x07a+'fter'.
  Always concatenate: "\x1b" + "c", "\x07" + "after". (Bit twice.)
- Headless pixel capture needs .UseSkia() + UseHeadlessDrawing=false in TestApp;
  Bitmap.Save needs PngBitmapEncoderOptions (Avalonia.Media.Imaging).
- Terminal tests: 278 (ColorOscTests 22, Osc52ClipboardTests 18, ColorRenderTests 2).

Findings (T6 fuzz smoke — 2 crashes found+fixed, regression tests added per user directive):
- crash-eb196f11: DCH (CSI P) → BufferLine.DeleteCells IndexOutOfRange — cursor
  X beyond line length after DECCOLM shrink; DeleteChars lacked RestrictCursor
  (ICH has it). Fix: RestrictCursor + clamp negative margin count + early-out;
  DECIC/DECDC (InsertColumn/DeleteColumn) X-clamped to Cols-1 (same hazard).
- crash-ab3f66a4: DECRQCRA null/OOB — GetRectangleFromRequest clamped BEFORE
  the origin-mode offset (order swapped) and csiDECRQCRA ignored rect.valid.
  Fix: clamp after offset + top/left>=1; honor rect.valid; per-line
  Math.Min(right, line.Length-1) shrink guard in DECRQCRA + DECCRA copy loops.
- crash-47430505: Print bufferRow[X++] IndexOutOfRange — stale X past row
  after DECCOLM shrink. Fix: clamp X/Y at Print entry; per-glyph right edge
  clamped to bufferRow.Length-1 + stale-X pullback; insert-mode last-cell via
  bufferRow.Length; final spacer-fit guard. All three crashes share one root
  cause class: DECCOLM shrink leaves stale cursor/margins vs shorter rows.
- crash-8025eb2c: CSI 1J (ED1) on the LAST row with X+1>=Cols →
  buffer.Lines[j+1] null. Fix: guard j+1 < Rows before unwrapping next line.
- Release-only flake: ColorRenderTests OSC 111 reset captured the STALE frame
  (red after reset) — headless compositor can return the previous frame right
  after InvalidateVisual. Fix: CaptureUntil bounded retry (20×20 ms dispatcher
  turns) asserting the background pixel converges.
- Regression: tests/LightSshClient.Terminal.Tests/FuzzCrashRegressionTests.cs
  (artifact replays with TerminalTarget slicing + synthetic triggers).
  Artifacts committed: tools/fuzz-findings/terminal/crash-eb196f11…, crash-ab3f66a4….
- docs/terminal-compatibility.md added per user directive (VT100-test.md
  template, [x]/[ ]/[—] marks, (**) = features above vttest, legend included).

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.