using CsSshClient.Core.Models;
using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>Tests for <see cref="SessionExportService"/> JSON round-trip behavior.</summary>
public sealed class SessionExportServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "exporttests-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes the isolated export directory after each test.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException)
        { // Best-effort cleanup; a locked temp dir must not fail the test run.
        }
    }

    /// <summary>Session export round-trips profiles and never writes secrets.</summary>
    [Fact]
    public void RoundTrip_WritesProfilesWithoutSecrets()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "export.json");
        var profile = new SessionProfile
        {
            Name = "prod",
            Host = "example.com",
            Port = 2222,
            Username = "alice",
            PrivateKeyPath = "/home/alice/.ssh/id_ed25519",
        };

        SessionExportService.Export([profile], path);
        var imported = SessionExportService.Import(path);

        var single = Assert.Single(imported);
        Assert.Equal(profile.Id, single.Id);
        Assert.Equal(profile.Name, single.Name);
        Assert.Equal(profile.Host, single.Host);
        Assert.Equal(profile.Port, single.Port);
        Assert.Equal(profile.Username, single.Username);
        Assert.Equal(profile.PrivateKeyPath, single.PrivateKeyPath);
        var json = File.ReadAllText(path);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passphrase", json, StringComparison.OrdinalIgnoreCase);
    }
}
