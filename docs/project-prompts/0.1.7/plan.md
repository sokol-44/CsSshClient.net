# 0.1.7 Plan — color & clipboard OSC support

Source spec: `docs/project-prompts/0.1.7-add-color-and-clipboard-osc.md` (PATCH; engine + renderer).
Supersedes the 0.1.1 "color OSCs are silent no-ops" contract intentionally.

## Architecture decisions

### Engine state (vendored, TABS, `// LightSshClient vendor edit (0.1.7):` comments)
- `XtermSharp.Terminal` gains per-session color state:
  - `Color[] Palette` (256, instance copy of `Color.DefaultAnsiColors`), `int PaletteVersion`
    (incremented on every mutation — renderer cache key).
  - `Color? ForegroundOverride / BackgroundOverride / CursorOverride` (null = theme default).
  - Internal setters `SetPaletteColor(int, Color)`, `ResetPalette(int index = -1)` (-1 = all),
    `SetSpecialColor(int oscId, Color?)` (10/11/12 set, 110/111/112 null).
  - Reset paths: `Reset()` (RIS) AND `SoftReset()` (DECSTR) restore palette + overrides
    (spec §4; xterm proper keeps colors on DECSTR — spec explicitly overrides, documented).
- `TerminalOptions`: `AllowOsc52Write = false`, `AllowOsc52Read = true` (security gate).
- OSC 52 engine events: `event Action<Terminal, string>? ClipboardWrite` (decoded text),
  `event Action<Terminal, string>? ClipboardQuery` (selection). Engine never touches the
  clipboard (parser thread; threading rule).

### InputHandler OSC wiring (replaces the 0.1.1 no-op loop for 4/10/11/12/104/110/111/112/52)
- OSC 4: `idx;spec[;idx;spec...]` pairs; spec = `rgb:R/G/B` (1–4 hex digits/channel, scaled
  to 8 bit) or `#RGB`/`#RRGGBB`/`#RRRRGGGGBBBB`. `?` → query response
  `OSC 4;idx;rgb:RRRR/GGGG/BBBB ST` via `terminal.SendResponse`. Guards: index 0–255,
  max 256 pairs per sequence (count-amplification lesson 0.1.5), malformed spec/pair →
  skip silently (never throw, never abort remaining pairs' parsing mid-sequence: stop).
- OSC 104: parameterless → reset all; `idx[;idx...]` → reset listed (same 256 cap).
- OSC 10/11/12: set fg/bg/cursor override; `?` → `OSC <id>;rgb:RRRR/GGGG/BBBB ST`.
  Continuation pairs (`;11;spec`) supported via shared pair loop.
- OSC 110/111/112: reset the matching override (args ignored).
- OSC 52: `selection;base64|?`. Selection chars c/p/q/s/0–7 (empty → c); all map to the
  system clipboard on Windows. Set: gate `AllowOsc52Write` (deny → ONE DebugLog line,
  never silent); base64 length cap 1_400_000 chars ≈ 1 MiB decoded; strict
  `Convert.TryFromBase64String` + strict UTF-8 decode (invalid → ignore + log).
  Query: gate `AllowOsc52Read` (deny → empty-payload response + log, so apps don't hang).
  5/6/13–19/105/106/113–116 stay no-ops (gap register).

### Bridge (Terminal project, non-vendored)
- Subscribes engine clipboard events; re-raises host-facing
  `event Action<string>? ClipboardWriteRequested` / `ClipboardQueryRequested(selection)`
  (SSH thread — consumers must post to UI thread).
- `SendClipboardQueryResponse(string selection, string? text)`: base64-encodes UTF-8,
  sends `OSC 52;<sel>;<b64> ST` via engine SendResponse OUTSIDE the lock (no engine
  state needed; response routing pattern). Null/empty text → empty payload.
- DebugLog (Core) used for deny/cap diagnostics — level Basic, one line per operation.

### Renderer (TerminalControl)
- Per-frame `ColorContext` (palette SKColor[256] cached by `PaletteVersion`, effective
  fg/bg/cursor SKColors) built under the terminal lock; static helpers take it as param.
- `canvas.Clear(effectiveBg)`; pass-1 skips runs equal to effectiveBg; default-bg cells
  with an override paint the override. Cursor uses cursor override. Selection/search
  overlay colors unchanged (theme chrome, not session colors).

### Desktop
- `SessionProfile.AllowOsc52Write` (false) / `AllowOsc52Read` (true), persisted JSON.
- `SessionFactory.Create` passes both into TerminalOptions.
- `TerminalView.RebuildControl` wires bridge clipboard events → Dispatcher.UIThread:
  write → `clipboard.SetDataAsync`; query → read clipboard → `SendClipboardQueryResponse`.
  No VM state needed (fire-and-forget chrome operation).

## Tasks
- T1: engine palette state + OSC 4/104 + reset paths + unit tests.
- T2: OSC 10/11/12 + 110/111/112 + queries + unit tests.
- T3: OSC 52 (options, gates, caps, events, bridge response API) + unit tests.
- T4: renderer ColorContext integration + palette-cache/override tests.
- T5: profile flags + SessionFactory + view clipboard wiring + Desktop tests.
- T6: rig `osc-colors` scenario; short terminal fuzz smoke (new OSC surface); full gates
  Debug+Release; docs/usage + gap register + README + AGENTS + memories; version 0.1.7; tag.

## Verification
- Old no-op tests (NcursesRegressionTests) updated with comments documenting the new
  contract — text-flow assertions still hold (OSC payloads never print).
- Hostile-input tests: truncated specs, huge pair lists, invalid base64, >cap payloads.
- Rig: engine-state asserts after printf OSC sequences + OSC 52 deny/allow event capture.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.