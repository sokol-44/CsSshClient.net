namespace CsSshClient.Desktop.ViewModels;

using System.Reflection;
using System.Text;
using XtermSharp.Net.Avalonia.Controls;
using XtermSharp.Net.Fonts.Universal;
using Renci.SshNet;
using SkiaSharp;

/// <summary>
/// 0.1.36: one read-only key/value row in the Information/About dialog.
/// </summary>
/// <param name="Label">Human-readable field label.</param>
/// <param name="Value">Display value.</param>
/// <param name="IsLink">True when the value is an external URL.</param>
public sealed record AboutField(string Label, string Value, bool IsLink = false);

/// <summary>
/// 0.2.16: component/library metadata shown in About dialog.
/// </summary>
/// <param name="Name">Component display name.</param>
/// <param name="Summary">Short version/license summary.</param>
/// <param name="Details">Full metadata details.</param>
/// <param name="Url">Primary URL.</param>
public sealed record AboutComponent(string Name, string Summary, string Details, string? Url = null);

/// <summary>
/// 0.1.36/0.2.16: Information/About state. Static fields come from README/git metadata;
/// build fields come from the MSBuild-generated <c>BuildInfo.g.cs</c>. Bottom section shows
/// component/library metadata (XtermSharp LibraryInfo pattern + app/dependency metadata).
/// </summary>
public sealed class AboutViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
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

    /// <summary>Component/library entries (bottom section).</summary>
    public IReadOnlyList<AboutComponent> Components { get; }

    private AboutComponent? _selectedComponent;
    /// <summary>Selected component whose details are shown.</summary>
    public AboutComponent? SelectedComponent
    {
        get => _selectedComponent;
        set
        {
            if (SetProperty(ref _selectedComponent, value))
            {
                OnPropertyChanged(nameof(SelectedComponentDetails));
            }
        }
    }

    /// <summary>Details text for the selected component.</summary>
    public string SelectedComponentDetails => SelectedComponent?.Details ?? "Select a component to view details.";

    /// <summary>
    /// Builds the field list. Optional metadata parameters are a test seam for
    /// the "omit unreadable" rule; production uses the generated constants.
    /// </summary>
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

        Components = BuildComponents(versionTag, buildNumber, buildDate);
        _selectedComponent = Components.Count > 0 ? Components[0] : null;
    }

    /// <summary>Adds a field only when its value is readable.</summary>
    private static void Add(List<AboutField> fields, string label, string? value, bool isLink = false)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            fields.Add(new AboutField(label, value!, isLink));
        }
    }

    /// <summary>
    /// Builds the component list shown in the About dialog.
    /// </summary>
    /// <param name="versionTag">Version tag, if available.</param>
    /// <param name="buildNumber">Build number, if available.</param>
    /// <param name="buildDate">Build date, if available.</param>
    /// <returns>Component metadata entries.</returns>
    private static IReadOnlyList<AboutComponent> BuildComponents(string? versionTag, string? buildNumber, string? buildDate)
    {
        return
        [
            BuildAppComponent(versionTag, buildNumber, buildDate),
            BuildXtermComponent("XtermSharp.Net", () => XtermSharp.Net.LibraryInfo.Get()),
            BuildXtermComponent("XtermSharp.Net.Skia", () => XtermSharp.Net.Skia.LibraryInfo.Get()),
            BuildXtermComponent("XtermSharp.Net.Avalonia", () => XtermSharp.Net.Avalonia.LibraryInfo.Get()),
            BuildXtermComponent("XtermSharp.Net.Fonts.Universal", () => LibraryInfo.Get()),
            BuildAssemblyComponent("SSH.NET", typeof(SshClient).Assembly, "https://github.com/sshnet/SSH.NET", "MIT"),
            BuildAssemblyComponent("Avalonia", typeof(Avalonia.Application).Assembly, "https://github.com/AvaloniaUI/Avalonia", "MIT"),
            BuildAssemblyComponent("SkiaSharp", typeof(SKCanvas).Assembly, "https://github.com/mono/SkiaSharp", "MIT"),
        ];
    }

    /// <summary>
    /// Builds the About component entry for the application itself.
    /// </summary>
    /// <param name="versionTag">Version tag, if available.</param>
    /// <param name="buildNumber">Build number, if available.</param>
    /// <param name="buildDate">Build date, if available.</param>
    /// <returns>Application component metadata.</returns>
    private static AboutComponent BuildAppComponent(string? versionTag, string? buildNumber, string? buildDate)
    {
        var asm = typeof(AboutViewModel).Assembly;
        var infoVersion = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? versionTag ?? string.Empty;
        var asmVersion = asm.GetName().Version?.ToString() ?? string.Empty;
        var framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
        var sb = new StringBuilder();
        sb.AppendLine("PackageId: CsSshClient.net");
        sb.AppendLine($"Version: {versionTag ?? infoVersion}");
        sb.AppendLine($"InformationalVersion: {infoVersion}");
        sb.AppendLine($"AssemblyVersion: {asmVersion}");
        sb.AppendLine($"BuildNumber: {buildNumber ?? string.Empty}");
        sb.AppendLine($"BuildDate: {buildDate ?? string.Empty}");
        sb.AppendLine("License: (see repository)");
        sb.AppendLine($"RepositoryUrl: {GitHubUrl}");
        sb.AppendLine($"FrameworkDescription: {framework}");
        sb.AppendLine($"Description: {Description}");
        sb.AppendLine($"Authors: {Author}");
        return new AboutComponent("CsSshClient.net", $"{versionTag ?? infoVersion} (see repository)", sb.ToString().TrimEnd(), GitHubUrl);
    }

    /// <summary>
    /// Builds an About component entry for an XtermSharp package.
    /// </summary>
    /// <param name="name">Component display name.</param>
    /// <param name="getInfo">Callback that returns package build info.</param>
    /// <returns>Component metadata.</returns>
    private static AboutComponent BuildXtermComponent(string name, Func<object> getInfo)
    {
        try
        {
            var info = getInfo();
            var version = Prop(info, "Version");
            var license = Prop(info, "License");
            var url = Prop(info, "RepositoryUrl");
            return new AboutComponent(name, $"{version} ({license})", FormatKeyValues(info), url);
        }
        catch (Exception ex)
        {
            return new AboutComponent(name, "metadata unavailable", $"{name}: metadata unavailable: {ex.Message}");
        }
    }

    /// <summary>
    /// Reads a string property value from an arbitrary object by reflection.
    /// </summary>
    /// <param name="info">Source object.</param>
    /// <param name="name">Property name.</param>
    /// <returns>Property value, or an empty string when unavailable.</returns>
    private static string Prop(object info, string name)
    {
        var value = info.GetType().GetProperty(name)?.GetValue(info);
        return value?.ToString() ?? string.Empty;
    }

    /// <summary>
    /// Formats public scalar/enum properties as key-value lines.
    /// </summary>
    /// <param name="info">Source object.</param>
    /// <returns>Formatted key-value text.</returns>
    private static string FormatKeyValues(object info)
    {
        var sb = new StringBuilder();
        foreach (var property in info.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var value = property.GetValue(info);
            if (value is null)
            {
                continue;
            }

            if (value is string s)
            {
                if (string.IsNullOrWhiteSpace(s))
                {
                    continue;
                }

                sb.AppendLine($"{property.Name}: {s}");
                continue;
            }

            if (value is System.Collections.IEnumerable enumerable and not string)
            {
                var items = new List<string>();
                foreach (var item in enumerable)
                {
                    if (item is null)
                    {
                        continue;
                    }

                    var text = item.ToString();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        items.Add(text);
                    }
                }

                if (items.Count > 0)
                {
                    sb.AppendLine($"{property.Name}: {string.Join(", ", items)}");
                }

                continue;
            }

            sb.AppendLine($"{property.Name}: {value}");
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Builds an About component entry from an assembly's metadata.
    /// </summary>
    /// <param name="name">Component display name.</param>
    /// <param name="assembly">Assembly to inspect.</param>
    /// <param name="url">Project URL.</param>
    /// <param name="licenseFallback">License text used when assembly metadata is missing.</param>
    /// <returns>Component metadata.</returns>
    private static AboutComponent BuildAssemblyComponent(string name, Assembly assembly, string url, string licenseFallback)
    {
        try
        {
            var infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;
            var asmVersion = assembly.GetName().Version?.ToString() ?? string.Empty;
            var product = assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? name;
            var company = assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company ?? string.Empty;
            var copyright = assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty;
            var description = assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? string.Empty;
            var version = infoVersion.Length > 0 ? infoVersion : asmVersion;
            var sb = new StringBuilder();
            sb.AppendLine($"Name: {name}");
            sb.AppendLine($"Product: {product}");
            sb.AppendLine($"Version: {version}");
            sb.AppendLine($"InformationalVersion: {infoVersion}");
            sb.AppendLine($"AssemblyVersion: {asmVersion}");
            sb.AppendLine($"License: {licenseFallback}");
            sb.AppendLine($"Url: {url}");
            if (!string.IsNullOrWhiteSpace(company)) sb.AppendLine($"Company: {company}");
            if (!string.IsNullOrWhiteSpace(copyright)) sb.AppendLine($"Copyright: {copyright}");
            if (!string.IsNullOrWhiteSpace(description)) sb.AppendLine($"Description: {description}");
            sb.AppendLine($"Assembly: {assembly.GetName().Name}");
            return new AboutComponent(name, $"{version} ({licenseFallback})", sb.ToString().TrimEnd(), url);
        }
        catch (Exception ex)
        {
            return new AboutComponent(name, "metadata unavailable", $"{name}: metadata unavailable: {ex.Message}");
        }
    }
}
