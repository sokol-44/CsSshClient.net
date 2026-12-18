using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.35 T2/T3: flat transfer-panel commands against a scripted service.
/// Verifies path composition, stream contents, selection-driven deletion,
/// cancellation, and graceful degradation when the session has no service.
/// </summary>
public sealed class FileTransferViewModelTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "lsc-panel-" + Guid.NewGuid().ToString("N"));

    /// <summary>Creates the isolated temp directory for local-file cases.</summary>
    public FileTransferViewModelTests() => Directory.CreateDirectory(_dir);

    /// <summary>Best-effort temp cleanup.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException)
        { // Swallowed intentionally: a stale temp dir is harmless.
        }
    }

    /// <summary>Listing populates the flat grid and selecting a row pre-fills the remote name.</summary>
    [AvaloniaFact]
    public async Task List_PopulatesEntriesAndPrefillsSelection()
    {
        var service = new FakeTransferService();
        service.Entries.Add(new RemoteFileEntry("f", "/home/u/f", false, 12, DateTimeOffset.UnixEpoch));
        var vm = new FileTransferViewModel(() => service);
        vm.RemotePath = "/home/u";

        await vm.ListDirectoryCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(vm.Entries);
        Assert.Equal("f", vm.Entries[0].Name);
        Assert.Equal("/home/u", service.LastListPath);
        Assert.Contains("1 entries", vm.Status, StringComparison.Ordinal);

        vm.SelectedEntry = vm.Entries[0];
        Assert.Equal("f", vm.RemoteFileName);
        vm.Dispose();
    }

    /// <summary>Upload combines the remote directory with the local file name and streams bytes.</summary>
    [AvaloniaFact]
    public async Task Upload_StreamsLocalFileToCombinedPath()
    {
        var service = new FakeTransferService();
        var vm = new FileTransferViewModel(() => service);
        var file = Path.Combine(_dir, "payload.bin");
        await File.WriteAllBytesAsync(file, [1, 2, 3]);
        vm.LocalPath = file;
        vm.RemotePath = "/home/u";

        await vm.UploadCommand.ExecuteAsync(null);

        Assert.Equal("/home/u/payload.bin", service.UploadPath);
        Assert.Equal([1, 2, 3], service.Uploaded);
        vm.Dispose();
    }

    /// <summary>Download writes the remote payload into the chosen local file.</summary>
    [AvaloniaFact]
    public async Task Download_WritesRemoteBytesToLocalFile()
    {
        var service = new FakeTransferService { DownloadPayload = [7, 8, 9] };
        var vm = new FileTransferViewModel(() => service);
        var file = Path.Combine(_dir, "downloaded.bin");
        vm.LocalPath = file;
        vm.RemoteFileName = "remote.bin";

        await vm.DownloadCommand.ExecuteAsync(null);

        Assert.Equal("remote.bin", service.DownloadPath);
        Assert.Equal([7, 8, 9], await File.ReadAllBytesAsync(file));
        vm.Dispose();
    }

    /// <summary>Delete uses the selected row's kind and full path (file vs directory).</summary>
    [AvaloniaFact]
    public async Task Delete_UsesSelectedRowKindAndPath()
    {
        var service = new FakeTransferService();
        var vm = new FileTransferViewModel(() => service);
        vm.SelectedEntry = new RemoteFileEntry("dir", "/home/u/dir", true, 0, DateTimeOffset.UnixEpoch);
        await vm.DeleteCommand.ExecuteAsync(null);
        vm.SelectedEntry = new RemoteFileEntry("f", "/home/u/f", false, 5, DateTimeOffset.UnixEpoch);
        await vm.DeleteCommand.ExecuteAsync(null);

        Assert.Equal(["/home/u/dir"], service.DeletedDirectories);
        Assert.Equal(["/home/u/f"], service.DeletedFiles);
        vm.Dispose();
    }

    /// <summary>Create Directory combines the current remote path with the typed name.</summary>
    [AvaloniaFact]
    public async Task CreateDirectory_CombinesPath()
    {
        var service = new FakeTransferService();
        var vm = new FileTransferViewModel(() => service) { RemotePath = "/home/u", NewFolderName = "new" };

        await vm.CreateDirectoryCommand.ExecuteAsync(null);

        Assert.Equal("/home/u/new", service.CreatedDirectory);
        vm.Dispose();
    }

    /// <summary>No service (test fake / unsupported transport) produces a status, not a crash.</summary>
    [AvaloniaFact]
    public async Task MissingService_DegradesWithStatus()
    {
        var vm = new FileTransferViewModel(() => null);

        await vm.ListDirectoryCommand.ExecuteAsync(null);

        Assert.Contains("unavailable", vm.Status, StringComparison.Ordinal);
        Assert.False(vm.IsBusy);
        vm.Dispose();
    }

    /// <summary>Cancel aborts an in-flight operation and clears busy state.</summary>
    [AvaloniaFact]
    public async Task Cancel_AbortsInFlightOperation()
    {
        var service = new FakeTransferService { BlockUpload = true };
        var vm = new FileTransferViewModel(() => service);
        var file = Path.Combine(_dir, "payload.bin");
        await File.WriteAllBytesAsync(file, [1]);
        vm.LocalPath = file;

        var running = vm.UploadCommand.ExecuteAsync(null);
        while (!service.UploadStarted)
        {
            await Task.Yield();
        }
        vm.CancelCommand.Execute(null);
        await running;

        Assert.Contains("Cancelled", vm.Status, StringComparison.Ordinal);
        Assert.False(vm.IsBusy);
        vm.Dispose();
    }

    /// <summary>SCP upload uses the local stream and the same combined remote path.</summary>
    [AvaloniaFact]
    public async Task ScpUpload_StreamsLocalFileToCombinedPath()
    {
        var service = new FakeTransferService();
        var vm = new FileTransferViewModel(() => service);
        var file = Path.Combine(_dir, "scp-up.bin");
        await File.WriteAllBytesAsync(file, [4, 5]);
        vm.LocalPath = file;
        vm.RemotePath = "/home/u";

        await vm.ScpUploadCommand.ExecuteAsync(null);

        Assert.Equal("/home/u/scp-up.bin", service.UploadPath);
        Assert.Equal([4, 5], service.ScpUploaded.ToArray());
        vm.Dispose();
    }

    /// <summary>SCP download has no listing: the explicit remote name is used and written locally.</summary>
    [AvaloniaFact]
    public async Task ScpDownload_WritesRemoteBytesToLocalFile()
    {
        var service = new FakeTransferService { DownloadPayload = [6, 7] };
        var vm = new FileTransferViewModel(() => service);
        var file = Path.Combine(_dir, "scp-down.bin");
        vm.LocalPath = file;
        vm.RemoteFileName = "remote-scp.bin";

        await vm.ScpDownloadCommand.ExecuteAsync(null);

        Assert.Equal("remote-scp.bin", service.DownloadPath);
        Assert.Equal([6, 7], await File.ReadAllBytesAsync(file));
        vm.Dispose();
    }

    /// <summary>Scripted transfer service; no sockets and no SSH.NET types.</summary>
    private sealed class FakeTransferService : IFileTransferService
    {
        /// <summary>Entries returned by ListDirectory.</summary>
        public List<RemoteFileEntry> Entries { get; } = [];

        /// <summary>Bytes returned by DownloadAsync.</summary>
        public byte[] DownloadPayload { get; set; } = [];

        /// <summary>When true, UploadAsync waits for cancellation.</summary>
        public bool BlockUpload { get; set; }

        /// <summary>True once UploadAsync started (test synchronization).</summary>
        public bool UploadStarted { get; private set; }

        /// <summary>Last list path.</summary>
        public string? LastListPath { get; private set; }

        /// <summary>Last upload path.</summary>
        public string? UploadPath { get; private set; }

        /// <summary>Last download path.</summary>
        public string? DownloadPath { get; private set; }

        /// <summary>Bytes received by UploadAsync (SFTP).</summary>
        public List<byte> Uploaded { get; } = [];

        /// <summary>Bytes received by ScpUploadAsync.</summary>
        public List<byte> ScpUploaded { get; } = [];

        /// <summary>Last created directory.</summary>
        public string? CreatedDirectory { get; private set; }

        /// <summary>Deleted files, in order.</summary>
        public List<string> DeletedFiles { get; } = [];

        /// <summary>Deleted directories, in order.</summary>
        public List<string> DeletedDirectories { get; } = [];

        /// <inheritdoc/>
        public bool IsBusy => false;

        /// <inheritdoc/>
        public Task<IReadOnlyList<RemoteFileEntry>> ListDirectoryAsync(
            string path, IProgress<int>? progress = null, CancellationToken ct = default)
        {
            LastListPath = path;
            progress?.Report(Entries.Count);
            return Task.FromResult<IReadOnlyList<RemoteFileEntry>>(Entries);
        }

        /// <inheritdoc/>
        public Task<bool> ExistsAsync(string path, CancellationToken ct = default) => Task.FromResult(true);

        /// <inheritdoc/>
        public async Task UploadAsync(Stream source, string remotePath, IProgress<ulong>? progress = null, CancellationToken ct = default)
        {
            UploadPath = remotePath;
            UploadStarted = true;
            if (BlockUpload)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                return;
            }
            var buffer = new byte[8192];
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                Uploaded.AddRange(buffer.AsSpan(0, read).ToArray());
            }
            progress?.Report((ulong)Uploaded.Count);
        }

        /// <inheritdoc/>
        public Task DownloadAsync(string remotePath, Stream destination, IProgress<ulong>? progress = null, CancellationToken ct = default)
        {
            DownloadPath = remotePath;
            destination.Write(DownloadPayload);
            progress?.Report((ulong)DownloadPayload.Length);
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task CreateDirectoryAsync(string path, CancellationToken ct = default)
        {
            CreatedDirectory = path;
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task DeleteFileAsync(string path, CancellationToken ct = default)
        {
            DeletedFiles.Add(path);
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task DeleteDirectoryAsync(string path, CancellationToken ct = default)
        {
            DeletedDirectories.Add(path);
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public async Task ScpUploadAsync(Stream source, string remotePath, IProgress<ulong>? progress = null, CancellationToken ct = default)
        {
            UploadPath = remotePath;
            var buffer = new byte[8192];
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                ScpUploaded.AddRange(buffer.AsSpan(0, read).ToArray());
            }
            progress?.Report((ulong)ScpUploaded.Count);
        }

        /// <inheritdoc/>
        public Task ScpDownloadAsync(string remotePath, Stream destination, IProgress<ulong>? progress = null, CancellationToken ct = default)
        {
            DownloadPath = remotePath;
            destination.Write(DownloadPayload);
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
