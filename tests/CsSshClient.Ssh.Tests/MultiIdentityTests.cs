using CsSshClient.Core.Models;
using CsSshClient.Core.Services;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.33 T2: repeated <c>-i</c> maps to the ordered
/// <see cref="SessionProfile.IdentityFiles"/> surface. Key loading happens in
/// <c>BuildConnectionInfo</c> before any TCP connect, so these tests are offline.
/// </summary>
[Collection("SshDebugLog")]
public sealed class MultiIdentityTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "lsc-ident-" + Guid.NewGuid().ToString("N"));

    /// <summary>Best-effort temp cleanup; a locked directory must not fail the run.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException)
        { // Swallowed intentionally: stale temp dir is harmless.
        }
    }

    /// <summary>Copies the committed PuTTY test key under a distinct name.</summary>
    private string CopyKey(string name)
    {
        Directory.CreateDirectory(_dir);
        var target = Path.Combine(_dir, name);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "TestVectors", "ed25519-v3-unencrypted.ppk"), target);
        return target;
    }

    /// <summary>Happy: every configured identity is offered in the configured order.</summary>
    [Fact]
    public void RepeatedIdentities_OfferedInOrder()
    {
        var k1 = CopyKey("k1.ppk");
        var k2 = CopyKey("k2.ppk");
        var lines = new List<string>();
        void Sink(int _, string m) { lock (lines) lines.Add(m); }
        DebugLog.AddSink(Sink);
        try
        {
            DebugLog.Level = DiagnosticLevel.Basic;
            var session = new SshNetSession(); // no connect: BuildConnectionInfo is synchronous
            var profile = new SessionProfile
            {
                Host = "h",
                Port = 22,
                Username = "u",
                IdentityAgent = "none",
                IdentitiesOnly = true,
                IdentityFiles = [k1, k2]
            };
            _ = session.BuildConnectionInfo(profile);

            var offers = lines.Where(l => l.Contains("offering identity file", StringComparison.Ordinal)).ToList();
            Assert.Equal(2, offers.Count);
            Assert.Contains(k1, offers[0], StringComparison.Ordinal);
            Assert.Contains(k2, offers[1], StringComparison.Ordinal);
        }
        finally
        {
            DebugLog.RemoveSink(Sink);
            DebugLog.Reset();
        }
    }

    /// <summary>Happy: legacy single-key profiles still offer one identity via the fallback.</summary>
    [Fact]
    public void LegacySingleKey_StillOffered()
    {
        var key = CopyKey("legacy.ppk");
        var lines = new List<string>();
        void Sink(int _, string m) { lock (lines) lines.Add(m); }
        DebugLog.AddSink(Sink);
        try
        {
            DebugLog.Level = DiagnosticLevel.Basic;
            var session = new SshNetSession();
            var profile = new SessionProfile
            {
                Host = "h",
                Port = 22,
                Username = "u",
                IdentityAgent = "none",
                PrivateKeyPath = key
            };
            _ = session.BuildConnectionInfo(profile);

            var offers = lines.Where(l => l.Contains("offering identity file", StringComparison.Ordinal)).ToList();
            Assert.Single(offers);
            Assert.Contains(key, offers[0], StringComparison.Ordinal);
        }
        finally
        {
            DebugLog.RemoveSink(Sink);
            DebugLog.Reset();
        }
    }

    /// <summary>Unhappy: a missing identity path fails during connection setup, before TCP.</summary>
    [Fact]
    public void MissingIdentity_FailsBeforeTcp()
    {
        var session = new SshNetSession();
        var profile = new SessionProfile
        {
            Host = "127.0.0.1",
            Port = 1,
            Username = "u",
            IdentityAgent = "none",
            IdentityFiles = [Path.Combine(_dir, "does-not-exist.ppk")]
        };
        Assert.ThrowsAny<Exception>(() => session.BuildConnectionInfo(profile));
    }
}
