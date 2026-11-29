using CommunityToolkit.Mvvm.ComponentModel;

namespace LightSshClient.Desktop.ViewModels;

/// <summary>
/// Base class for the flat tab strip (docs/prompt/0.1.0/04 §2): each tab is either a
/// <see cref="QuickConnectViewModel"/> (new connection form) or a
/// <see cref="TerminalViewModel"/> (active session).
/// </summary>
public abstract partial class TabItemViewModel : ObservableObject
{
    /// <summary>Tab header text.</summary>
    [ObservableProperty]
    private string _title = "New Connection";

    /// <summary>
    /// Releases tab-owned resources (SSH session, bridge). Default: nothing.
    /// </summary>
    public virtual ValueTask DisposeAsync() => ValueTask.CompletedTask;
}