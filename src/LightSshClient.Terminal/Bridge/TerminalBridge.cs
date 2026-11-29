#nullable enable
using System.Buffers;
using System.Diagnostics;
using System.Text;
using LightSshClient.Core.Interfaces;
using XtermSharp;

namespace LightSshClient.Terminal.Bridge;

/// <summary>
/// Adapter (docs/prompt/0.1.0/03 §3) between <see cref="ISshSession"/> byte I/O and the
/// non-thread-safe XtermSharp engine. Owns the terminal lock and the dirty-flag
/// contract: SSH reads (background thread) feed under the lock; the UI renders
/// under the same lock via <see cref="AcquireLock"/>. No I/O is awaited while
/// holding the lock (threading rule).
/// </summary>
public sealed class TerminalBridge : ITerminalBridge, ITerminalDelegate
{
    private readonly Lock _terminalLock = new();
    private readonly XtermSharp.Terminal _terminal;
    private readonly SearchService _search; // 0.1.6: vendored search service, wired by the host
    private ISshSession? _session;
    private Action<ReadOnlyMemory<byte>>? _dataHandler;
    private Action<string>? _disconnectHandler;
    private int _dirtyFlag = 1; // start dirty: first frame must paint
    private bool _searchStale;  // buffer changed since last search → snapshot/highlights unusable
    private bool _disposed;

    /// <inheritdoc/>
    public event Action<string>? TitleChanged;

    /// <inheritdoc/>
    public event Action? BellRang;

    /// <summary>
    /// 0.1.7: OSC 52 clipboard write passed the security gate — host should put
    /// the decoded text on the system clipboard. Raised on the SSH/parser thread:
    /// consumers MUST post to the UI thread (clipboard APIs are UI-thread-only).
    /// </summary>
    public event Action<string>? ClipboardWriteRequested;

    /// <summary>
    /// 0.1.7: OSC 52 clipboard query passed the gate — host should read the
    /// clipboard and answer via <see cref="SendClipboardQueryResponse"/>.
    /// Raised on the SSH/parser thread; same UI-thread rule.
    /// </summary>
    public event Action<string>? ClipboardQueryRequested;

    /// <summary>
    /// Raised on the SSH thread when terminal state changes (data fed, scroll,
    /// cursor style). Consumers must only set a flag / post to the UI thread.
    /// </summary>
    public event Action? StateChanged;

    /// <summary>The engine. All access must hold <see cref="AcquireLock"/>.</summary>
    public XtermSharp.Terminal Terminal => _terminal;

    /// <summary>
    /// Creates the bridge with docs/prompt/0.1.0/03 §2 defaults: 80x24, 5000 scrollback,
    /// ConvertEol=false (remote PTY owns EOL), xterm-256color.
    /// </summary>
    /// <param name="options">Optional overrides (cols/rows/scrollback).</param>
    public TerminalBridge(TerminalOptions? options = null)
    {
        _terminal = new XtermSharp.Terminal(this, options ?? new TerminalOptions
        {
            Cols = 80,
            Rows = 24,
            Scrollback = 5000,
            ConvertEol = false,
            TermName = "xterm-256color"
        });
        _terminal.BellEvent += _ => BellRang?.Invoke();
        _terminal.Scrolled += (_, _) => MarkDirty();
        _terminal.CursorStyleChanged += (_, _) => MarkDirty();
        // 0.1.7: OSC 52 clipboard seams — engine (parser thread) raises, host
        // must post to the UI thread before touching the system clipboard.
        _terminal.ClipboardWrite += (_, text) => ClipboardWriteRequested?.Invoke(text);
        _terminal.ClipboardQuery += (_, selection) => ClipboardQueryRequested?.Invoke(selection);
        _search = new SearchService(_terminal);
    }

    /// <summary>
    /// Enters the terminal lock (guard object for <c>lock</c> statements).
    /// The renderer snapshots/draws inside this scope; never await I/O inside it.
    /// </summary>
    public Lock AcquireLock() => _terminalLock;

    /// <summary>
    /// Atomically consumes the dirty flag (Interlocked.Exchange): true means
    /// "state changed since last paint" — the 60 FPS timer's repaint condition.
    /// </summary>
    public bool ConsumeDirty() => Interlocked.Exchange(ref _dirtyFlag, 0) == 1;

    /// <summary>Flags the next frame for repaint (thread-safe).</summary>
    public void MarkDirty()
    {
        Interlocked.Exchange(ref _dirtyFlag, 1);
        StateChanged?.Invoke();
    }

    /// <inheritdoc/>
    public void Attach(ISshSession session)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(session);

        // Single attach per bridge lifetime: one bridge per connection/tab.
        if (_session is not null)
        {
            throw new InvalidOperationException("Bridge is already attached to a session.");
        }

        _session = session;
        _dataHandler = OnSshDataReceived;
        _disconnectHandler = OnSshDisconnected;
        session.DataReceived += _dataHandler;
        session.Disconnected += _disconnectHandler;
    }

    /// <summary>
    /// Inbound SSH path (docs/prompt/0.1.0/03 §3.2). Memory is valid only for the callback
    /// duration (pooled buffer contract) — copy into a rented array, feed under
    /// the lock, return the rental. Feed copies again internally if it needs to
    /// retain bytes across packets (Utf8Decoder handles split sequences).
    /// </summary>
    private void OnSshDataReceived(ReadOnlyMemory<byte> data)
    {
        var rented = ArrayPool<byte>.Shared.Rent(data.Length);
        data.CopyTo(rented);

        // Feed in bounded slices, releasing the lock between them: a 16 KB
        // packet can take tens of ms to parse, and holding the lock for the
        // whole packet starves the 60 FPS renderer (visible UI stalls during
        // `yes` floods). The parser keeps its state machine across Feed calls,
        // so slicing mid-escape-sequence is safe. Slice boundaries may split a
        // UTF-8 sequence; the engine's reading buffer putback handles that.
        const int sliceSize = 512;
        var offset = 0;
        var sliceSw = Stopwatch.StartNew();
        while (offset < data.Length)
        {
            var slice = Math.Min(sliceSize, data.Length - offset);
            lock (_terminalLock)
            {
                // Feed(byte[], len) parses from index 0, so slice via the
                // IntPtr overload instead of copying per slice.
                unsafe
                {
                    fixed (byte* p = &rented[offset])
                    {
                        _terminal.Feed((IntPtr)p, slice);
                    }
                }
            }

            offset += slice;
            // Budget ~4 ms of parsing per 16 ms frame, then yield so a waiting
            // renderer acquires the lock instead of the reader re-entering it
            // back-to-back (Windows locks are not fair queues).
            if (sliceSw.ElapsedMilliseconds >= 4 && offset < data.Length)
            {
                Thread.Sleep(1);
                sliceSw.Restart();
            }
        }

        ArrayPool<byte>.Shared.Return(rented);
        _searchStale = true; // buffer content changed: search snapshot may no longer map to lines
        MarkDirty();
    }

    /// <summary>
    /// Transport closed: surface a visible notice in the terminal itself
    /// (PuTTY-style) so the user sees why the session ended.
    /// </summary>
    private void OnSshDisconnected(string reason)
    {
        lock (_terminalLock)
        {
            _terminal.Feed(Encoding.UTF8.GetBytes($"\r\n\x1b[90m[connection closed: {reason}]\x1b[0m\r\n"));
        }
        MarkDirty();
    }

    /// <inheritdoc/>
    public void SendUserInput(ReadOnlySpan<byte> utf8OrVtBytes)
    {
        if (_session is not { } session || utf8OrVtBytes.IsEmpty)
        {
            return;
        }

        // Copy: the span may point at UI-thread stack memory; SendAsync is async.
        var copy = utf8OrVtBytes.ToArray();

        // Fire-and-forget with explicit failure swallow: a dead transport raises
        // Disconnected which already informs the user; input echo must not crash the UI.
        _ = SendAsyncSafe(session, copy);
    }

    /// <summary>Sends input, swallowing transport errors (see caller comment).</summary>
    private static async Task SendAsyncSafe(ISshSession session, byte[] data)
    {
        try
        {
            await session.SendAsync(data).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Best-effort input echo: any send failure means the transport is gone
            // (or going); the Disconnected event is the user-facing signal. Swallow
            // deliberately — a fire-and-forget UI input path must never crash the app.
            // Broad catch because Terminal cannot reference SSH.NET exception types
            // (dependency boundary, docs/prompt/0.1.0/00).
        }
    }

    /// <summary>
    /// Drops scrollback history above the current viewport, keeping the visible
    /// screen and cursor intact (context-menu "Clear Scrollback", docs/prompt/0.1.0/04 §3).
    /// The engine has no such API — Buffer.Clear() would wipe the screen too,
    /// so we trim the circular list in place under the terminal lock.
    /// </summary>
    public void ClearScrollback()
    {
        lock (_terminalLock)
        {
            var buffer = _terminal.Buffer;
            var history = buffer.Lines.Length - _terminal.Rows;
            if (history <= 0)
            {
                return; // no scrollback rows exist yet (also true for the alt buffer)
            }

            // TrimStart shifts the list origin; viewport rows keep their content.
            // Both anchors lose exactly the trimmed count (YBase counts history,
            // YDisp tracks it while scrolled back).
            buffer.Lines.TrimStart(history);
            buffer.YBase = Math.Max(0, buffer.YBase - history);
            buffer.YDisp = Math.Max(0, buffer.YDisp - history);
            _searchStale = true; // line indices shifted: search snapshot invalid
        }

        MarkDirty();
    }

    // ---- 0.1.6 search (scrollback + screen) ----

    /// <summary>
    /// Searches scrollback + visible screen for <paramref name="text"/> (case-insensitive,
    /// ordinal). Returns the match count; 0 for empty text. Rebuilds the snapshot
    /// when the buffer changed since the last search (stale-flag design: never
    /// re-snapshot per network packet — that would starve the renderer).
    /// The snapshot's SelectAll uses a private SelectionService inside the
    /// engine's SearchService, so the user's visible selection is untouched.
    /// </summary>
    public int SearchText(string text)
    {
        lock (_terminalLock)
        {
            if (_searchStale)
            {
                _search.Invalidate();
                _searchStale = false;
            }

            var count = _search.GetSnapshot().FindText(text);
            MarkDirty();
            return count;
        }
    }

    /// <summary>
    /// Advances to the next match (wrap-around), scrolls it into view and returns
    /// its 1-based index + total; null when there are no matches. Scrolling uses
    /// the engine's user-scroll path so live output does not yank the viewport.
    /// </summary>
    public SearchMatchInfo? FindNext() => StepSearch(forward: true);

    /// <summary>Previous match (wrap-around); see <see cref="FindNext"/>.</summary>
    public SearchMatchInfo? FindPrevious() => StepSearch(forward: false);

    /// <summary>Shared next/prev implementation; must be called under no lock (acquires it).</summary>
    private SearchMatchInfo? StepSearch(bool forward)
    {
        lock (_terminalLock)
        {
            // Stale snapshot (output arrived since the search): rebuild it with
            // the same term BEFORE stepping, preserving the current position so
            // live output doesn't reset the user's place in the result list.
            if (_searchStale)
            {
                var old = _search.GetSnapshot();
                var term = old.LastSearch;
                var oldIndex = old.CurrentSearchResult;
                _search.Invalidate();
                _searchStale = false;
                if (!string.IsNullOrEmpty(term))
                {
                    var fresh = _search.GetSnapshot();
                    fresh.FindText(term);
                    fresh.CurrentSearchResult = Math.Min(oldIndex, fresh.LastSearchResults.Length - 1);
                }
            }

            var snapshot = _search.GetSnapshot();
            var result = forward ? snapshot.FindNext() : snapshot.FindPrevious();
            if (result is null)
            {
                return null;
            }

            ScrollMatchIntoView(result.Start.Y);
            MarkDirty();
            return new SearchMatchInfo(snapshot.CurrentSearchResult + 1, snapshot.LastSearchResults.Length);
        }
    }

    /// <summary>
    /// Centers the match row in the viewport via the user-scroll path
    /// (negative deltas set engine userScrolling, keeping the view pinned
    /// while output continues — spec: don't disturb the live cursor).
    /// </summary>
    private void ScrollMatchIntoView(int bufferRow)
    {
        var buffer = _terminal.Buffer;
        var viewRow = bufferRow - buffer.YDisp;
        if (viewRow >= 0 && viewRow < _terminal.Rows)
        {
            return; // already visible: no viewport move
        }

        var target = Math.Clamp(bufferRow - _terminal.Rows / 2, 0, buffer.YBase);
        _terminal.ScrollLines(target - buffer.YDisp);
    }

    /// <summary>
    /// Marks the search snapshot stale after direct engine manipulation
    /// (tests, replay tools). The session feed path sets this internally.
    /// </summary>
    public void MarkBufferChanged() => _searchStale = true;

    /// <summary>Clears search state and highlights (search bar closed / term emptied).</summary>
    public void ClearSearch()
    {
        lock (_terminalLock)
        {
            _search.Invalidate();
            _searchStale = false;
        }

        MarkDirty();
    }

    /// <summary>
    /// 0.1.7: answers an OSC 52 clipboard query with the clipboard text
    /// (null/empty → empty payload). Base64-encodes UTF-8 and routes the
    /// response to the remote via the engine's Send path. Called from the UI
    /// thread AFTER clipboard I/O completes — never under the terminal lock
    /// (response routing pattern; no engine state is read).
    /// </summary>
    /// <param name="selection">Selection target from the query (echoed back).</param>
    /// <param name="text">Clipboard text, or null when empty/unavailable.</param>
    public void SendClipboardQueryResponse(string selection, string? text)
    {
        if (_disposed)
        {
            return; // late clipboard completion after tab close: drop the answer
        }

        var payload = string.IsNullOrEmpty(text) ? "" : Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        // SendResponse → delegate.Send → SendUserInput: fire-and-forget network
        // path, safe outside the lock (no engine buffer access).
        _terminal.SendResponse($"\x1b]52;{selection};{payload}\x1b\\");
    }

    /// <summary>
    /// Snapshot of current matches for the renderer: one entry per match, each a
    /// list of per-row (row, startCol, endColExclusive) segments in buffer
    /// coordinates (wrapped matches span rows). Caller MUST hold
    /// <see cref="AcquireLock"/>. Returns empty when the buffer changed since
    /// the search (stale highlights are hidden, not mis-drawn).
    /// </summary>
    public IReadOnlyList<IReadOnlyList<(int Row, int StartCol, int EndCol)>> GetSearchHighlights()
    {
        if (_searchStale)
        {
            return [];
        }

        var snapshot = _search.GetSnapshot();
        var results = snapshot.LastSearchResults;
        if (results is null || results.Length == 0)
        {
            return [];
        }

        var matches = new List<IReadOnlyList<(int, int, int)>>(results.Length);
        var cols = _terminal.Cols;
        foreach (var r in results)
        {
            var segments = new List<(int, int, int)>();
            // SearchResult.End.X is exclusive-ish (index + len); clamp defensively.
            var startRow = Math.Min(r.Start.Y, r.End.Y);
            var endRow = Math.Max(r.Start.Y, r.End.Y);
            for (var row = startRow; row <= endRow; row++)
            {
                var startCol = row == r.Start.Y ? Math.Clamp(r.Start.X, 0, cols) : 0;
                var endCol = row == r.End.Y ? Math.Clamp(r.End.X, 0, cols) : cols;
                if (endCol > startCol)
                {
                    segments.Add((row, startCol, endCol));
                }
            }

            matches.Add(segments);
        }

        return matches;
    }

    /// <summary>
    /// 1-based index of the currently selected match and total count, or null when
    /// no active search results. Caller MUST hold <see cref="AcquireLock"/>.
    /// </summary>
    public SearchMatchInfo? CurrentSearchMatch
    {
        get
        {
            if (_searchStale)
            {
                return null;
            }

            var snapshot = _search.GetSnapshot();
            if (snapshot.LastSearchResults is not { Length: > 0 } results || snapshot.CurrentSearchResult < 0)
            {
                return null;
            }

            return new SearchMatchInfo(snapshot.CurrentSearchResult + 1, results.Length);
        }
    }

    /// <inheritdoc/>
    public void NotifyViewportResized(uint columns, uint rows, uint widthPx, uint heightPx)
    {
        var cols = (int)Math.Max(2, columns);
        var rowCount = (int)Math.Max(1, rows);
        lock (_terminalLock)
        {
            if (_terminal.Cols == cols && _terminal.Rows == rowCount)
            {
                return; // no grid change: skip both engine resize and window-change
            }

            _terminal.Resize(cols, rowCount);
            _searchStale = true; // reflow changed line indices
        }

        // Outside the lock: network-adjacent call (threading rule).
        _session?.ResizeTerminal((uint)cols, (uint)rowCount, widthPx, heightPx);
        MarkDirty();
    }

    // ---- ITerminalDelegate: engine → remote responses (DSR/DA/mouse) ----

    /// <summary>Engine-generated response bytes go straight to the remote (docs/prompt/0.1.0/03 §2.3).</summary>
    void ITerminalDelegate.Send(byte[] data) => SendUserInput(data);

    /// <summary>OSC title change → UI event.</summary>
    void ITerminalDelegate.SetTerminalTitle(XtermSharp.Terminal source, string title) => TitleChanged?.Invoke(title);

    /// <summary>Icon title: not surfaced (no taskbar-per-tab UI in scope).</summary>
    void ITerminalDelegate.SetTerminalIconTitle(XtermSharp.Terminal source, string title) { }

    /// <summary>Cursor re-shown: repaint.</summary>
    void ITerminalDelegate.ShowCursor(XtermSharp.Terminal source) => MarkDirty();

    /// <summary>
    /// Remote-requested resize (CSI 8;rows;cols t): ignored — the local window
    /// size is authoritative in this client (PuTTY default behavior).
    /// </summary>
    void ITerminalDelegate.SizeChanged(XtermSharp.Terminal source) { }

    /// <summary>Window manipulation queries: null lets the engine pick defaults.</summary>
    string ITerminalDelegate.WindowCommand(XtermSharp.Terminal source, WindowManipulationCommand command, int[] args) => null!;

    /// <summary>
    /// Buffer read-back (DECRCRA checksums) allowed: needed for vttest/esctest
    /// conformance runs against the test rig.
    /// </summary>
    bool ITerminalDelegate.IsProcessTrusted() => true;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // Unsubscribe before the session dies to avoid callbacks into a dead bridge.
        if (_session is { } session)
        {
            session.DataReceived -= _dataHandler;
            session.Disconnected -= _disconnectHandler;
            _session = null;
        }
    }
}