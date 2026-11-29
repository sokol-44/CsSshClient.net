using System.Text.Json;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using LightSshClient.Core.Models;
using LightSshClient.Core.Services;

namespace LightSshClient.Benchmarks;

/// <summary>
/// Load/save of the 0.1.9 JSON schema with a large <c>known_hosts.json</c>
/// (2,000 TOFU entries). Async APIs are driven with <c>GetAwaiter().GetResult()</c>
/// so BenchmarkDotNet measures the operation synchronously; the temp directory
/// keeps benchmark I/O out of the real <c>%APPDATA%</c> store.
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1, warmupCount: 3, iterationCount: 10)]
public sealed class JsonSessionStorageBenchmarks
{
    private const int KnownHostCount = 2000;

    private string _directory = null!;
    private JsonSessionStorage _storage = null!;
    private List<SessionProfile> _profiles = null!;
    private HostFingerprint _upsert = null!;

    /// <summary>Seeds an isolated directory with the session/known-host JSON files.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _directory = Path.Combine(Path.GetTempPath(), "LightSshClient.Benchmarks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);

        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };
        var hosts = new List<HostFingerprint>(KnownHostCount);
        for (var i = 0; i < KnownHostCount; i++)
        {
            hosts.Add(new HostFingerprint(
                $"host-{i}.example", 22, "ssh-ed25519",
                "SHA256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", DateTimeOffset.UnixEpoch));
        }
        File.WriteAllText(Path.Combine(_directory, "known_hosts.json"), JsonSerializer.Serialize(hosts, options));

        _profiles = [new SessionProfile { Name = "rig", Host = "rig.example", Username = "alice" }];
        File.WriteAllText(Path.Combine(_directory, "sessions.json"), JsonSerializer.Serialize(_profiles, options));

        _upsert = new HostFingerprint(
            "rig.example", 22, "ssh-ed25519",
            "SHA256:BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB", DateTimeOffset.UnixEpoch);
        _storage = new JsonSessionStorage(_directory);
    }

    /// <summary>Parses the 2,000-entry known_hosts.json file.</summary>
    [Benchmark(Baseline = true)]
    public int LoadLargeKnownHosts()
        => _storage.LoadKnownHostsAsync().GetAwaiter().GetResult().Count;

    /// <summary>Atomic temp-file save of a small sessions.json file.</summary>
    [Benchmark]
    public void SaveProfiles() => _storage.SaveProfilesAsync(_profiles).GetAwaiter().GetResult();

    /// <summary>TOFU upsert: load 2,000 entries, replace/add one, atomic save.</summary>
    [Benchmark]
    public void SaveKnownHostUpsert() => _storage.SaveKnownHostAsync(_upsert).GetAwaiter().GetResult();

    /// <summary>Disposes the semaphore and removes the benchmark-only temp directory.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _storage.Dispose();
        // Best effort: benchmark temp files must not leak into the real config dir.
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Antivirus or a pending handle: harmless for a temp-only benchmark directory.
        }
    }
}
