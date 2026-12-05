#nullable enable
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using CsSshClient.Core.Services;
using CsSshClient.Terminal.Fonts;
using CsSshClient.Terminal.Bridge;
using CsSshClient.Terminal.Input;
using SkiaSharp;
using XtermSharp;

namespace CsSshClient.Terminal.Controls;

/// <summary>
/// 60 FPS Skia terminal surface (docs/prompt/0.1.0/03 §4). Renders XtermSharp cells directly
/// via <see cref="ICustomDrawOperation"/> — no TextBlock/ItemsControl. A 16 ms
/// DispatcherTimer repaints only when the bridge's dirty flag is set or the
/// cursor blink phase flips, so an idle terminal consumes ~0 CPU.
/// </summary>
public sealed class TerminalControl : Control
{
    private readonly TerminalBridge _bridge;
    private readonly SelectionService _selection; // engine ships the service but never instantiates it; host owns it
    private readonly DispatcherTimer _frameTimer;
    private readonly SKPaint _textPaint = new() { IsAntialias = true };
    private readonly SKPaint _fillPaint = new() { IsAntialias = false };
    private SKFont _font = null!;
    private SKTypeface _typeface = null!;
    private bool _ownsTypeface; // cached catalog typefaces are shared; never dispose them here

    private float _cellWidth = 8f;
    private float _cellHeight = 16f;
    private float _baselineOffset = 12f;
    private double _fontSize = 14.0;
    private string _fontFamily = string.Empty;
    private bool _blinkOn = true;
    private DateTime _lastBlinkFlip = DateTime.UtcNow;
    private bool _selecting;
    private int _lastReportedCols, _lastReportedRows;
    private KeyModifiers _lastKeyModifiers; // TextInput carries no modifiers in Avalonia 12

    // Default terminal palette (docs/prompt/0.1.0/03 §4.3: black background,
    // #BBBBBB display text; short 0.1.40 UI change).
    private static readonly SKColor DefaultBackground = new(0x00, 0x00, 0x00);
    private static readonly SKColor DefaultForeground = new(0xBB, 0xBB, 0xBB);
    private static readonly SKColor SelectionColor = new(0x26, 0x4F, 0x78);
    private static readonly SKColor CursorColor = new(0xAE, 0xAF, 0xAD);
    private static readonly SKColor SearchMatchColor = new(0x51, 0x5C, 0x2B);       // dim olive: all matches
    private static readonly SKColor SearchCurrentColor = new(0xA8, 0x7F, 0x1F);     // amber: current match

    /// <summary>
    /// 0.1.6: Ctrl+Shift+F pressed — the hosting view toggles its search bar
    /// (control cannot reference Desktop; event is the MVVM seam).
    /// </summary>
    public event Action? SearchRequested;

    /// <summary>
    /// 0.1.6: zoom shortcut pressed. Delta +1/-1 steps the font size; 0 resets
    /// to the profile size. The hosting view routes this to the tab VM.
    /// </summary>
    public event Action<int>? ZoomRequested;

    // 0.1.7: per-session palette cache. The engine bumps ColorVersion on any
    // OSC color mutation; the renderer rebuilds only when the version moves
    // (per-frame 256-entry conversion would waste the 2 ms paint budget).
    private SKColor[]? _sessionPalette;
    private int _sessionPaletteVersion = -1;

    /// <summary>
    /// 0.1.7: effective color context for one frame — session palette (OSC 4)
    /// plus default fg/bg/cursor overrides (OSC 10/11/12). Built under the
    /// terminal lock; theme constants are the fallbacks.
    /// </summary>
    private sealed class ColorContext
    {
        /// <summary>Session 256-color palette (SKColor form).</summary>
        public required SKColor[] Palette { get; init; }

        /// <summary>Effective default foreground (override or theme).</summary>
        public required SKColor Foreground { get; init; }

        /// <summary>Effective default background (override or theme).</summary>
        public required SKColor Background { get; init; }

        /// <summary>Effective cursor color (override or theme).</summary>
        public required SKColor Cursor { get; init; }

        /// <summary>Maps an SGR color index (0-255, 256=default, 257=inverted-default) to SKColor.</summary>
        public SKColor Resolve(int index, bool isForeground)
            => index switch
            {
                Renderer.DefaultColor => isForeground ? Foreground : Background,
                Renderer.InvertedDefaultColor => isForeground ? Background : Foreground,
                >= 0 and < 256 => Palette[index],
                _ => isForeground ? Foreground : Background
            };
    }

    /// <summary>
    /// Builds the frame's color context; caller MUST hold the terminal lock.
    /// Palette conversion is cached by engine ColorVersion.
    /// </summary>
    private ColorContext GetColorContext(XtermSharp.Terminal terminal)
    {
        if (_sessionPaletteVersion != terminal.ColorVersion || _sessionPalette is null)
        {
            var palette = new SKColor[256];
            for (var i = 0; i < 256; i++)
            {
                var c = terminal.Palette[i];
                palette[i] = new SKColor(c.Red, c.Green, c.Blue);
            }

            _sessionPalette = palette;
            _sessionPaletteVersion = terminal.ColorVersion;
        }

        return new ColorContext
        {
            Palette = _sessionPalette,
            Foreground = ToSk(terminal.ForegroundOverride) ?? DefaultForeground,
            Background = ToSk(terminal.BackgroundOverride) ?? DefaultBackground,
            Cursor = ToSk(terminal.CursorOverride) ?? CursorColor
        };
    }

    /// <summary>Engine Color → SKColor (null override passes through).</summary>
    private static SKColor? ToSk(XtermSharp.Color? c)
        => c is { } v ? new SKColor(v.Red, v.Green, v.Blue) : null;

    /// <summary>Creates the control bound to a bridge (composition root wires both).</summary>
    /// <param name="bridge">Terminal engine + SSH adapter; control never owns the session.</param>
    public TerminalControl(TerminalBridge bridge)
    {
        _bridge = bridge;
        _selection = new SelectionService(bridge.Terminal);
        Focusable = true;
        ClipToBounds = true;

        // ~60 FPS invalidation timer; ticks are cheap when nothing is dirty.
        _frameTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, OnFrameTick);

        RebuildFont();
        // The timer polls the bridge's dirty flag; no StateChanged subscription
        // needed (an empty lambda would only leak the bridge → control reference).
    }

    /// <summary>Terminal font size in DIPs; rebuilds metrics and re-measures the grid.</summary>
    public double FontSize
    {
        get => _fontSize;
        set
        {
            if (Math.Abs(_fontSize - value) < 0.01) return;
            _fontSize = value;
            RebuildFont();
            InvalidateMeasure();
            _bridge.MarkDirty();
        }
    }

    /// <summary>
    /// 0.1.36: selected font family. A name registered in
    /// <see cref="FontCatalog"/> resolves to that bundled face; an unregistered
    /// name or a stream that fails to parse falls back to the system monospace
    /// chain (last resort only — 0.1.39 removed the selectable system entry).
    /// </summary>
    public string FontFamily
    {
        get => _fontFamily;
        set
        {
            if (string.Equals(_fontFamily, value, StringComparison.Ordinal)) return;
            _fontFamily = value ?? string.Empty;
            RebuildFont();
            InvalidateMeasure();
            _bridge.MarkDirty();
        }
    }

    /// <summary>Starts/stops the frame timer with visual-tree attachment (docs/prompt/0.1.0/03 §4.1).</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _frameTimer.Start();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _frameTimer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>
    /// 16 ms tick: repaint only when dirty or blink phase changed (idle = no work).
    /// </summary>
    private void OnFrameTick(object? sender, EventArgs e)
    {
        var dirty = _bridge.ConsumeDirty();

        // Cursor blink: 530 ms phase, standard xterm cadence.
        if ((DateTime.UtcNow - _lastBlinkFlip).TotalMilliseconds >= 530)
        {
            _blinkOn = !_blinkOn;
            _lastBlinkFlip = DateTime.UtcNow;
            dirty = true;
        }

        if (dirty)
        {
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Loads the selected bundled typeface when available, then falls back to
    /// the system monospace chain (Cascadia Mono → Consolas → DejaVu → Liberation,
    /// docs/prompt/0.1.0/03 §4.2). Cell metrics are recomputed in logical pixels.
    /// 0.1.37: emits the resolved family/source and metrics to diagnostics so a
    /// host-specific font failure can be identified without a debugger.
    /// </summary>
    private void RebuildFont()
    {
        if (_ownsTypeface)
        {
            _typeface?.Dispose();
        }
        _font?.Dispose();

        var bundled = FontCatalog.Resolve(_fontFamily);
        // A registered face can still be empty/corrupt; validate before using it
        // so a broken asset falls through to the system chain instead of tofu.
        if (bundled is not null && !UsableTypeface(bundled))
        {
            DebugLog.Emit(DiagnosticLevel.Detailed, $"terminal font rejected bundled={_fontFamily}");
            bundled = null;
        }

        _ownsTypeface = bundled is null;

        // Report which link of the chain won — the 0.1.37 glyph-rendering report
        // showed identical symptoms with several faces, so the actual host font
        // must be recorded rather than inferred from the selected combo entry.
        (SKTypeface typeface, string source) resolved = bundled is not null
            ? (bundled, $"bundled:{_fontFamily}")
            : ResolveSystemFont();
        _typeface = resolved.typeface;
        _font = new SKFont(_typeface, (float)_fontSize) { LinearMetrics = true };

        _font.GetFontMetrics(out var m);
        _cellWidth = MathF.Ceiling(_font.MeasureText("M"));
        _cellHeight = MathF.Ceiling(m.Descent - m.Ascent + m.Leading);
        _baselineOffset = MathF.Ceiling(-m.Ascent);

        DebugLog.Emit(DiagnosticLevel.Detailed,
            $"terminal font family={_typeface.FamilyName} source={resolved.source} size={_fontSize:0.##} cell={_cellWidth:0.##}x{_cellHeight:0.##} baseline={_baselineOffset:0.##}");
    }

    /// <summary>
    /// Walks the system monospace fallback chain and reports the winning link.
    /// <see cref="SKTypeface.Default"/> is the last resort when no named family resolves.
    /// </summary>
    private static (SKTypeface Typeface, string Source) ResolveSystemFont()
    {
        // Documented priority order (docs/prompt/0.1.0/03 §4.2); the diagnostic
        // label is derived from the same literal so it cannot drift from behavior.
        string[] chain = ["Cascadia Mono", "Consolas", "DejaVu Sans Mono", "Liberation Mono"];
        foreach (var family in chain)
        {
            var candidate = SKTypeface.FromFamilyName(family);
            if (UsableTypeface(candidate))
            {
                return (candidate!, $"system:{family}");
            }

            // Skia 3.x may return a fallback face for a missing family; reject it
            // explicitly instead of rendering an unrelated face under its name.
            DebugLog.Emit(DiagnosticLevel.Detailed, $"terminal font rejected family={family}");
        }

        return (SKTypeface.Default, "system:default");
    }

    /// <summary>
    /// 0.1.37: rejects empty/broken faces and faces without ASCII coverage before
    /// they reach the renderer (the bundled-asset fallback path must be trusted).
    /// </summary>
    private static bool UsableTypeface(SKTypeface? typeface)
        => typeface is not null
           && !string.IsNullOrWhiteSpace(typeface.FamilyName)
           && typeface.GlyphCount > 0
           && typeface.ContainsGlyphs("AM");

    /// <summary>Grid geometry from pixel size (docs/prompt/0.1.0/03 §4.2 formulas).</summary>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var result = base.ArrangeOverride(finalSize);
        var cols = Math.Max(2, (int)Math.Floor(finalSize.Width / _cellWidth));
        var rows = Math.Max(1, (int)Math.Floor(finalSize.Height / _cellHeight));

        if (cols != _lastReportedCols || rows != _lastReportedRows)
        {
            _lastReportedCols = cols;
            _lastReportedRows = rows;
            // Notify engine + remote SIGWINCH (bridge skips no-op resizes).
            _bridge.NotifyViewportResized((uint)cols, (uint)rows,
                (uint)finalSize.Width, (uint)finalSize.Height);
        }

        return result;
    }

    /// <summary>Desired size: the engine's current grid in pixels.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        lock (_bridge.AcquireLock())
        {
            return new Size(_bridge.Terminal.Cols * _cellWidth, _bridge.Terminal.Rows * _cellHeight);
        }
    }

    /// <summary>Hands rendering to the custom Skia draw operation.</summary>
    public override void Render(DrawingContext context)
    {
        context.Custom(new TerminalDrawOperation(this, new Rect(0, 0, Bounds.Width, Bounds.Height)));
    }

    // ---- Input (docs/prompt/0.1.0/03 §5) ----

    /// <summary>Key press → VT bytes via KeyMapper; clipboard shortcuts intercepted first.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        _lastKeyModifiers = e.KeyModifiers;

        // Ctrl+Shift+C / Ctrl+Shift+V: clipboard, not terminal input (docs/prompt/0.1.0/03 §5.3).
        // Ctrl+Shift+F (0.1.6): search bar toggle — the view owns the bar.
        if (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            if (e.Key == Key.C) { _ = CopySelectionAsync(); e.Handled = true; return; }
            if (e.Key == Key.V) { _ = PasteAsync(); e.Handled = true; return; }
            if (e.Key == Key.F) { SearchRequested?.Invoke(); e.Handled = true; return; }
        }

        // 0.1.6 font zoom: Ctrl+= / Ctrl+- step, Ctrl+0 resets to the profile size.
        // OemPlus/OemMinus are the unshifted keys; Add/Subtract cover the numpad.
        if (e.KeyModifiers == KeyModifiers.Control)
        {
            if (e.Key is Key.OemPlus or Key.Add) { ZoomRequested?.Invoke(+1); e.Handled = true; return; }
            if (e.Key is Key.OemMinus or Key.Subtract) { ZoomRequested?.Invoke(-1); e.Handled = true; return; }
            if (e.Key is Key.D0 or Key.NumPad0) { ZoomRequested?.Invoke(0); e.Handled = true; return; }
        }

        bool appCursor, appKeypad;
        lock (_bridge.AcquireLock())
        {
            appCursor = _bridge.Terminal.ApplicationCursor;
            appKeypad = _bridge.Terminal.ApplicationKeypad;
        }

        var bytes = KeyMapper.MapKey(e, appCursor, appKeypad);
        if (bytes is not null)
        {
            _bridge.SendUserInput(bytes);
            e.Handled = true;
        }
    }

    /// <summary>Composed printable text (IME/dead keys) → UTF-8 (docs/prompt/0.1.0/03 §5.1).</summary>
    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        // TextInputEventArgs has no modifiers in Avalonia 12; use the last key-down
        // modifiers (Ctrl-composed text is suppressed by MapKey handling already).
        var bytes = KeyMapper.MapTextInput(e.Text, _lastKeyModifiers);
        if (bytes is not null)
        {
            _bridge.SendUserInput(bytes);
            e.Handled = true;
        }
    }

    /// <summary>Copies the engine selection to the system clipboard (Avalonia 12 DataTransfer API). Public for the view's context menu.</summary>
    public async Task CopySelectionAsync()
    {
        string text;
        lock (_bridge.AcquireLock())
        {
            text = _selection.GetSelectedText();
        }

        if (text.Length > 0 && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.CreateText(text));
            // Ownership passes to the clipboard; do not dispose (API contract).
            await clipboard.SetDataAsync(transfer);
        }
    }

    /// <summary>Pastes clipboard text, honoring bracketed paste mode (docs/prompt/0.1.0/03 §5.3). Public for the view's context menu.</summary>
    public async Task PasteAsync()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }

        string? text;
        using (var transfer = await clipboard.TryGetDataAsync())
        {
            // Returned transfer must be disposed by the caller (API contract).
            text = transfer is null ? null : await transfer.TryGetTextAsync();
        }

        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        bool bracketed;
        lock (_bridge.AcquireLock())
        {
            bracketed = _bridge.Terminal.BracketedPasteMode;
        }

        // Normalize CRLF→CR: shells expect Enter, not embedded LFs (PuTTY behavior).
        var payload = System.Text.Encoding.UTF8.GetBytes(text.Replace("\r\n", "\r").Replace("\n", "\r"));
        if (bracketed)
        {
            var wrapped = new byte[payload.Length + 12];
            "\x1b[200~"u8.CopyTo(wrapped);
            payload.CopyTo(wrapped.AsSpan(6));
            "\x1b[201~"u8.CopyTo(wrapped.AsSpan(6 + payload.Length));
            _bridge.SendUserInput(wrapped);
        }
        else
        {
            _bridge.SendUserInput(payload);
        }
    }

    /// <summary>Converts a pointer position to (col, row) cell coordinates.</summary>
    private (int Col, int Row) PointToCell(Point p)
        => ((int)Math.Clamp(p.X / _cellWidth, 0, int.MaxValue),
            (int)Math.Clamp(p.Y / _cellHeight, 0, int.MaxValue));

    /// <summary>Wheel: mouse reporting when active, else scrollback ±3 lines (docs/prompt/0.1.0/03 §4.4).</summary>
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var (col, row) = PointToCell(e.GetPosition(this));
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (terminal.MouseMode != MouseMode.Off)
            {
                // Wheel up = button 4, down = 5 (engine EncodeMouseButton contract).
                var flags = terminal.EncodeMouseButton(e.Delta.Y > 0 ? 4 : 5, false,
                    e.KeyModifiers.HasFlag(KeyModifiers.Shift),
                    e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                    e.KeyModifiers.HasFlag(KeyModifiers.Control));
                terminal.SendEvent(flags, col, row);
            }
            else
            {
                terminal.ScrollLines(e.Delta.Y > 0 ? -3 : 3);
                _bridge.MarkDirty();
            }
        }

        e.Handled = true;
    }

    /// <summary>Press: start selection or forward mouse-down to the remote app.</summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var props = e.GetCurrentPoint(this).Properties;
        var (col, row) = PointToCell(e.GetPosition(this));

        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (terminal.MouseMode != MouseMode.Off && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                // Shift bypasses reporting (xterm convention) for local selection.
                if (terminal.MouseMode.SendButtonPress() || terminal.MouseMode == MouseMode.X10)
                {
                    var button = props.IsLeftButtonPressed ? 0 : props.IsMiddleButtonPressed ? 1 : 2;
                    var flags = terminal.EncodeMouseButton(button, false,
                        false, e.KeyModifiers.HasFlag(KeyModifiers.Alt), e.KeyModifiers.HasFlag(KeyModifiers.Control));
                    terminal.SendEvent(flags, col, row);
                }
            }
            else if (props.IsLeftButtonPressed)
            {
                if (e.ClickCount == 2)
                {
                    _selection.SelectWordOrExpression(col, row);
                }
                else if (e.ClickCount == 3)
                {
                    _selection.SelectRow(row);
                }
                else
                {
                    _selection.StartSelection(row, col);
                    _selecting = true;
                    e.Pointer.Capture(this);
                }

                _bridge.MarkDirty();
            }
            else if (props.IsRightButtonPressed)
            {
                // PuTTY convention: right-click with a selection pastes it;
                // without one, leave the event unhandled so the context menu opens.
                if (_selection.Active && _selection.GetSelectedText().Length > 0)
                {
                    _ = PasteAsync();
                    e.Handled = true;
                }

                return;
            }
        }

        e.Handled = true;
    }

    /// <summary>Drag: extend selection or forward motion events.</summary>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var (col, row) = PointToCell(e.GetPosition(this));
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (_selecting)
            {
                _selection.DragExtend(row, col);
                _bridge.MarkDirty();
            }
            else if (terminal.MouseMode.SendButtonTracking() || terminal.MouseMode.SendMotionEvent())
            {
                var props = e.GetCurrentPoint(this).Properties;
                var button = props.IsLeftButtonPressed ? 0 : props.IsMiddleButtonPressed ? 1 : props.IsRightButtonPressed ? 2 : 3;
                terminal.SendMouseMotion(terminal.EncodeMouseButton(button, false,
                    e.KeyModifiers.HasFlag(KeyModifiers.Shift),
                    e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                    e.KeyModifiers.HasFlag(KeyModifiers.Control)), col, row);
            }
        }
    }

    /// <summary>Release: finish selection (auto-copy) or forward mouse-up.</summary>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var (col, row) = PointToCell(e.GetPosition(this));
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (_selecting)
            {
                _selecting = false;
                e.Pointer.Capture(null);
                _selection.DragExtend(row, col);
                _bridge.MarkDirty();

                // PuTTY behavior: selecting copies immediately.
                if (_selection.GetSelectedText().Length > 0)
                {
                    _ = CopySelectionAsync();
                }
            }
            else if (terminal.MouseMode != MouseMode.Off && terminal.MouseMode.SendButtonRelease()
                     && e.InitialPressMouseButton != MouseButton.Right)
            {
                var button = e.InitialPressMouseButton switch
                {
                    MouseButton.Left => 0,
                    MouseButton.Middle => 1,
                    _ => 2
                };
                var flags = terminal.EncodeMouseButton(button, true,
                    e.KeyModifiers.HasFlag(KeyModifiers.Shift),
                    e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                    e.KeyModifiers.HasFlag(KeyModifiers.Control));
                terminal.SendEvent(flags, col, row);
            }
        }

        e.Handled = true;
    }

    /// <summary>Releases Skia resources when the control dies.</summary>
    protected override void OnUnloaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnUnloaded(e);
        _frameTimer.Stop();
        _font.Dispose();
        // Bundled typefaces are owned by FontCatalog's cache and shared across tabs.
        if (_ownsTypeface)
        {
            _typeface.Dispose();
        }
        _textPaint.Dispose();
        _fillPaint.Dispose();
    }

    /// <summary>
    /// Custom Skia draw operation (docs/prompt/0.1.0/03 §4.3). Runs on the render thread;
    /// takes the terminal lock for the whole paint (frame budget &lt; 2 ms for
    /// an 80x24 grid, so direct-under-lock is the sanctioned option).
    /// </summary>
    private sealed class TerminalDrawOperation : ICustomDrawOperation
    {
        private readonly TerminalControl _owner;

        /// <summary>Creates the operation for one frame.</summary>
        public TerminalDrawOperation(TerminalControl owner, Rect bounds)
        {
            _owner = owner;
            Bounds = bounds;
        }

        /// <inheritdoc/>
        public Rect Bounds { get; }

        /// <inheritdoc/>
        public bool HitTest(Point p) => Bounds.Contains(p);

        /// <inheritdoc/>
        public bool Equals(ICustomDrawOperation? other) => false; // always re-render

        /// <inheritdoc/>
        public void Dispose() { }

        /// <summary>Three-pass paint: backgrounds → glyph runs → cursor (docs/prompt/0.1.0/03 §4.3).</summary>
        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) is not ISkiaSharpApiLeaseFeature leaseFeature)
            {
                return; // non-Skia backend: nothing to draw
            }

            using var lease = leaseFeature.Lease();
            var canvas = lease.SkCanvas;
            var o = _owner;

            lock (o._bridge.AcquireLock())
            {
                var terminal = o._bridge.Terminal;
                var buffer = terminal.Buffer;
                var cols = terminal.Cols;
                var rows = terminal.Rows;
                var cw = o._cellWidth;
                var ch = o._cellHeight;

                // 0.1.7: session palette + fg/bg/cursor overrides (OSC 4/10/11/12).
                var colors = o.GetColorContext(terminal);
                canvas.Clear(colors.Background);

                var selection = o._selection;
                var selActive = selection.Active;
                var (selStart, selEnd) = OrderSelection(selection.Start, selection.End);

                // 0.1.6: search highlights per visible row (buffer coords). Snapshot
                // taken under the same lock; stale searches return empty (no mis-draw).
                var highlights = o._bridge.GetSearchHighlights();
                var currentMatch = o._bridge.CurrentSearchMatch;
                var currentMatchIndex = currentMatch is { } cm ? cm.Index - 1 : -1;

                for (var row = 0; row < rows; row++)
                {
                    var lineIndex = buffer.YDisp + row;
                    if (lineIndex >= buffer.Lines.Length)
                    {
                        break; // viewport beyond buffer content: default background stays
                    }

                    var line = buffer.Lines[lineIndex];
                    var y = row * ch;

                    // Pass 1: batched background runs.
                    var runStart = 0;
                    var runColor = CellBackground(line[0], selActive, lineIndex, 0, selStart, selEnd, colors);
                    for (var col = 1; col <= cols; col++)
                    {
                        var color = col < cols
                            ? CellBackground(line[Math.Min(col, line.Length - 1)], selActive, lineIndex, col, selStart, selEnd, colors)
                            : (SKColor?)null;
                        if (color != runColor || col == cols)
                        {
                            if (runColor is { } bg && bg != colors.Background)
                            {
                                o._fillPaint.Color = bg;
                                canvas.DrawRect(runStart * cw, y, (col - runStart) * cw, ch, o._fillPaint);
                            }

                            runStart = col;
                            runColor = color;
                        }
                    }

                    // Pass 1.5 (0.1.6): search-match highlight overlays. Semi-transparent
                    // so SGR backgrounds/selection stay visible beneath; the current
                    // match uses the stronger amber tint.
                    for (var mi = 0; mi < highlights.Count; mi++)
                    {
                        foreach (var (hRow, hStart, hEnd) in highlights[mi])
                        {
                            if (hRow != lineIndex)
                            {
                                continue;
                            }

                            o._fillPaint.Color = (mi == currentMatchIndex ? SearchCurrentColor : SearchMatchColor).WithAlpha(140);
                            canvas.DrawRect(hStart * cw, y, (hEnd - hStart) * cw, ch, o._fillPaint);
                        }
                    }

                    // Pass 2: glyph runs grouped by attribute. Runs are flushed at
                    // attribute changes AND wide-char boundaries so every glyph lands
                    // on its exact cell x (font advances ≠ integer cell widths).
                    var textStart = 0;
                    var sb = new System.Text.StringBuilder();
                    var runAttr = line[0].Attribute;
                    for (var col = 0; col <= cols; col++)
                    {
                        var cell = col < cols ? line[Math.Min(col, line.Length - 1)] : default;
                        var attr = col < cols ? cell.Attribute : -1;

                        // Spacer cell after a wide glyph (Width==0): contributes nothing.
                        var isSpacer = col < cols && cell.Width == 0;
                        // A wide glyph must start its own run: it occupies 2 cells and
                        // the following cell is a spacer, never part of the same string.
                        var isWide = col < cols && cell.Width == 2;

                        if (attr != runAttr || isWide || col == cols)
                        {
                            if (sb.Length > 0)
                            {
                                DrawGlyphRun(canvas, o, sb.ToString(), textStart, y, runAttr, colors);
                                sb.Clear();
                            }

                            textStart = col;
                            runAttr = attr;
                        }

                        if (col < cols && !isSpacer)
                        {
                            // CharData.Code==0 means blank cell; render as space to keep run alignment.
                            // 0.1.37: NStack's Rune.ToString() pads ASCII to 4 UTF-16 chars
                            // ("L\0\0\0"), so appending it made Skia draw 3 NUL tofu boxes
                            // after every letter. Code is the authoritative code point.
                            sb.Append(cell.Code == 0 ? ' ' : char.ConvertFromUtf32(cell.Code));

                            if (isWide)
                            {
                                // Flush the wide glyph alone; next iteration starts after its spacer.
                                DrawGlyphRun(canvas, o, sb.ToString(), textStart, y, runAttr, colors);
                                sb.Clear();
                                textStart = col + 2;
                            }
                        }
                    }
                }

                // Pass 3: cursor (block/underline/bar per DECSCUSR, blink honored).
                DrawCursor(canvas, o, terminal, buffer, cols, rows, colors);
            }
        }

        /// <summary>
        /// Draws one attribute-homogeneous glyph run starting at cell <paramref name="startCol"/>.
        /// Each character is positioned at its exact cell x (font advance widths drift from the
        /// integer cell grid over long runs). Handles INVERSE fg/bg swap, DIM, BLINK, decorations.
        /// </summary>
        private static void DrawGlyphRun(SKCanvas canvas, TerminalControl o, string text, int startCol, float y, int attribute, ColorContext colors)
        {
            var flags = (FLAGS)(attribute >> 18);
            if (flags.HasFlag(FLAGS.INVISIBLE))
            {
                return; // hidden text: skip glyphs entirely
            }

            if (flags.HasFlag(FLAGS.BLINK) && !o._blinkOn)
            {
                return; // blink-off phase shares the cursor's 530 ms clock
            }

            var fgIndex = (attribute >> 9) & 0x1FF;
            var bgIndex = attribute & 0x1FF;
            var fg = flags.HasFlag(FLAGS.INVERSE)
                ? colors.Resolve(bgIndex, isForeground: false) // inverse: paint the background color as text
                : colors.Resolve(fgIndex, isForeground: true);
            if (flags.HasFlag(FLAGS.DIM))
            {
                fg = fg.WithAlpha(160);
            }

            o._textPaint.Color = fg;
            o._textPaint.IsStroke = false;
            o._font.Embolden = flags.HasFlag(FLAGS.BOLD);
            o._font.SkewX = flags.HasFlag(FLAGS.ITALIC) ? -0.2f : 0f;

            var baselineY = y + o._baselineOffset;
            var cell = 0;
            foreach (var rune in text.EnumerateRunes())
            {
                var cells = Math.Max(1, XtermSharp.RuneHelper.ConsoleWidth((uint)rune.Value));
                var x = (startCol + cell) * o._cellWidth;
                var glyph = rune.ToString();

                // Blank cells are alignment padding — no glyph, no decorations.
                if (glyph != " ")
                {
                    // Underline/strikethrough decorate a run AFTER its glyphs and
                    // leave SKPaint in stroke mode. Reset immediately before every
                    // DrawText so a later run can never rasterize outlined tofu.
                    o._textPaint.IsStroke = false;
                    o._textPaint.StrokeWidth = 0;
                    o._textPaint.PathEffect = null;
                    canvas.DrawText(glyph, x, baselineY, o._font, o._textPaint);
                }

                cell += cells;
            }

            var runX = startCol * o._cellWidth;
            var runWidth = cell * o._cellWidth;
            if (flags.HasFlag(FLAGS.UNDERLINE))
            {
                o._textPaint.IsStroke = true;
                o._textPaint.StrokeWidth = 1;
                canvas.DrawLine(runX, baselineY + 2, runX + runWidth, baselineY + 2, o._textPaint);
            }

            if (flags.HasFlag(FLAGS.CrossedOut))
            {
                o._textPaint.IsStroke = true;
                o._textPaint.StrokeWidth = 1;
                canvas.DrawLine(runX, y + o._cellHeight / 2, runX + runWidth, y + o._cellHeight / 2, o._textPaint);
            }

            // Leave the shared paint in fill mode for the next frame's decorations
            // and cursor; glyph drawing resets it again regardless.
            o._textPaint.IsStroke = false;
            o._textPaint.StrokeWidth = 0;
            o._textPaint.PathEffect = null;
        }

        /// <summary>Paints the cursor if visible, in-viewport, and blink-on.</summary>
        private static void DrawCursor(SKCanvas canvas, TerminalControl o, XtermSharp.Terminal terminal, XtermSharp.Buffer buffer, int cols, int rows, ColorContext colors)
        {
            if (terminal.CursorHidden)
            {
                return;
            }

            var cursorRow = buffer.Y + buffer.YBase - buffer.YDisp;
            if (cursorRow < 0 || cursorRow >= rows)
            {
                return; // scrolled out of view
            }

            var style = terminal.CursorStyle;
            var blinking = style is CursorStyle.BlinkBlock or CursorStyle.BlinkUnderline or CursorStyle.BlinkingBar;
            if (blinking && !o._blinkOn)
            {
                return;
            }

            var x = Math.Min(buffer.X, cols - 1) * o._cellWidth;
            var y = cursorRow * o._cellHeight;
            o._fillPaint.Color = colors.Cursor.WithAlpha(180);

            switch (style)
            {
                case CursorStyle.BlinkUnderline or CursorStyle.SteadyUnderline:
                    canvas.DrawRect(x, y + o._cellHeight - 2, o._cellWidth, 2, o._fillPaint);
                    break;
                case CursorStyle.BlinkingBar or CursorStyle.SteadyBar:
                    canvas.DrawRect(x, y, 2, o._cellHeight, o._fillPaint);
                    break;
                default: // block
                    canvas.DrawRect(x, y, o._cellWidth, o._cellHeight, o._fillPaint);
                    break;
            }
        }

        /// <summary>Cell background: inverse video and selection override the SGR background.</summary>
        private static SKColor? CellBackground(CharData cell, bool selActive, int lineIndex, int col,
            System.Drawing.Point selStart, System.Drawing.Point selEnd, ColorContext colors)
        {
            if (selActive && InSelection(lineIndex, col, selStart, selEnd))
            {
                return SelectionColor;
            }

            var flags = (FLAGS)(cell.Attribute >> 18);
            var bg = cell.Attribute & 0x1FF;
            var fg = (cell.Attribute >> 9) & 0x1FF;
            if (flags.HasFlag(FLAGS.INVERSE))
            {
                return colors.Resolve(fg, isForeground: true);
            }

            return bg == Renderer.DefaultColor ? null : colors.Resolve(bg, isForeground: false);
        }

        /// <summary>Orders selection endpoints (engine stores drag order, not sorted order).</summary>
        private static (System.Drawing.Point Start, System.Drawing.Point End) OrderSelection(System.Drawing.Point a, System.Drawing.Point b)
            => (a.Y < b.Y || (a.Y == b.Y && a.X <= b.X)) ? (a, b) : (b, a);

        /// <summary>Linear selection containment test in buffer coordinates.</summary>
        private static bool InSelection(int row, int col, System.Drawing.Point start, System.Drawing.Point end)
        {
            if (row < start.Y || row > end.Y) return false;
            if (row == start.Y && col < start.X) return false;
            if (row == end.Y && col > end.X) return false;
            return true;
        }
    }
}