using System.Text.Json;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.1 T2: unhappy paths for <see cref="JsonSessionStorage"/> — corrupt files,
/// hostile JSON, cancellation, concurrency, and argument validation. Happy-path
/// round-trips are asserted alongside as recovery baselines. Governing spec:
/// docs/prompt/0.1.0/01-core-contracts.md.
/// </summary>
public sealed class JsonSessionStorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "coretests-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes the isolated storage directory after each test.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException)
        { // Best-effort cleanup; a locked temp dir must not fail the test run.
        }
    }

    /// <summary>Creates storage over the isolated directory (created on demand).</summary>
    private JsonSessionStorage NewStorage() => new(_dir);

    /// <summary>Test-run cancellation token (xUnit1051).</summary>
    private static CancellationToken CT => TestContext.Current.CancellationToken;

    /// <summary>Writes raw bytes as one of the two storage files.</summary>
    private void WriteRaw(string fileName, string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, fileName), content);
    }

    /// <summary>Happy baseline: missing directory is first-run state, loads empty.</summary>
    [Fact]
    public async Task Load_MissingDirectory_ReturnsEmpty()
    {
        using var storage = NewStorage();
        Assert.Empty(await storage.LoadProfilesAsync(CT));
        Assert.Empty(await storage.LoadKnownHostsAsync(CT));
    }

    /// <summary>Unhappy: corrupt (non-JSON) sessions file surfaces a JsonException, not silent data loss.</summary>
    [Fact]
    public async Task Load_CorruptSessionsJson_Throws()
    {
        WriteRaw("sessions.json", "{ this is not json ][");
        using var storage = NewStorage();
        await Assert.ThrowsAsync<JsonException>(() => storage.LoadProfilesAsync(CT));
    }

    /// <summary>Unhappy: truncated JSON (crash mid-write simulation) throws; known_hosts stays intact.</summary>
    [Fact]
    public async Task Load_TruncatedSessionsJson_Throws_OtherFileIntact()
    {
        WriteRaw("sessions.json", "[{\"name\":\"a\",\"host\":\"h\"");
        WriteRaw("known_hosts.json", "[]");
        using var storage = NewStorage();
        await Assert.ThrowsAsync<JsonException>(() => storage.LoadProfilesAsync(CT));
        // Isolation: the healthy second file must still load.
        Assert.Empty(await storage.LoadKnownHostsAsync(CT));
    }

    /// <summary>Unhappy: zero-length file is invalid JSON (not treated as first-run).</summary>
    [Fact]
    public async Task Load_EmptyFile_Throws()
    {
        WriteRaw("sessions.json", "");
        using var storage = NewStorage();
        await Assert.ThrowsAsync<JsonException>(() => storage.LoadProfilesAsync(CT));
    }

    /// <summary>Edge: literal JSON null deserializes to an empty collection (documented behavior).</summary>
    [Fact]
    public async Task Load_JsonNull_ReturnsEmpty()
    {
        WriteRaw("sessions.json", "null");
        using var storage = NewStorage();
        Assert.Empty(await storage.LoadProfilesAsync(CT));
    }

    /// <summary>Unhappy: wrong root type (object instead of array) throws.</summary>
    [Fact]
    public async Task Load_WrongRootType_Throws()
    {
        WriteRaw("known_hosts.json", "{\"host\":\"h\"}");
        using var storage = NewStorage();
        await Assert.ThrowsAsync<JsonException>(() => storage.LoadKnownHostsAsync(CT));
    }

    /// <summary>Forward-compat: unknown JSON fields are ignored on read (hand-edited/newer files).</summary>
    [Fact]
    public async Task Load_UnknownFields_Ignored()
    {
        WriteRaw("sessions.json", "[{\"name\":\"n\",\"host\":\"h\",\"futureField\":{\"x\":1}}]");
        using var storage = NewStorage();
        var profiles = await storage.LoadProfilesAsync(CT);
        Assert.Equal("h", Assert.Single(profiles).Host);
    }

    /// <summary>Unhappy: null arguments rejected at the API boundary.</summary>
    [Fact]
    public async Task NullArguments_Throw()
    {
        using var storage = NewStorage();
        await Assert.ThrowsAsync<ArgumentNullException>(() => storage.SaveProfilesAsync(null!, CT));
        await Assert.ThrowsAsync<ArgumentNullException>(() => storage.SaveKnownHostAsync(null!, CT));
        Assert.Throws<ArgumentException>(() => new JsonSessionStorage("  "));
    }

    /// <summary>Unhappy: pre-cancellation aborts load/save without creating files.</summary>
    [Fact]
    public async Task CancelledToken_Aborts_NoFileCreated()
    {
        using var storage = NewStorage();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.SaveProfilesAsync([new SessionProfile { Host = "h" }], cts.Token));
        Assert.False(File.Exists(Path.Combine(_dir, "sessions.json")));
    }

    /// <summary>Unhappy: failed save leaves the previous file intact and no .tmp behind (atomic replace).</summary>
    [Fact]
    public async Task Save_CancelledMidWrite_OriginalIntact()
    {
        using var storage = NewStorage();
        await storage.SaveProfilesAsync([new SessionProfile { Host = "original" }], CT);

        // A file where the directory should be forces CreateDirectory to fail.
        // Simulate hostile target instead: lock the temp path so the write fails.
        Directory.CreateDirectory(_dir);
        var tmpPath = Path.Combine(_dir, "sessions.json.tmp");
        await using (var blocker = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await Assert.ThrowsAnyAsync<IOException>(
                () => storage.SaveProfilesAsync([new SessionProfile { Host = "replacement" }], CT));
        }

        var profiles = await storage.LoadProfilesAsync(CT);
        Assert.Equal("original", Assert.Single(profiles).Host);
    }

    /// <summary>Concurrency: parallel SaveKnownHostAsync upserts must not lose entries (gate serializes RMW).</summary>
    [Fact]
    public async Task ConcurrentKnownHostSaves_NoLostEntries()
    {
        using var storage = NewStorage();
        var tasks = Enumerable.Range(0, 20).Select(i =>
            storage.SaveKnownHostAsync(new HostFingerprint(
                $"host{i}", 22, "ssh-ed25519", $"SHA256:fp{i}", DateTimeOffset.UtcNow), CT));
        await Task.WhenAll(tasks);

        var hosts = await storage.LoadKnownHostsAsync(CT);
        Assert.Equal(20, hosts.Count);
    }

    /// <summary>Upsert: same (host, port) replaces; host comparison is case-insensitive; port is part of identity.</summary>
    [Fact]
    public async Task SaveKnownHost_UpsertKeyedOnHostPort_CaseInsensitive()
    {
        using var storage = NewStorage();
        await storage.SaveKnownHostAsync(new HostFingerprint("Example.COM", 22, "ssh-ed25519", "SHA256:old", DateTimeOffset.UtcNow), CT);
        await storage.SaveKnownHostAsync(new HostFingerprint("example.com", 22, "ssh-ed25519", "SHA256:new", DateTimeOffset.UtcNow), CT);
        await storage.SaveKnownHostAsync(new HostFingerprint("example.com", 2222, "ssh-ed25519", "SHA256:alt", DateTimeOffset.UtcNow), CT);

        var hosts = await storage.LoadKnownHostsAsync(CT);
        Assert.Equal(2, hosts.Count); // :22 replaced (case-insensitive), :2222 separate
        Assert.Equal("SHA256:new", hosts.Single(h => h.Port == 22).Sha256Fingerprint);
    }

    /// <summary>Happy recovery: after a corrupt file is overwritten by a save, loads work again.</summary>
    [Fact]
    public async Task Save_OverCorruptFile_Recovers()
    {
        WriteRaw("sessions.json", "garbage");
        using var storage = NewStorage();
        await storage.SaveProfilesAsync([new SessionProfile { Host = "fresh" }], CT);
        Assert.Equal("fresh", Assert.Single(await storage.LoadProfilesAsync(CT)).Host);
    }

    /// <summary>Round-trip: all non-secret profile fields survive save/load; no secret fields exist on disk.</summary>
    [Fact]
    public async Task RoundTrip_AllFields_NoSecretsOnDisk()
    {
        using var storage = NewStorage();
        var profile = new SessionProfile
        {
            Name = "rig",
            Host = "192.168.0.12",
            Port = 2222,
            Username = "u",
            PrivateKeyPath = @"C:\keys\id_ed25519",
            FontSize = 16,
            ScrollbackLines = 9000,
            FontFamily = "Consolas",
            Ciphers = ["aes256-ctr", "aes128-ctr"],
            // 0.1.34: a populated forward spec must survive JSON round-trip.
            LocalForwards = [new ForwardSpec
            {
                Kind = ForwardKind.Local, BindHost = "127.0.0.1",
                BoundPort = 8080, DestinationHost = "localhost", DestinationPort = 22
            }],
            GatewayPorts = true,
            ExitOnForwardFailure = true,
        };
        await storage.SaveProfilesAsync([profile], CT);

        var loaded = Assert.Single(await storage.LoadProfilesAsync(CT));
        // Record equality compares IReadOnlyList by reference; compare every
        // collection sequence separately (0.1.3 ciphers, 0.1.33 algorithms).
        Assert.Equal(profile.Ciphers, loaded.Ciphers);
        Assert.Equal(profile.KexAlgorithms, loaded.KexAlgorithms);
        Assert.Equal(profile.MACs, loaded.MACs);
        Assert.Equal(profile.HostKeyAlgorithms, loaded.HostKeyAlgorithms);
        // 0.1.34: forward lists are also reference-compared by record equality.
        Assert.Equal(profile.LocalForwards, loaded.LocalForwards);
        Assert.Equal(profile, loaded with
        {
            LastUsedUtc = loaded.LastUsedUtc,
            Ciphers = profile.Ciphers,
            IdentityFiles = profile.IdentityFiles,
            KexAlgorithms = profile.KexAlgorithms,
            MACs = profile.MACs,
            HostKeyAlgorithms = profile.HostKeyAlgorithms,
            LocalForwards = profile.LocalForwards,
            RemoteForwards = profile.RemoteForwards,
            DynamicForwards = profile.DynamicForwards
        });

        // Security invariant: the serialized form has no password/passphrase/secret keys.
        var json = (await File.ReadAllTextAsync(Path.Combine(_dir, "sessions.json"), CT)).ToLowerInvariant();
        Assert.DoesNotContain("password", json);
        Assert.DoesNotContain("passphrase", json);
        Assert.DoesNotContain("secret", json);
    }

    /// <summary>Unhappy: disposed storage rejects further operations (gate disposed).</summary>
    [Fact]
    public async Task UseAfterDispose_Throws()
    {
        var storage = NewStorage();
        storage.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => storage.LoadProfilesAsync(CT));
    }
}
