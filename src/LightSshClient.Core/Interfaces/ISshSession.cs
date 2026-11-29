using LightSshClient.Core.Models;

namespace LightSshClient.Core.Interfaces;

/// <summary>
/// Transport-agnostic contract for one SSH connection, implemented by
/// <c>LightSshClient.Ssh.SshNetSession</c> (SSH.NET) and consumed by the Terminal
/// and Desktop layers. This interface is the seam that keeps SSH.NET out of the
/// UI projects (dependency inversion; see <c>docs/prompt/0.1.0/00-architecture-and-boundaries.md</c>).
/// One instance per connection/tab; callers must <c>DisposeAsync</c> it when the tab closes.
/// </summary>
public interface ISshSession : IAsyncDisposable
{
    /// <summary>Whether the SSH transport is currently connected and the shell is open.</summary>
    bool IsConnected { get; }

    /// <summary>
    /// Raised on a background thread when raw bytes arrive from the remote shell.
    /// Producer/consumer pattern: the memory is backed by a pooled buffer and is
    /// valid only for the duration of the callback — subscribers must consume or
    /// copy it synchronously before returning.
    /// </summary>
    event Action<ReadOnlyMemory<byte>>? DataReceived;

    /// <summary>
    /// Raised when the SSH transport closes cleanly or due to an error,
    /// with a human-readable reason for the status bar.
    /// </summary>
    event Action<string>? Disconnected;

    /// <summary>
    /// Callback invoked when user confirmation is needed for an unknown or changed
    /// host key (Trust-On-First-Use flow). Set by the UI layer before connecting.
    /// </summary>
    Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }

    /// <summary>
    /// Callback invoked when interactive password or key-passphrase input is required
    /// prior to shell allocation. Arguments: prompt text and whether input is a secret
    /// (mask it). Returns the entered value, or <c>null</c> if the user cancelled.
    /// Secrets are never persisted.
    /// </summary>
    Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }

    /// <summary>
    /// Authenticates and opens an interactive shell (<c>xterm-256color</c>) sized to
    /// <paramref name="initialColumns"/> x <paramref name="initialRows"/>, then starts
    /// the background read loop that raises <see cref="DataReceived"/>.
    /// </summary>
    /// <param name="profile">Connection metadata; may reference a private key file.</param>
    /// <param name="initialColumns">Initial terminal width in character cells.</param>
    /// <param name="initialRows">Initial terminal height in character cells.</param>
    /// <param name="ct">Cancels the connect attempt (not the established session).</param>
    Task ConnectAsync(SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct = default);

    /// <summary>Sends user input (UTF-8 text or VT escape bytes) to the remote shell.</summary>
    /// <param name="data">Bytes to write; copied by the implementation if needed.</param>
    /// <param name="ct">Cancels the pending write.</param>
    ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default);

    /// <summary>
    /// Propagates a terminal resize to the remote side (SSH <c>window-change</c> request,
    /// which triggers <c>SIGWINCH</c> for the remote process).
    /// </summary>
    /// <param name="columns">New width in character cells.</param>
    /// <param name="rows">New height in character cells.</param>
    /// <param name="widthPx">New viewport width in pixels (advisory to the remote).</param>
    /// <param name="heightPx">New viewport height in pixels (advisory to the remote).</param>
    void ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx);
}
