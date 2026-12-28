using System.Text;
using SkiaSharp;
using XtermSharp.Net.Fonts.Universal;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// 0.2.16: font selection helpers for Quick Connect. Provides the universal
/// default entry, installed-system font enumeration, missing-font validation,
/// and universal font-pack metadata tooltip. No font files are copied/stored.
/// </summary>
internal static class TerminalFontService
{
    /// <summary>Display/stored value for the bundled universal XtermSharp font pack.</summary>
    internal const string UniversalFontName = "Universal (based on DejaVu/Noto)";

    /// <summary>Provider seam for tests; defaults to Skia system font enumeration.</summary>
    internal static Func<IReadOnlyList<string>> SystemFontsProvider { get; set; } = GetSystemFonts;

    /// <summary>Returns selectable font names: universal first, then installed system fonts.</summary>
    internal static IReadOnlyList<string> GetAvailableFonts()
    {
        var names = new List<string> { UniversalFontName };
        IEnumerable<string> system;
        try
        {
            system = SystemFontsProvider() ?? [];
        }
        catch
        {
            system = [];
        }

        names.AddRange(system
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(n => !string.Equals(n, UniversalFontName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
        return names;
    }

    /// <summary>True when the value is the universal pack entry.</summary>
    internal static bool IsUniversal(string? value)
        => string.Equals(value, UniversalFontName, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the selected value can be resolved (universal or installed system font).</summary>
    internal static bool IsAvailable(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || IsUniversal(value))
        {
            return true;
        }

        return GetInstalledSystemFontSet().Contains(value);
    }

    /// <summary>Status glyph shown near font name: (i) universal, (!) missing, empty otherwise.</summary>
    internal static string GetStatusGlyph(string? value)
    {
        if (IsUniversal(value) || string.IsNullOrWhiteSpace(value))
        {
            return "ⓘ";
        }

        return IsAvailable(value) ? string.Empty : "⚠";
    }

    /// <summary>True when a status glyph should be shown.</summary>
    internal static bool IsStatusVisible(string? value)
        => !string.IsNullOrEmpty(GetStatusGlyph(value));

    /// <summary>Tooltip for the font status/icon.</summary>
    internal static string GetStatusToolTip(string? value)
    {
        if (IsUniversal(value) || string.IsNullOrWhiteSpace(value))
        {
            return BuildUniversalTooltip();
        }

        if (IsAvailable(value))
        {
            return $"System font: {value}";
        }

        return $"Font '{value}' was not found on this system. Select another font to connect.";
    }

    /// <summary>
    /// Maps a stored/selected font value to the family name passed to XtermSharp.
    /// Universal maps to empty string so XtermSharp selects the universal pack.
    /// System fonts pass through unchanged.
    /// </summary>
    internal static string ToTerminalFontFamily(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || IsUniversal(value))
        {
            return string.Empty;
        }

        return value;
    }

    /// <summary>Normalizes persisted value for form display; preserves missing names (no silent remap).</summary>
    internal static string NormalizeStoredValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return UniversalFontName;
        }

        if (IsUniversal(value))
        {
            return UniversalFontName;
        }

        // Keep the stored name (legacy or system) so missing fonts are visible and can be replaced.
        return value.Trim();
    }

    /// <summary>Returns missing-font validation message, or null when font is usable.</summary>
    internal static string? Validate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || IsUniversal(value))
        {
            return null;
        }

        if (!IsAvailable(value))
        {
            return $"Font '{value}' is not installed on this system. Select an available font.";
        }

        return null;
    }

    /// <summary>Builds extended universal font metadata tooltip from XtermSharp.Net.Fonts.Universal.</summary>
    internal static string BuildUniversalTooltip()
    {
        try
        {
            var info = LibraryInfo.Get();
            var sb = new StringBuilder();
            sb.AppendLine("Universal (based on DejaVu/Noto)");
            sb.AppendLine("Default embedded XtermSharp universal font pack (no local font files).");
            sb.AppendLine($"Package: {info.PackageId} {info.Version} ({info.License})");
            sb.AppendLine($"Source: {info.RepositoryUrl}");
            sb.AppendLine();
            sb.AppendLine("Font packs:");
            foreach (var pack in info.Fonts.Packs)
            {
                sb.AppendLine($"- {pack.Name} ({pack.Status}, primary={pack.Primary.ToString().ToLowerInvariant()}, lazy={pack.Lazy.ToString().ToLowerInvariant()})");
                foreach (var font in pack.Fonts)
                {
                    sb.AppendLine($"  • {font.Family} — {font.Version}");
                    sb.AppendLine($"    License: {font.License} ({font.LicenseFile})");
                    sb.AppendLine($"    Source: {font.Source}");
                    if (font.Modified)
                    {
                        sb.AppendLine($"    Modified: yes. {font.RfnSafeNote}");
                    }
                    else
                    {
                        sb.AppendLine("    Modified: no (unmodified upstream).");
                    }
                }
            }

            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            return "Universal (based on DejaVu/Noto)\nDefault embedded XtermSharp universal font pack.\n" +
                   $"(Metadata unavailable: {ex.Message})";
        }
    }

    /// <summary>
    /// Gets available system font family names.
    /// </summary>
    /// <returns>Sorted list of system font family names.</returns>
    private static IReadOnlyList<string> GetSystemFonts()
    {
        return SKFontManager.Default.FontFamilies?.ToArray() ?? [];
    }

    /// <summary>
    /// Gets installed system font family names as a case-insensitive set.
    /// </summary>
    /// <returns>Installed font family names.</returns>
    private static HashSet<string> GetInstalledSystemFontSet()
    {
        IEnumerable<string> names;
        try
        {
            names = SystemFontsProvider() ?? [];
        }
        catch
        {
            names = [];
        }

        return new HashSet<string>(names.Where(n => !string.IsNullOrWhiteSpace(n)), StringComparer.OrdinalIgnoreCase);
    }
}
