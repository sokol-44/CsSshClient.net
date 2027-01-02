using CsSshClient.Core.Models;
using CsSshClient.Core.Services;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// TOFU decision-matrix tests for <see cref="KnownHostsVerifier"/>
/// (docs/prompt/0.1.0/06 §2.A.2). Uses the real <see cref="JsonSessionStorage"/> against an
/// isolated temp directory — no mocks, no live SSH server; the string-based
/// VerifyAsync overload is the transport-agnostic test seam.
/// </summary>
public sealed class KnownHostsVerifierTests : IDisposable
{
    private const string Fingerprint = "SHA256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private const string OtherFingerprint = "SHA256:BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

    private readonly string _directory;
    private readonly JsonSessionStorage _storage;
    private readonly KnownHostsVerifier _verifier;

    // xUnit v3 analyzer (xUnit1051): pass the test's cancellation token to all
    // token-accepting APIs so a cancelled test run stops promptly.
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Creates isolated storage per test so runs cannot interfere.</summary>
    public KnownHostsVerifierTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "CsSshClient-tests", Guid.NewGuid().ToString("N"));
        _storage = new JsonSessionStorage(_directory);
        _verifier = new KnownHostsVerifier(_storage);
    }

    /// <summary>Test 1 (TOFU New Host): unknown host prompts; AcceptAndSave persists the fingerprint.</summary>
    [Fact]
    public async Task UnknownHost_AcceptAndSave_PromptsAndPersists()
    {
        HostKeyVerificationRequest? seen = null;

        var trusted = await _verifier.VerifyAsync("new.example", 22, "ssh-ed25519", Fingerprint,
            request =>
            {
                seen = request;
                return Task.FromResult(HostKeyDecision.AcceptAndSave);
            });

        Assert.True(trusted);
        Assert.NotNull(seen);
        Assert.False(seen!.IsKeyMismatch);          // first contact, not a MITM warning
        Assert.Null(seen.PreviousFingerprint);

        // Persistence went through ISessionStorage to known_hosts.json.
        var stored = await _storage.LoadKnownHostsAsync(Ct);
        var entry = Assert.Single(stored);
        Assert.Equal("new.example", entry.Host);
        Assert.Equal(Fingerprint, entry.Sha256Fingerprint);
    }

    /// <summary>Test 2 (Known Matching Host): stored fingerprint trusts silently, no prompt.</summary>
    [Fact]
    public async Task KnownMatchingHost_TrustsSilently_WithoutPrompt()
    {
        await _storage.SaveKnownHostAsync(
            new HostFingerprint("known.example", 22, "ssh-ed25519", Fingerprint, DateTimeOffset.UtcNow), Ct);

        var prompted = false;
        var trusted = await _verifier.VerifyAsync("known.example", 22, "ssh-ed25519", Fingerprint,
            _ =>
            {
                prompted = true;
                return Task.FromResult(HostKeyDecision.Reject);
            });

        Assert.True(trusted);
        Assert.False(prompted);
    }

    /// <summary>
    /// Test 3 (Host Key Mismatch / MITM): a changed key raises a mismatch warning
    /// request and rejection aborts the connection; nothing is persisted.
    /// </summary>
    [Fact]
    public async Task MismatchedHostKey_Reject_AbortsAndWarns()
    {
        await _storage.SaveKnownHostAsync(
            new HostFingerprint("mitm.example", 22, "ssh-ed25519", Fingerprint, DateTimeOffset.UtcNow), Ct);

        HostKeyVerificationRequest? seen = null;
        var trusted = await _verifier.VerifyAsync("mitm.example", 22, "ssh-ed25519", OtherFingerprint,
            request =>
            {
                seen = request;
                return Task.FromResult(HostKeyDecision.Reject);
            });

        Assert.False(trusted);
        Assert.NotNull(seen);
        Assert.True(seen!.IsKeyMismatch);                    // security warning, not routine TOFU
        Assert.Equal(Fingerprint, seen.PreviousFingerprint); // UI shows old vs new

        // Rejection must not overwrite the stored trust anchor.
        var stored = await _storage.LoadKnownHostsAsync(Ct);
        Assert.Equal(Fingerprint, Assert.Single(stored).Sha256Fingerprint);
    }

    /// <summary>AcceptOnce trusts the connection but deliberately persists nothing.</summary>
    [Fact]
    public async Task UnknownHost_AcceptOnce_DoesNotPersist()
    {
        var trusted = await _verifier.VerifyAsync("once.example", 22, "ssh-ed25519", Fingerprint,
            _ => Task.FromResult(HostKeyDecision.AcceptOnce));

        Assert.True(trusted);
        Assert.Empty(await _storage.LoadKnownHostsAsync(Ct));
    }

    /// <summary>Fail-closed: with no UI callback, unknown hosts must be rejected.</summary>
    [Fact]
    public async Task UnknownHost_NoCallback_FailsClosed()
    {
        var trusted = await _verifier.VerifyAsync("nocallback.example", 22, "ssh-ed25519", Fingerprint, null);

        Assert.False(trusted);
        Assert.Empty(await _storage.LoadKnownHostsAsync(Ct));
    }

    /// <summary>DNS names are case-insensitive; the port is part of the identity.</summary>
    [Fact]
    public async Task HostLookup_IsCaseInsensitive_AndPortScoped()
    {
        await _storage.SaveKnownHostAsync(
            new HostFingerprint("Case.Example", 22, "ssh-ed25519", Fingerprint, DateTimeOffset.UtcNow), Ct);

        // Same host, different casing: silent trust.
        Assert.True(await _verifier.VerifyAsync("case.example", 22, "ssh-ed25519", Fingerprint, null));

        // Same host, different port: unknown endpoint, fail closed without a callback.
        Assert.False(await _verifier.VerifyAsync("case.example", 2222, "ssh-ed25519", Fingerprint, null));
    }

    /// <summary>AcceptAndSave on a mismatch replaces the old fingerprint (upsert).</summary>
    [Fact]
    public async Task MismatchedHostKey_AcceptAndSave_UpsertsFingerprint()
    {
        await _storage.SaveKnownHostAsync(
            new HostFingerprint("rotate.example", 22, "ssh-ed25519", Fingerprint, DateTimeOffset.UtcNow), Ct);

        var trusted = await _verifier.VerifyAsync("rotate.example", 22, "ssh-ed25519", OtherFingerprint,
            _ => Task.FromResult(HostKeyDecision.AcceptAndSave));

        Assert.True(trusted);
        var entry = Assert.Single(await _storage.LoadKnownHostsAsync(Ct));
        Assert.Equal(OtherFingerprint, entry.Sha256Fingerprint);

        // The in-memory cache must reflect the rotation: next check is silent.
        Assert.True(await _verifier.VerifyAsync("rotate.example", 22, "ssh-ed25519", OtherFingerprint, null));
    }

    /// <summary>Fingerprint format matches OpenSSH: SHA256: prefix, unpadded base64.</summary>
    [Fact]
    public void ComputeFingerprint_MatchesOpenSshFormat()
    {
        var key = new byte[] { 1, 2, 3, 4, 5 };
        var expected = "SHA256:" + Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(key)).TrimEnd('=');

        Assert.Equal(expected, KnownHostsVerifier.ComputeFingerprint(key));
        Assert.DoesNotContain("=", KnownHostsVerifier.ComputeFingerprint(key));
    }

    /// <summary>
    /// 0.1.1 T3 unhappy: storage failure during AcceptAndSave must surface the
    /// error, never silently trust (fail closed on persistence errors).
    /// </summary>
    [Fact]
    public async Task AcceptAndSave_StorageFailure_PropagatesNotSilentTrust()
    {
        // A file where the storage directory should be makes CreateDirectory throw.
        var blockerDir = Path.Combine(Path.GetTempPath(), "tofu-block-" + Guid.NewGuid().ToString("N"));
        await File.WriteAllTextAsync(blockerDir, "not a directory", Ct);
        try
        {
            using var storage = new JsonSessionStorage(blockerDir);
            var verifier = new KnownHostsVerifier(storage);
            await Assert.ThrowsAnyAsync<IOException>(() => verifier.VerifyAsync(
                "blocked.example", 22, "ssh-ed25519", Fingerprint,
                _ => Task.FromResult(HostKeyDecision.AcceptAndSave)));
        }
        finally
        {
            File.Delete(blockerDir);
        }
    }

    /// <summary>0.1.1 T3 unhappy: corrupt known_hosts.json fails closed (throws), never trusts blindly.</summary>
    [Fact]
    public async Task CorruptKnownHostsFile_FailsClosed()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(Path.Combine(_directory, "known_hosts.json"), "{corrupt!", Ct);
        await Assert.ThrowsAnyAsync<System.Text.Json.JsonException>(() => _verifier.VerifyAsync(
            "any.example", 22, "ssh-ed25519", Fingerprint,
            _ => Task.FromResult(HostKeyDecision.AcceptAndSave)));
    }

    /// <summary>0.1.1 T3 unhappy: mismatch with no UI callback fails closed without touching storage.</summary>
    [Fact]
    public async Task MismatchedKey_NoCallback_FailsClosed_NoOverwrite()
    {
        await _storage.SaveKnownHostAsync(
            new HostFingerprint("guard.example", 22, "ssh-ed25519", Fingerprint, DateTimeOffset.UtcNow), Ct);

        Assert.False(await _verifier.VerifyAsync("guard.example", 22, "ssh-ed25519", OtherFingerprint, null));

        // The original anchor must be untouched (no silent overwrite).
        var entry = Assert.Single(await _storage.LoadKnownHostsAsync(Ct));
        Assert.Equal(Fingerprint, entry.Sha256Fingerprint);
    }

    /// <summary>Removes the isolated storage directory after each test.</summary>
    public void Dispose()
    {
        _storage.Dispose();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup: a locked temp dir is harmless and must not fail the test.
        }
    }
}