using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.Services;
using XtermSharp.Net.Bridge;

namespace CsSshClient.Desktop.ViewModels;

/// <summary>
/// One active SSH session tab (docs/prompt/0.1.0/04 §2): owns the SessionBundle lifecycle,
/// bridges SSH-thread events to UI-thread property updates, and routes the
/// host-key/secret callbacks through <see cref="IDialogService"/>.
/// </summary>
public sealed partial class TerminalViewModel : TabItemViewModel
{
    /// <summary>0.1.6 zoom bounds in typographical points (PuTTY-style).</summary>
    public const double MinFontSize = 6.0;

    /// <summary>0.1.6 zoom bounds in typographical points (PuTTY-style).</summary>
    public const double MaxFontSize = 72.0;

    private readonly ISessionFactory _factory;
    private readonly IDialogService _dialogs;
    private readonly ISessionStorage? _storage; // 0.1.6: zoom persistence (null = ad-hoc, no persistence)
    private readonly SessionProfile _profile;
    private SessionBundle _bundle;
    private int _disposed;

    /// <summary>Terminal engine adapter bound to TerminalControl.</summary>
    public TerminalBridge Bridge => _bundle.Bridge;

    /// <summary>0.1.35: flat SFTP/SCP panel state (service read live from the bundle).</summary>
    public FileTransferViewModel Transfer { get; }

    /// <summary>Profile in use (reconnect reuses it).</summary>
    public SessionProfile Profile => _profile;

    /// <summary>Live connection state for the status bar / banner.</summary>
    [ObservableProperty] private bool _isConnected;

    /// <summary>Human-readable disconnect reason (banner text).</summary>
    [ObservableProperty] private string? _disconnectReason;

    /// <summary>True while (re)connecting.</summary>
    [ObservableProperty] private bool _isBusy;

    // ---- 0.1.6 search bar state (view binds; engine stays behind the bridge) ----

    /// <summary>Search bar visibility (Ctrl+Shift+F toggles).</summary>
    [ObservableProperty] private bool _isSearchVisible;

    /// <summary>Current search term; each edit re-runs the search.</summary>
    [ObservableProperty] private string _searchText = string.Empty;

    /// <summary>Search progress text ("3 of 17" / "No matches"); null when idle.</summary>
    [ObservableProperty] private string? _searchStatus;

    // ---- 0.1.6 font zoom ----

    /// <summary>Effective terminal font size in typographical points (profile size ± zoom, clamped 6–72).</summary>
    [ObservableProperty] private double _zoomFontSize;

    /// <summary>0.1.36: selected font face from the connection profile.</summary>
    [ObservableProperty] private string _fontFamily;

    /// <summary>Status-bar indicator text for the current font size.</summary>
    public string FontSizeDisplay => $"{ZoomFontSize:0.#} pt";

    /// <summary>
    /// Converts a font size in typographical points (as entered/stored, PuTTY-style)
    /// to Avalonia device-independent pixels (1 pt = 1/72 in, 1 DIP = 1/96 in).
    /// </summary>
    public static double PointsToDips(double points) => points * 96.0 / 72.0;

    /// <summary>Updates the status text when the zoomed size changes.</summary>
    partial void OnZoomFontSizeChanged(double value) => OnPropertyChanged(nameof(FontSizeDisplay));

    // ---- 0.1.6 auto-reconnect (opt-in, transport drops only) ----

    /// <summary>True while the reconnect countdown/attempt cycle is active.</summary>
    [ObservableProperty] private bool _isReconnecting;

    /// <summary>Seconds until the next reconnect attempt (banner countdown).</summary>
    [ObservableProperty] private int _reconnectCountdown;

    /// <summary>Cancels an in-flight auto-reconnect cycle (banner Cancel button).</summary>
    private CancellationTokenSource? _reconnectCts;

    /// <summary>Backoff cap per spec: 1, 2, 4, … 30 s.</summary>
    internal const int ReconnectBackoffCapSeconds = 30;

    /// <summary>
    /// Test seam: countdown delay per attempt. Production waits real seconds;
    /// tests substitute an immediate delay to keep the suite fast.
    /// </summary>
    internal Func<int, CancellationToken, Task> ReconnectDelay { get; set; }
        = (seconds, ct) => Task.Delay(TimeSpan.FromSeconds(seconds), ct);

    /// <summary>
    /// Raised on the UI thread when Reconnect installs a fresh bridge; the view
    /// must rebuild its TerminalControl (the old one is bound to the dead bridge).
    /// </summary>
    public event Action? BridgeChanged;

    /// <summary>
    /// 0.1.36: raised after a user-requested disconnect so <c>--no-tabs</c> mode
    /// can restore the connect form. Tabbed mode ignores it and keeps the banner.
    /// </summary>
    public event Action<TerminalViewModel>? ReturnToFormRequested;

    /// <summary>Creates the tab and starts connecting immediately.</summary>
    /// <param name="profile">Validated connection metadata.</param>
    /// <param name="factory">Transport/terminal bundle factory.</param>
    /// <param name="dialogs">Host-key/secret UI port.</param>
    /// <param name="storage">Optional persistence for zoom changes (0.1.6); null disables saving.</param>
    public TerminalViewModel(SessionProfile profile, ISessionFactory factory, IDialogService dialogs, ISessionStorage? storage = null)
    {
        _profile = profile;
        _factory = factory;
        _dialogs = dialogs;
        _storage = storage;
        _zoomFontSize = Math.Clamp(profile.FontSize, MinFontSize, MaxFontSize);
        _fontFamily = profile.FontFamily;
        Title = string.IsNullOrEmpty(profile.Name) ? $"{profile.Username}@{profile.Host}" : profile.Name;
        _bundle = factory.Create(profile);
        Transfer = new FileTransferViewModel(() => _bundle.FileTransfer);
        _ = ConnectAsync();
    }

    // ---- 0.1.6 search commands ----

    /// <summary>Ctrl+Shift+F: toggles the search bar; closing clears highlights.</summary>
    [RelayCommand]
    private void ToggleSearch()
    {
        IsSearchVisible = !IsSearchVisible;
        if (!IsSearchVisible)
        {
            _bundle.Bridge.ClearSearch();
            SearchStatus = null;
        }
        else if (SearchText.Length > 0)
        {
            RunSearch(); // reopening with a term restores results
        }
    }

    /// <summary>Esc / close button: hides the bar and clears highlights.</summary>
    [RelayCommand]
    private void CloseSearch()
    {
        if (!IsSearchVisible)
        {
            return;
        }

        IsSearchVisible = false;
        _bundle.Bridge.ClearSearch();
        SearchStatus = null;
    }

    /// <summary>Each term edit re-runs the search (stale snapshots rebuild on demand).</summary>
    partial void OnSearchTextChanged(string value)
    {
        if (IsSearchVisible)
        {
            RunSearch();
        }
    }

    /// <summary>Runs the search and updates the status text; empty term clears.</summary>
    private void RunSearch()
    {
        var count = _bundle.Bridge.SearchText(SearchText);
        if (SearchText.Length == 0)
        {
            SearchStatus = null;
            return;
        }
        SearchStatus = count == 0 ? "No matches" : $"{count} matches";
    }

    /// <summary>Enter: next match (wrap-around), scrolled into view.</summary>
    [RelayCommand]
    private void SearchNext() => StepSearch(forward: true);

    /// <summary>Shift+Enter: previous match (wrap-around).</summary>
    [RelayCommand]
    private void SearchPrevious() => StepSearch(forward: false);

    /// <summary>Shared step: re-search if the buffer changed, then move + report position.</summary>
    private void StepSearch(bool forward)
    {
        if (!IsSearchVisible || SearchText.Length == 0)
        {
            return;
        }

        // Bridge hides stale highlights after output; re-run keeps them honest.
        var info = forward ? _bundle.Bridge.FindNext() : _bundle.Bridge.FindPrevious();
        if (info is null)
        {
            RunSearch();
            info = forward ? _bundle.Bridge.FindNext() : _bundle.Bridge.FindPrevious();
        }

        SearchStatus = info is { } m ? $"{m.Index} of {m.Total}" : "No matches";
    }

    // ---- 0.1.6 zoom commands ----

    /// <summary>Ctrl+= : one point larger (clamped), persisted for saved profiles.</summary>
    [RelayCommand]
    private void ZoomIn() => SetZoom(ZoomFontSize + 1.0);

    /// <summary>Ctrl+- : one point smaller (clamped), persisted for saved profiles.</summary>
    [RelayCommand]
    private void ZoomOut() => SetZoom(ZoomFontSize - 1.0);

    /// <summary>Ctrl+0 : back to the profile's saved font size.</summary>
    [RelayCommand]
    private void ZoomReset() => SetZoom(_profile.FontSize);

    /// <summary>Clamps, applies and best-effort persists the new size.</summary>
    private void SetZoom(double size)
    {
        var clamped = Math.Clamp(size, MinFontSize, MaxFontSize);
        if (Math.Abs(clamped - ZoomFontSize) < 0.01)
        {
            return; // no change: skip persistence churn
        }

        ZoomFontSize = clamped;
        _ = PersistFontSizeAsync(clamped);
    }

    /// <summary>
    /// Upserts FontSize into the saved profile by Id (only when the profile was
    /// loaded from storage and storage is wired). Best-effort: a locked/corrupt
    /// store must never block zooming.
    /// </summary>
    private async Task PersistFontSizeAsync(double size)
    {
        if (_storage is null || string.IsNullOrEmpty(_profile.Name))
        {
            return; // ad-hoc session: nothing saved to update
        }

        try
        {
            // Best-effort zoom persistence must not be aborted by reconnect cancellation.
            var all = await _storage.LoadProfilesAsync(CancellationToken.None);
            if (all.FirstOrDefault(p => p.Id == _profile.Id) is not { } saved)
            {
                return; // not a saved profile
            }

            var updated = all.Select(p => p.Id == saved.Id ? p with { FontSize = size } : p).ToList();
            await _storage.SaveProfilesAsync(updated, CancellationToken.None);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
        {
            // Deliberate swallow: persistence is bookkeeping, not a zoom gate
            // (same degradation rule as QuickConnect LastUsed bookkeeping).
        }
    }

    /// <summary>Wires callbacks and connects; failures surface in the banner, not exceptions.</summary>
    private async Task ConnectAsync()
    {
        IsBusy = true;
        DisconnectReason = null;
        // 0.1.40 T4: stage names the target (host/user/port are non-secret
        // profile metadata already persisted in sessions.json).
        RuntimeStage.Set($"connect.start:{_profile.Username}@{_profile.Host}:{_profile.Port}");
        try
        {
            var session = _bundle.Session;

            // Callbacks run on SSH worker threads; the dialog service marshals to UI.
            session.VerifyHostKeyCallback = request => _dialogs.ConfirmHostKeyAsync(request);
            session.PromptSecretCallback = (prompt, secret) => _dialogs.PromptSecretAsync(prompt, secret);
            session.Disconnected += OnDisconnected;
            _bundle.Bridge.TitleChanged += OnTitleChanged;

            // 0.2.1 #1: wait briefly for a real control viewport before opening the PTY.
            // The view creates TerminalControl after VM construction; first arrange reports
            // real size via bridge/transport. Timeout keeps tests/headless paths responsive.
            var viewportReady = _bundle.InitialViewportReady;
            var reconnectToken = _reconnectCts?.Token ?? CancellationToken.None;
            if (viewportReady is { IsCompleted: false })
            {
                try
                {
                    await viewportReady.WaitAsync(TimeSpan.FromMilliseconds(300), reconnectToken).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    // No real viewport arrived in time; proceed with current bridge size.
                }
            }

            var cols = (uint)Math.Max(2, _bundle.Bridge.Terminal.Cols);
            var rows = (uint)Math.Max(1, _bundle.Bridge.Terminal.Rows);
            await session.ConnectAsync(_profile, cols, rows, reconnectToken);

            // Close-during-connect race (0.1.1): the tab may have been disposed
            // while the connect was in flight - a late success must not resurrect
            // IsConnected on a dead VM.
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            IsConnected = true;
            RuntimeStage.Set("connect.ok");
            RuntimeStage.Set("terminal.attach");
        }
        catch (Exception ex)
        {
            // Connect failures (auth rejected, host unreachable, cancelled prompts)
            // are user-facing state, not crashes: show the banner with Reconnect.
            // A disposed VM ignores late failures for the same race reason.
            RuntimeStage.Set($"connect.fail:{ex.GetType().Name}");
            if (Volatile.Read(ref _disposed) == 0)
            {
                DisconnectReason = ex.Message;
                IsConnected = false;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>SSH-thread disconnect → UI-thread banner update (+ opt-in auto-reconnect).</summary>
    private void OnDisconnected(string reason)
        => Dispatcher.UIThread.Post(() =>
        {
            // A stale event from a disposed bundle (e.g. after Reconnect) must
            // not stomp the live session's state.
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            IsConnected = false;
            DisconnectReason = reason;

            // 0.1.6: transport drops only reach this event (auth/host-key failures
            // throw from ConnectAsync and never fire Disconnected) — but re-check
            // the reason text defensively for trust-related closures.
            if (_profile.AutoReconnect && !IsTrustFailure(reason) && !IsReconnecting)
            {
                _ = AutoReconnectLoopAsync(reason);
            }
        });

    /// <summary>
    /// Trust-decision failures must NEVER auto-reconnect (TOFU invariant):
    /// host-key mismatch/rejection or auth refusal stay manual.
    /// </summary>
    internal static bool IsTrustFailure(string reason)
        => reason.Contains("host key", StringComparison.OrdinalIgnoreCase)
        || reason.Contains("authentication", StringComparison.OrdinalIgnoreCase)
        || reason.Contains("auth ", StringComparison.OrdinalIgnoreCase)
        || reason.Contains("passphrase", StringComparison.OrdinalIgnoreCase)
        || reason.Contains("cancelled", StringComparison.OrdinalIgnoreCase)
        || reason.Contains("canceled", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Exponential-backoff reconnect cycle (1, 2, 4, … cap 30 s) with a visible
    /// countdown. Stops on success, Cancel, disposal, or a trust/auth failure.
    /// Runs on the UI thread; only the delay is awaited (no lock held).
    /// </summary>
    private async Task AutoReconnectLoopAsync(string initialReason)
    {
        _reconnectCts = new CancellationTokenSource();
        var ct = _reconnectCts.Token;
        IsReconnecting = true;
        var delaySeconds = 1;
        var trustFailure = false; // trust/auth stop keeps the failure reason visible
        try
        {
            while (!ct.IsCancellationRequested && Volatile.Read(ref _disposed) == 0)
            {
                // Countdown banner: one tick per second so the user sees progress.
                for (var remaining = delaySeconds; remaining > 0; remaining--)
                {
                    ReconnectCountdown = remaining;
                    DisconnectReason = $"{initialReason} Reconnecting in {remaining}s…";
                    await ReconnectDelay(1, ct);
                }

                if (ct.IsCancellationRequested || Volatile.Read(ref _disposed) != 0)
                {
                    break;
                }

                DisconnectReason = $"{initialReason} Reconnecting…";
                await ReconnectAsync();
                if (IsConnected)
                {
                    DisconnectReason = null;
                    return; // success: cycle ends
                }

                // Attempt failed: trust/auth failures stop the cycle (manual only).
                if (DisconnectReason is { } failure && IsTrustFailure(failure))
                {
                    trustFailure = true;
                    return;
                }

                delaySeconds = Math.Min(delaySeconds * 2, ReconnectBackoffCapSeconds);
            }
        }
        catch (OperationCanceledException)
        {
            // Cancel button / disposal: leave the manual-Reconnect banner in place.
        }
        finally
        {
            IsReconnecting = false;
            ReconnectCountdown = 0;
            if (!trustFailure && Volatile.Read(ref _disposed) == 0 && !IsConnected && DisconnectReason is not null)
            {
                DisconnectReason = initialReason; // restore the plain reason for manual Reconnect
            }

            _reconnectCts?.Dispose();
            _reconnectCts = null;
        }
    }

    /// <summary>Banner Cancel: aborts the auto-reconnect cycle, keeps manual Reconnect.</summary>
    [RelayCommand]
    private void CancelReconnect() => _reconnectCts?.Cancel();

    /// <summary>OSC title → tab header (UI thread).</summary>
    private void OnTitleChanged(string title)
        => Dispatcher.UIThread.Post(() => Title = title);

    /// <summary>
    /// User-requested disconnect (status-bar button, docs/prompt/0.1.0/05 M4 task 4):
    /// disposes the transport but keeps the tab + scrollback; the banner's
    /// Reconnect button re-establishes the session.
    /// </summary>
    [RelayCommand]
    private async Task DisconnectAsync()
    {
        if (!IsConnected || IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            // Detach our handlers first: DisposeAsync raises Disconnected on the
            // read-loop thread; we set the banner deterministically here instead.
            _bundle.Session.Disconnected -= OnDisconnected;
            await _bundle.Session.DisposeAsync();
            // 0.1.35: the transfer clients are independent transports; close
            // them too so a later Reconnect starts with a fresh service.
            if (_bundle.FileTransfer is { } transfer)
            {
                await transfer.DisposeAsync();
            }
            IsConnected = false;
            DisconnectReason = "Disconnected by user.";
            RuntimeStage.Set("terminal.detach");
            // Only a manual disconnect returns to the form; transport drops
            // keep the banner and the opt-in auto-reconnect cycle intact.
            ReturnToFormRequested?.Invoke(this);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Re-establishes the session with the same profile after a disconnect.</summary>
    [RelayCommand]
    private async Task ReconnectAsync()
    {
        // Auto-reconnect cycles call this while IsReconnecting — allowed;
        // manual Reconnect stays blocked during a cycle (Cancel first).
        if (IsConnected || IsBusy || Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        // Tear the old bundle down completely before creating a fresh one:
        // SshNetSession is single-use (one connect per instance).
        var old = _bundle;
        old.Bridge.TitleChanged -= OnTitleChanged;
        old.Session.Disconnected -= OnDisconnected;
        _bundle = _factory.Create(_profile);
        old.Bridge.Dispose();
        await old.Session.DisposeAsync();
        if (old.FileTransfer is { } oldTransfer)
        {
            await oldTransfer.DisposeAsync();
        }

        // The view's TerminalControl still points at the old bridge — rebuild it.
        BridgeChanged?.Invoke();

        await ConnectAsync();
    }

    /// <summary>Disposes bridge + session (tab close / app shutdown).</summary>
    public override async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            await base.DisposeAsync().ConfigureAwait(false);
            return;
        }

        // Stop any auto-reconnect cycle before tearing the bundle down.
        if (_reconnectCts is { } reconnectCts)
        {
            try
            {
                await reconnectCts.CancelAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                // Cycle already completed and disposed its CTS.
            }
        }
        Transfer.Dispose();
        _bundle.Bridge.TitleChanged -= OnTitleChanged;
        _bundle.Session.Disconnected -= OnDisconnected;
        _bundle.Bridge.Dispose();
        await _bundle.Session.DisposeAsync().ConfigureAwait(false);
        if (_bundle.FileTransfer is { } transfer)
        {
            // Cancel + swallow is handled inside the service; teardown must
            // never throw from tab close (even mid-transfer).
            await transfer.DisposeAsync().ConfigureAwait(false);
        }

        // Closed tabs report disconnected; late events can no longer change state.
        IsConnected = false;
        await base.DisposeAsync().ConfigureAwait(false);
    }
}