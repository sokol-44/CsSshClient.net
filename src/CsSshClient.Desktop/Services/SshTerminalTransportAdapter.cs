using CsSshClient.Core.Interfaces;
using XtermSharp.Net;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// Thin adapter bridging <see cref="ISshSession"/> (Core transport contract) to
/// <see cref="ITerminalTransport"/> (XtermSharp.Net control seam). Keeps Desktop
/// decoupled from the package's transport shape while reusing the existing SSH session.
/// </summary>
public sealed class SshTerminalTransportAdapter : ITerminalTransport
{
    private readonly ISshSession _session;

    /// <summary>Wraps an SSH session as a terminal transport.</summary>
    /// <param name="session">Connected/connecting SSH session.</param>
    public SshTerminalTransportAdapter(ISshSession session)
    {
        _session = session;
        // Forward disconnect (Core gives reason string; transport seam is parameterless).
        _session.Disconnected += _ => Disconnected?.Invoke();
    }

    /// <inheritdoc/>
    public event Action<ReadOnlyMemory<byte>>? DataReceived
    {
        add => _session.DataReceived += value;
        remove => _session.DataReceived -= value;
    }

    /// <inheritdoc/>
    public event Action? Disconnected;

    /// <inheritdoc/>
    public void Send(ReadOnlySpan<byte> userInput)
    {
        if (userInput.IsEmpty) return;
        // ISshSession.SendAsync copies/queues; fire-and-forget (transport seam is sync).
        _ = _session.SendAsync(userInput.ToArray());
    }

    /// <inheritdoc/>
    public void Resize(int columns, int rows, int widthPixels, int heightPixels)
        => _session.ResizeTerminal(
            (uint)Math.Max(0, columns),
            (uint)Math.Max(0, rows),
            (uint)Math.Max(0, widthPixels),
            (uint)Math.Max(0, heightPixels));
}
