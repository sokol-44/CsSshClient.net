using CsSshClient.Core.Models;
using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.35 T1: transfer settings are non-secret profile metadata (finite
/// defaults, JSON round-trip, legacy-file compatibility, no credential fields).
/// </summary>
public sealed class FileTransferContractTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "lsc-transfer-" + Guid.NewGuid().ToString("N"));

    /// <summary>Best-effort temp cleanup; a locked directory must not fail the suite.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException)
        { // Swallowed intentionally: a stale temp dir is harmless.
        }
    }

    /// <summary>Finite defaults keep a stalled transfer from hanging the UI.</summary>
    [Fact]
    public void Defaults_AreFiniteAndBounded()
    {
        var profile = new SessionProfile();
        Assert.Equal(30, profile.TransferTimeoutSeconds);
        Assert.Equal(32768, profile.TransferBufferSize);
    }

    /// <summary>Happy: both settings survive a save/load cycle.</summary>
    [Fact]
    public async Task RoundTrip_PreservesTransferSettings()
    {
        using var storage = new JsonSessionStorage(_dir);
        var profile = new SessionProfile
        {
            Host = "h",
            TransferTimeoutSeconds = 90,
            TransferBufferSize = 65536
        };

        await storage.SaveProfilesAsync([profile], TestContext.Current.CancellationToken);
        var loaded = Assert.Single(await storage.LoadProfilesAsync(TestContext.Current.CancellationToken));

        Assert.Equal(90, loaded.TransferTimeoutSeconds);
        Assert.Equal(65536, loaded.TransferBufferSize);
    }

    /// <summary>Legacy file without the new fields loads with the safe defaults.</summary>
    [Fact]
    public async Task LegacyFile_LoadsDefaults()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(Path.Combine(_dir, "sessions.json"),
            """[{"Host":"legacy","Port":22,"Username":"u"}]""", TestContext.Current.CancellationToken);
        using var storage = new JsonSessionStorage(_dir);

        var loaded = Assert.Single(await storage.LoadProfilesAsync(TestContext.Current.CancellationToken));
        Assert.Equal(30, loaded.TransferTimeoutSeconds);
        Assert.Equal(32768, loaded.TransferBufferSize);
    }

    /// <summary>Secret audit: no credential value or field name reaches sessions.json.</summary>
    [Fact]
    public async Task SavedJson_ContainsNoSecrets()
    {
        using var storage = new JsonSessionStorage(_dir);
        await storage.SaveProfilesAsync(
            [new SessionProfile { Host = "h", Username = "u", TransferTimeoutSeconds = 5 }],
            TestContext.Current.CancellationToken);

        var json = await File.ReadAllTextAsync(Path.Combine(_dir, "sessions.json"), TestContext.Current.CancellationToken);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passphrase", json, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>RemoteFileEntry is an immutable value snapshot (record equality).</summary>
    [Fact]
    public void RemoteFileEntry_ValueEquality()
    {
        var when = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var a = new RemoteFileEntry("f", "/home/u/f", false, 42, when);
        var b = new RemoteFileEntry("f", "/home/u/f", false, 42, when);
        Assert.Equal(a, b);
        Assert.NotEqual(a, a with { Length = 43 });
    }
}
