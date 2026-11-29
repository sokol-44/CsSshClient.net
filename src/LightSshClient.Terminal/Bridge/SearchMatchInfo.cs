namespace LightSshClient.Terminal.Bridge;

/// <summary>
/// 0.1.6 search progress for the UI status text ("3 of 17"): 1-based index of
/// the currently selected match and the total match count. BCL-only shape so
/// Desktop view-models never reference engine types (MVVM boundary).
/// </summary>
/// <param name="Index">1-based position of the current match.</param>
/// <param name="Total">Total number of matches in scrollback + screen.</param>
public readonly record struct SearchMatchInfo(int Index, int Total);