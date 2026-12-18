using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.3 T2: cipher preference (CLI -c / -o Ciphers=) — reorder of SSH.NET's
/// encryption dictionary, unknown-name rejection before TCP, persistence
/// round-trip. Offline: ApplyCipherPreference is the internal seam; live
/// negotiation is asserted by RigProbe cli-options.
/// </summary>
[Collection("SshDebugLog")]
public sealed class CipherPreferenceTests
{
    /// <summary>Minimal ConnectionInfo for the reorder seam (no connect).</summary>
    private static ConnectionInfo Info()
        => new("localhost", 22, "u", new KeyboardInteractiveAuthenticationMethod("u"));

    /// <summary>Happy: requested order replaces the dictionary order exactly.</summary>
    [Fact]
    public void Restriction_AppliesRequestedOrder()
    {
        var ci = Info();
        SshNetSession.ApplyCipherPreference(ci, ["aes128-ctr", "aes256-ctr"]);
        Assert.Equal(["aes128-ctr", "aes256-ctr"], ci.Encryptions.Keys);
    }

    /// <summary>Happy: empty list leaves the library default order untouched.</summary>
    [Fact]
    public void EmptyList_KeepsDefaultOrder()
    {
        var ci = Info();
        var before = ci.Encryptions.Keys.ToList();
        SshNetSession.ApplyCipherPreference(ci, []);
        Assert.Equal(before, ci.Encryptions.Keys);
    }

    /// <summary>Unhappy: unknown cipher name rejected with the supported set listed.</summary>
    [Fact]
    public void UnknownCipher_Rejected()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            SshNetSession.ApplyCipherPreference(Info(), ["aes128-ctr", "rot13-cbc"]));
        Assert.Contains("rot13-cbc", ex.Message);
        Assert.Contains("supported:", ex.Message);
    }

    /// <summary>Unhappy: a rejected list must not partially mutate the dictionary.</summary>
    [Fact]
    public void UnknownCipher_NoPartialMutation()
    {
        var ci = Info();
        var before = ci.Encryptions.Keys.ToList();
        Assert.Throws<ArgumentException>(() =>
            SshNetSession.ApplyCipherPreference(ci, ["aes128-ctr", "bogus"]));
        Assert.Equal(before, ci.Encryptions.Keys); // validation precedes Clear()
    }

    /// <summary>Happy: full profile path — ConnectAsync rejects unknown cipher before TCP.</summary>
    [Fact]
    public async Task Connect_UnknownCipher_FailsBeforeTcp()
    {
        await using var session = new SshNetSession();
        var profile = new SessionProfile
        {
            Host = "127.0.0.1",
            Port = 1,
            Username = "u",
            Ciphers = ["not-a-cipher"],
            IdentityAgent = "none"
        };
        // ArgumentException from BuildConnectionInfo — not a socket failure.
        await Assert.ThrowsAsync<ArgumentException>(() => session.ConnectAsync(profile, 80, 24, TestContext.Current.CancellationToken));
    }

    /// <summary>Happy: preference emits a level-1 diagnostic line (host:port context).</summary>
    [Fact]
    public void Restriction_LogsPreference()
    {
        var lines = new List<string>();
        void Sink(int _, string m) { lock (lines) lines.Add(m); }
        DebugLog.AddSink(Sink);
        try
        {
            DebugLog.Level = DiagnosticLevel.Basic;
            SshNetSession.ApplyCipherPreference(Info(), ["aes128-ctr"]);
            Assert.Contains("cipher preference: aes128-ctr", string.Join("\n", lines));
        }
        finally
        {
            DebugLog.RemoveSink(Sink);
            DebugLog.Reset();
        }
    }

    /// <summary>Happy: Ciphers round-trips through JSON storage; legacy files (no field) load with default.</summary>
    [Fact]
    public async Task Persistence_RoundTrip_AndLegacyDefault()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lsc-cipher-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var storage = new JsonSessionStorage(dir);
            var profile = new SessionProfile { Host = "h", Ciphers = ["aes256-ctr"] };
            await storage.SaveProfilesAsync([profile], TestContext.Current.CancellationToken);
            var loaded = Assert.Single(await storage.LoadProfilesAsync(TestContext.Current.CancellationToken));
            Assert.Equal(["aes256-ctr"], loaded.Ciphers);

            // Legacy sessions.json without the Ciphers field still loads (0.1.1 compat).
            await File.WriteAllTextAsync(Path.Combine(dir, "sessions.json"),
                """[{"Host":"legacy","Port":22,"Username":"u"}]""", TestContext.Current.CancellationToken);
            var legacy = Assert.Single(await storage.LoadProfilesAsync(TestContext.Current.CancellationToken));
            Assert.Empty(legacy.Ciphers);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); }
            catch (IOException)
            { // Best-effort temp cleanup.
            }
        }
    }
}
