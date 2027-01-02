using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using CsSshClient.Ssh;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.35 T1: offline file-transfer tests. Fake client handles replace SSH.NET
/// sockets so lifecycle, settings, mapping, progress and teardown are verified
/// without a live server.
/// </summary>
public sealed class FileTransferServiceTests
{
    /// <summary>xUnit-supplied token (required by xUnit1051).</summary>
    private static CancellationToken CT => TestContext.Current.CancellationToken;

    private static ConnectionInfo Info => new("h", 22, "u", new PasswordAuthenticationMethod("u", "p"));
    private static SessionProfile Profile => new() { Host = "h", TransferTimeoutSeconds = 45, TransferBufferSize = 8192 };

    /// <summary>Happy: a flat listing maps ISftpFile fields into RemoteFileEntry rows.</summary>
    [Fact]
    public async Task ListDirectory_MapsEntriesAndReportsProgress()
    {
        var factory = new FakeFactory();
        var service = NewService(factory);
        factory.Sftp.Entries =
        [
            new RemoteFileEntry("dir", "/home/u/dir", true, 0, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            new RemoteFileEntry("f", "/home/u/f", false, 123, new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero))
        ];
        var progress = new CollectingProgress<int>();

        var entries = await service.ListDirectoryAsync("/home/u", progress, CT);

        Assert.Equal(2, entries.Count);
        Assert.True(entries[0].IsDirectory);
        Assert.Equal(123, entries[1].Length);
        Assert.Equal([2], progress.Values);
        Assert.Equal(1, factory.Sftp.ConnectCount);
        Assert.Equal(TimeSpan.FromSeconds(45), factory.Sftp.Timeout);
        Assert.Equal(8192u, factory.Sftp.BufferSize);
        await service.DisposeAsync();
    }

    /// <summary>SFTP operations share ONE connected client and forward all arguments.</summary>
    [Fact]
    public async Task SftpOperations_ReuseClientAndDelegate()
    {
        var factory = new FakeFactory();
        var service = NewService(factory);
        using var source = new MemoryStream([1, 2, 3]);
        using var destination = new MemoryStream();
        var bytes = new CollectingProgress<ulong>();

        await service.ExistsAsync("/tmp/x", CT);
        await service.UploadAsync(source, "/tmp/x", bytes, CT);
        await service.DownloadAsync("/tmp/x", destination, bytes, CT);
        await service.CreateDirectoryAsync("/tmp/d", CT);
        await service.DeleteFileAsync("/tmp/x", CT);
        await service.DeleteDirectoryAsync("/tmp/d", CT);

        Assert.Equal(1, factory.SftpCreateCount);
        Assert.Equal(1, factory.Sftp.ConnectCount);
        Assert.Equal("/tmp/x", factory.Sftp.UploadPath);
        Assert.Equal("/tmp/x", factory.Sftp.DownloadPath);
        Assert.Equal("/tmp/d", factory.Sftp.CreatedDirectory);
        Assert.Equal(["/tmp/x"], factory.Sftp.DeletedFiles);
        Assert.Equal(["/tmp/d"], factory.Sftp.DeletedDirectories);
        // Upload reports the 3-byte source; the fake download also reports 3.
        Assert.Equal([3ul, 3ul], bytes.Values);
        await service.DisposeAsync();
    }

    /// <summary>SCP uses stream overloads and forwards event-based progress.</summary>
    [Fact]
    public async Task ScpOperations_UploadDownloadWithProgress()
    {
        var factory = new FakeFactory();
        var service = NewService(factory);
        using var source = new MemoryStream([9, 8]);
        using var destination = new MemoryStream();
        var bytes = new CollectingProgress<ulong>();

        await service.ScpUploadAsync(source, "remote.txt", bytes, CT);
        factory.Scp.RaiseUpload(7);
        await service.ScpDownloadAsync("remote.txt", destination, bytes, CT);
        factory.Scp.RaiseDownload(11);

        Assert.Equal(1, factory.ScpCreateCount);
        Assert.Equal(1, factory.Scp.ConnectCount);
        Assert.Equal("remote.txt", factory.Scp.UploadPath);
        Assert.Equal("remote.txt", factory.Scp.DownloadPath);
        Assert.Equal([7ul, 11ul], bytes.Values);
        await service.DisposeAsync();
    }

    /// <summary>Pre-cancelled operations fail before any client is created.</summary>
    [Fact]
    public async Task CancelledOperation_CreatesNoClient()
    {
        var factory = new FakeFactory();
        var service = NewService(factory);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ListDirectoryAsync(".", null, cts.Token)); // explicit test-owned token

        Assert.Equal(0, factory.SftpCreateCount);
        await service.DisposeAsync();
    }

    /// <summary>A missing terminal connection fails fast with a clear message.</summary>
    [Fact]
    public async Task NoConnectionInfo_FailsBeforeConnect()
    {
        var factory = new FakeFactory();
        var service = new FileTransferService(
            () => throw new InvalidOperationException("Connect the session before transferring files."),
            Profile, () => null, () => null, null, factory);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ListDirectoryAsync(".", null, CT));
        Assert.Contains("Connect the session", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, factory.SftpCreateCount);
        await service.DisposeAsync();
    }

    /// <summary>Disposal is idempotent, disconnects clients and rejects later work.</summary>
    [Fact]
    public async Task Dispose_StopsClientsAndRejectsNewWork()
    {
        var factory = new FakeFactory();
        var service = NewService(factory);
        await service.ExistsAsync("/tmp/x", CT);

        await service.DisposeAsync();
        await service.DisposeAsync();

        Assert.Equal(1, factory.Sftp.DisconnectCount);
        Assert.True(factory.Sftp.Disposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => service.ExistsAsync("/tmp/x", CT));
    }

    /// <summary>Host-key handler is wired on each independent transport.</summary>
    [Fact]
    public async Task Connect_WiresHostKeyOnBothClients()
    {
        var factory = new FakeFactory();
        var service = NewService(factory);

        await service.ExistsAsync("/tmp/x", CT);
        await service.ScpUploadAsync(new MemoryStream([1]), "f", null, CT);

        Assert.True(factory.Sftp.HostKeyWired);
        Assert.True(factory.Scp.HostKeyWired);
        await service.DisposeAsync();
    }

    /// <summary>New Service.</summary>
    /// <param name="factory">The factory.</param>
    /// <returns>The result.</returns>
    private static FileTransferService NewService(FakeFactory factory)
        => new(() => Info, Profile, () => null, () => null, null, factory);

    /// <summary>Collects IProgress values without a UI context.</summary>
    private sealed class CollectingProgress<T> : IProgress<T>
    {
        /// <summary>Values reported so far.</summary>
        public List<T> Values { get; } = [];

        /// <inheritdoc/>
        public void Report(T value) => Values.Add(value);
    }

    /// <summary>Injectable client factory recording created handles.</summary>
    private sealed class FakeFactory : IFileTransferClientFactory
    {
        /// <summary>The single fake SFTP handle.</summary>
        public FakeSftp Sftp { get; } = new();

        /// <summary>The single fake SCP handle.</summary>
        public FakeScp Scp { get; } = new();

        /// <summary>Number of SFTP handle creations.</summary>
        public int SftpCreateCount { get; private set; }

        /// <summary>Number of SCP handle creations.</summary>
        public int ScpCreateCount { get; private set; }

        /// <inheritdoc/>
        public ISftpClientHandle CreateSftp(ConnectionInfo connectionInfo)
        {
            SftpCreateCount++;
            return Sftp;
        }

        /// <inheritdoc/>
        public IScpClientHandle CreateScp(ConnectionInfo connectionInfo)
        {
            ScpCreateCount++;
            return Scp;
        }
    }

    /// <summary>Scripted SFTP handle.</summary>
    private sealed class FakeSftp : ISftpClientHandle
    {
        /// <summary>Entries returned by ListDirectory.</summary>
        public List<RemoteFileEntry> Entries { get; set; } = [];

        /// <summary>Successful connect count.</summary>
        public int ConnectCount { get; private set; }

        /// <summary>Successful disconnect count.</summary>
        public int DisconnectCount { get; private set; }

        /// <summary>True after disposal.</summary>
        public bool Disposed { get; private set; }

        /// <summary>Applied timeout.</summary>
        public TimeSpan Timeout { get; private set; }

        /// <summary>Applied buffer size.</summary>
        public uint BufferSize { get; private set; }

        /// <summary>True when a host-key handler was wired.</summary>
        public bool HostKeyWired { get; private set; }

        /// <summary>Last upload destination.</summary>
        public string? UploadPath { get; private set; }

        /// <summary>Last download source.</summary>
        public string? DownloadPath { get; private set; }

        /// <summary>Last created directory.</summary>
        public string? CreatedDirectory { get; private set; }

        /// <summary>Deleted files, in order.</summary>
        public List<string> DeletedFiles { get; } = [];

        /// <summary>Deleted directories, in order.</summary>
        public List<string> DeletedDirectories { get; } = [];

        /// <inheritdoc/>
        public void Configure(TimeSpan timeout, uint bufferSize) { Timeout = timeout; BufferSize = bufferSize; }

        /// <inheritdoc/>
        public void WireHostKey(Action<object?, HostKeyEventArgs> handler) => HostKeyWired = true;

        /// <inheritdoc/>
        public Task ConnectAsync(CancellationToken ct) { ConnectCount++; return Task.CompletedTask; }

        /// <inheritdoc/>
        public Task DisconnectAsync() { DisconnectCount++; return Task.CompletedTask; }

        /// <inheritdoc/>
        public IReadOnlyList<RemoteFileEntry> ListDirectory(string path, Action<int> progress)
        {
            progress(Entries.Count);
            return Entries;
        }

        /// <inheritdoc/>
        public bool Exists(string path) => true;

        /// <inheritdoc/>
        public void Upload(Stream source, string path, Action<ulong> progress)
        {
            UploadPath = path;
            progress((ulong)source.Length);
        }

        /// <inheritdoc/>
        public void Download(string path, Stream destination, Action<ulong> progress)
        {
            DownloadPath = path;
            progress(3);
        }

        /// <inheritdoc/>
        public void CreateDirectory(string path) => CreatedDirectory = path;

        /// <inheritdoc/>
        public void DeleteFile(string path) => DeletedFiles.Add(path);

        /// <inheritdoc/>
        public void DeleteDirectory(string path) => DeletedDirectories.Add(path);

        /// <inheritdoc/>
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }

    /// <summary>Scripted SCP handle with raisable progress events.</summary>
    private sealed class FakeScp : IScpClientHandle
    {
        private Action<ulong> _upload = _ => { };
        private Action<ulong> _download = _ => { };

        /// <summary>Successful connect count.</summary>
        public int ConnectCount { get; private set; }

        /// <summary>Successful disconnect count.</summary>
        public int DisconnectCount { get; private set; }

        /// <summary>True after disposal.</summary>
        public bool Disposed { get; private set; }

        /// <summary>True when a host-key handler was wired.</summary>
        public bool HostKeyWired { get; private set; }

        /// <summary>Last upload destination.</summary>
        public string? UploadPath { get; private set; }

        /// <summary>Last download source.</summary>
        public string? DownloadPath { get; private set; }

        /// <inheritdoc/>
        public void Configure(TimeSpan timeout, uint bufferSize) { }

        /// <inheritdoc/>
        public void WireHostKey(Action<object?, HostKeyEventArgs> handler) => HostKeyWired = true;

        /// <inheritdoc/>
        public void SetProgress(Action<ulong> upload, Action<ulong> download) { _upload = upload; _download = download; }

        /// <inheritdoc/>
        public Task ConnectAsync(CancellationToken ct) { ConnectCount++; return Task.CompletedTask; }

        /// <inheritdoc/>
        public Task DisconnectAsync() { DisconnectCount++; return Task.CompletedTask; }

        /// <inheritdoc/>
        public void Upload(Stream source, string path) => UploadPath = path;

        /// <inheritdoc/>
        public void Download(string path, Stream destination) => DownloadPath = path;

        /// <summary>Simulates an SSH.NET Uploading event.</summary>
        public void RaiseUpload(ulong bytes) => _upload(bytes);

        /// <summary>Simulates an SSH.NET Downloading event.</summary>
        public void RaiseDownload(ulong bytes) => _download(bytes);

        /// <inheritdoc/>
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }
}
