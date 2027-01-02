using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet;
using Renci.SshNet.Common;
using Renci.SshNet.Sftp;

namespace CsSshClient.Ssh;

/// <summary>Common lifecycle surface shared by the SFTP and SCP client handles.</summary>
internal interface ITransferClientHandle : IAsyncDisposable
{
    /// <summary>Applies the bounded operation timeout and transfer buffer size.</summary>
    void Configure(TimeSpan timeout, uint bufferSize);

    /// <summary>Wires TOFU host-key verification for this independent transport.</summary>
    void WireHostKey(Action<object?, HostKeyEventArgs> handler);

    /// <summary>Authenticates this transport (separate from the terminal client).</summary>
    Task ConnectAsync(CancellationToken ct);

    /// <summary>Closes this transport; must be safe when never connected.</summary>
    Task DisconnectAsync();
}

/// <summary>Test seam for one SSH.NET <see cref="SftpClient"/>.</summary>
internal interface ISftpClientHandle : ITransferClientHandle
{
    /// <summary>Lists a flat directory, reporting received-entry counts.</summary>
    IReadOnlyList<RemoteFileEntry> ListDirectory(string path, Action<int> progress);

    /// <summary>Tests remote path existence.</summary>
    bool Exists(string path);

    /// <summary>Uploads a stream (callback receives uploaded bytes).</summary>
    void Upload(Stream source, string path, Action<ulong> progress);

    /// <summary>Downloads into a stream (callback receives downloaded bytes).</summary>
    void Download(string path, Stream destination, Action<ulong> progress);

    /// <summary>Creates a remote directory.</summary>
    void CreateDirectory(string path);

    /// <summary>Deletes a remote file.</summary>
    void DeleteFile(string path);

    /// <summary>Deletes a remote directory.</summary>
    void DeleteDirectory(string path);
}

/// <summary>Test seam for one SSH.NET <see cref="ScpClient"/>.</summary>
internal interface IScpClientHandle : ITransferClientHandle
{
    /// <summary>Wires SCP upload/download progress events.</summary>
    void SetProgress(Action<ulong> upload, Action<ulong> download);

    /// <summary>Uploads a stream to a remote path.</summary>
    void Upload(Stream source, string path);

    /// <summary>Downloads a remote file into a stream.</summary>
    void Download(string path, Stream destination);
}

/// <summary>Creates SSH.NET transfer clients; injected in tests so no server is needed.</summary>
internal interface IFileTransferClientFactory
{
    /// <summary>Creates an unconnected SFTP client over shared auth.</summary>
    ISftpClientHandle CreateSftp(ConnectionInfo connectionInfo);

    /// <summary>Creates an unconnected SCP client over shared auth.</summary>
    IScpClientHandle CreateScp(ConnectionInfo connectionInfo);
}

/// <summary>Production factory backed by SSH.NET 2026.0.1 (reflection-verified API).</summary>
internal sealed class FileTransferClientFactory : IFileTransferClientFactory
{
    /// <inheritdoc/>
    public ISftpClientHandle CreateSftp(ConnectionInfo connectionInfo) => new SshSftpClientHandle(connectionInfo);

    /// <inheritdoc/>
    public IScpClientHandle CreateScp(ConnectionInfo connectionInfo) => new SshScpClientHandle(connectionInfo);
}

/// <summary>Adapter over <see cref="SftpClient"/> (SSH.NET is never exposed to Core/Desktop).</summary>
internal sealed class SshSftpClientHandle : ISftpClientHandle
{
    private readonly SftpClient _client;

    /// <summary>Creates a handle around an authenticated connection config.</summary>
    internal SshSftpClientHandle(ConnectionInfo connectionInfo) => _client = new SftpClient(connectionInfo);

    /// <inheritdoc/>
    public void Configure(TimeSpan timeout, uint bufferSize)
    {
        _client.OperationTimeout = timeout;
        _client.BufferSize = bufferSize;
    }

    /// <inheritdoc/>
    public void WireHostKey(Action<object?, HostKeyEventArgs> handler) => _client.HostKeyReceived += (s, e) => handler(s, e);

    /// <inheritdoc/>
    public Task ConnectAsync(CancellationToken ct) => _client.ConnectAsync(ct);

    /// <inheritdoc/>
    public Task DisconnectAsync() => Task.Run(() =>
    {
        // IsConnected throws once disposed; a failed connect has no transport to close.
        try
        {
            if (_client.IsConnected)
            {
                _client.Disconnect();
            }
        }
        catch (ObjectDisposedException)
        {
            // Already gone — nothing to disconnect.
        }
    }, CancellationToken.None);

    /// <inheritdoc/>
    public IReadOnlyList<RemoteFileEntry> ListDirectory(string path, Action<int> progress)
        => _client.ListDirectory(path, progress)
            .Select(file => new RemoteFileEntry(
                file.Name,
                file.FullName,
                file.IsDirectory,
                file.Length,
                new DateTimeOffset(DateTime.SpecifyKind(file.LastWriteTimeUtc, DateTimeKind.Utc))))
            .ToList();

    /// <inheritdoc/>
    public bool Exists(string path) => _client.Exists(path);

    /// <inheritdoc/>
    public void Upload(Stream source, string path, Action<ulong> progress) => _client.UploadFile(source, path, progress);

    /// <inheritdoc/>
    public void Download(string path, Stream destination, Action<ulong> progress) => _client.DownloadFile(path, destination, progress);

    /// <inheritdoc/>
    public void CreateDirectory(string path) => _client.CreateDirectory(path);

    /// <inheritdoc/>
    public void DeleteFile(string path) => _client.DeleteFile(path);

    /// <inheritdoc/>
    public void DeleteDirectory(string path) => _client.DeleteDirectory(path);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
        _client.Dispose();
    }
}

/// <summary>Adapter over <see cref="ScpClient"/>; SCP progress is event-based.</summary>
internal sealed class SshScpClientHandle : IScpClientHandle
{
    private readonly ScpClient _client;

    // SSH.NET 2026.0.1 obsoletes the plain ctor: an unescaped remote path can
    // inject shell commands. ShellQuote is the safe default for a client
    // whose paths come from the user/UI (never from the remote server).
    /// <summary>Initializes a new SCP client handle for the given connection info.</summary>
    /// <param name="connectionInfo">Authenticated SSH connection info.</param>
    internal SshScpClientHandle(ConnectionInfo connectionInfo)
        => _client = new ScpClient(connectionInfo, RemotePathTransformation.ShellQuote);

    /// <inheritdoc/>
    public void Configure(TimeSpan timeout, uint bufferSize)
    {
        _client.OperationTimeout = timeout;
        _client.BufferSize = bufferSize;
    }

    /// <inheritdoc/>
    public void WireHostKey(Action<object?, HostKeyEventArgs> handler) => _client.HostKeyReceived += (s, e) => handler(s, e);

    /// <inheritdoc/>
    public void SetProgress(Action<ulong> upload, Action<ulong> download)
    {
        _client.Uploading += (_, e) => upload((ulong)Math.Max(0, e.Uploaded));
        _client.Downloading += (_, e) => download((ulong)Math.Max(0, e.Downloaded));
    }

    /// <inheritdoc/>
    public Task ConnectAsync(CancellationToken ct) => _client.ConnectAsync(ct);

    /// <inheritdoc/>
    public Task DisconnectAsync() => Task.Run(() =>
    {
        try
        {
            if (_client.IsConnected)
            {
                _client.Disconnect();
            }
        }
        catch (ObjectDisposedException)
        {
            // Already gone — nothing to disconnect.
        }
    }, CancellationToken.None);

    /// <inheritdoc/>
    public void Upload(Stream source, string path) => _client.Upload(source, path);

    /// <inheritdoc/>
    public void Download(string path, Stream destination) => _client.Download(path, destination);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
        _client.Dispose();
    }
}

/// <summary>
/// Per-session file-transfer service (0.1.35). Owns independently connected
/// SFTP and SCP clients built from the terminal session's live
/// <see cref="ConnectionInfo"/>, so auth is reused without re-prompting while
/// each transfer transport performs its own TOFU host-key check. Operations are
/// serialized by a gate; cancellation and a finite timeout bound every call;
/// disposal cancels in-flight work and swallows late SSH exceptions.
/// </summary>
public sealed class FileTransferService : IFileTransferService
{
    private readonly Func<ConnectionInfo> _connectionInfo;
    private readonly SessionProfile _profile;
    private readonly Func<KnownHostsVerifier?> _verifierFactory;
    private readonly Func<Func<HostKeyVerificationRequest, Task<HostKeyDecision>>?> _callbackFactory;
    private readonly Action<DiagnosticLevel, string> _log;
    private readonly IFileTransferClientFactory _factory;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _lifetime = new();

    private ISftpClientHandle? _sftp;
    private IScpClientHandle? _scp;
    private IProgress<ulong>? _scpUploadProgress;
    private IProgress<ulong>? _scpDownloadProgress;
    private bool _disposed;
    private int _busy;

    /// <summary>
    /// Production constructor. The factories are invoked lazily at connect time
    /// so callbacks installed after bundle creation (before ConnectAsync) are
    /// observed, and so the live terminal <see cref="ConnectionInfo"/> is used.
    /// </summary>
    /// <param name="connectionInfo">Supplies the terminal session's auth config.</param>
    /// <param name="profile">Connection metadata with transfer timeout/buffer settings.</param>
    /// <param name="verifierFactory">Supplies the current TOFU verifier.</param>
    /// <param name="callbackFactory">Supplies the current host-key UI callback.</param>
    /// <param name="log">Optional diagnostic sink (default: <see cref="DebugLog"/>).</param>
    public FileTransferService(
        Func<ConnectionInfo> connectionInfo,
        SessionProfile profile,
        Func<KnownHostsVerifier?> verifierFactory,
        Func<Func<HostKeyVerificationRequest, Task<HostKeyDecision>>?> callbackFactory,
        Action<DiagnosticLevel, string>? log = null)
        : this(connectionInfo, profile, verifierFactory, callbackFactory, log, new FileTransferClientFactory())
    {
    }

    /// <summary>Test seam constructor with an injectable client factory.</summary>
    internal FileTransferService(
        Func<ConnectionInfo> connectionInfo,
        SessionProfile profile,
        Func<KnownHostsVerifier?> verifierFactory,
        Func<Func<HostKeyVerificationRequest, Task<HostKeyDecision>>?> callbackFactory,
        Action<DiagnosticLevel, string>? log,
        IFileTransferClientFactory factory)
    {
        _connectionInfo = connectionInfo;
        _profile = profile;
        _verifierFactory = verifierFactory;
        _callbackFactory = callbackFactory;
        _log = log ?? ((level, message) => DebugLog.Emit(level, message));
        _factory = factory;
    }

    /// <inheritdoc/>
    public bool IsBusy => Volatile.Read(ref _busy) != 0;

    /// <inheritdoc/>
    public Task<IReadOnlyList<RemoteFileEntry>> ListDirectoryAsync(
        string path, IProgress<int>? progress = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return RunAsync(async () =>
        {
            var client = await EnsureSftpAsync(ct).ConfigureAwait(false);
            return client.ListDirectory(path, count => progress?.Report(count));
        }, ct);
    }

    /// <inheritdoc/>
    public Task<bool> ExistsAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return RunAsync(async () =>
        {
            var client = await EnsureSftpAsync(ct).ConfigureAwait(false);
            return client.Exists(path);
        }, ct);
    }

    /// <inheritdoc/>
    public Task UploadAsync(Stream source, string remotePath, IProgress<ulong>? progress = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(remotePath);
        return RunVoidAsync(async () =>
        {
            var client = await EnsureSftpAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            client.Upload(source, remotePath, bytes => progress?.Report(bytes));
        }, ct);
    }

    /// <inheritdoc/>
    public Task DownloadAsync(string remotePath, Stream destination, IProgress<ulong>? progress = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(remotePath);
        ArgumentNullException.ThrowIfNull(destination);
        return RunVoidAsync(async () =>
        {
            var client = await EnsureSftpAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            client.Download(remotePath, destination, bytes => progress?.Report(bytes));
        }, ct);
    }

    /// <inheritdoc/>
    public Task CreateDirectoryAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return RunVoidAsync(async () =>
        {
            var client = await EnsureSftpAsync(ct).ConfigureAwait(false);
            client.CreateDirectory(path);
        }, ct);
    }

    /// <inheritdoc/>
    public Task DeleteFileAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return RunVoidAsync(async () =>
        {
            var client = await EnsureSftpAsync(ct).ConfigureAwait(false);
            client.DeleteFile(path);
        }, ct);
    }

    /// <inheritdoc/>
    public Task DeleteDirectoryAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return RunVoidAsync(async () =>
        {
            var client = await EnsureSftpAsync(ct).ConfigureAwait(false);
            client.DeleteDirectory(path);
        }, ct);
    }

    /// <inheritdoc/>
    public Task ScpUploadAsync(Stream source, string remotePath, IProgress<ulong>? progress = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(remotePath);
        _scpUploadProgress = progress;
        return RunVoidAsync(async () =>
        {
            var client = await EnsureScpAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            client.Upload(source, remotePath);
        }, ct);
    }

    /// <inheritdoc/>
    public Task ScpDownloadAsync(string remotePath, Stream destination, IProgress<ulong>? progress = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(remotePath);
        ArgumentNullException.ThrowIfNull(destination);
        _scpDownloadProgress = progress;
        return RunVoidAsync(async () =>
        {
            var client = await EnsureScpAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            client.Download(remotePath, destination);
        }, ct);
    }

    /// <summary>Runs one operation under the gate with a linked cancellation token.</summary>
    private async Task<T> RunAsync<T>(Func<Task<T>> body, CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetime.Token);
            linked.Token.ThrowIfCancellationRequested();
            Interlocked.Exchange(ref _busy, 1);
            try
            {
                // SSH.NET's transfer methods are synchronous; Task.Run keeps them
                // off the UI thread and lets cancellation/disposal abort them.
                return await Task.Run(body, linked.Token).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        }
        catch (Exception ex) when (_disposed && ex is not OperationCanceledException)
        {
            // Tab closed mid-transfer: report cancellation instead of leaking a
            // disposed-client exception into the UI or diagnostics.
            throw new OperationCanceledException(_lifetime.Token);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Void-operation adapter over <see cref="RunAsync{T}"/>.</summary>
    private Task RunVoidAsync(Func<Task> body, CancellationToken ct)
        => RunAsync(async () =>
        {
            await body().ConfigureAwait(false);
            return true;
        }, ct);

    /// <summary>Lazily connects the SFTP client with shared auth + per-client TOFU.</summary>
    private async Task<ISftpClientHandle> EnsureSftpAsync(CancellationToken ct)
    {
        if (_sftp is not null)
        {
            return _sftp;
        }

        var info = _connectionInfo();
        var handle = _factory.CreateSftp(info);
        Configure(handle);
        handle.WireHostKey((_, e) => ApplyHostKey(e));
        try
        {
            await handle.ConnectAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            // Never retain a half-connected client — a retry must start clean.
            await handle.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        _sftp = handle;
        _log(DiagnosticLevel.Basic, $"SFTP connected to {info.Host}:{info.Port}");
        return handle;
    }

    /// <summary>Lazily connects the SCP client with shared auth + per-client TOFU.</summary>
    private async Task<IScpClientHandle> EnsureScpAsync(CancellationToken ct)
    {
        if (_scp is not null)
        {
            return _scp;
        }

        var info = _connectionInfo();
        var handle = _factory.CreateScp(info);
        Configure(handle);
        handle.WireHostKey((_, e) => ApplyHostKey(e));
        handle.SetProgress(
            bytes => _scpUploadProgress?.Report(bytes),
            bytes => _scpDownloadProgress?.Report(bytes));
        try
        {
            await handle.ConnectAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            await handle.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        _scp = handle;
        _log(DiagnosticLevel.Basic, $"SCP connected to {info.Host}:{info.Port}");
        return handle;
    }

    /// <summary>Applies the same TOFU verifier/callback used by the terminal shell.</summary>
    private void ApplyHostKey(HostKeyEventArgs e)
        => HostKeyDecisionHelper.Apply(_profile, e, _verifierFactory(), _callbackFactory(), _log);

    /// <summary>Apply bounded, validated settings to a newly created client.</summary>
    private void Configure(ITransferClientHandle handle)
        => handle.Configure(
            TimeSpan.FromSeconds(Math.Clamp(_profile.TransferTimeoutSeconds, 1, 3600)),
            (uint)Math.Clamp(_profile.TransferBufferSize, 1024, 1024 * 1024));

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        // Cancel first: an in-flight Task.Run observes this and unwinds.
        await _lifetime.CancelAsync().ConfigureAwait(false);
        // Teardown must finish even though _lifetime is already cancelled.
        await _gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            foreach (var handle in new ITransferClientHandle?[] { _sftp, _scp })
            {
                if (handle is null)
                {
                    continue;
                }

                try
                {
                    await handle.DisconnectAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // Teardown must never mask the tab-close reason (and must
                    // never surface a disposed-client exception to the UI).
                    _log(DiagnosticLevel.Detailed, $"file transfer disconnect: {ex.GetType().Name}");
                }

                try
                {
                    await handle.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _log(DiagnosticLevel.Detailed, $"file transfer dispose: {ex.GetType().Name}");
                }
            }

            _sftp = null;
            _scp = null;
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
            _lifetime.Dispose();
        }
    }
}
