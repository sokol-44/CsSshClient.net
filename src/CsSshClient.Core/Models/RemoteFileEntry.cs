namespace CsSshClient.Core.Models;

/// <summary>
/// One flat entry returned by an SFTP directory listing (0.1.35). Deliberately a
/// transport-neutral snapshot: SSH.NET's <c>ISftpFile</c> never crosses the Ssh
/// boundary, and the Desktop panel binds to immutable rows.
/// </summary>
/// <param name="Name">File name without the directory prefix.</param>
/// <param name="FullName">Absolute remote path reported by the server.</param>
/// <param name="IsDirectory">True when the entry is a subdirectory.</param>
/// <param name="Length">Size in bytes (0 for directories).</param>
/// <param name="LastWriteTimeUtc">Server-reported modification time in UTC.</param>
public sealed record RemoteFileEntry(
    string Name,
    string FullName,
    bool IsDirectory,
    long Length,
    DateTimeOffset LastWriteTimeUtc);
