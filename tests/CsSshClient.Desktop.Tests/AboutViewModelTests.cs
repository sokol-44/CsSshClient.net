using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.36: About dialog field list and the "omit unreadable" rule.
/// </summary>
public sealed class AboutViewModelTests
{
    /// <summary>Generated metadata is present and version follows the v&lt;Version&gt; tag scheme.</summary>
    [Fact]
    public void Defaults_IncludeRequestedFields()
    {
        var vm = new AboutViewModel();

        Assert.Equal(6, vm.Fields.Count);
        Assert.Equal("C#sshClient.net", Field(vm, "Application").Value);
        Assert.Equal("Michał Sokołowski", Field(vm, "Author").Value);
        Assert.Matches(@"^v\d+\.\d+\.\d+", Field(vm, "Version").Value);
        Assert.Matches(@"^\d+", Field(vm, "Build").Value); // CI may override BuildNumber
        Assert.Equal("https://github.com/sokol-44/CsSshClient.net", Field(vm, "Source").Value);
        Assert.True(Field(vm, "Source").IsLink);
    }

    /// <summary>Unreadable fields are omitted; no placeholder text appears.</summary>
    [Fact]
    public void UnreadableMetadata_OmitsFields()
    {
        var vm = new AboutViewModel(versionTag: null, buildNumber: null, buildDate: null);

        Assert.Equal(4, vm.Fields.Count);
        Assert.DoesNotContain(vm.Fields, f => f.Label is "Version" or "Build");
        Assert.All(vm.Fields, f => Assert.False(string.IsNullOrWhiteSpace(f.Value)));
    }

    /// <summary>A build number without a date is shown without an empty parenthesis.</summary>
    [Fact]
    public void MissingBuildDate_ShowsNumberOnly()
    {
        var vm = new AboutViewModel(buildNumber: "1234", buildDate: null);

        Assert.Equal("1234", Field(vm, "Build").Value);
    }

    /// <summary>0.2.16: component list exposes app and key dependencies with details.</summary>
    [Fact]
    public void Components_IncludeRequiredLibraries()
    {
        var vm = new AboutViewModel();

        Assert.Contains(vm.Components, c => c.Name == "CsSshClient.net" && c.Details.Contains("PackageId: CsSshClient.net"));
        Assert.Contains(vm.Components, c => c.Name == "XtermSharp.Net" && (c.Details.Contains("PackageId:") || c.Details.Contains("Version:")));
        Assert.Contains(vm.Components, c => c.Name == "XtermSharp.Net.Skia");
        Assert.Contains(vm.Components, c => c.Name == "XtermSharp.Net.Avalonia");
        Assert.Contains(vm.Components, c => c.Name == "XtermSharp.Net.Fonts.Universal");
        Assert.Contains(vm.Components, c => c.Name == "SSH.NET");
        Assert.Contains(vm.Components, c => c.Name == "Avalonia");
        Assert.Contains(vm.Components, c => c.Name == "SkiaSharp");
        Assert.NotNull(vm.SelectedComponent);
        Assert.NotEmpty(vm.SelectedComponentDetails);
    }

    /// <summary>Finds a field by label.</summary>
    private static AboutField Field(AboutViewModel vm, string label)
        => Assert.Single(vm.Fields, f => f.Label == label);
}
