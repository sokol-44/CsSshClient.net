using CsSshClient.Core.Models;
using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.33 T1: algorithm preference lists are non-secret profile metadata and
/// must round-trip through <see cref="JsonSessionStorage"/>; legacy files with
/// no such fields load with empty lists (library defaults).
/// </summary>
public sealed class AlgorithmPreferenceStorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "lsc-alg-" + Guid.NewGuid().ToString("N"));

    /// <summary>Best-effort temp cleanup; a locked directory must not fail the suite.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException)
        { // Swallowed intentionally: stale temp dir is harmless.
        }
    }

    /// <summary>Happy: all three preference lists survive a save/load cycle.</summary>
    [Fact]
    public async Task RoundTrip_PreservesAllPreferenceLists()
    {
        using var storage = new JsonSessionStorage(_dir);
        var profile = new SessionProfile
        {
            Host = "h",
            KexAlgorithms = ["curve25519-sha256"],
            MACs = ["hmac-sha2-256"],
            HostKeyAlgorithms = ["ssh-ed25519"]
        };

        await storage.SaveProfilesAsync([profile], TestContext.Current.CancellationToken);
        var loaded = Assert.Single(await storage.LoadProfilesAsync(TestContext.Current.CancellationToken));

        Assert.Equal(["curve25519-sha256"], loaded.KexAlgorithms);
        Assert.Equal(["hmac-sha2-256"], loaded.MACs);
        Assert.Equal(["ssh-ed25519"], loaded.HostKeyAlgorithms);
    }

    /// <summary>Legacy file without the new fields deserializes to empty lists (defaults).</summary>
    [Fact]
    public async Task LegacyFile_LoadsEmptyPreferenceLists()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(Path.Combine(_dir, "sessions.json"),
            """[{"Host":"legacy","Port":22,"Username":"u"}]""", TestContext.Current.CancellationToken);
        using var storage = new JsonSessionStorage(_dir);

        var loaded = Assert.Single(await storage.LoadProfilesAsync(TestContext.Current.CancellationToken));
        Assert.Empty(loaded.KexAlgorithms);
        Assert.Empty(loaded.MACs);
        Assert.Empty(loaded.HostKeyAlgorithms);
    }
}
