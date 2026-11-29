using System.Text.Json;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;

namespace LightSshClient.Core.Services;

public sealed class JsonSessionStorage : ISessionStorage, IDisposable
{
    private const string SessionsFileName = "sessions.json";
    private const string KnownHostsFileName = "known_hosts.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _baseDirectory;

    public JsonSessionStorage()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "LightSshClient"))
    {
    }

    public JsonSessionStorage(string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);
        _baseDirectory = baseDirectory;
    }

    public Task<IReadOnlyList<SessionProfile>> LoadProfilesAsync(CancellationToken ct = default)
        => LoadAsync<SessionProfile>(SessionsFileName, ct);

    public Task SaveProfilesAsync(IEnumerable<SessionProfile> profiles, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        return SaveAsync(SessionsFileName, profiles.ToList(), ct);
    }

    public Task<IReadOnlyList<HostFingerprint>> LoadKnownHostsAsync(CancellationToken ct = default)
        => LoadAsync<HostFingerprint>(KnownHostsFileName, ct);

    public async Task SaveKnownHostAsync(HostFingerprint fingerprint, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fingerprint);

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var knownHosts = await LoadCoreAsync<HostFingerprint>(KnownHostsFileName, ct).ConfigureAwait(false);
            var updated = knownHosts
                .Where(existing =>
                    !string.Equals(existing.Host, fingerprint.Host, StringComparison.OrdinalIgnoreCase)
                    || existing.Port != fingerprint.Port)
                .Append(fingerprint)
                .ToList();

            await SaveCoreAsync(KnownHostsFileName, updated, ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IReadOnlyList<T>> LoadAsync<T>(string fileName, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await LoadCoreAsync<T>(fileName, ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IReadOnlyList<T>> LoadCoreAsync<T>(string fileName, CancellationToken ct)
    {
        var path = Path.Combine(_baseDirectory, fileName);
        if (!File.Exists(path))
        {
            return Array.Empty<T>();
        }

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            useAsync: true);

        var items = await JsonSerializer
            .DeserializeAsync<List<T>>(stream, SerializerOptions, ct)
            .ConfigureAwait(false);

        return items ?? [];
    }

    private async Task SaveAsync<T>(string fileName, IReadOnlyList<T> items, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await SaveCoreAsync(fileName, items, ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveCoreAsync<T>(string fileName, IReadOnlyList<T> items, CancellationToken ct)
    {
        Directory.CreateDirectory(_baseDirectory);

        var path = Path.Combine(_baseDirectory, fileName);
        var tempPath = path + ".tmp";

        try
        {
            await using (var stream = new FileStream(
                tempPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                useAsync: true))
            {
                await JsonSerializer
                    .SerializeAsync(stream, items, SerializerOptions, ct)
                    .ConfigureAwait(false);
                await stream.FlushAsync(ct).ConfigureAwait(false);
            }

            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    public void Dispose() => _gate.Dispose();
}
