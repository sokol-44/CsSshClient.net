using Avalonia.Headless.XUnit;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.Services;
using CsSshClient.Desktop.ViewModels;
using XtermSharp.Net.Avalonia.Fonts;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.2.16: font selection/validation and XtermSharp universal font metadata.
/// </summary>
public sealed class BundledFontsTests
{
    /// <summary>Legacy XtermSharp FontCatalog API remains available (compat shim).</summary>
    [AvaloniaFact]
    public void BundledFamilies_ResolveAndCache()
    {
        FontCatalog.RegisterBundledFonts();

        foreach (var family in FontCatalog.BundledFamilies)
        {
            var first = FontCatalog.Resolve(family);
            Assert.Null(first); // 0.2.19 compat shim returns null; rendering uses ResolveConfiguration
        }

        Assert.Null(FontCatalog.Resolve("System default"));
        Assert.Null(FontCatalog.Resolve("Definitely Not A Font"));
        Assert.Null(FontCatalog.Resolve(null));
    }

    /// <summary>Selected installed system font persists and reselects on load (no local font storage).</summary>
    [Fact]
    public async Task FontFamily_RoundTripsThroughStorage()
    {
        var original = TerminalFontService.SystemFontsProvider;
        TerminalFontService.SystemFontsProvider = () => ["JetBrains Mono", "Consolas"];
        try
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
            Assert.Empty(reopened.FontStatusGlyph);
        }
        finally
        {
            TerminalFontService.SystemFontsProvider = original;
        }
    }

    /// <summary>0.2.16: new profiles/forms default to Universal (DejaVu/Noto) pack.</summary>
    [Fact]
    public async Task NewProfile_DefaultsToUniversal()
    {
        Assert.Equal("Inconsolata", new SessionProfile().FontFamily);

        var original = TerminalFontService.SystemFontsProvider;
        TerminalFontService.SystemFontsProvider = () => ["Consolas"];
        try
        {
            var storage = new FakeStorage();
            var form = new QuickConnectViewModel(storage) { Host = "rig", Username = "u" };
            Assert.Equal(TerminalFontService.UniversalFontName, form.FontFamily);
            Assert.Equal("ⓘ", form.FontStatusGlyph);
            await form.SaveProfileCommand.ExecuteAsync(null);
            Assert.Equal(TerminalFontService.UniversalFontName, Assert.Single(storage.Profiles).FontFamily);
        }
        finally
        {
            TerminalFontService.SystemFontsProvider = original;
        }
    }

    /// <summary>0.2.16: missing legacy font is kept visible, shows (!) and blocks connect/save (no silent remap).</summary>
    [Fact]
    public async Task MissingLegacyFont_IsMarkedMissing_AndBlocksConnectAndSave()
    {
        var original = TerminalFontService.SystemFontsProvider;
        TerminalFontService.SystemFontsProvider = () => ["Consolas"]; // no legacy fonts installed
        try
        {
            var storage = new FakeStorage();
            var form = new QuickConnectViewModel(storage);

            form.SelectedProfile = new SessionProfile { FontFamily = "Courier New" };
            Assert.Equal("Courier New", form.FontFamily);
            Assert.Equal("⚠", form.FontStatusGlyph);
            Assert.Contains("not found", form.FontStatusToolTip, StringComparison.OrdinalIgnoreCase);

            SessionProfile? requested = null;
            form.ConnectRequested += p => requested = p;
            form.Host = "rig";
            form.Username = "u";
            form.Port = 22;
            form.FontSize = 14;
            await form.ConnectCommand.ExecuteAsync(null);
            Assert.Null(requested);
            Assert.Contains("not installed", form.ErrorMessage ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            await form.SaveProfileCommand.ExecuteAsync(null);
            Assert.Empty(storage.Profiles);
        }
        finally
        {
            TerminalFontService.SystemFontsProvider = original;
        }
    }

    /// <summary>0.2.16: universal tooltip exposes bundled font source/license metadata.</summary>
    [Fact]
    public void UniversalFont_TooltipContainsMetadata()
    {
        var tooltip = TerminalFontService.BuildUniversalTooltip();
        Assert.Contains("DejaVu", tooltip, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Noto", tooltip, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("License", tooltip, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Source", tooltip, StringComparison.OrdinalIgnoreCase);
    }
}
