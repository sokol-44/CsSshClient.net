using CommunityToolkit.Mvvm.ComponentModel;

namespace CsSshClient.Desktop.ViewModels;

/// <summary>
/// 0.1.36: editable row in the Advanced options forward list. Holds the textual
/// OpenSSH specification (same grammar as CLI <c>-L</c>/<c>-R</c>/<c>-D</c>) and
/// is parsed once when Apply is pressed, so invalid input never reaches the
/// <see cref="Core.Models.SessionProfile"/>.
/// </summary>
public sealed partial class ForwardRowViewModel : ObservableObject
{
    /// <summary>Forward kind label: Local, Remote, or Dynamic.</summary>
    [ObservableProperty] private string _kind = "Local";

    /// <summary>OpenSSH-style forward specification text.</summary>
    [ObservableProperty] private string _spec = string.Empty;

    /// <summary>Creates an empty row.</summary>
    /// <param name="kind">Initial kind label.</param>
    /// <param name="spec">Initial specification text.</param>
    public ForwardRowViewModel(string kind = "Local", string spec = "")
    {
        _kind = kind;
        _spec = spec;
    }
}
