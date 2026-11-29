# CONTINUE — LightSshClient (resume in new session)

Load this file as context. Working dir: `C:\cygwin64\home\msokolowski\git\LightSshClient`.
Branch: main (worktree clean except uncommitted changes listed below).

## State
- 0.1.7 T1–T5 committed ("Milestone 0.1.7 - T5 ..."). T6 in progress, uncommitted.
- Uncommitted: fuzz fixes in `Terminal.cs` + `InputHandler.cs` + `TerminalBufferManipulationCommandExtensions.cs`; `ColorRenderTests.cs` CaptureUntil; `FuzzCrashRegressionTests.cs`; `docs/terminal-compatibility.md`, `docs/todo-color-osc.md`, `docs/usage.md`, `docs/README.md`, `AGENTS.md`, `docs/prompt/0.1.7/todo.md`, 4 crash artifacts under `tools/fuzz-findings/terminal/`.
- Tests (Debug, last run): 566 total = 87 Core + 105 Ssh + 295 Terminal + 79 Desktop. Release: same (all green after CaptureUntil fix).
- Rig: last full run 39/39 PASS (before fuzz fixes; re-run pending).
- Fuzz: 5 crash artifacts committed; cli/json/agent targets not yet re-run this round (only terminal done).

## What T6 still needs (do in order)
1. Re-run full rig: `dotnet run --project tools/RigProbe -c Debug --no-build` → expect 39/39.
2. Tick todo: `docs/prompt/0.1.7/todo.md` T6 → [x]; finalize findings block.
3. Update test count in AGENTS/README already 566 — verify.
4. `git add -A && git commit -m "Milestone 0.1.7 - T6 rig + fuzz smoke + docs"` then tag `v0.1.7`.
5. Serena memories: update `task_completion` (already partially) + `core`/`tech_stack` if needed.
6. Proceed 0.1.8 (`docs/0.1.8-add-terminal-fidelity.md`) → 0.1.16, then 0.1.17 compression, then fuzz re-run → 0.1.18.

## Key files changed (uncommitted)
- `src/LightSshClient.Terminal/XtermEngine/Terminal.cs` — DeleteChars RestrictCursor + clamp; InsertColumn/DeleteColumn X-clamp.
- `src/LightSshClient.Terminal/XtermEngine/InputHandlers/InputHandler.cs` — Print entry clamp + per-glyph right≤row.Length-1 + insert-mode last-cell via row length + spacer-fit guard + ED1 last-row guard.
- `src/LightSshClient.Terminal/XtermEngine/InputHandlers/TerminalBufferManipulationCommandExtensions.cs` — GetRectangleFromRequest clamp after origin offset + top/left≥1; csiDECRQCRA honor rect.valid + per-line length guard; DECCRA copy loop per-line length.
- `tests/LightSshClient.Terminal.Tests/FuzzCrashRegressionTests.cs` — 9 artifact-replay + synthetic tests.
- `tests/LightSshClient.Terminal.Tests/ColorRenderTests.cs` — CaptureUntil bounded retry.
- `docs/terminal-compatibility.md` (NEW) — vttest sheet + (**) features.
- `docs/usage.md`, `docs/README.md`, `docs/todo-color-osc.md`, `AGENTS.md`, `docs/prompt/0.1.7/todo.md`.

## Build/test commands
```
dotnet build LightSshClient.slnx -c Debug
dotnet test LightSshClient.slnx --no-build
dotnet run --project tools/RigProbe -c Debug --no-build   # exit code = failures
```
Toolchain: .NET 10, xUnit v3 3.2.2, TreatWarningsAsErrors. Rig: 192.168.0.12 testbash/testbash.

## Gotchas (do not regress)
- C# hex escapes greedy: `"\x1bc"` = U+01BC; concatenate `"\x1b"+"c"`.
- Headless pixel capture needs TestApp `.UseSkia()` + `UseHeadlessDrawing=false`; `Bitmap.Save(stream, new PngBitmapEncoderOptions())`.
- `IAsyncDataTransfer` has no `TryGetTextAsync` (extension on `IClipboard`).
- DebugLog.Level defaults Off — rig scenarios asserting debug2 lines must set Level.
- FakeSession.Emit runs on thread-pool continuation — Task.Yield before polling buffer.
- `Lines[^1]` is last SCREEN row (blank), not newest content.
- Every fixed fuzz crash MUST get a unit test (user directive).
- Fuzz replay: `Fuzz.exe <file> --target=<name>` (file FIRST).

## Next spec
0.1.8 (`docs/0.1.8-add-terminal-fidelity.md`) — double-size chars need explicit user approval (still pending from 0.1.1). Then 0.1.9–0.1.16, 0.1.17 compression, then fuzz re-run → 0.1.18.

## User directive (do not forget)
After ALL specs through 0.1.17: repeat fuzz campaigns (terminal/cli/json/agent), fix findings in 0.1.18. No duplicate work. Stay at 0.1.x.
## Compressed knowledge (this session)

### 0.1.7 color & clipboard OSC
- Per-session color state on `XtermSharp.Terminal`: `Palette[256]`, `ForegroundOverride/BackgroundOverride/CursorOverride` (null=theme), monotonic `ColorVersion` (renderer cache key). Reset on RIS AND DECSTR (deliberate xterm deviation, spec §4).
- OSC handlers in vendored `TerminalColorOscExtensions.cs`: OSC 4 pairs (idx;spec, `?` query), 104 reset, 10/11/12 set+query with continuation pairs, 110/111/112 reset, 52 clipboard. MaxPairs=256. Specs `rgb:R/G/B` (1–4 hex digits) + `#RGB/#RRGGBB/#RRRRGGGGBBBB`; X11 names unsupported (gap). Query format `rgb:RRRR/GGGG/BBBB` (byte*257).
- OSC dispatcher strips the leading OSC id: handler `data` for OSC 10 is the SPEC itself; continuation pairs start at parts[1] (OSC 4 pairs start at parts[0]).
- OSC 52: `TerminalOptions.AllowOsc52Write=false` (deny → ONE DebugLog Basic line), `AllowOsc52Read=true` (deny → empty-payload response); caps 1_400_000 base64 chars / 1_048_576 decoded bytes; strict base64+UTF-8; engine raises `ClipboardWrite/ClipboardQuery` → bridge `ClipboardWriteRequested/ClipboardQueryRequested` → host UI thread; answer via `TerminalBridge.SendClipboardQueryResponse(selection, text)` (outside lock, disposed-guard).
- Renderer: per-frame `ColorContext` (SKColor palette cached by ColorVersion + effective fg/bg/cursor) built under terminal lock in `TerminalControl.GetColorContext`; `canvas.Clear(colors.Background)`; null overrides fall back to RENDERER theme constants (#D4D4D4/#1E1E1E), engine query responses use engine defaults; selection/search overlay stay theme chrome. Old static `AnsiPalette`/`BuildPalette`/`ResolveColor` removed.
- Remaining no-op OSCs: 5/6/13–19/105/106/113–116 (gap register `docs/todo-color-osc.md`).

### Vendored parser bug fixed (pre-0.1.7, shipped with 0.1.7)
- `EscapeSequenceParser.OscPut` dropped `data[i]` (first payload byte of EVERY OSC — block started at i+1 while dispatcher does not re-inject triggering byte). Titles lost first char since 0.1.0; color OSCs misrouted to id 0. Fix: block = data[i..j), scan j=i+1, i=j-1 so terminator runs OscEnd transition.

### Fuzz crashes found in T6 smoke (root cause class: DECCOLM shrink leaves stale cursor/margins vs shorter rows)
1. `crash-eb196f11`: DCH (`CSI P`) → `BufferLine.DeleteCells` IndexOutOfRange — `DeleteChars` lacked `RestrictCursor` (ICH has it). Fix: RestrictCursor + clamp negative margin count + early-out; DECIC/DECDC X-clamped to Cols-1.
2. `crash-ab3f66a4`: DECRQCRA null/OOB — `GetRectangleFromRequest` clamped BEFORE origin-mode offset; `csiDECRQCRA` ignored `rect.valid`. Fix: clamp after offset + top/left≥1; honor rect.valid; per-line `Math.Min(right, line.Length-1)` shrink guard in DECRQCRA + DECCRA copy loops.
3. `crash-47430505`: Print `bufferRow[X++]` IndexOutOfRange — stale X past row. Fix: clamp X/Y at Print entry; per-glyph right≤bufferRow.Length-1 + stale-X pullback; insert-mode last-cell via row length; final spacer-fit guard.
4. `crash-8025eb2c`: `CSI 1J` (ED1) on last row with X+1≥Cols → `buffer.Lines[j+1]` null. Fix: guard j+1 < Rows before unwrapping next line.
5. `crash-1423cf8f`: Print spacer loop `bufferRow[X++]` IndexOutOfRange — defensive `continue` when X out of range.
- USER DIRECTIVE: every fixed fuzz crash gets a unit test. `FuzzCrashRegressionTests` replays committed artifacts with TerminalTarget input-derived slicing + synthetic triggers.

### Other findings
- Release-only pixel-test flake: headless compositor can return the STALE frame right after `InvalidateVisual` (red after OSC 111 reset). Fix: `CaptureUntil` bounded retry (20×20 ms dispatcher turns) asserting background pixel converges.
- `IAsyncDataTransfer` has no `TryGetTextAsync` (extension is on `IClipboard`); use `Avalonia.Input` + `Avalonia.Input.Platform`.
- Headless pixel capture needs TestApp `.UseSkia()` + `UseHeadlessDrawing=false`; `Bitmap.Save(stream, new PngBitmapEncoderOptions())` (Avalonia.Media.Imaging).
- C# hex escapes GREEDY: `"\x1bc"` = U+01BC, `"\x07after"` = \x07a+'fter'; always concatenate `"\x1b"+"c"`.
- `DebugLog.Level` defaults Off — rig scenarios asserting debug2 lines must set Level; restore after.
- `FakeSession.Emit` runs on thread-pool continuation — tests must `Task.Yield` before polling buffer.
- `Lines[^1]` is last SCREEN row (blank), not newest content.
- Terminal tests: 287 (was 278 + 9 fuzz regression). Total 566 (87 Core + 105 Ssh + 295 Terminal + 79 Desktop).
- Rig: 39/39 (last full run before fuzz fixes; re-run pending).
- Gap register: `docs/todo-color-osc.md` (X11 names, OSC 5/6/13–19/105/106/113–116 no-ops, no UI toggles).
- Compatibility sheet: `docs/terminal-compatibility.md` (VT100-test.md template; [x]/[ ]/[—]; `(**)` = features above vttest).

### Fuzz infra
- `tools/fuzz.ps1`/`fuzz-all.ps1`/`fuzz-repro.ps1`; driver `tools/LightSshClient.Fuzz` NOT in slnx; replay `Fuzz.exe <file> --target=<name>` (file FIRST). Instrumentation allowlist Core/Terminal/Ssh only. Artifacts in `tools/fuzz-findings/terminal/`.

### Next
0.1.8 (`docs/0.1.8-add-terminal-fidelity.md`) → 0.1.16, then 0.1.17 compression, then fuzz re-run → 0.1.18. Double-size chars need explicit user approval (pending from 0.1.1).