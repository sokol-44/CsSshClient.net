namespace LightSshClient.Core.Interfaces;

/// <summary>
/// Adapter between <see cref="ISshSession"/> byte I/O and the (non-thread-safe)
/// XtermSharp terminal engine. Lives in the Terminal layer; the bridge owns the
/// locking strategy and the dirty-flag/60 FPS invalidation contract so neither
/// the SSH layer nor the views need to know about terminal internals.
/// </summary>
public interface ITerminalBridge : IDisposable
{
    /// <summary>Raised when the remote sets the window title via an OSC escape sequence.</summary>
    event Action<string>? TitleChanged;

    /// <summary>Raised when the remote sends a BEL character.</summary>
    event Action? BellRang;

    /// <summary>
    /// Subscribes to the session's <c>DataReceived</c>/<c>Disconnected</c> events and
    /// begins feeding bytes into the terminal buffer under the terminal lock.
    /// </summary>
    /// <param name="session">The connection whose output should be rendered.</param>
    void Attach(ISshSession session);

    /// <summary>Forwards keyboard/clipboard input to the remote shell.</summary>
    /// <param name="utf8OrVtBytes">UTF-8 text or raw VT escape bytes produced by the key mapper.</param>
    void SendUserInput(ReadOnlySpan<byte> utf8OrVtBytes);

    /// <summary>
    /// Resizes the terminal grid and notifies the remote via <c>window-change</c>.
    /// Called by the view when its pixel viewport changes.
    /// </summary>
    /// <param name="columns">New width in character cells.</param>
    /// <param name="rows">New height in character cells.</param>
    /// <param name="widthPx">New viewport width in pixels.</param>
    /// <param name="heightPx">New viewport height in pixels.</param>
    void NotifyViewportResized(uint columns, uint rows, uint widthPx, uint heightPx);
}
