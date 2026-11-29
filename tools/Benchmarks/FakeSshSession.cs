using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;

namespace LightSshClient.Benchmarks;

/// <summary>
/// Minimal <see cref="ISshSession"/> that raises <see cref="DataReceived"/>
/// synchronously, driving the production TerminalBridge inbound path without a
/// network or SSH.NET dependency. Production copies pooled memory for the
/// callback duration; here the caller owns the array for the whole call.
/// </summary>
public sealed class FakeSshSession : ISshSession
{
    /// <inheritdoc/>
    public bool IsConnected => true;

    /// <inheritdoc/>
    public event Action<ReadOnlyMemory<byte>>? DataReceived;

    /// <inheritdoc/>
    public event Action<string>? Disconnected;

    /// <inheritdoc/>
    public Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }

    /// <inheritdoc/>
    public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }

    /// <summary>Delivers <paramref name="data"/> to the attached bridge on the current thread.</summary>
    /// <param name="data">Raw bytes, valid for the duration of this call.</param>
    public void Emit(byte[] data) => DataReceived?.Invoke(data);

    /// <summary>Raises the disconnect seam (unused by the feed benchmarks, kept for API completeness).</summary>
    /// <param name="reason">Human-readable disconnect reason.</param>
    public void RaiseDisconnected(string reason) => Disconnected?.Invoke(reason);

    /// <inheritdoc/>
    public Task ConnectAsync(SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct = default)
        => Task.CompletedTask;

    /// <inheritdoc/>
    public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
        => ValueTask.CompletedTask;

    /// <inheritdoc/>
    public void ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx)
    {
        // No transport in the harness: resize is a no-op.
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
