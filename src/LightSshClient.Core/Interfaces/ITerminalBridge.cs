namespace LightSshClient.Core.Interfaces;

public interface ITerminalBridge : IDisposable
{
    event Action<string>? TitleChanged;
    event Action? BellRang;

    void Attach(ISshSession session);
    void SendUserInput(ReadOnlySpan<byte> utf8OrVtBytes);
    void NotifyViewportResized(uint columns, uint rows, uint widthPx, uint heightPx);
}
