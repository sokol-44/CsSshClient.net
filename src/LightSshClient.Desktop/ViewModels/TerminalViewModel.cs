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
    private readonly ISessionFactory _factory;
    private readonly IDialogService _dialogs;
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

    /// <summary>
    /// Raised on the UI thread when Reconnect installs a fresh bridge; the view
    /// must rebuild its TerminalControl (the old one is bound to the dead bridge).
    /// </summary>
    public event Action? BridgeChanged;

    /// <summary>Creates the tab and starts connecting immediately.</summary>
    /// <param name="profile">Validated connection metadata.</param>
    /// <param name="factory">Transport/terminal bundle factory.</param>
    /// <param name="dialogs">Host-key/secret UI port.</param>
    public TerminalViewModel(SessionProfile profile, ISessionFactory factory, IDialogService dialogs)
    {
        _profile = profile;
        _factory = factory;
        _dialogs = dialogs;
        Title = string.IsNullOrEmpty(profile.Name) ? $"{profile.Username}@{profile.Host}" : profile.Name;
        _bundle = factory.Create(profile);
        _ = ConnectAsync();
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