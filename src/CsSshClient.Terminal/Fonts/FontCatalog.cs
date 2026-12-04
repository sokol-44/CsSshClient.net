#nullable enable
using System.Collections.Concurrent;
using SkiaSharp;

namespace CsSshClient.Terminal.Fonts;

/// <summary>
/// 0.1.36: registry of bundled typefaces. The composition root registers a
/// stream factory per family; <see cref="Terminal.Controls.TerminalControl"/>
/// resolves the selected family through this catalog and keeps its own system
/// fallback chain when a registered stream cannot be parsed.
/// </summary>
public static class FontCatalog
{
    private static readonly ConcurrentDictionary<string, Func<Stream>> Factories = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Lazy<SKTypeface?>> Typefaces = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Families offered in the UI (order matches the combo box). 0.1.39: the
    /// "System default" entry is gone; every selectable face is bundled.
    /// </summary>
    public static IReadOnlyList<string> BundledFamilies { get; } =
        ["Inconsolata", "JetBrains Mono", "Source Code Pro", "Fixedsys Excelsior"];

    /// <summary>
    /// Registers a font family backed by a fresh stream on each resolve attempt.
    /// Re-registering a family clears its cached typeface.
    /// </summary>
    /// <param name="family">Family name (case-insensitive).</param>
    /// <param name="streamFactory">Creates a new font stream; ownership passes to SkiaSharp.</param>
    public static void Register(string family, Func<Stream> streamFactory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        ArgumentNullException.ThrowIfNull(streamFactory);

        Factories[family] = streamFactory;
        Typefaces.TryRemove(family, out _);
    }

    /// <summary>
    /// Resolves a registered family to a cached typeface, or null when unknown or
    /// the stream cannot be parsed. Cache uses Lazy so concurrent renders load it once.
    /// </summary>
    /// <param name="family">Family name; whitespace returns null.</param>
    /// <returns>Cached typeface, or null to let the caller use its fallback chain.</returns>
    public static SKTypeface? Resolve(string? family)
    {
        if (string.IsNullOrWhiteSpace(family)
            || !Factories.TryGetValue(family, out var factory))
        {
            return null;
        }

        var lazy = Typefaces.GetOrAdd(family, name =>
            new Lazy<SKTypeface?>(() =>
            {
                try
                {
                    // SKTypeface.FromStream takes ownership of the stream.
                    using var stream = factory();
                    return SKTypeface.FromStream(stream);
                }
                catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException)
                {
                    // A malformed/missing resource must not break the terminal;
                    // the caller's system fallback chain takes over.
                    return null;
                }
            }, LazyThreadSafetyMode.ExecutionAndPublication));
        return lazy.Value;
    }

    /// <summary>
    /// Clears registrations and cached typefaces. Used by tests to isolate cases;
    /// production calls this only during startup registration.
    /// </summary>
    public static void Clear()
    {
        Factories.Clear();
        Typefaces.Clear();
    }
}
