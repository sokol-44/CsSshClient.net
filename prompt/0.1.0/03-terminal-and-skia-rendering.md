# 03 — XtermSharp Engine, SkiaSharp 60 FPS Renderer & Input Mapping

> **Status update (Milestone 3 complete):** XtermSharp vendored @ `1bed529` into `XtermEngine/`
> (MIT, LICENSE included; minimal marked vendor edits: `using Rune = System.Rune;` aliases,
> `BellEvent`, `CursorStyle`/`CursorStyleChanged`, `TerminalOptions.Scrollback/TabStopWidth` init setters).
> Shipped: `Input/KeyMapper.cs`, `Bridge/TerminalBridge.cs`, `Controls/TerminalControl.cs`.
> Deviations from this spec found during implementation: engine `Feed` takes `byte[]` (bridge rents from
> ArrayPool); `SelectionService` is NOT instantiated by the engine — the control owns it;
> Avalonia 12 clipboard uses `DataTransfer`/`TryGetDataAsync` (no Set/GetTextAsync);
> `TextInputEventArgs` has no KeyModifiers (control tracks last key-down modifiers);
> project-wide `Nullable=disable` + `NoWarn` for upstream noise (see Terminal.csproj comment).

## 1. Module Overview & Constraints
- **Project:** `src/LightSshClient.Terminal/LightSshClient.Terminal.csproj`
- **Target Framework:** `net10.0` (`<Nullable>enable</Nullable>`)
- **Allowed Dependencies:** `LightSshClient.Core`, `Avalonia`, `Avalonia.Skia`.
- **Strict Boundary:** Zero references to `SSH.NET`. All network I/O flows through `ISshSession` via `ITerminalBridge`.

---

## 2. Integrating the `XtermSharp` Engine (`XtermEngine/`)

1. **Fork Adaptation:**
   - Place the adapted `XtermSharp` source code inside `src/LightSshClient.Terminal/XtermEngine/`.
   - Remove any platform-specific Cocoa/AppKit/UIKit/WinForms files from the imported source; retain only the core terminal state machine (`Terminal`, `Buffer`, `BufferLine`, `CharData`, `InputHandler`, `EscapeSequenceParser`, `CircularList`, `UnicodeV6` / wide-char width tables).
2. **Required `TerminalOptions` Defaults:**
   - `Cols = 80`, `Rows = 24` (overridden immediately on first control measure).
   - `Scrollback = 5000` lines.
   - `ConvertEol = false` (let the remote PTY handle `\r\n` translation).
   - `TermName = "xterm-256color"`.
3. **Outbound Terminal Responses (`DataGenerated` / `SendData` event):**
   - `XtermSharp` emits automatic responses when the remote shell sends Device Status Reports (`CSI 6 n` → cursor position) or Device Attributes (`CSI c`).
   - `ITerminalBridge` must subscribe to `Terminal`'s outbound data event and forward those bytes directly to `ISshSession.SendAsync(...)`.

---

## 3. Thread-Safe Bridge (`TerminalBridge : ITerminalBridge`)

`ISshSession.DataReceived` fires on a background thread, whereas `TerminalControl` renders on Avalonia's UI thread.

1. **Synchronization Lock:**
   - Protect all reads and writes to `XtermSharp.Terminal` with a dedicated `private readonly object _terminalLock = new();`.
2. **Inbound SSH Data Path:**
   ```csharp
   public void OnSshDataReceived(ReadOnlyMemory<byte> data)
   {
       lock (_terminalLock)
       {
           // Feed raw UTF-8 bytes directly into XtermSharp's parser
           _terminal.Feed(data.Span);
       }
       _dirtyFlag = 1; // Interlocked flag picked up by the 60 FPS render timer
   }

```

*(Note: If the chosen `XtermSharp` fork accepts `byte[]` or `ReadOnlySpan<byte>`, pass `data.Span` directly to avoid `Encoding.UTF8.GetString` heap allocations on every packet. Ensure incomplete multi-byte UTF-8 sequences split across TCP packets are buffered by `XtermSharp`'s `Utf8Decoder`.)*
3. **Resize Synchronization:**

* When `TerminalControl` detects a new grid size `(cols, rows)`:
```csharp
lock (_terminalLock)
{
    if (_terminal.Cols == cols && _terminal.Rows == rows) return;
    _terminal.Resize(cols, rows);
}
_sshSession.ResizeTerminal((uint)cols, (uint)rows, widthPx, heightPx);

```



---

## 4. High-Performance SkiaSharp Renderer (`TerminalControl.cs`)

Do **not** use Avalonia `TextBlock`, `SelectableTextBlock`, or `ItemsControl` to render cells. Render directly onto SkiaSharp's `SKCanvas` via Avalonia's `ICustomDrawOperation`.

### 4.1 60 FPS Frame Throttling

* Create a `DispatcherTimer` running at `TimeSpan.FromMilliseconds(16)` (~60 FPS) while the control is attached to the visual tree (`OnAttachedToVisualTree` / `OnDetachedFromVisualTree`).
* On each tick, check `Interlocked.Exchange(ref _dirtyFlag, 0) == 1` (or cursor blink state change). Only call `InvalidateVisual()` when dirty — idle terminals consume **0% CPU/GPU**.

### 4.2 Font Metrics & DPI Scaling

* Load a monospace `SKTypeface` (default: `"Cascadia Mono"`, fallback: `"Consolas"`, `"DejaVu Sans Mono"`, `"Liberation Mono"`).
* Compute exact cell dimensions in logical pixels (accounting for `VisualRoot.RenderScaling`):
* `CellWidth = MathF.Ceiling(skFont.MeasureText("M"))`
* `CellHeight = MathF.Ceiling(skFont.Metrics.Descent - skFont.Metrics.Ascent + skFont.Metrics.Leading)`
* `BaselineOffset = MathF.Ceiling(-skFont.Metrics.Ascent)`


* Compute grid dimensions on `ArrangeOverride(Size finalSize)`:
* `Cols = Math.Max(2, (int)Math.Floor(finalSize.Width / CellWidth))`
* `Rows = Math.Max(1, (int)Math.Floor(finalSize.Height / CellHeight))`



### 4.3 `ICustomDrawOperation.Render(ImmediateDrawingContext context)`

Inside `ISkiaSharpApiLeaseFeature` (`lease.SkCanvas`):

1. Acquire `_terminalLock` for the shortest possible duration to snapshot visible rows (`Buffer.YDisp` to `Buffer.YDisp + Rows`), cursor coordinates `(CursorX, CursorY)`, cursor visibility, and selection range—or render directly under lock if frame time is `< 2 ms`.
2. **Pass 1 — Background Rectangles:**
* Fill canvas background with default terminal background color (`#1E1E1E`).
* Iterate rows `0..Rows-1`: batch adjacent cells sharing the same non-default background color (or inverse video / mouse selection highlight) into a single `canvas.DrawRect(...)` call to minimize native Skia draw calls.


3. **Pass 2 — Text Glyphs & Decorations:**
* Group consecutive cells on a row that share identical `(ForegroundColor, Bold, Italic)` attributes into a single string/glyph run and draw via `canvas.DrawText(...)` using cached `SKPaint` / `SKFont` instances (never allocate `new SKPaint()` inside the cell loop).
* Handle wide characters (`wcwidth == 2`, e.g., CJK/emoji) by advancing `x` by `2 * CellWidth` and skipping the trailing spacer cell.
* Draw underline and strikethrough lines via `canvas.DrawLine(...)` when cell attribute flags are set.


4. **Pass 3 — Cursor:**
* If terminal cursor is visible and blink phase is active:
* Draw Block (`DrawRect`), Underline (`DrawRect` bottom 2px), or Bar (`DrawRect` left 2px) at `(CursorX * CellWidth, CursorY * CellHeight)`.





### 4.4 Mouse Selection & Scrollback

* **Mouse Wheel:** Adjust `Buffer.YDisp` by `±3` lines per wheel notch (`_terminal.ScrollLines(...)`), set `_dirtyFlag = 1`, and mark `e.Handled = true`.
* **Click & Drag Selection:** Convert pointer `(X, Y)` to `(col, row + YDisp)`. Track selection anchor and active endpoint. On pointer release, if selection is non-empty, extract trimmed text lines and copy to clipboard (or support PuTTY-style right-click paste if configured).
* **Mouse Reporting Mode:** If `_terminal.MouseEvents` is active (e.g., inside `htop`, `vim`, or `tmux`), forward mouse press/release/wheel events as SGR (`CSI < btn ; col ; row M/m`) or X10 escape sequences to `ISshSession.SendAsync(...)` instead of local text selection.

---

## 5. Keyboard Mapping (`KeyMapper.cs`)

Translate Avalonia `KeyEventArgs` (`OnKeyDown`) and `TextInputEventArgs` (`OnTextInput`) into VT100/Xterm byte sequences.

### 5.1 Printable Text vs Control Keys

* Let `OnTextInput` handle regular printable Unicode characters (including dead keys and IME composition) and send UTF-8 bytes directly to `ISshSession.SendAsync(...)`, **except** when `Ctrl` (without `AltGr`) or `Meta` is held.

### 5.2 Standard Escape Sequence Table (`KeyMapper.MapKey`)

Respect `_terminal.ApplicationCursorKeys` (`DECCKM` mode):

| Key | Normal Mode | Application Cursor Mode (`DECCKM`) | With `Ctrl` Modifier |
| --- | --- | --- | --- |
| `Up` | `\x1b[A` | `\x1bOA` | `\x1b[1;5A` |
| `Down` | `\x1b[B` | `\x1bOB` | `\x1b[1;5B` |
| `Right` | `\x1b[C` | `\x1bOC` | `\x1b[1;5C` |
| `Left` | `\x1b[D` | `\x1bOD` | `\x1b[1;5D` |
| `Home` | `\x1b[H` | `\x1bOH` | `\x1b[1;5H` |
| `End` | `\x1b[F` | `\x1bOF` | `\x1b[1;5F` |
| `Insert` | `\x1b[2~` | `\x1b[2~` | `\x1b[2;5~` |
| `Delete` | `\x1b[3~` | `\x1b[3~` | `\x1b[3;5~` |
| `PageUp` | `\x1b[5~` | `\x1b[5~` | `\x1b[5;5~` |
| `PageDown` | `\x1b[6~` | `\x1b[6~` | `\x1b[6;5~` |
| `Backspace` | `\x7f` (DEL) | `\x7f` | `\x08` (BS) |
| `Tab` | `\t` (`\x09`) | `\t` | Shift+Tab → `\x1b[Z` |
| `Enter` | `\r` (`\x0d`) | `\r` | `\r` |
| `Escape` | `\x1b` | `\x1b` | `\x1b` |
| `F1` – `F4` | `\x1bOP` – `\x1bOS` | `\x1bOP` – `\x1bOS` | `\x1b[1;5P` – `\x1b[1;5S` |
| `F5` – `F12` | `\x1b[15~`, `17~`, `18~`, `19~`, `20~`, `21~`, `23~`, `24~` | Same | Insert `;5` before `~` |

### 5.3 `Ctrl + A..Z` & Clipboard Shortcuts

* **`Ctrl + Shift + C`:** Copy current terminal selection to `TopLevel.Clipboard` (do **not** send `\x03`).
* **`Ctrl + Shift + V`:** Read text from `TopLevel.Clipboard`; if `_terminal.BracketedPasteMode` is true, wrap payload in `\x1b[200~` + payload + `\x1b[201~` before sending to `ISshSession.SendAsync(...)`.
* **`Ctrl + A` through `Ctrl + Z` (without `Shift`):** Map to ASCII control bytes `0x01` through `0x1A` (e.g., `Ctrl + C` → `0x03` `ETX` / `SIGINT`, `Ctrl + D` → `0x04` `EOT`, `Ctrl + L` → `0x0C` `FF`).
* **`Alt + <char>`:** Prefix the character's UTF-8 bytes with `0x1B` (`ESC`).