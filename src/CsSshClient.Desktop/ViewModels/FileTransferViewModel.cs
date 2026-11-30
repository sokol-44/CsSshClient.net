using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;

namespace CsSshClient.Desktop.ViewModels;

/// <summary>
/// Flat SFTP/SCP transfer panel state for one terminal tab (0.1.35). Owns no
/// transport: the service is supplied by the bundle, and all SSH.NET types stay
/// behind <see cref="IFileTransferService"/>. Progress callbacks arrive on
/// worker threads and are marshalled to the UI thread before binding updates.
/// </summary>
public sealed partial class FileTransferViewModel : ObservableObject, IDisposable
{
    private readonly Func<IFileTransferService?> _service;
    private CancellationTokenSource? _operationCts;
    private bool _disposed;

    /// <summary>Creates the panel over a live service provider (bundle reads).</summary>
    /// <param name="service">Supplies the current per-session service (null when unavailable).</param>
    public FileTransferViewModel(Func<IFileTransferService?> service) => _service = service;

    /// <summary>Panel visibility, toggled from the terminal status bar.</summary>
    [ObservableProperty] private bool _isPanelVisible;

    /// <summary>Current remote directory for listing and SFTP uploads.</summary>
    [ObservableProperty] private string _remotePath = ".";

    /// <summary>Explicit remote file name (used for downloads and SCP, which has no listing).</summary>
    [ObservableProperty] private string _remoteFileName = string.Empty;

    /// <summary>Local file path (upload source or download destination).</summary>
    [ObservableProperty] private string _localPath = string.Empty;

    /// <summary>Name for the Create Directory action.</summary>
    [ObservableProperty] private string _newFolderName = string.Empty;

    private RemoteFileEntry? _selectedEntry;

    /// <summary>Entry selected in the flat listing (drives Delete and download name).</summary>
    public RemoteFileEntry? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (SetProperty(ref _selectedEntry, value) && value is not null)
            {
                // Selecting a row pre-fills the explicit name for download/SCP.
                RemoteFileName = value.Name;
            }
        }
    }

    /// <summary>True while an operation is in flight.</summary>
    [ObservableProperty] private bool _isBusy;

    /// <summary>User-facing status / error text (never a secret).</summary>
    [ObservableProperty] private string? _status;

    /// <summary>Bytes transferred in the current operation.</summary>
    [ObservableProperty] private ulong _progressBytes;

    /// <summary>Progress-bar maximum; stays at least 1 to avoid division by zero.</summary>
    [ObservableProperty] private ulong _progressTotal = 1;

    /// <summary>Flat rows from the last successful directory listing.</summary>
    public ObservableCollection<RemoteFileEntry> Entries { get; } = [];

    /// <summary>True when the current session supports file transfer.</summary>
    public bool CanTransfer => _service() is not null;

    /// <summary>Status-bar toggle: show/hide the flat transfer panel.</summary>
    [RelayCommand]
    private void TogglePanel() => IsPanelVisible = !IsPanelVisible;

    /// <summary>Lists one remote directory into the flat grid.</summary>
    [RelayCommand]
    private async Task ListDirectoryAsync()
    {
        if (!TryBegin("list", out var service, out var ct))
        {
            return;
        }

        try
        {
            var progress = new Progress<int>(count => Dispatcher.UIThread.Post(
                () => Status = $"Received {count} entries"));
            var entries = await service.ListDirectoryAsync(RemotePath, progress, ct).ConfigureAwait(false);
            Entries.Clear();
            foreach (var entry in entries)
            {
                Entries.Add(entry);
            }
            Status = $"{entries.Count} entries in {RemotePath}";
            ProgressBytes = 0;
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled.";
        }
        catch (Exception ex)
        {
            Status = $"List failed: {ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            End();
        }
    }

    /// <summary>SFTP upload: opens the local file and streams it to <c>RemotePath</c>.</summary>
    [RelayCommand]
    private async Task UploadAsync()
    {
        if (!TryBegin("upload", out var service, out var ct))
        {
            return;
        }

        try
        {
            await using var source = new FileStream(LocalPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            ProgressTotal = (ulong)Math.Max(1, source.Length);
            var target = Combine(RemotePath, Path.GetFileName(LocalPath));
            var progress = ByteProgress();
            await service.UploadAsync(source, target, progress, ct).ConfigureAwait(false);
            Status = $"Uploaded {target}";
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled.";
        }
        catch (Exception ex)
        {
            Status = $"Upload failed: {ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            End();
        }
    }

    /// <summary>SFTP download: streams one remote file to the local path.</summary>
    [RelayCommand]
    private async Task DownloadAsync()
    {
        if (!TryBegin("download", out var service, out var ct))
        {
            return;
        }

        var remote = RemoteName();
        try
        {
            await using var destination = new FileStream(LocalPath, FileMode.Create, FileAccess.Write, FileShare.None);
            var progress = ByteProgress();
            await service.DownloadAsync(remote, destination, progress, ct).ConfigureAwait(false);
            Status = $"Downloaded {remote} → {LocalPath}";
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled.";
        }
        catch (Exception ex)
        {
            Status = $"Download failed: {ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            End();
        }
    }

    /// <summary>Creates a directory under the current remote path.</summary>
    [RelayCommand]
    private async Task CreateDirectoryAsync()
    {
        if (!TryBegin("create directory", out var service, out var ct))
        {
            return;
        }

        try
        {
            await service.CreateDirectoryAsync(Combine(RemotePath, NewFolderName), ct).ConfigureAwait(false);
            Status = $"Created {NewFolderName}";
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled.";
        }
        catch (Exception ex)
        {
            Status = $"Create directory failed: {ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            End();
        }
    }

    /// <summary>Deletes the selected row (directory vs file decided by the row).</summary>
    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!TryBegin("delete", out var service, out var ct))
        {
            return;
        }
        if (SelectedEntry is not { } entry)
        {
            Status = "Select a row to delete.";
            End();
            return;
        }

        try
        {
            if (entry.IsDirectory)
            {
                await service.DeleteDirectoryAsync(entry.FullName, ct).ConfigureAwait(false);
            }
            else
            {
                await service.DeleteFileAsync(entry.FullName, ct).ConfigureAwait(false);
            }
            Status = $"Deleted {entry.Name}";
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled.";
        }
        catch (Exception ex)
        {
            Status = $"Delete failed: {ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            End();
        }
    }

    /// <summary>SCP upload: same local stream, separate SCP transport.</summary>
    [RelayCommand]
    private async Task ScpUploadAsync()
    {
        if (!TryBegin("SCP upload", out var service, out var ct))
        {
            return;
        }

        try
        {
            await using var source = new FileStream(LocalPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            ProgressTotal = (ulong)Math.Max(1, source.Length);
            await service.ScpUploadAsync(source, Combine(RemotePath, Path.GetFileName(LocalPath)), ByteProgress(), ct)
                .ConfigureAwait(false);
            Status = $"SCP uploaded {Path.GetFileName(LocalPath)}";
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled.";
        }
        catch (Exception ex)
        {
            Status = $"SCP upload failed: {ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            End();
        }
    }

    /// <summary>SCP download: SCP has no listing, so the explicit remote name is used.</summary>
    [RelayCommand]
    private async Task ScpDownloadAsync()
    {
        if (!TryBegin("SCP download", out var service, out var ct))
        {
            return;
        }

        var remote = RemoteName();
        try
        {
            await using var destination = new FileStream(LocalPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await service.ScpDownloadAsync(remote, destination, ByteProgress(), ct).ConfigureAwait(false);
            Status = $"SCP downloaded {remote} → {LocalPath}";
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled.";
        }
        catch (Exception ex)
        {
            Status = $"SCP download failed: {ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            End();
        }
    }

    /// <summary>Cancels the in-flight operation (no effect when idle).</summary>
    [RelayCommand]
    private void Cancel() => _operationCts?.Cancel();

    /// <summary>Shares the guard used by every command: availability, reentrancy, token.</summary>
    private bool TryBegin(string action, out IFileTransferService service, out CancellationToken ct)
    {
        ct = default;
        service = null!;
        if (_disposed || IsBusy)
        {
            return false;
        }
        if (_service() is not { } available)
        {
            Status = $"{action} unavailable: this session has no file transfer service.";
            return false;
        }

        _operationCts = new CancellationTokenSource();
        ct = _operationCts.Token;
        service = available;
        IsBusy = true;
        Status = $"{action}…";
        ProgressBytes = 0;
        return true;
    }

    /// <summary>Clears busy state and the per-operation CTS.</summary>
    private void End()
    {
        IsBusy = false;
        _operationCts?.Dispose();
        _operationCts = null;
    }

    /// <summary>Byte progress that always updates bindings on the UI thread.</summary>
    private IProgress<ulong> ByteProgress()
        => new Progress<ulong>(bytes => Dispatcher.UIThread.Post(() => ProgressBytes = bytes));

    /// <summary>Explicit remote name, falling back to the selected row.</summary>
    private string RemoteName()
        => string.IsNullOrWhiteSpace(RemoteFileName) ? SelectedEntry?.Name ?? string.Empty : RemoteFileName;

    /// <summary>Remote paths always use '/' regardless of the local OS separator.</summary>
    private static string Combine(string directory, string name)
        => string.IsNullOrWhiteSpace(directory) || directory == "."
            ? name
            : directory.TrimEnd('/') + "/" + name;

    /// <summary>Cancels any pending operation; the service itself is owned by the bundle.</summary>
    public void Dispose()
    {
        _disposed = true;
        _operationCts?.Cancel();
        _operationCts?.Dispose();
        _operationCts = null;
    }
}
