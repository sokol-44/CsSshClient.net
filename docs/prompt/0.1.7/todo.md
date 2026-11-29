# 0.1.7 TODO

- [x] T1: engine per-session palette + OSC 4/104 handlers + RIS/DECSTR reset + tests
- [x] T2: OSC 10/11/12 set/query + 110/111/112 reset + tests
- [x] T3: OSC 52 security-gated clipboard (options, caps, events, bridge response) + tests
- [x] T4: renderer ColorContext (palette cache, fg/bg/cursor overrides) + tests
- [ ] T5: SessionProfile.AllowOsc52Write/Read + SessionFactory + view clipboard wiring + Desktop tests
- [ ] T6: rig osc-colors scenario; terminal fuzz smoke; full gates; docs/usage+gap register+README+AGENTS;
      version 0.1.7; Serena memories; tag v0.1.7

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

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.