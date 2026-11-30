using CsSshClient.Core.Models;

namespace CsSshClient.Core.Interfaces;

/// <summary>
/// Transport-agnostic file-transfer contract (0.1.35). One instance belongs to
/// one SSH session; callers must <see cref="IAsyncDisposable.DisposeAsync"/> it
/// when the tab closes. Implementations own their SSH.NET clients and never
/// leak those types across this boundary.
/// </summary>
public interface IFileTransferService : IAsyncDisposable
{
    /// <summary>True while a list/transfer operation is in flight.</summary>
    bool IsBusy { get; }

    /// <summary>Lists one remote directory (flat, no recursion).</summary>
    /// <param name="path">Remote directory path.</param>
    /// <param name="progress">Optional count of entries received so far.</param>
    /// <param name="ct">Cancels the pending operation.</param>
    Task<IReadOnlyList<RemoteFileEntry>> ListDirectoryAsync(
        string path, IProgress<int>? progress = null, CancellationToken ct = default);

    /// <summary>Tests remote path existence.</summary>
    /// <param name="path">Remote path.</param>
    /// <param name="ct">Cancels the pending operation.</param>
    Task<bool> ExistsAsync(string path, CancellationToken ct = default);

    /// <summary>Uploads a local stream over SFTP.</summary>
    /// <param name="source">Local content; the caller owns the stream.</param>
    /// <param name="remotePath">Destination path on the server.</param>
    /// <param name="progress">Optional uploaded-byte count.</param>
    /// <param name="ct">Cancels the pending operation.</param>
    Task UploadAsync(Stream source, string remotePath, IProgress<ulong>? progress = null, CancellationToken ct = default);

    /// <summary>Downloads a remote file over SFTP into a local stream.</summary>
    /// <param name="remotePath">Source path on the server.</param>
    /// <param name="destination">Local destination stream; the caller owns it.</param>
    /// <param name="progress">Optional downloaded-byte count.</param>
    /// <param name="ct">Cancels the pending operation.</param>
    Task DownloadAsync(string remotePath, Stream destination, IProgress<ulong>? progress = null, CancellationToken ct = default);

    /// <summary>Creates a remote directory (SFTP).</summary>
    /// <param name="path">Directory path.</param>
    /// <param name="ct">Cancels the pending operation.</param>
    Task CreateDirectoryAsync(string path, CancellationToken ct = default);

    /// <summary>Deletes a remote file (SFTP).</summary>
    /// <param name="path">File path.</param>
    /// <param name="ct">Cancels the pending operation.</param>
    Task DeleteFileAsync(string path, CancellationToken ct = default);

    /// <summary>Deletes a remote directory (SFTP; server may require it to be empty).</summary>
    /// <param name="path">Directory path.</param>
    /// <param name="ct">Cancels the pending operation.</param>
    Task DeleteDirectoryAsync(string path, CancellationToken ct = default);

    /// <summary>Uploads a local stream over SCP (0.1.35 T3).</summary>
    /// <param name="source">Local content; the caller owns the stream.</param>
    /// <param name="remotePath">Destination path on the server.</param>
    /// <param name="progress">Optional uploaded-byte count.</param>
    /// <param name="ct">Cancels the pending operation.</param>
    Task ScpUploadAsync(Stream source, string remotePath, IProgress<ulong>? progress = null, CancellationToken ct = default);

    /// <summary>Downloads a remote file over SCP (0.1.35 T3).</summary>
    /// <param name="remotePath">Source path on the server.</param>
    /// <param name="destination">Local destination stream; the caller owns it.</param>
    /// <param name="progress">Optional downloaded-byte count.</param>
    /// <param name="ct">Cancels the pending operation.</param>
    Task ScpDownloadAsync(string remotePath, Stream destination, IProgress<ulong>? progress = null, CancellationToken ct = default);
}

/// <summary>
/// Factory seam for the per-session transfer service (0.1.35). Implemented by
/// the SSH transport so Desktop never constructs SSH.NET types itself.
/// </summary>
public interface IFileTransferSessionFactory
{
    /// <summary>Creates a transfer service bound to this session's auth + TOFU settings.</summary>
    /// <param name="profile">Connection metadata carrying transfer timeout/buffer settings.</param>
    IFileTransferService CreateFileTransferService(SessionProfile profile);
}
