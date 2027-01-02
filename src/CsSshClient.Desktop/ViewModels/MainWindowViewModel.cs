using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using CsSshClient.Desktop.Services;

namespace CsSshClient.Desktop.ViewModels;

/// <summary>
/// Root VM (docs/prompt/0.1.0/04 §2): flat tab collection, selection, new/close/cycle commands.
/// Composition root injects storage + session factory + dialog port.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly ISessionStorage _storage;
    private readonly ISessionFactory _factory;
    private readonly IDialogService _dialogs;

    /// <summary>Open tabs (quick-connect forms and active sessions).</summary>
    public ObservableCollection<TabItemViewModel> Tabs { get; } = new();

    /// <summary>Currently visible tab.</summary>
    [ObservableProperty] private TabItemViewModel? _selectedTab;

    /// <summary>
    /// 0.1.36 <c>--no-tabs</c>: single-connection mode (tab strip hidden, one
    /// form/terminal only). Set from CLI startup options before auto-connect.
    /// </summary>
    [ObservableProperty] private bool _noTabs;

    /// <summary>Tab strip visibility: the inverse of <see cref="NoTabs"/> (compiled XAML binding).</summary>
    public bool ShowTabs => !NoTabs;

    /// <summary>Keeps <see cref="ShowTabs"/> in sync with the CLI mode switch.</summary>
    partial void OnNoTabsChanged(bool value) => OnPropertyChanged(nameof(ShowTabs));

    /// <summary>0.1.40 T4: records the selected tab for crash-dump <c>stage=</c>.</summary>
    partial void OnSelectedTabChanged(TabItemViewModel? value)
        => RuntimeStage.Set($"tabs.select:{value?.Title ?? "none"}");

    /// <summary>
    /// Raised when the user opens the diagnostics window (toolbar button /
    /// Ctrl+Shift+D). The View owns window creation — VMs never touch Avalonia
    /// window types (MVVM boundary, docs/prompt/0.1.0/04).
    /// </summary>
    public event Action? DiagnosticsRequested;

    /// <summary>Requests the diagnostics window (PuTTY Event Log equivalent).</summary>
    [RelayCommand]
    private void OpenDiagnostics() => DiagnosticsRequested?.Invoke();

    /// <summary>
    /// 0.1.36: raised when the user clicks the Information (🛈) toolbar button.
    /// The View owns window creation; the dialog itself arrives in T5.
    /// </summary>
    public event Action? AboutRequested;

    /// <summary>Requests the Information/About window.</summary>
    [RelayCommand]
    private void OpenAbout() => AboutRequested?.Invoke();

    /// <summary>Creates the root VM with one initial quick-connect tab.</summary>
    /// <param name="storage">Profile persistence.</param>
    /// <param name="factory">Session bundle factory.</param>
    /// <param name="dialogs">Host-key/secret dialog port.</param>
    public MainWindowViewModel(ISessionStorage storage, ISessionFactory factory, IDialogService dialogs)
    {
        _storage = storage;
        _factory = factory;
        _dialogs = dialogs;
        NewConnectionTab();
    }

    /// <summary>
    /// Applies a parsed CLI invocation (0.1.3) to the initial quick-connect
    /// tab: pre-fills host/user/port/key/ciphers and auto-connects when the
    /// target is complete (host AND user). Host-only → form pre-filled, user
    /// completes it (recommended action: never guess a username).
    /// </summary>
    /// <param name="options">Parsed command line from Program.Main.</param>
    public void ApplyStartupOptions(CommandLineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        // 0.1.36: mode is set before auto-connect so the new/close commands and
        // the terminal's return-to-form hook see the final value.
        NoTabs = options.NoTabs;
        if (SelectedTab is not QuickConnectViewModel form)
        {
            return; // defensive: only the startup form can be pre-filled
        }

        form.Host = options.Host ?? string.Empty;
        form.Username = options.Username ?? string.Empty;
        form.Port = options.Port;
        form.PrivateKeyPath = options.IdentityFile;
        form.IdentityFiles = options.IdentityFiles;
        form.IdentitiesOnly = options.IdentitiesOnly ?? false;
        form.Ciphers = options.Ciphers;
        form.KexAlgorithms = options.KexAlgorithms;
        form.MACs = options.MACs;
        form.HostKeyAlgorithms = options.HostKeyAlgorithms;
        form.IdentityAgent = options.IdentityAgent;
        // 0.1.36: CLI compression/keepalive metadata is pre-filled too. CLI
        // semantics keep compression "none" unless -o Compression was given;
        // GUI-only new forms use the Advanced-popup default (zlib@openssh.com).
        form.Compression = options.Compression ?? "none";
        form.KeepAliveInterval = options.KeepAliveInterval ?? 15;
        // 0.1.34: forwarding is metadata on the form; the Ssh layer owns execution.
        form.LocalForwards = options.LocalForwards;
        form.RemoteForwards = options.RemoteForwards;
        form.DynamicForwards = options.DynamicForwards;
        form.GatewayPorts = options.GatewayPorts;
        form.ExitOnForwardFailure = options.ExitOnForwardFailure ?? false;
        form.Proxy = options.Proxy;
        form.ProxyHost = options.ProxyHost;
        form.ProxyPort = options.ProxyPort ?? 0;
        form.ProxyUser = options.ProxyUser;
        form.ProxyJump = options.ProxyJump;

        // Auto-connect reuses the exact form→terminal swap path (validation,
        // LastUsed bookkeeping, error display all stay in QuickConnectViewModel).
        if (options.CanAutoConnect)
        {
            _ = form.ConnectCommand.ExecuteAsync(null);
        }
    }

    /// <summary>Appends and selects a fresh quick-connect tab (Ctrl+Shift+T / + button).</summary>
    [RelayCommand]
    private void NewConnectionTab()
    {
        // Single-connection mode never opens a second tab; the one form/terminal
        // is swapped in place instead.
        if (NoTabs && Tabs.Count > 0)
        {
            return;
        }
        AddConnectForm();
    }

    /// <summary>Creates a quick-connect tab and selects it.</summary>
    private void AddConnectForm()
    {
        var vm = CreateConnectForm();
        Tabs.Add(vm);
        // 0.1.40 T4: stage before selection so tabs.select is the final value.
        RuntimeStage.Set("tabs.new");
        SelectedTab = vm;
    }

    /// <summary>Builds a form with its connect hook subscribed once.</summary>
    private QuickConnectViewModel CreateConnectForm()
    {
        var vm = new QuickConnectViewModel(_storage);
        vm.ConnectRequested += profile => SwapToTerminal(vm, profile);
        return vm;
    }

    /// <summary>
    /// Replaces a quick-connect tab in place with an active terminal tab
    /// (PuTTY workflow: the form becomes the session).
    /// </summary>
    private void SwapToTerminal(QuickConnectViewModel form, SessionProfile profile)
    {
        var index = Tabs.IndexOf(form);
        if (index < 0)
        {
            return; // tab closed while connecting
        }

        var terminal = new TerminalViewModel(profile, _factory, _dialogs, _storage);
        // In --no-tabs mode a manual disconnect restores the connect form;
        // tabbed mode keeps the disconnected terminal + scrollback banner.
        terminal.ReturnToFormRequested += OnReturnToForm;
        Tabs[index] = terminal;
        SelectedTab = terminal;
    }

    /// <summary>Replaces a disconnected terminal with a fresh connect form (no-tabs mode only).</summary>
    private void OnReturnToForm(TerminalViewModel terminal)
    {
        if (!NoTabs)
        {
            return;
        }
        var index = Tabs.IndexOf(terminal);
        if (index < 0)
        {
            return;
        }
        terminal.ReturnToFormRequested -= OnReturnToForm;
        // A fresh form has exactly one ConnectRequested subscription; reusing the
        // old form would double-subscribe and swap the same tab twice.
        var form = CreateConnectForm();
        Tabs[index] = form;
        SelectedTab = form;
        // DisconnectAsync already disposed the transport; this is idempotent cleanup.
        _ = DisposeTerminalAsync(terminal);
    }

    /// <summary>Disposes the replaced terminal without leaking a faulted <see cref="ValueTask"/>.</summary>
    internal static async Task DisposeTerminalAsync(TerminalViewModel terminal)
    {
        try
        {
            await terminal.DisposeAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
        {
            DebugLog.Emit(DiagnosticLevel.Basic, $"terminal cleanup failed ({ex.GetType().Name}): {ex.Message}");
        }
    }

    /// <summary>Closes a tab, disposing its session; keeps at least one tab open (docs/prompt/0.1.0/04 §2).</summary>
    /// <param name="tab">Tab to close (× button / Ctrl+Shift+W).</param>
    [RelayCommand]
    private async Task CloseTabAsync(TabItemViewModel? tab)
    {
        tab ??= SelectedTab;
        if (tab is null || !Tabs.Remove(tab))
        {
            return;
        }

        var wasSelected = ReferenceEquals(SelectedTab, tab);
        var closingTitle = tab.Title;
        await tab.DisposeAsync();
        RuntimeStage.Set($"tabs.close:{closingTitle}");

        // Never show an empty window: reopen the connect form when the last tab closes.
        if (Tabs.Count == 0)
        {
            NewConnectionTab();
        }
        else if (wasSelected || SelectedTab is null)
        {
            // Removing the selected item does not null the VM property — reselect explicitly.
            SelectedTab = Tabs[^1];
        }
    }

    /// <summary>Cycles selection forward (Ctrl+Tab) or backward (Ctrl+Shift+Tab).</summary>
    /// <param name="backward">True to move to the previous tab.</param>
    [RelayCommand]
    private void CycleTab(string? backward)
    {
        if (Tabs.Count < 2 || SelectedTab is null)
        {
            return;
        }

        var delta = backward == "back" ? -1 : 1;
        var index = (Tabs.IndexOf(SelectedTab) + delta + Tabs.Count) % Tabs.Count;
        SelectedTab = Tabs[index];
    }

    /// <summary>Disposes all sessions on app shutdown.</summary>
    public async Task ShutdownAsync()
    {
        foreach (var tab in Tabs.ToArray())
        {
            await tab.DisposeAsync().ConfigureAwait(false);
        }

        Tabs.Clear();
    }
}