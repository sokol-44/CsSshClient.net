namespace CsSshClient.Desktop.ViewModels;

/// <summary>
/// 0.1.36: one read-only key/value row in the Information/About dialog.
/// </summary>
/// <param name="Label">Human-readable field label.</param>
/// <param name="Value">Display value.</param>
/// <param name="IsLink">True when the value is an external URL.</param>
public sealed record AboutField(string Label, string Value, bool IsLink = false);

/// <summary>
/// 0.1.36: Information/About state. Static fields come from README/git metadata;
/// build fields come from the MSBuild-generated <c>BuildInfo.g.cs</c>. Any value
/// that cannot be read is omitted entirely — no placeholders are displayed.
/// </summary>
public sealed class AboutViewModel
{
    /// <summary>Application name (README title).</summary>
    public const string AppName = "C#sshClient.net";

    /// <summary>Short description (README intro).</summary>
    public const string Description = "A lightweight, PuTTY-inspired desktop SSH client for Windows, Linux, and macOS.";

    /// <summary>Author from git log.</summary>
    public const string Author = "Michał Sokołowski";

    /// <summary>Project URL (git remote origin).</summary>
    public const string GitHubUrl = "https://github.com/sokol-44/CsSshClient.net";

    /// <summary>Fields to display, in order; unreadable values are absent.</summary>
    public IReadOnlyList<AboutField> Fields { get; }

    /// <summary>
    /// Builds the field list. Optional metadata parameters are a test seam for
    /// the "omit unreadable" rule; production uses the generated constants.
    /// </summary>
    /// <param name="versionTag">Release tag (e.g. <c>v0.1.36</c>).</param>
    /// <param name="buildNumber">Build number from MSBuild/CI.</param>
    /// <param name="buildDate">Build timestamp (UTC ISO).</param>
    public AboutViewModel(
        string? versionTag = BuildInfo.VersionTag,
        string? buildNumber = BuildInfo.BuildNumber,
        string? buildDate = BuildInfo.BuildDate)
    {
        var fields = new List<AboutField>();
        Add(fields, "Application", AppName);
        Add(fields, "Description", Description);
        Add(fields, "Author", Author);
        Add(fields, "Version", versionTag);
        var build = buildNumber;
        if (!string.IsNullOrWhiteSpace(build) && !string.IsNullOrWhiteSpace(buildDate))
        {
            build = $"{build} ({buildDate})";
        }
        Add(fields, "Build", build);
        Add(fields, "Source", GitHubUrl, isLink: true);
        Fields = fields;
    }

    /// <summary>Adds a field only when its value is readable.</summary>
    private static void Add(List<AboutField> fields, string label, string? value, bool isLink = false)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            fields.Add(new AboutField(label, value!, isLink));
        }
    }
}
