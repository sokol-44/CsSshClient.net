using LightSshClient.Core.Models;
using LightSshClient.Core.Services;

namespace LightSshClient.Core.Tests;

/// <summary>
/// 0.1.7 T5: OSC 52 gate flags on SessionProfile — secure defaults (write deny,
/// read allow), JSON round-trip, legacy-file compatibility (missing fields load
/// with defaults, never opt-in by accident).
/// </summary>
public sealed class Osc52ProfileFlagTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "coretests-osc52-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes the isolated storage directory after each test.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { // Best-effort cleanup; a locked temp dir must not fail the test run.
        }
    }

    /// <summary>Test-run cancellation token (xUnit1051).</summary>
    private static CancellationToken CT => TestContext.Current.CancellationToken;

    /// <summary>Defaults: write denied, read allowed (PuTTY-style security gate).</summary>
    [Fact]
    public void Defaults_WriteDeny_ReadAllow()
    {
        var profile = new SessionProfile();
        Assert.False(profile.AllowOsc52Write);
        Assert.True(profile.AllowOsc52Read);
    }

    /// <summary>Flags round-trip through JSON storage; legacy files load with secure defaults.</summary>
    [Fact]
    public async Task Persistence_RoundTrip_AndLegacyDefault()
    {
        using var storage = new JsonSessionStorage(_dir);
        var profile = new SessionProfile { Host = "h", AllowOsc52Write = true, AllowOsc52Read = false };
        await storage.SaveProfilesAsync([profile], CT);
        var loaded = Assert.Single(await storage.LoadProfilesAsync(CT));
        Assert.True(loaded.AllowOsc52Write);
        Assert.False(loaded.AllowOsc52Read);

        // Legacy sessions.json without the fields: write must stay DENIED.
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(Path.Combine(_dir, "sessions.json"),
            """[{"Host":"legacy","Port":22,"Username":"u"}]""", CT);
        var legacy = Assert.Single(await storage.LoadProfilesAsync(CT));
        Assert.False(legacy.AllowOsc52Write);
        Assert.True(legacy.AllowOsc52Read);
    }
}