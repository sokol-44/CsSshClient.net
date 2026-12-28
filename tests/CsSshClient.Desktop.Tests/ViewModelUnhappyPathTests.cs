using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.1 T6: unhappy paths for the Desktop ViewModels — validation bounds,
/// storage failures, cancelled dialogs, close-during-connect races, stale
/// profiles, and command no-ops. Fake transport/storage only (no network).
/// Governing spec: docs/prompt/0.1.0/04-avalonia-ui-and-mvvm.md §2.
/// </summary>
public sealed class ViewModelUnhappyPathTests
{
    private static readonly SessionProfile Profile = new() { Host = "rig", Username = "u", Name = "s" };

    /// <summary>Drains posted dispatcher work.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Storage double that fails every load (corrupt/locked file simulation).</summary>
    private sealed class ThrowingStorage : ISessionStorage
    {
        /// <summary>Load Profiles Async.</summary>
        /// <param name="ct">The ct.</param>
        /// <returns>The result.</returns>
        public Task<IReadOnlyList<SessionProfile>> LoadProfilesAsync(CancellationToken ct = default)
            => throw new IOException("disk on fire");
        /// <summary>Save Profiles Async.</summary>
        /// <param name="profiles">The profiles.</param>
        /// <param name="ct">The ct.</param>
        /// <returns>The result.</returns>
        public Task SaveProfilesAsync(IEnumerable<SessionProfile> profiles, CancellationToken ct = default)
            => throw new IOException("disk on fire");
        /// <summary>Load Known Hosts Async.</summary>
        /// <param name="ct">The ct.</param>
        /// <returns>The result.</returns>
        public Task<IReadOnlyList<HostFingerprint>> LoadKnownHostsAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<HostFingerprint>>([]);
        /// <summary>Save Known Host Async.</summary>
        /// <param name="fingerprint">The fingerprint.</param>
        /// <param name="ct">The ct.</param>
        /// <returns>The result.</returns>
        public Task SaveKnownHostAsync(HostFingerprint fingerprint, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    /// <summary>Unhappy: whitespace-only host/username rejected; no connect request raised.</summary>
    [AvaloniaFact]
    public async Task Connect_WhitespaceFields_Rejected()
    {
        var vm = new QuickConnectViewModel(new FakeStorage()) { Host = "   ", Username = "\t" };
        SessionProfile? requested = null;
        vm.ConnectRequested += p => requested = p;

        await vm.ConnectCommand.ExecuteAsync(null);

        Assert.Null(requested);
        Assert.NotNull(vm.ErrorMessage);
        Assert.False(vm.IsConnecting); // finally-block resets the busy flag
    }

    /// <summary>Unhappy: port bounds — 0, negative, 65536 rejected; 1 and 65535 accepted.</summary>
    [AvaloniaFact]
    public async Task Connect_PortBounds()
    {
        var vm = new QuickConnectViewModel(new FakeStorage()) { Host = "h", Username = "u" };
        var requests = 0;
        vm.ConnectRequested += _ => requests++;

        foreach (var bad in new[] { 0, -1, 65536 })
        {
            vm.Port = bad;
            await vm.ConnectCommand.ExecuteAsync(null);
            Assert.Contains("Port", vm.ErrorMessage);
        }
        Assert.Equal(0, requests);

        foreach (var good in new[] { 1, 65535 })
        {
            vm.Port = good;
            await vm.ConnectCommand.ExecuteAsync(null);
            Assert.Null(vm.ErrorMessage);
        }
        Assert.Equal(2, requests);
    }

    /// <summary>Unhappy: corrupt storage surfaces an inline error; the form still works.</summary>
    [AvaloniaFact]
    public async Task LoadProfiles_StorageFailure_InlineError_FormUsable()
    {
        var vm = new QuickConnectViewModel(new ThrowingStorage());
        await Task.Yield();
        RunDispatcher();

        Assert.Contains("Could not load saved sessions", vm.ErrorMessage);
        Assert.Empty(vm.SavedProfiles);

        // Ad-hoc connect must still validate locally (storage failure happens on
        // the LastUsed path only for saved names; SessionName empty skips it).
        vm.Host = "h";
        vm.Username = "u";
        SessionProfile? requested = null;
        vm.ConnectRequested += p => requested = p;
        await vm.ConnectCommand.ExecuteAsync(null);
        Assert.NotNull(requested);
    }

    /// <summary>Unhappy: SaveProfile with missing fields sets error, persists nothing.</summary>
    [AvaloniaFact]
    public async Task SaveProfile_MissingFields_NoPersist()
    {
        var storage = new FakeStorage();
        var vm = new QuickConnectViewModel(storage) { Host = "", Username = "u" };
        await vm.SaveProfileCommand.ExecuteAsync(null);
        Assert.NotNull(vm.ErrorMessage);
        Assert.Empty(storage.Profiles);
    }

    /// <summary>Unhappy: connecting a stale (deleted) profile name falls back to ad-hoc, no crash.</summary>
    [AvaloniaFact]
    public async Task Connect_DeletedProfileName_FallsBackToFormValues()
    {
        var storage = new FakeStorage();
        var vm = new QuickConnectViewModel(storage) { Host = "h", Username = "u", SessionName = "ghost" };
        SessionProfile? requested = null;
        vm.ConnectRequested += p => requested = p;

        await vm.ConnectCommand.ExecuteAsync(null);

        // No saved match: request carries the form snapshot, storage untouched.
        Assert.NotNull(requested);
        Assert.Equal("h", requested!.Host);
        Assert.Empty(storage.Profiles);
    }

    /// <summary>Unhappy: nonexistent key path → connect failure banner (SSH layer rejects), tab survives.</summary>
    [AvaloniaFact]
    public async Task Connect_MissingKeyPath_BannerNotCrash()
    {
        var factory = new FakeSessionFactory
        {
            Created = s => s.ConnectError = new FileNotFoundException("key not found", @"C:\nope\id_ed25519")
        };
        var vm = new TerminalViewModel(
            Profile with { PrivateKeyPath = @"C:\nope\id_ed25519" }, factory, new FakeDialogs());
        RunDispatcher();
        await Task.Yield();
        RunDispatcher();

        Assert.False(vm.IsConnected);
        Assert.Contains("key not found", vm.DisconnectReason);
        Assert.False(vm.IsBusy);

        await vm.DisposeAsync();
    }

    /// <summary>Unhappy: host-key Reject decision reaches the callback; failed connect leaves no live state.</summary>
    [AvaloniaFact]
    public async Task HostKeyReject_CallbackReturnsReject_BannerShown()
    {
        var factory = new FakeSessionFactory
        {
            // Real SshNetSession aborts the handshake when verification returns false.
            Created = s => s.ConnectError = new InvalidOperationException("Host key rejected by user.")
        };
        var dialogs = new FakeDialogs { HostKeyAnswer = HostKeyDecision.Reject };
        var vm = new TerminalViewModel(Profile, factory, dialogs);
        RunDispatcher();

        var decision = await factory.Sessions[0].VerifyHostKeyCallback!(
            new HostKeyVerificationRequest("rig", 22, "ssh-ed25519", "SHA256:x", false, null));
        Assert.Equal(HostKeyDecision.Reject, decision);

        await Task.Yield();
        RunDispatcher();
        Assert.False(vm.IsConnected);
        Assert.Contains("rejected", vm.DisconnectReason);

        // Closing the failed tab disposes the session (no leak).
        await vm.DisposeAsync();
        Assert.True(factory.Sessions[0].Disposed);
    }

    /// <summary>Unhappy: secret-dialog cancel (null) aborts connect cleanly via the failure banner.</summary>
    [AvaloniaFact]
    public async Task SecretDialogCancel_CleanAbort()
    {
        var factory = new FakeSessionFactory
        {
            Created = s => s.ConnectError = new OperationCanceledException("Authentication cancelled.")
        };
        var dialogs = new FakeDialogs { SecretAnswer = null };
        var vm = new TerminalViewModel(Profile, factory, dialogs);
        RunDispatcher();

        Assert.Null(await factory.Sessions[0].PromptSecretCallback!("Passphrase:", true));

        await Task.Yield();
        RunDispatcher();
        Assert.False(vm.IsConnected);
        Assert.Contains("cancelled", vm.DisconnectReason);
        await vm.DisposeAsync();
    }

    /// <summary>
    /// Race: tab closed while ConnectAsync is still in flight — the late success
    /// must NOT resurrect IsConnected on the disposed VM (0.1.1 fix).
    /// </summary>
    [AvaloniaFact]
    public async Task CloseDuringConnect_LateSuccess_DoesNotResurrect()
    {
        // Custom factory that does NOT auto-complete the connect gate.
        var held = new FakeSession();
        var bridge = new XtermSharp.Net.Avalonia.Bridge.TerminalBridge();
        bridge.Attach(new CsSshClient.Desktop.Services.SshTerminalTransportAdapter(held));
        var factory = new HeldSessionFactory(new CsSshClient.Desktop.Services.SessionBundle(held, bridge));
        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());

        // Close the tab while the connect is still awaiting the gate.
        await vm.DisposeAsync();
        Assert.True(held.Disposed);

        // Now the transport "finishes connecting" — the late continuation must
        // not flip IsConnected back on the disposed VM.
        held.ConnectGate.TrySetResult();
        await Task.Yield();
        RunDispatcher();

        Assert.False(vm.IsConnected);
        Assert.False(vm.IsBusy);
    }

    /// <summary>Unhappy: Reconnect after a failed connect builds a fresh bundle and can succeed.</summary>
    [AvaloniaFact]
    public async Task Reconnect_AfterFailedConnect_FreshBundleSucceeds()
    {
        var fail = true;
        var factory = new FakeSessionFactory
        {
            Created = s =>
            {
                if (fail) { s.ConnectError = new IOException("unreachable"); }
            }
        };
        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());
        RunDispatcher();
        await Task.Yield();
        RunDispatcher();
        Assert.False(vm.IsConnected);

        fail = false; // network "comes back"
        await vm.ReconnectCommand.ExecuteAsync(null);
        RunDispatcher();

        Assert.Equal(2, factory.Sessions.Count);
        Assert.True(factory.Sessions[0].Disposed);
        Assert.True(vm.IsConnected);
        Assert.Null(vm.DisconnectReason);
        await vm.DisposeAsync();
    }

    /// <summary>Unhappy: Reconnect after disposal is a no-op (no zombie bundle).</summary>
    [AvaloniaFact]
    public async Task Reconnect_AfterDispose_NoOp()
    {
        var factory = new FakeSessionFactory();
        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());
        RunDispatcher();
        factory.Sessions[0].Drop("closed");
        RunDispatcher();
        await vm.DisposeAsync();

        await vm.ReconnectCommand.ExecuteAsync(null);

        Assert.Single(factory.Sessions); // no fresh bundle created
    }

    /// <summary>Unhappy: Disconnect while not connected / while busy is a no-op.</summary>
    [AvaloniaFact]
    public async Task Disconnect_WhenNotConnected_NoOp()
    {
        var factory = new FakeSessionFactory
        {
            Created = s => s.ConnectError = new IOException("down")
        };
        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());
        RunDispatcher();
        await Task.Yield();
        RunDispatcher();

        await vm.DisconnectCommand.ExecuteAsync(null);

        Assert.False(factory.Sessions[0].Disposed); // nothing to disconnect
        await vm.DisposeAsync();
    }

    /// <summary>Unhappy: closing a form tab that is mid-connect removes it; late swap is ignored.</summary>
    [AvaloniaFact]
    public async Task CloseFormTab_LateConnectRequest_NoSwap()
    {
        var storage = new FakeStorage();
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(storage, factory, new FakeDialogs());
        var form = (QuickConnectViewModel)vm.SelectedTab!;
        form.Host = "h";
        form.Username = "u";

        // Close the form before executing connect: the stale ConnectRequested
        // handler must find index < 0 and skip the swap (guard in SwapToTerminal).
        await vm.CloseTabCommand.ExecuteAsync(form);
        await form.ConnectCommand.ExecuteAsync(null);
        RunDispatcher();

        Assert.Single(vm.Tabs);
        Assert.IsType<QuickConnectViewModel>(vm.SelectedTab);
        Assert.Empty(factory.Sessions); // no orphan session created
    }

    /// <summary>Unhappy: CloseTab with a foreign tab object is a no-op.</summary>
    [AvaloniaFact]
    public async Task CloseTab_ForeignTab_NoOp()
    {
        var vm = new MainWindowViewModel(new FakeStorage(), new FakeSessionFactory(), new FakeDialogs());
        var foreign = new QuickConnectViewModel(new FakeStorage());

        await vm.CloseTabCommand.ExecuteAsync(foreign);

        Assert.Single(vm.Tabs);
        Assert.DoesNotContain(foreign, vm.Tabs);
    }

    /// <summary>Unhappy: CycleTab with a single tab does nothing.</summary>
    [AvaloniaFact]
    public void CycleTab_SingleTab_NoOp()
    {
        var vm = new MainWindowViewModel(new FakeStorage(), new FakeSessionFactory(), new FakeDialogs());
        var only = vm.SelectedTab;
        vm.CycleTabCommand.Execute(null);
        Assert.Same(only, vm.SelectedTab);
    }

    /// <summary>Factory handing out one pre-built bundle whose connect gate stays open.</summary>
    private sealed class HeldSessionFactory(CsSshClient.Desktop.Services.SessionBundle bundle)
        : CsSshClient.Desktop.Services.ISessionFactory
    {
        /// <summary>Creates .</summary>
        /// <param name="profile">The profile.</param>
        /// <returns>The result.</returns>
        public CsSshClient.Desktop.Services.SessionBundle Create(SessionProfile profile) => bundle;
    }
}
