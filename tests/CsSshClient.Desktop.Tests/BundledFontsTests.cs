using CsSshClient.Core.Models;
using CsSshClient.Desktop.Fonts;
using CsSshClient.Desktop.ViewModels;
using CsSshClient.Terminal.Fonts;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.36: bundled font catalog resolution and profile round-trip. The Desktop
/// assembly embeds the three OFL fonts, so these tests exercise real streams.
/// </summary>
public sealed class BundledFontsTests
{
    /// <summary>Every bundled family resolves to a non-null typeface; unknown names fall back.</summary>
    [Fact]
    public void BundledFamilies_ResolveAndCache()
    {
        BundledFonts.Register();

        foreach (var family in BundledFontsFamilies())
        {
            var first = FontCatalog.Resolve(family);
            Assert.NotNull(first);
            Assert.Same(first, FontCatalog.Resolve(family)); // cached, not reloaded
        }

        Assert.Null(FontCatalog.Resolve("System default"));
        Assert.Null(FontCatalog.Resolve("Definitely Not A Font"));
        Assert.Null(FontCatalog.Resolve(null));
    }

    /// <summary>Font-family choice persists to the profile and reselects on load; default maps to legacy chain.</summary>
    [Fact]
    public async Task FontFamily_RoundTripsThroughStorage()
    {
        var storage = new FakeStorage();
        var form = new QuickConnectViewModel(storage)
        {
            Host = "rig",
            Username = "u",
            FontFamily = "JetBrains Mono"
        };
        await form.SaveProfileCommand.ExecuteAsync(null);

        var saved = Assert.Single(storage.Profiles);
        Assert.Equal("JetBrains Mono", saved.FontFamily);

        var reopened = new QuickConnectViewModel(storage);
        reopened.SelectedProfile = saved;
        Assert.Equal("JetBrains Mono", reopened.FontFamily);

        reopened.FontFamily = "System default";
        await reopened.SaveProfileCommand.ExecuteAsync(null);
        var systemDefault = storage.Profiles.Single(p => p.Name == "u@rig");
        Assert.Equal("Cascadia Mono, Consolas, Monospace", systemDefault.FontFamily);
    }

    /// <summary>Legacy/unknown persisted families collapse to "System default".</summary>
    [Fact]
    public void LegacyFontFamily_MapsToSystemDefault()
    {
        var storage = new FakeStorage();
        var form = new QuickConnectViewModel(storage);
        form.SelectedProfile = new SessionProfile { FontFamily = "Courier New" };

        Assert.Equal("System default", form.FontFamily);
    }

    /// <summary>Bundled family names (kept in sync with FontCatalog.BundledFamilies).</summary>
    private static string[] BundledFontsFamilies()
        => ["Inconsolata", "JetBrains Mono", "Source Code Pro"];
}
