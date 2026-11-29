using LightSshClient.Core.Models;

namespace LightSshClient.Core.Interfaces;

public interface ISshSession : IAsyncDisposable
{
    bool IsConnected { get; }

    /// <summary>
    /// Raised on a background thread when raw bytes arrive from the remote shell.
    /// Subscribers must consume or copy the memory synchronously before returning.
    /// </summary>
    event Action<ReadOnlyMemory<byte>>? DataReceived;

    /// <summary>
    /// Raised when the SSH transport closes cleanly or due to an error.
    /// </summary>
    event Action<string>? Disconnected;

    /// <summary>
    /// Callback invoked when user confirmation is needed for an unknown or changed host key.
    /// </summary>
    Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }

    /// <summary>
    /// Callback invoked when interactive password or key passphrase input is required prior to shell allocation.
    /// </summary>
    Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }

    Task ConnectAsync(SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct = default);
    ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default);
    void ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx);
}
