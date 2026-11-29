using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Desktop.Services;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Desktop.ViewModels;

/// <summary>
/// One active SSH session tab (docs/prompt/0.1.0/04 §2): owns the SessionBundle lifecycle,
/// bridges SSH-thread events to UI-thread property updates, and routes the
/// host-key/secret callbacks through <see cref="IDialogService"/>.
/// </summary>
public sealed partial class TerminalViewModel : TabItemViewModel
{
    /// <summary>0.1.6 zoom bounds (device-independent pixels).</summary>
    public const double MinFontSize = 6.0;

    /// <summary>0.1.6 zoom bounds (device-independent pixels).</summary>
    public const double MaxFontSize = 72.0;

    private readonly ISessionFactory _factory;
    private readonly IDialogService _dialogs;
    private readonly ISessionStorage? _storage; // 0.1.6: zoom persistence (null = ad-hoc, no persistence)
    private readonly SessionProfile _profile;
    private SessionBundle _bundle;
    private int _disposed;

    /// <summary>Terminal engine adapter bound to TerminalControl.</summary>
    public TerminalBridge Bridge => _bundle.Bridge;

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

    /// <summary>Effective terminal font size (profile size ± zoom, clamped 6–72).</summary>
    [ObservableProperty] private double _zoomFontSize;

    /// <summary>Status-bar indicator text for the current font size.</summary>
    public string FontSizeDisplay => $"{ZoomFontSize:0.#} pt";

    /// <summary>Updates the status text when the zoomed size changes.</summary>
    partial void OnZoomFontSizeChanged(double value) => OnPropertyChanged(nameof(FontSizeDisplay));

    /// <summary>
    /// Raised on the UI thread when Reconnect installs a fresh bridge; the view
    /// must rebuild its TerminalControl (the old one is bound to the dead bridge).
    /// </summary>
    public event Action? BridgeChanged;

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
        Title = string.IsNullOrEmpty(profile.Name) ? $"{profile.Username}@{profile.Host}" : profile.Name;
        _bundle = factory.Create(profile);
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
        SearchStatus = SearchText.Length == 0 ? null : count == 0 ? "No matches" : $"{count} matches";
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
            var all = await _storage.LoadProfilesAsync();
            if (all.FirstOrDefault(p => p.Id == _profile.Id) is not { } saved)
            {
                return; // not a saved profile
            }

            var updated = all.Select(p => p.Id == saved.Id ? p with { FontSize = size } : p).ToList();
            await _storage.SaveProfilesAsync(updated);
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
        try
        {
            var session = _bundle.Session;

            // Callbacks run on SSH worker threads; the dialog service marshals to UI.
            session.VerifyHostKeyCallback = request => _dialogs.ConfirmHostKeyAsync(request);
            session.PromptSecretCallback = (prompt, secret) => _dialogs.PromptSecretAsync(prompt, secret);
            session.Disconnected += OnDisconnected;
            _bundle.Bridge.TitleChanged += OnTitleChanged;

            await session.ConnectAsync(_profile, (uint)_bundle.Bridge.Terminal.Cols, (uint)_bundle.Bridge.Terminal.Rows);

            // Close-during-connect race (0.1.1): the tab may have been disposed
            // while the connect was in flight — a late success must not resurrect
            // IsConnected on a dead VM.
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            IsConnected = true;
        }
        catch (Exception ex)
        {
            // Connect failures (auth rejected, host unreachable, cancelled prompts)
            // are user-facing state, not crashes: show the banner with Reconnect.
            // A disposed VM ignores late failures for the same race reason.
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

    /// <summary>SSH-thread disconnect → UI-thread banner update.</summary>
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
        });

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
            IsConnected = false;
            DisconnectReason = "Disconnected by user.";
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

        // The view's TerminalControl still points at the old bridge — rebuild it.
        BridgeChanged?.Invoke();

        await ConnectAsync();
    }

    /// <summary>Disposes bridge + session (tab close / app shutdown).</summary>
    public override async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _bundle.Bridge.TitleChanged -= OnTitleChanged;
        _bundle.Session.Disconnected -= OnDisconnected;
        _bundle.Bridge.Dispose();
        await _bundle.Session.DisposeAsync();

        // Closed tabs report disconnected; late events can no longer change state.
        IsConnected = false;
    }
}