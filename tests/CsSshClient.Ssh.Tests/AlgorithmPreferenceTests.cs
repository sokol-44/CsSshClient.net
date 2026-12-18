using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.33 T1: ordered KEX/MAC/host-key preferences — in-place reorder of
/// SSH.NET's supported-algorithm dictionaries, validation before mutation,
/// level-1 configuration diagnostic. Live negotiation is asserted by RigProbe.
/// </summary>
[Collection("SshDebugLog")]
public sealed class AlgorithmPreferenceTests
{
    /// <summary>Minimal ConnectionInfo for the reorder seam (no connect).</summary>
    private static ConnectionInfo Info()
        => new("localhost", 22, "u", new KeyboardInteractiveAuthenticationMethod("u"));

    /// <summary>Happy: all three dictionaries are reordered to the requested order.</summary>
    [Fact]
    public void Restriction_AppliesRequestedOrder()
    {
        var ci = Info();
        SshNetSession.ApplyAlgorithmPreferences(ci,
            ["ecdh-sha2-nistp256", "curve25519-sha256"],
            ["hmac-sha2-256", "hmac-sha1"],
            ["ssh-ed25519", "rsa-sha2-512"]);

        Assert.Equal(["ecdh-sha2-nistp256", "curve25519-sha256"], ci.KeyExchangeAlgorithms.Keys);
        Assert.Equal(["hmac-sha2-256", "hmac-sha1"], ci.HmacAlgorithms.Keys);
        Assert.Equal(["ssh-ed25519", "rsa-sha2-512"], ci.HostKeyAlgorithms.Keys);
    }

    /// <summary>Happy: empty lists leave the library default order untouched.</summary>
    [Fact]
    public void EmptyLists_KeepDefaultOrder()
    {
        var ci = Info();
        var kexBefore = ci.KeyExchangeAlgorithms.Keys.ToList();
        var macBefore = ci.HmacAlgorithms.Keys.ToList();
        var hostBefore = ci.HostKeyAlgorithms.Keys.ToList();

        SshNetSession.ApplyAlgorithmPreferences(ci, [], [], []);

        Assert.Equal(kexBefore, ci.KeyExchangeAlgorithms.Keys);
        Assert.Equal(macBefore, ci.HmacAlgorithms.Keys);
        Assert.Equal(hostBefore, ci.HostKeyAlgorithms.Keys);
    }

    /// <summary>Unhappy: unknown KEX name rejected with the supported set listed.</summary>
    [Fact]
    public void UnknownKex_Rejected()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            SshNetSession.ApplyAlgorithmPreferences(Info(), ["not-a-kex"], [], []));
        Assert.Contains("not-a-kex", ex.Message);
        Assert.Contains("key exchange", ex.Message);
        Assert.Contains("supported:", ex.Message);
    }

    /// <summary>Unhappy: unknown MAC name rejected with the supported set listed.</summary>
    [Fact]
    public void UnknownMac_Rejected()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            SshNetSession.ApplyAlgorithmPreferences(Info(), [], ["not-a-mac"], []));
        Assert.Contains("not-a-mac", ex.Message);
        Assert.Contains("MAC", ex.Message);
        Assert.Contains("supported:", ex.Message);
    }

    /// <summary>Unhappy: unknown host-key name rejected with the supported set listed.</summary>
    [Fact]
    public void UnknownHostKey_Rejected()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            SshNetSession.ApplyAlgorithmPreferences(Info(), [], [], ["not-a-hostkey"]));
        Assert.Contains("not-a-hostkey", ex.Message);
        Assert.Contains("host key", ex.Message);
        Assert.Contains("supported:", ex.Message);
    }

    /// <summary>Unhappy: a rejected late list must not partially reorder earlier lists.</summary>
    [Fact]
    public void UnknownHostKey_NoPartialMutation()
    {
        var ci = Info();
        var kexBefore = ci.KeyExchangeAlgorithms.Keys.ToList();
        var macBefore = ci.HmacAlgorithms.Keys.ToList();
        var hostBefore = ci.HostKeyAlgorithms.Keys.ToList();

        Assert.Throws<ArgumentException>(() => SshNetSession.ApplyAlgorithmPreferences(ci,
            ["ecdh-sha2-nistp256"], ["hmac-sha2-256"], ["not-a-hostkey"]));

        Assert.Equal(kexBefore, ci.KeyExchangeAlgorithms.Keys);
        Assert.Equal(macBefore, ci.HmacAlgorithms.Keys);
        Assert.Equal(hostBefore, ci.HostKeyAlgorithms.Keys);
    }

    /// <summary>Happy: ConnectAsync rejects an invalid preference before any TCP connect.</summary>
    [Fact]
    public async Task Connect_UnknownAlgorithm_FailsBeforeTcp()
    {
        await using var session = new SshNetSession();
        var profile = new SessionProfile
        {
            Host = "127.0.0.1",
            Port = 1,
            Username = "u",
            KexAlgorithms = ["not-a-kex"],
            IdentityAgent = "none"
        };
        await Assert.ThrowsAsync<ArgumentException>(() =>
            session.ConnectAsync(profile, 80, 24, TestContext.Current.CancellationToken));
    }

    /// <summary>Happy: configured preferences emit a level-1 diagnostic line.</summary>
    [Fact]
    public void Restriction_LogsPreference()
    {
        var lines = new List<string>();
        void Sink(int _, string m) { lock (lines) lines.Add(m); }
        DebugLog.AddSink(Sink);
        try
        {
            DebugLog.Level = DiagnosticLevel.Basic;
            SshNetSession.ApplyAlgorithmPreferences(Info(), ["curve25519-sha256"], ["hmac-sha2-256"], ["ssh-ed25519"]);
            Assert.Contains("algorithm preference: kex=[curve25519-sha256]", string.Join("\n", lines));
        }
        finally
        {
            DebugLog.RemoveSink(Sink);
            DebugLog.Reset();
        }
    }
}
