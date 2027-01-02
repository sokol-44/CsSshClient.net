using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.Services;
using XtermSharp.Net.Bridge;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// Scripted test doubles for the ViewModel suite: storage is an in-memory list,
/// the session factory hands out fake sessions, dialogs return canned answers.
/// No network, no files, no windows.
/// </summary>
internal sealed class FakeStorage : ISessionStorage
{
    /// <summary>In-memory profile collection (persisted by SaveProfilesAsync).</summary>
    public List<SessionProfile> Profiles { get; } = new();

    /// <summary>In-memory known-host collection.</summary>
    public List<HostFingerprint> KnownHosts { get; } = new();

    /// <summary>Load Profiles Async.</summary>
    /// <param name="ct">The ct.</param>
    /// <returns>The result.</returns>
    public Task<IReadOnlyList<SessionProfile>> LoadProfilesAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<SessionProfile>>(Profiles.ToList());

    /// <summary>Save Profiles Async.</summary>
    /// <param name="profiles">The profiles.</param>
    /// <param name="ct">The ct.</param>
    /// <returns>The result.</returns>
    public Task SaveProfilesAsync(IEnumerable<SessionProfile> profiles, CancellationToken ct = default)
    {
        Profiles.Clear();
        Profiles.AddRange(profiles);
        return Task.CompletedTask;
    }

    /// <summary>Load Known Hosts Async.</summary>
    /// <param name="ct">The ct.</param>
    /// <returns>The result.</returns>
    public Task<IReadOnlyList<HostFingerprint>> LoadKnownHostsAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<HostFingerprint>>(KnownHosts.ToList());

    /// <summary>Save Known Host Async.</summary>
    /// <param name="fingerprint">The fingerprint.</param>
    /// <param name="ct">The ct.</param>
    /// <returns>The result.</returns>
    public Task SaveKnownHostAsync(HostFingerprint fingerprint, CancellationToken ct = default)
    {
        // Upsert by host:port (same semantics as JsonSessionStorage).
        KnownHosts.RemoveAll(k => k.Host == fingerprint.Host && k.Port == fingerprint.Port);
        KnownHosts.Add(fingerprint);
        return Task.CompletedTask;
    }
}

/// <summary>Fake transport: records sends/resizes, raises events on demand, connect result scriptable.</summary>
internal sealed class FakeSession : ISshSession
{
    /// <summary>Bytes sent to the "remote".</summary>
    public List<byte[]> Sent { get; } = new();

    /// <summary>Window-change notifications.</summary>
    public List<(uint Cols, uint Rows)> Resizes { get; } = new();

    /// <summary>ConnectAsync invocations (reconnect creates a fresh fake).</summary>
    public int ConnectCount { get; private set; }

    /// <summary>Profile passed to the last ConnectAsync (CLI flow assertions).</summary>
    public SessionProfile? LastProfile { get; private set; }

    /// <summary>Initial PTY size passed to the last ConnectAsync.</summary>
    public (uint Cols, uint Rows) LastInitialSize { get; private set; }

    /// <summary>When set, ConnectAsync throws it (simulates auth failure etc.).</summary>
    public Exception? ConnectError { get; set; }

    /// <summary>Completion source gating ConnectAsync (lets tests hold the connect open).</summary>
    public TaskCompletionSource ConnectGate { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>True after DisposeAsync.</summary>
    public bool Disposed { get; private set; }

    /// <summary>When set, DisposeAsync fails with it (cleanup error test seam).</summary>
    public Exception? DisposeError { get; set; }

    /// <summary>When set, SendAsync fails with it (transport failure test seam).</summary>
    public Exception? SendError { get; set; }

    public bool IsConnected => ConnectCount > 0 && !Disposed;
    public event Action<ReadOnlyMemory<byte>>? DataReceived;
    public event Action<string>? Disconnected;
    /// <summary>Gets or sets verify host key callback.</summary>
    public Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }
    /// <summary>Gets or sets prompt secret callback.</summary>
    public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }

    /// <summary>Simulates inbound remote bytes.</summary>
    public void Emit(byte[] data) => DataReceived?.Invoke(data);

    /// <summary>Simulates transport closure.</summary>
    public void Drop(string reason) => Disconnected?.Invoke(reason);

    /// <summary>Connect Async.</summary>
    /// <param name="profile">The profile.</param>
    /// <param name="initialColumns">The initial columns.</param>
    /// <param name="initialRows">The initial rows.</param>
    /// <param name="ct">The ct.</param>
    /// <returns>The result.</returns>
    public async Task ConnectAsync(SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct = default)
    {
        ConnectCount++;
        LastProfile = profile;
        LastInitialSize = (initialColumns, initialRows);
        await ConnectGate.Task;
        if (ConnectError is { } error)
        {
            throw error;
        }
    }

    /// <summary>Send Async.</summary>
    /// <param name="data">The data.</param>
    /// <param name="ct">The ct.</param>
    /// <returns>The result.</returns>
    public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
    {
        if (SendError is { } error)
        {
            return ValueTask.FromException(error);
        }

        Sent.Add(data.ToArray());
        return ValueTask.CompletedTask;
    }

    /// <summary>Resize Terminal.</summary>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="widthPx">The width px.</param>
    /// <param name="heightPx">The height px.</param>
    public void ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx)
        => Resizes.Add((columns, rows));

    /// <summary>Disposes test resources.</summary>
    /// <returns>The result.</returns>
    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return DisposeError is { } error ? ValueTask.FromException(error) : ValueTask.CompletedTask;
    }
}

/// <summary>Factory producing FakeSession + real TerminalBridge bundles; keeps every created fake for assertions.</summary>
internal sealed class FakeSessionFactory : ISessionFactory
{
    /// <summary>All sessions ever created (index 0 = first connect, later = reconnects).</summary>
    public List<FakeSession> Sessions { get; } = new();

    /// <summary>Optional viewport-ready task per bundle (defaults to completed).</summary>
    public Func<Task>? ViewportReadyFactory { get; set; }

    /// <summary>Optional bridge options hook (e.g. to start with non-default size in tests).</summary>
    public Func<SessionProfile, TerminalBridge>? BridgeFactory { get; set; }

    /// <summary>Creates .</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The result.</returns>
    public SessionBundle Create(SessionProfile profile)
    {
        var session = new FakeSession();
        // Auto-complete connect unless a test grabs the fake first via Created hook.
        session.ConnectGate.TrySetResult();
        Sessions.Add(session);
        Created?.Invoke(session);
        var bridge = BridgeFactory?.Invoke(profile) ?? new TerminalBridge();
        var viewportReady = ViewportReadyFactory?.Invoke() ?? Task.CompletedTask;
        bridge.Attach(new SshTerminalTransportAdapter(session, (cols, rows, _, _) =>
        {
            // no-op: tests can complete ViewportReadyFactory task externally
        }));
        return new SessionBundle(session, bridge, null, viewportReady);
    }

    /// <summary>Hook to script a fake before ConnectAsync runs (set ConnectError / reset gate).</summary>
    public Action<FakeSession>? Created { get; set; }
}

/// <summary>Dialog port with scripted answers; records prompts for assertions.</summary>
internal sealed class FakeDialogs : IDialogService
{
    /// <summary>Answer for host-key requests.</summary>
    public HostKeyDecision HostKeyAnswer { get; set; } = HostKeyDecision.AcceptAndSave;

    /// <summary>Answer for secret prompts (null = cancel).</summary>
    public string? SecretAnswer { get; set; } = "secret";

    /// <summary>Secret prompts received, in order.</summary>
    public List<(string Prompt, bool IsSecret)> Prompts { get; } = new();

    /// <summary>Confirm Host Key Async.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The result.</returns>
    public Task<HostKeyDecision> ConfirmHostKeyAsync(HostKeyVerificationRequest request)
        => Task.FromResult(HostKeyAnswer);

    /// <summary>Prompt Secret Async.</summary>
    /// <param name="prompt">The prompt.</param>
    /// <param name="isSecret">The is secret.</param>
    /// <returns>The result.</returns>
    public Task<string?> PromptSecretAsync(string prompt, bool isSecret)
    {
        Prompts.Add((prompt, isSecret));
        return Task.FromResult(SecretAnswer);
    }
}
