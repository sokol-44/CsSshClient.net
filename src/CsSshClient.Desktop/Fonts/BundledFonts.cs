using CsSshClient.Terminal.Fonts;

namespace CsSshClient.Desktop.Fonts;

/// <summary>
/// 0.1.36: registers the three bundled SIL OFL 1.1 fonts with the Terminal
/// layer's <see cref="FontCatalog"/>. Streams come from embedded resources so
/// no external font file is needed at runtime (bare Linux included).
/// </summary>
public static class BundledFonts
{
    private static readonly (string Family, string Resource)[] Entries =
    [
        ("Inconsolata", "Fonts.Inconsolata.ttf"),
        ("JetBrains Mono", "Fonts.JetBrainsMono-Regular.ttf"),
        ("Source Code Pro", "Fonts.SourceCodePro-Regular.ttf"),
        ("Fixedsys Excelsior", "Fonts.FSEX301.ttf"),
    ];

    /// <summary>Registers every bundled family exactly once at startup.</summary>
    public static void Register()
    {
        var assembly = typeof(BundledFonts).Assembly;
        foreach (var (family, resource) in Entries)
        {
            FontCatalog.Register(family, () =>
                assembly.GetManifestResourceStream(resource)
                ?? throw new FileNotFoundException($"Embedded font resource missing: {resource}"));
        }
    }
}
