using System.Buffers;
using System.Net.Sockets;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using CsSshClient.Ssh.Agent;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace CsSshClient.Ssh;

/// <summary>
/// SSH.NET-backed implementation of <see cref="ISshSession"/> (Adapter pattern):
/// wraps <see cref="SshClient"/> + <see cref="ShellStream"/> and exposes raw byte
/// I/O to the Terminal layer without leaking SSH.NET types across the boundary.
/// Threading model (docs/prompt/0.1.0/00 §3): one background read loop raises
/// <see cref="DataReceived"/> with pooled-buffer memory valid only during the
/// callback; writes are serialized by a semaphore because ShellStream writes
/// are not safe under concurrent callers.
/// </summary>
public sealed class SshNetSession : ISshSession, IFileTransferSessionFactory
{
    private const int ReadBufferSize = 16384;   // 16 KB pooled read buffer (spec §2.2)
    private const int ShellBufferSize = 65536;  // ShellStream internal buffer
    private static readonly TimeSpan DefaultInitialViewportWait = TimeSpan.FromMilliseconds(50);

    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly Lock _stateLock = new();
    private readonly Lock _viewportLock = new();
    private readonly TaskCompletionSource<bool> _viewportReadyTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _initialViewportWait;

    private SshClient? _client;
    private ShellStream? _shellStream;
    private CancellationTokenSource? _readCts;
    private Task? _readLoop;
    private byte[]? _readBuffer;
    private int _disconnectRaised; // 0/1 flag; Interlocked guarantees single Disconnected event
    private bool _disposed;
    private AgentPrivateKeySource? _agentSource; // agent connection lifetime = session lifetime
    private ForwardingManager? _forwarding; // 0.1.34: owns forwards for this connection
    private ProxyJumpConnector? _jumpConnector; // 0.1.34 T4: owns jump-hop clients/forwards
    private TerminalViewport? _latestViewport;  // last requested size (may arrive before shell is ready)
    private TerminalViewport? _appliedViewport; // last size applied to PTY (dedupe)
    private readonly int _diagId = SessionDiagnosticsRegistry.Register("SshNetSession");

    /// <summary>Creates a session with default time/viewport-wait behavior.</summary>
    public SshNetSession()
        : this(TimeProvider.System, DefaultInitialViewportWait)
    {
    }

    /// <summary>Creates a session with configurable time source/wait (tests).</summary>
    internal SshNetSession(TimeProvider timeProvider, TimeSpan? initialViewportWait = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _initialViewportWait = initialViewportWait ?? DefaultInitialViewportWait;
    }

    /// <summary>
    /// Terminal viewport size (grid and pixel dimensions) used for PTY sizing.
    /// </summary>
    /// <param name="Columns">Column count.</param>
    /// <param name="Rows">Row count.</param>
    /// <param name="WidthPx">Width in pixels.</param>
    /// <param name="HeightPx">Height in pixels.</param>
    private readonly record struct TerminalViewport(uint Columns, uint Rows, uint WidthPx, uint HeightPx)
    {
        public bool IsValid => Columns > 0 && Rows > 0;
    }

    /// <inheritdoc/>
    public bool IsConnected
    {
        get
        {
            try
            {
                return _client?.IsConnected == true && _shellStream is not null;
            }
            catch (ObjectDisposedException)
            {
                // SSH.NET throws once the client is disposed (e.g. after a failed
                // connect); a disposed transport is by definition not connected.
                return false;
            }
        }
    }

    /// <inheritdoc/>
    public event Action<ReadOnlyMemory<byte>>? DataReceived;

    /// <inheritdoc/>
    public event Action<string>? Disconnected;

    /// <inheritdoc/>
    public Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }

    /// <inheritdoc/>
    public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }

    /// <summary>
    /// Optional TOFU verifier. When set, host keys are checked against
    /// <c>known_hosts.json</c>; when null, <see cref="VerifyHostKeyCallback"/> alone decides.
    /// </summary>
    public KnownHostsVerifier? HostKeyVerifier { get; set; }

    /// <inheritdoc/>
    public async Task ConnectAsync(SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_client is not null)
        {
            throw new InvalidOperationException("Session is already connecting or connected.");
        }
        SessionDiagnosticsRegistry.Update(_diagId, $"connecting {profile.Host}:{profile.Port}");
        SessionDiagnosticsRegistry.SetMetadata(_diagId, new SessionDiagnosticsRegistry.SessionMetadata(
            Host: profile.Host,
            Username: profile.Username,
            Port: profile.Port,
            AuthMethod: DescribeAuthMethods(profile)));

        // Spec A/B (level 1): resolved target + client identity. SSH.NET logs
        // the TCP/DNS detail and version banners itself (bridged via SshDiagnostics).
        DebugLog.Emit(DiagnosticLevel.Basic,
            $"Connecting to {profile.Host}:{profile.Port} as '{profile.Username}' (SSH.NET {typeof(SshClient).Assembly.GetName().Version})");

        // 0.1.34 T3: proxy credential is prompted through the existing masked
        // secret callback and held only for this connection — never persisted.
        var proxyPassword = await PromptProxyPasswordAsync(profile).ConfigureAwait(false);

        // 0.1.34 T4: ProxyJump is a composed chain of real SSH connections.
        // Each hop gets its own TOFU check and auth; the connector rewrites the
        // destination to the last hop's loopback forward. The final client below
        // is connected exactly as in the direct case.
        SessionProfile effective = profile;
        if (!string.IsNullOrWhiteSpace(profile.ProxyJump))
        {
            _jumpConnector = new ProxyJumpConnector(
                async (hopProfile, token) =>
                {
                    var hopInfo = BuildConnectionInfo(hopProfile, null);
                    var hopClient = new SshClient(hopInfo)
                    {
                        KeepAliveInterval = hopProfile.KeepAliveInterval <= 0
                            ? Timeout.InfiniteTimeSpan
                            : TimeSpan.FromSeconds(hopProfile.KeepAliveInterval)
                    };
                    // Per-hop TOFU: never reuse the destination's trust decision.
                    hopClient.HostKeyReceived += (_, e) => OnHostKeyReceived(hopProfile, e);
                    await hopClient.ConnectAsync(token).ConfigureAwait(false);
                    return hopClient;
                },
                (c, h, p) => new SshJumpForward(c, h, p),
                (level, message) => DebugLog.Emit(level, message));
            try
            {
                effective = await _jumpConnector.ConnectAsync(profile, ct).ConfigureAwait(false);
            }
            catch
            {
                // Connector self-disposes on failure; this guards the outer
                // field so a failed connect leaves no dangling hop sockets.
                _jumpConnector.Dispose();
                _jumpConnector = null;
                throw;
            }
        }

        var connectionInfo = BuildConnectionInfo(effective, proxyPassword);
        var client = new SshClient(connectionInfo)
        {
            // 0.1.6: profile-configurable keepalive; 0 → InfiniteTimeSpan, which
            // SSH.NET treats as "stop the keepalive timer" (decompile-verified:
            // BaseClient.KeepAliveInterval setter, EnsureValidTimeout allows -1 ms).
            KeepAliveInterval = effective.KeepAliveInterval <= 0
                ? Timeout.InfiniteTimeSpan
                : TimeSpan.FromSeconds(effective.KeepAliveInterval)
        };
        // Spec H (level 2): keepalive configuration for this session.
        DebugLog.Emit(DiagnosticLevel.Detailed,
            $"{profile.Host}:{profile.Port} keepalive interval {(effective.KeepAliveInterval <= 0 ? "off" : $"{effective.KeepAliveInterval} s")}, connect timeout {effective.ConnectTimeout} s");

        // Subscribe BEFORE connecting: the event fires during the key exchange.
        client.HostKeyReceived += (_, e) => OnHostKeyReceived(effective, e);

        _client = client;

        try
        {
            var connectTask = client.ConnectAsync(ct);
            try
            {
                await connectTask.WaitAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // SSH.NET may ignore ct during KEX/auth waits (qB/2026.0.1). Unblock caller,
                // but do not dispose concurrently: background connect owns cleanup after it finishes.
                var abandoned = Interlocked.Exchange(ref _client, null);
                var abandonedJump = Interlocked.Exchange(ref _jumpConnector, null);
                if (abandoned is not null || abandonedJump is not null)
                {
                    _ = connectTask.ContinueWith(t =>
                    {
                        if (t.IsFaulted) _ = t.Exception;
                        try { abandoned?.Dispose(); } catch { }
                        try { abandonedJump?.Dispose(); } catch { }
                    }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                }
                SessionDiagnosticsRegistry.Update(_diagId, $"connect cancelled {profile.Host}:{profile.Port}");
                throw;
            }

            await OpenShellAndStartReadLoopAsync(client, profile, initialColumns, initialRows, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Spec H (level 1): connect failure reason. SSH.NET exception
            // messages are secret-free (verified by SshChecklistGapTests).
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"{profile.Host}:{profile.Port} connect failed: {ex.GetType().Name}: {ex.Message}");
            // Connect failed: tear down partial state so the instance can be discarded cleanly.
            await DisposeCoreAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Opens the interactive shell channel and starts the read loop.
    /// </summary>
    /// <param name="client">Connected SSH client.</param>
    /// <param name="profile">Session profile.</param>
    /// <param name="initialColumns">Initial terminal columns.</param>
    /// <param name="initialRows">Initial terminal rows.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the shell is opened and the read loop has started.</returns>
    private async Task OpenShellAndStartReadLoopAsync(SshClient client, SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct)
    {
        // Spec F (level 1): transport up + authenticated.
        DebugLog.Emit(DiagnosticLevel.Basic,
            $"{profile.Host}:{profile.Port} authenticated; opening shell");
        ct.ThrowIfCancellationRequested();

        // 0.1.33 (level 2): negotiated algorithm names from SSH.NET's
        // ConnectionInfo. Nullable strings: AEAD ciphers have no separate MAC.
        var negotiated = client.ConnectionInfo;
        DebugLog.Emit(DiagnosticLevel.Detailed,
            $"{profile.Host}:{profile.Port} negotiated: kex={negotiated.CurrentKeyExchangeAlgorithm ?? "-"}, " +
            $"hostkey={negotiated.CurrentHostKeyAlgorithm ?? "-"}, " +
            $"cipher={negotiated.CurrentClientEncryption ?? "-"}/{negotiated.CurrentServerEncryption ?? "-"}, " +
            $"mac={negotiated.CurrentClientHmacAlgorithm ?? "-"}/{negotiated.CurrentServerHmacAlgorithm ?? "-"}");

        // 0.1.34: forwards are attached and started after authentication,
        // before the shell, so a failed forward is reported before any
        // remote command runs. Ports are stopped in DisposeCoreAsync.
        _forwarding = new ForwardingManager(new ForwardedPortFactory(),
            (level, message) => DebugLog.Emit(level, message));
        _forwarding.Start(client, profile);

        // 0.2.1: wait briefly for a real arranged viewport (control -> bridge -> transport)
        // before pty-req so TUI apps (mc/vim) start at the real size. Bounded to avoid hangs.
        if (!HasViewport && _initialViewportWait > TimeSpan.Zero)
        {
            await WaitForInitialViewportAsync(ct).ConfigureAwait(false);
        }

        TerminalViewport startSize;
        lock (_viewportLock)
        {
            startSize = _latestViewport is { IsValid: true } vp
                ? vp
                : new TerminalViewport(initialColumns > 0 ? initialColumns : 80, initialRows > 0 ? initialRows : 24, 0, 0);
            _appliedViewport = startSize;
        }

        // xterm-256color matches the terminal emulator's capabilities.
        var shellStream = client.CreateShellStream(
            terminalName: "xterm-256color",
            columns: startSize.Columns,
            rows: startSize.Rows,
            width: startSize.WidthPx,
            height: startSize.HeightPx,
            bufferSize: ShellBufferSize);
        // Spec G (level 2): PTY/shell request parameters.
        DebugLog.Emit(DiagnosticLevel.Detailed,
            $"{profile.Host}:{profile.Port} shell + pty-req: TERM=xterm-256color {startSize.Columns}x{startSize.Rows}");

        TerminalViewport? replaySize = null;
        lock (_viewportLock)
        {
            _shellStream = shellStream;
            if (_latestViewport is { IsValid: true } latest && !IsSameGridSize(latest, startSize))
            {
                _appliedViewport = latest;
                replaySize = latest;
            }
        }

        if (replaySize is { } replay)
        {
            DebugLog.Emit(DiagnosticLevel.Detailed, $"window-change replay: {replay.Columns}x{replay.Rows} ({replay.WidthPx}x{replay.HeightPx} px)");
            SendWindowChangeSafe(shellStream, replay);
        }

        _readBuffer = ArrayPool<byte>.Shared.Rent(ReadBufferSize);
        _readCts = new CancellationTokenSource();

        // Dedicated background loop: ShellStream.Read blocks, so it must not
        // run on the caller's (UI) thread or the thread pool via fake-async.
        _readLoop = Task.Run(() => ReadLoopAsync(_readCts.Token), CancellationToken.None);
        SessionDiagnosticsRegistry.Update(_diagId, $"connected {profile.Host}:{profile.Port}");
    }

    /// <inheritdoc/>
    public async ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
    {
        var stream = _shellStream ?? throw new InvalidOperationException("Session is not connected.");

        // Serialize writes: UI key events and terminal auto-responses (e.g. DA
        // queries) can race; ShellStream.WriteAsync is not concurrency-safe.
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(data, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <inheritdoc/>
    public void ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx)
    {
        // Zero-sized grids are meaningless to the remote pty; ignore them.
        if (columns == 0 || rows == 0)
        {
            return;
        }

        var next = new TerminalViewport(columns, rows, widthPx, heightPx);
        ShellStream? streamToNotify = null;

        lock (_viewportLock)
        {
            _latestViewport = next;
            _viewportReadyTcs.TrySetResult(true);

            if (_shellStream is not null && (_appliedViewport is null || !IsSameGridSize(next, _appliedViewport.Value)))
            {
                _appliedViewport = next;
                streamToNotify = _shellStream;
            }
        }

        // Spec G (level 2): window-change request (server-side SIGWINCH).
        DebugLog.Emit(DiagnosticLevel.Detailed, $"window-change: {columns}x{rows} ({widthPx}x{heightPx} px)");

        if (streamToNotify is not null)
        {
            SendWindowChangeSafe(streamToNotify, next);
        }
    }

    /// <summary>
    /// Gets a value indicating whether a terminal viewport size has been requested.
    /// </summary>
    private bool HasViewport
    {
        get { lock (_viewportLock) { return _latestViewport is { IsValid: true }; } }
    }

    /// <summary>
    /// Waits briefly for an initial terminal viewport before opening the shell.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the wait ends or a viewport is available.</returns>
    private async Task WaitForInitialViewportAsync(CancellationToken ct)
    {
        try
        {
            using var timeoutCts = new CancellationTokenSource(_initialViewportWait, _timeProvider);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
            await _viewportReadyTcs.Task.WaitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Bounded wait elapsed (headless test, hidden tab, or real 80x24 size).
        }
    }

    /// <summary>
    /// Determines whether two viewports have the same grid size.
    /// </summary>
    /// <param name="a">First viewport.</param>
    /// <param name="b">Second viewport.</param>
    /// <returns><c>true</c> when column and row counts match; otherwise <c>false</c>.</returns>
    private static bool IsSameGridSize(TerminalViewport a, TerminalViewport b) =>
        a.Columns == b.Columns && a.Rows == b.Rows && a.WidthPx == b.WidthPx && a.HeightPx == b.HeightPx;

    /// <summary>
    /// Sends a PTY window-change request, swallowing errors during teardown/races.
    /// </summary>
    /// <param name="stream">Active shell stream.</param>
    /// <param name="size">Viewport size to apply.</param>
    private static void SendWindowChangeSafe(ShellStream stream, TerminalViewport size)
    {
        try
        {
            stream.ChangeWindowSize(size.Columns, size.Rows, size.WidthPx, size.HeightPx);
        }
        catch (ObjectDisposedException) { }
        catch (SshException) { }
    }

    internal bool HasViewportForTest => HasViewport;
    /// <summary>
    /// Waits for an initial viewport (test hook).
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the wait ends or a viewport is available.</returns>
    internal Task WaitForInitialViewportForTestAsync(CancellationToken ct) => WaitForInitialViewportAsync(ct);
    /// <summary>
    /// Gets the latest requested viewport (test hook).
    /// </summary>
    internal (uint Cols, uint Rows, uint WidthPx, uint HeightPx)? LatestViewportForTest
    {
        get { lock (_viewportLock) { return _latestViewport is { } vp ? (vp.Columns, vp.Rows, vp.WidthPx, vp.HeightPx) : null; } }
    }
    /// <summary>
    /// Gets the last viewport applied to the PTY (test hook).
    /// </summary>
    internal (uint Cols, uint Rows, uint WidthPx, uint HeightPx)? AppliedViewportForTest
    {
        get { lock (_viewportLock) { return _appliedViewport is { } vp ? (vp.Columns, vp.Rows, vp.WidthPx, vp.HeightPx) : null; } }
    }

    /// <summary>
    /// Resolves the startup viewport used when opening the shell (test hook).
    /// </summary>
    /// <param name="initialColumns">Fallback column count.</param>
    /// <param name="initialRows">Fallback row count.</param>
    /// <returns>The resolved viewport tuple.</returns>
    internal (uint Cols, uint Rows, uint WidthPx, uint HeightPx) ResolveStartViewportForTest(uint initialColumns, uint initialRows)
    {
        lock (_viewportLock)
        {
            var start = _latestViewport is { IsValid: true } vp
                ? vp
                : new TerminalViewport(initialColumns > 0 ? initialColumns : 80, initialRows > 0 ? initialRows : 24, 0, 0);
            _appliedViewport = start;
            return (start.Columns, start.Rows, start.WidthPx, start.HeightPx);
        }
    }

    /// <summary>
    /// Computes a replay viewport when the latest requested size differs from startup (test hook).
    /// </summary>
    /// <param name="start">Startup viewport.</param>
    /// <returns>The viewport to replay, or <c>null</c> when no replay is needed.</returns>
    internal (uint Cols, uint Rows, uint WidthPx, uint HeightPx)? ConsumeReplayForTest((uint Cols, uint Rows, uint WidthPx, uint HeightPx) start)
    {
        lock (_viewportLock)
        {
            var startVp = new TerminalViewport(start.Cols, start.Rows, start.WidthPx, start.HeightPx);
            if (_latestViewport is { IsValid: true } latest && !IsSameGridSize(latest, startVp))
            {
                _appliedViewport = latest;
                return (latest.Columns, latest.Rows, latest.WidthPx, latest.HeightPx);
            }
            return null;
        }
    }
    /// <summary>
    /// Prompts for the proxy password only when a proxy is configured and a
    /// secret callback exists. A null answer means anonymous proxy access; no
    /// retry loop exists here because the proxy handshake happens inside SSH.NET.
    /// </summary>
    /// <param name="profile">Connection profile with proxy metadata.</param>
    /// <returns>Prompted password, or null when none is needed/available.</returns>
    internal async Task<string?> PromptProxyPasswordAsync(SessionProfile profile)
    {
        if (ParseProxyType(profile.Proxy) == ProxyTypes.None)
        {
            return null;
        }
        if (PromptSecretCallback is not { } prompt)
        {
            return null; // offline transports/tests have no UI prompt
        }
        return await prompt($"Proxy password for {profile.ProxyUser ?? profile.Username}@{profile.ProxyHost}:", true)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Maps a persisted/CLI proxy name to SSH.NET's <see cref="ProxyTypes"/>.
    /// Unknown names fail fast (hand-edited sessions.json must not silently
    /// downgrade to a direct connection).
    /// </summary>
    /// <param name="value">Proxy name from the profile.</param>
    /// <returns>The corresponding proxy type.</returns>
    private static ProxyTypes ParseProxyType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return ProxyTypes.None;
        }
        if (value.Equals("socks4", StringComparison.OrdinalIgnoreCase))
        {
            return ProxyTypes.Socks4;
        }
        if (value.Equals("socks5", StringComparison.OrdinalIgnoreCase))
        {
            return ProxyTypes.Socks5;
        }
        if (value.Equals("http", StringComparison.OrdinalIgnoreCase))
        {
            return ProxyTypes.Http;
        }
        throw new ArgumentException($"invalid Proxy '{value}' (none|socks4|socks5|http)", nameof(value));
    }

    /// <summary>
    /// Builds authentication methods per spec §2.1 + 0.1.4: agent identities
    /// first (when enabled and reachable), then the configured private key
    /// (SSH.NET 2026.0.1 parses OpenSSH/PEM AND PuTTY .ppk v2/v3 natively),
    /// always keyboard-interactive so password/2FA prompts reach the UI callback.
    /// Internal for unit testing (InternalsVisibleTo): auth order assertions.
    /// </summary>
    internal ConnectionInfo BuildConnectionInfo(SessionProfile profile, string? proxyPassword = null)
    {
        var methods = new List<AuthenticationMethod>();

        // 0.1.4: agent auth first (OpenSSH parity - agent keys are the user's
        // preferred identities). Unreachable/empty agent -> graceful skip.
        // 0.1.9: IdentitiesOnly=yes skips the agent sweep entirely.
        if (!profile.IdentitiesOnly)
        {
            var agentMethod = TryBuildAgentMethod(profile);
            if (agentMethod is not null)
            {
                methods.Add(agentMethod);
            }
        }
        // 0.1.9: ordered multi-identity support.
        foreach (var identityPath in profile.EffectiveIdentityFiles)
        {
            if (string.IsNullOrWhiteSpace(identityPath))
                continue;
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"{profile.Host}:{profile.Port} offering identity file {identityPath}");
            var keyFile = LoadKeyWithPassphrasePrompt(identityPath);
            methods.Add(new PrivateKeyAuthenticationMethod(profile.Username, keyFile));
        }

        // Keyboard-interactive covers server-side password and OTP/2FA prompts
        // without ever persisting the secret (PromptSecretCallback contract).
        var keyboardInteractive = new KeyboardInteractiveAuthenticationMethod(profile.Username);
        keyboardInteractive.AuthenticationPrompt += OnAuthenticationPrompt;
        methods.Add(keyboardInteractive);

        // Many servers offer only "publickey,password" (no keyboard-interactive).
        // The lazy wrapper prompts only when the server actually selects password
        // auth, so key-only logins never see a password dialog.
        if (PromptSecretCallback is { } prompt)
        {
            methods.Add(new PromptPasswordAuthenticationMethod(profile.Username, prompt));
        }

        // Spec F (level 2): configured auth method order (server may pick any).
        DebugLog.Emit(DiagnosticLevel.Detailed,
            $"{profile.Host}:{profile.Port} auth methods configured: {string.Join(", ", methods.Select(m => m.Name))}");

        // 0.1.34 T3: proxy-aware ConnectionInfo carries the SAME auth methods;
        // the proxy password is passed in memory only (never logged/persisted).
        var proxyType = ParseProxyType(profile.Proxy);
        ConnectionInfo connectionInfo;
        if (proxyType == ProxyTypes.None)
        {
            connectionInfo = new ConnectionInfo(profile.Host, profile.Port, profile.Username, methods.ToArray());
        }
        else
        {
            // Validate here so hand-edited JSON fails before any TCP connect.
            if (string.IsNullOrWhiteSpace(profile.ProxyHost))
            {
                throw new ArgumentException("ProxyHost is required when Proxy is enabled", nameof(profile));
            }
            if (profile.ProxyPort is < 1 or > 65535)
            {
                throw new ArgumentOutOfRangeException(nameof(profile), "ProxyPort must be 1-65535 when Proxy is enabled");
            }
            connectionInfo = new ConnectionInfo(profile.Host, profile.Port, profile.Username,
                proxyType, profile.ProxyHost, profile.ProxyPort, profile.ProxyUser, proxyPassword, methods.ToArray());
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"{profile.Host}:{profile.Port} via {proxyType} proxy {profile.ProxyHost}:{profile.ProxyPort} as '{profile.ProxyUser ?? "anonymous"}'");
        }
        // 0.1.6: profile-configurable connect timeout (clamp defensively —
        // profiles can also come from JSON edited by hand).
        connectionInfo.Timeout = TimeSpan.FromSeconds(Math.Clamp(profile.ConnectTimeout, 1, 3600));

        ApplyCipherPreference(connectionInfo, profile.Ciphers);
        ApplyAlgorithmPreferences(connectionInfo, profile.KexAlgorithms, profile.MACs, profile.HostKeyAlgorithms);
        ApplyCompressionPreference(connectionInfo, profile.Compression ?? "none");
        return connectionInfo;
    }

    /// <summary>
    /// Applies the profile's cipher preference order (0.1.3 CLI -c) by
    /// reordering SSH.NET's supported-encryption dictionary. Unknown names are
    /// rejected BEFORE any TCP connect (fail fast; a typo must not silently
    /// fall back to the default order). Internal for unit testing.
    /// </summary>
    /// <param name="connectionInfo">Connection being configured.</param>
    /// <param name="ciphers">Preference order; empty leaves the library default.</param>
    internal static void ApplyCipherPreference(ConnectionInfo connectionInfo, IReadOnlyList<string> ciphers)
    {
        if (ciphers.Count == 0)
        {
            return; // library default order (security-reviewed in 0.1.1 T15)
        }

        var supported = connectionInfo.Encryptions;
        var reordered = new List<KeyValuePair<string, CipherInfo>>();
        foreach (var name in ciphers)
        {
            if (!supported.TryGetValue(name, out var factory))
            {
                throw new ArgumentException(
                    $"unknown cipher '{name}'; supported: {string.Join(", ", supported.Keys)}", nameof(ciphers));
            }
            reordered.Add(new KeyValuePair<string, CipherInfo>(name, factory));
        }

        // Replace the dictionary contents in the requested order; SSH.NET
        // negotiates by iterating this dictionary's insertion order.
        supported.Clear();
        foreach (var (name, factory) in reordered)
        {
            supported[name] = factory;
        }

        DebugLog.Emit(DiagnosticLevel.Basic,
            $"{connectionInfo.Host}:{connectionInfo.Port} cipher preference: {string.Join(", ", ciphers)}");
    }

    /// <summary>
    /// Applies the 0.1.33 ordered preferences for key exchange, MAC and host key
    /// by reordering SSH.NET's supported-algorithm dictionaries in place. All
    /// names are validated BEFORE any dictionary is cleared, so an invalid name
    /// cannot leave the connection half-configured. Empty list = library default.
    /// Internal for unit testing.
    /// </summary>
    /// <param name="connectionInfo">Connection being configured.</param>
    /// <param name="kexAlgorithms">Key exchange preference order.</param>
    /// <param name="macs">MAC preference order.</param>
    /// <param name="hostKeyAlgorithms">Host key preference order.</param>
    internal static void ApplyAlgorithmPreferences(
        ConnectionInfo connectionInfo,
        IReadOnlyList<string> kexAlgorithms,
        IReadOnlyList<string> macs,
        IReadOnlyList<string> hostKeyAlgorithms)
    {
        // Validate all three lists first — a single typo must not partially
        // reorder the negotiation surface (fail fast, before TCP connect).
        var kex = BuildPreference(connectionInfo.KeyExchangeAlgorithms, kexAlgorithms, "key exchange");
        var mac = BuildPreference(connectionInfo.HmacAlgorithms, macs, "MAC");
        var hostKey = BuildPreference(connectionInfo.HostKeyAlgorithms, hostKeyAlgorithms, "host key");

        CommitPreference(connectionInfo.KeyExchangeAlgorithms, kex);
        CommitPreference(connectionInfo.HmacAlgorithms, mac);
        CommitPreference(connectionInfo.HostKeyAlgorithms, hostKey);

        if (kexAlgorithms.Count > 0 || macs.Count > 0 || hostKeyAlgorithms.Count > 0)
        {
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"{connectionInfo.Host}:{connectionInfo.Port} algorithm preference: " +
                $"kex=[{string.Join(", ", kexAlgorithms)}] mac=[{string.Join(", ", macs)}] " +
                $"hostkey=[{string.Join(", ", hostKeyAlgorithms)}]");
        }
    }

    /// <summary>
    /// Validates a preference list against the supported algorithm names and
    /// returns the ordered (name, factory) entries; empty input yields no change.
    /// </summary>
    private static List<KeyValuePair<string, T>> BuildPreference<T>(
        IOrderedDictionary<string, T> supported, IReadOnlyList<string> names, string label)
    {
        if (names.Count == 0)
        {
            return []; // library default order (security-reviewed)
        }

        var ordered = new List<KeyValuePair<string, T>>(names.Count);
        foreach (var name in names)
        {
            if (!supported.TryGetValue(name, out var factory))
            {
                throw new ArgumentException(
                    $"unknown {label} algorithm '{name}'; supported: {string.Join(", ", supported.Keys)}", nameof(names));
            }
            ordered.Add(new KeyValuePair<string, T>(name, factory));
        }
        return ordered;
    }

    /// <summary>Commits pre-validated entries in preference order; SSH.NET iterates insertion order.</summary>
    private static void CommitPreference<T>(
        IOrderedDictionary<string, T> supported, List<KeyValuePair<string, T>> ordered)
    {
        if (ordered.Count == 0)
        {
            return;
        }
        supported.Clear();
        foreach (var (name, factory) in ordered)
        {
            supported[name] = factory;
        }
    }

    /// <summary>
    /// Applies SSH compression preference to connection info algorithms.
    /// </summary>
    /// <param name="connectionInfo">SSH.NET connection info to update.</param>
    /// <param name="compression">Compression preference (<c>yes</c>/<c>no</c>/<c>delayed</c>).</param>
    internal static void ApplyCompressionPreference(ConnectionInfo connectionInfo, string compression)
    {
        var supported = connectionInfo.CompressionAlgorithms;
        var requested = string.IsNullOrWhiteSpace(compression) ? "none" : compression;
        if (requested.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            // Keep only the "none" (null) entry.
            var noneFactory = supported.TryGetValue("none", out var nf) ? nf : null;
            supported.Clear();
            if (noneFactory is not null || supported.ContainsKey("none"))
            {
                // re-add none if present originally; fall through to add null mapping
            }
            // SSH.NET maps "none" -> null factory; ensure entry exists.
            if (!supported.ContainsKey("none"))
            {
                supported["none"] = null;
            }
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"{connectionInfo.Host}:{connectionInfo.Port} compression preference: none");
            return;
        }
        if (!supported.TryGetValue(requested, out var factory))
        {
            throw new ArgumentException(
                $"unknown compression '{requested}'; supported: {string.Join(", ", supported.Keys)}", nameof(compression));
        }
        supported.Clear();
        supported[requested] = factory;
        DebugLog.Emit(DiagnosticLevel.Basic,
            $"{connectionInfo.Host}:{connectionInfo.Port} compression preference: {requested}");
    }

    /// <summary>
    /// 0.1.4: builds agent publickey auth when enabled and reachable.
    /// IdentityAgent semantics (OpenSSH parity): null = default resolution
    /// (SSH_AUTH_SOCK → Windows default pipe), "none" = disabled, other =
    /// explicit endpoint. Every failure path logs a level-1 line and returns
    /// null so connect falls back to keyfile/keyboard-interactive/password
    /// (spec §4: stopped service must not break other auth).
    /// </summary>
    private AuthenticationMethod? TryBuildAgentMethod(SessionProfile profile)
    {
        if (string.Equals(profile.IdentityAgent, "none", StringComparison.OrdinalIgnoreCase))
        {
            DebugLog.Emit(DiagnosticLevel.Detailed, "agent authentication disabled (IdentityAgent=none)");
            return null;
        }

        // Explicit IdentityAgent path takes precedence over SSH_AUTH_SOCK;
        // resolver applies the same pipe-vs-socket rules to both.
        var sock = profile.IdentityAgent ?? Environment.GetEnvironmentVariable("SSH_AUTH_SOCK");
        if (!AgentEndpoint.TryResolve(sock, OperatingSystem.IsWindows(), out var endpoint, out var resolveError))
        {
            DebugLog.Emit(DiagnosticLevel.Basic, $"agent unavailable: {resolveError}");
            return null;
        }

        SshAgentClient client;
        IReadOnlyList<AgentIdentity> identities;
        try
        {
            client = new SshAgentClient(AgentConnection.Open(endpoint!));
        }
        catch (SshAgentException ex)
        {
            // Spec §4: stopped/disabled service, ACL denial, busy pipe →
            // actionable message already embedded; fall through to other auth.
            DebugLog.Emit(DiagnosticLevel.Basic, $"agent unavailable: {ex.Message}");
            return null;
        }

        try
        {
            identities = client.ListIdentities();
        }
        catch (SshAgentException ex)
        {
            // Malformed/hostile agent or mid-list disconnect: abandon the agent.
            client.Dispose();
            DebugLog.Emit(DiagnosticLevel.Basic, $"agent identity listing failed: {ex.Message}");
            return null;
        }

        if (identities.Count == 0)
        {
            client.Dispose();
            DebugLog.Emit(DiagnosticLevel.Basic, $"agent {endpoint!.Path}: no usable identities; using other auth");
            return null;
        }

        SshAgentClient.LogIdentities(endpoint!.Path, identities);
        _agentSource = new AgentPrivateKeySource(client, identities);
        return new AgentAuthenticationMethod(profile.Username, _agentSource);
    }

    /// <summary>
    /// Loads a key file via SSH.NET (OpenSSH/PEM and PuTTY .ppk v2/v3 are parsed
    /// natively since SSH.NET 2026.0.1), prompting for the passphrase via
    /// <see cref="PromptSecretCallback"/> when the file is encrypted (bounded
    /// retries to avoid infinite prompt loops).
    /// </summary>
    private PrivateKeyFile LoadKeyWithPassphrasePrompt(string keyPath)
    {
        string? passphrase = null;
        const int maxAttempts = 3;

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return new PrivateKeyFile(keyPath, passphrase);
            }
            catch (Exception ex) when (ex is SshPassPhraseNullOrEmptyException or System.Security.Cryptography.CryptographicException
                || (ex is SshException sshEx && IsWrongPassphrase(sshEx)))
            {
                // Encrypted key or wrong passphrase: ask the user and retry.
                // Live-verified (2026-11-22): a wrong passphrase on an OpenSSH key
                // throws plain SshException ("random check bytes ... do not match"),
                // and a wrong .ppk passphrase throws SshException ("MAC verification
                // failed") — neither derives from CryptographicException.
                if (attempt >= maxAttempts - 1 || PromptSecretCallback is null)
                {
                    throw;
                }

                // Spec F (level 2): retry count only — the passphrase value is
                // never logged at any level (redaction by construction).
                DebugLog.Emit(DiagnosticLevel.Detailed,
                    $"key {Path.GetFileName(keyPath)} encrypted or wrong passphrase; prompting (attempt {attempt + 2}/{maxAttempts})");
                // SSH.NET key loading is synchronous on a worker thread; the UI
                // passphrase prompt is awaited there by contract.
#pragma warning disable VSTHRD002
                passphrase = PromptSecretCallback($"Passphrase for {Path.GetFileName(keyPath)}:", true)
                    .ConfigureAwait(false).GetAwaiter().GetResult()
                    ?? throw new SshAuthenticationException("Passphrase prompt was cancelled.");
#pragma warning restore VSTHRD002
            }
        }
    }

    /// <summary>
    /// Distinguishes wrong-passphrase SshExceptions (retryable via prompt) from
    /// unrelated SshExceptions (corrupt file, unsupported format — not retryable).
    /// SSH.NET surfaces these as message text only, so match the known signatures.
    /// Internal for unit testing (InternalsVisibleTo).
    /// </summary>
    internal static bool IsWrongPassphrase(SshException ex)
        => ex.Message.Contains("random check bytes", StringComparison.OrdinalIgnoreCase)   // OpenSSH check1/check2 mismatch
        || ex.Message.Contains("MAC verification failed", StringComparison.OrdinalIgnoreCase); // PuTTY .ppk HMAC mismatch

    /// <summary>
    /// Bridges SSH.NET keyboard-interactive prompts to the UI callback.
    /// Delegates to <see cref="AuthenticationPromptBridge"/> (unit-testable seam).
    /// </summary>
    private void OnAuthenticationPrompt(object? sender, AuthenticationPromptEventArgs e)
        => AuthenticationPromptBridge.Respond(e, PromptSecretCallback);

    /// <summary>
    /// Host-key decision during key exchange. Delegates to the shared TOFU
    /// helper (0.1.35) so the terminal, ProxyJump hops and SFTP/SCP clients
    /// apply exactly the same trust policy.
    /// </summary>
    private void OnHostKeyReceived(SessionProfile profile, HostKeyEventArgs e)
    {
        try
        {
            var fp = e.FingerPrint is { Length: > 0 } fpBytes ? Convert.ToHexString(fpBytes).ToLowerInvariant() : null;
            SessionDiagnosticsRegistry.SetMetadata(_diagId, new SessionDiagnosticsRegistry.SessionMetadata(
                Host: profile.Host,
                Username: profile.Username,
                Port: profile.Port,
                AuthMethod: DescribeAuthMethods(profile),
                HostFingerprint: fp));
        }
        catch
        {
            // Diagnostics metadata only.
        }

        HostKeyDecisionHelper.Apply(profile, e, HostKeyVerifier, VerifyHostKeyCallback);
    }

    /// <summary>
    /// Builds a human-readable description of configured authentication methods for logging.
    /// </summary>
    /// <param name="profile">Session profile.</param>
    /// <returns>Comma-separated auth method description.</returns>
    private static string DescribeAuthMethods(SessionProfile profile)
    {
        var methods = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(profile.IdentityAgent) &&
            !string.Equals(profile.IdentityAgent, "none", StringComparison.OrdinalIgnoreCase))
        {
            methods.Add("agent");
        }
        if (profile.IdentityFiles.Count > 0) methods.Add("publickey");
        methods.Add("keyboard-interactive");
        methods.Add("password");
        return string.Join(",", methods);
    }

    /// <inheritdoc/>
    public IFileTransferService CreateFileTransferService(SessionProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        // Factories read live state: callbacks are installed by the VM after
        // the bundle is created, and ConnectionInfo exists only after connect.
        return new FileTransferService(
            () => _client?.ConnectionInfo
                ?? throw new InvalidOperationException("Connect the session before transferring files."),
            profile,
            () => HostKeyVerifier,
            () => VerifyHostKeyCallback);
    }

    /// <summary>
    /// Background producer loop: reads pooled-buffer chunks and dispatches them
    /// synchronously via <see cref="DataReceived"/>. Exits on EOF, cancellation,
    /// or transport error, raising <see cref="Disconnected"/> exactly once.
    /// </summary>
    private async Task ReadLoopAsync(CancellationToken ct)
    {
        var buffer = _readBuffer!;
        var stream = _shellStream!;
        var reason = "Connection closed.";

        try
        {
            while (!ct.IsCancellationRequested)
            {
                // ShellStream has no true async Read; Task.Run keeps this blocking
                // wait off the UI thread. Read returns 0 once the stream is disposed.
                var bytesRead = stream.Read(buffer.AsSpan());
                if (bytesRead == 0)
                {
                    break; // EOF or disposal
                }

                // CRITICAL: memory is only valid inside the callback; the buffer is
                // overwritten on the next iteration (producer/consumer contract).
                DataReceived?.Invoke(buffer.AsMemory(0, bytesRead));
            }
        }
        catch (Exception ex) when (ex is SshException or SocketException or ObjectDisposedException or IOException)
        {
            // Transport-level failures end the session; surface a readable reason.
            reason = ex is ObjectDisposedException ? "Connection closed." : ex.Message;
        }
        catch (OperationCanceledException)
        {
            // Local shutdown requested via DisposeAsync; not an error.
            reason = "Disconnected.";
        }
        finally
        {
            RaiseDisconnected(reason);
        }

        await Task.CompletedTask; // keeps the method async-shaped for future true-async reads
    }

    /// <summary>Raises <see cref="Disconnected"/> exactly once and flips state.</summary>
    private void RaiseDisconnected(string reason)
    {
        // Interlocked guard: read-loop exit and DisposeAsync can race.
        if (Interlocked.Exchange(ref _disconnectRaised, 1) == 0)
        {
            // Spec H (level 1): final disconnect reason for the status bar/log.
            DebugLog.Emit(DiagnosticLevel.Basic, $"Disconnected: {reason}");
            Disconnected?.Invoke(reason);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        await DisposeCoreAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Deterministic teardown order (docs/prompt/0.1.0/00 §4): cancel the read loop first,
    /// dispose the stream to unblock the pending Read, await the loop, then
    /// dispose the client — avoids ObjectDisposedException races.
    /// </summary>
    private async Task DisposeCoreAsync()
    {
        SessionDiagnosticsRegistry.Update(_diagId, "disposing");
        var cts = Interlocked.Exchange(ref _readCts, null);
        var stream = Interlocked.Exchange(ref _shellStream, null);
        var client = Interlocked.Exchange(ref _client, null);
        var readLoop = Interlocked.Exchange(ref _readLoop, null);
        var forwarding = Interlocked.Exchange(ref _forwarding, null);
        var jump = Interlocked.Exchange(ref _jumpConnector, null);
        var agent = Interlocked.Exchange(ref _agentSource, null);
        var readBuffer = Interlocked.Exchange(ref _readBuffer, null);

        CancelReadCts(cts);
        StopForwarding(forwarding);
        await DisposeSshTransportAsync(client, stream).ConfigureAwait(false);
        await AwaitReadLoopAsync(readLoop).ConfigureAwait(false);
        DisposeRemainingResources(jump, agent, readBuffer, cts);
    }

    /// <summary>
    /// Cancels a read-loop cancellation token source, ignoring teardown races.
    /// </summary>
    /// <param name="cts">Cancellation token source to cancel.</param>
    private static void CancelReadCts(CancellationTokenSource? cts)
    {
        try { cts?.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    /// <summary>
    /// Stops active forwarding manager, ignoring teardown errors.
    /// </summary>
    /// <param name="forwarding">Forwarding manager instance.</param>
    private static void StopForwarding(ForwardingManager? forwarding)
    {
        try
        {
            forwarding?.Stop();
        }
        catch (Exception ex) when (ex is ObjectDisposedException or SshException or SocketException)
        {
            // Best effort.
        }
    }

    /// <summary>
    /// Disposes SSH transport resources with timeout protection.
    /// </summary>
    /// <param name="client">SSH client.</param>
    /// <param name="stream">Shell stream.</param>
    /// <returns>A task that completes when disposal finishes or times out.</returns>
    private async Task DisposeSshTransportAsync(SshClient? client, ShellStream? stream)
    {
        // Bound SSH.NET teardown on a background thread. Dispose SshClient before
        // ShellStream to prevent sshnet/SSH.NET#1851 (ShellStream._sync vs Channel._messagingLock).
        // Do NOT call Disconnect() before Dispose(): BaseClient.Dispose() disconnects once.
        // Teardown must always run; the timeout below bounds the wait.
        var sshTeardownTask = Task.Run(() => DisposeSshTransportCore(client, stream), CancellationToken.None);

        try
        {
            SessionDiagnosticsRegistry.Update(_diagId, "waiting-ssh-teardown");
            await sshTeardownTask.WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            SessionDiagnosticsRegistry.Update(_diagId, "ssh-teardown-timeout");
            DebugLog.Emit(DiagnosticLevel.Basic, "ssh teardown timed out after 2s; abandoning background cleanup");
        }
        catch (Exception ex)
        {
            DebugLog.Emit(DiagnosticLevel.Detailed, $"ssh teardown error ({ex.GetType().Name}): {ex.Message}");
        }
    }

    /// <summary>
    /// Disposes shell stream and SSH client resources.
    /// </summary>
    /// <param name="client">SSH client.</param>
    /// <param name="stream">Shell stream.</param>
    private void DisposeSshTransportCore(SshClient? client, ShellStream? stream)
    {
        if (client is not null)
        {
            try
            {
                SessionDiagnosticsRegistry.Update(_diagId, "disposing-client");
                DebugLog.Emit(DiagnosticLevel.Detailed, "ssh client dispose: begin (sends SSH_MSG_DISCONNECT)");
                client.Dispose();
                DebugLog.Emit(DiagnosticLevel.Detailed, "ssh client dispose: end");
            }
            catch (Exception ex) when (ex is ObjectDisposedException or SshException or SocketException or IOException)
            {
                DebugLog.Emit(DiagnosticLevel.Detailed, $"ssh client dispose error ({ex.GetType().Name}): {ex.Message}");
            }
        }

        if (stream is not null)
        {
            try
            {
                SessionDiagnosticsRegistry.Update(_diagId, "disposing-stream");
                DebugLog.Emit(DiagnosticLevel.Detailed, "shell stream dispose: begin");
                stream.Dispose();
                DebugLog.Emit(DiagnosticLevel.Detailed, "shell stream dispose: end");
            }
            catch (Exception ex) when (ex is ObjectDisposedException or SshException or SocketException or IOException)
            {
                DebugLog.Emit(DiagnosticLevel.Detailed, $"shell stream dispose error ({ex.GetType().Name}): {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Awaits read-loop completion with timeout and fault observation.
    /// </summary>
    /// <param name="readLoop">Read loop task.</param>
    /// <returns>A task that completes when the read loop exits or the wait times out.</returns>
    private async Task AwaitReadLoopAsync(Task? readLoop)
    {
        if (readLoop is null)
        {
            return;
        }

        try
        {
            SessionDiagnosticsRegistry.Update(_diagId, "waiting-read-loop");
            // The read loop is already cancelled; timeout bounds the cleanup wait.
            await readLoop.WaitAsync(TimeSpan.FromSeconds(1), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DebugLog.Emit(DiagnosticLevel.Detailed, $"read loop join skipped ({ex.GetType().Name}): {ex.Message}");
        }
    }

    /// <summary>
    /// Disposes remaining session resources after transport teardown.
    /// </summary>
    /// <param name="jump">ProxyJump connector.</param>
    /// <param name="agent">Agent key source.</param>
    /// <param name="readBuffer">Pooled read buffer.</param>
    /// <param name="cts">Read-loop cancellation token source.</param>
    private void DisposeRemainingResources(ProxyJumpConnector? jump, IDisposable? agent, byte[]? readBuffer, CancellationTokenSource? cts)
    {
        try { jump?.Dispose(); } catch (Exception ex) { DebugLog.Emit(DiagnosticLevel.Detailed, $"jump dispose error ({ex.GetType().Name}): {ex.Message}"); }
        try { agent?.Dispose(); } catch (Exception ex) { DebugLog.Emit(DiagnosticLevel.Detailed, $"agent dispose error ({ex.GetType().Name}): {ex.Message}"); }

        if (readBuffer is not null)
        {
            ArrayPool<byte>.Shared.Return(readBuffer);
        }

        cts?.Dispose();
        _writeLock.Dispose();
        SessionDiagnosticsRegistry.Update(_diagId, "disposed");
        SessionDiagnosticsRegistry.Unregister(_diagId);
        DebugLog.Emit(DiagnosticLevel.Detailed, "ssh session DisposeAsync: complete");
    }
}
