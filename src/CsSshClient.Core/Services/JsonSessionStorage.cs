using System.Text.Json;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;

namespace CsSshClient.Core.Services;

/// <summary>
/// BCL-only JSON adapter for <see cref="ISessionStorage"/> (Core must have zero
/// NuGet dependencies). Persists <c>sessions.json</c> and <c>known_hosts.json</c>
/// under <c>%APPDATA%/CsSshClient</c> (or <c>~/.config/CsSshClient</c> on
/// Linux/macOS via <see cref="Environment.SpecialFolder.ApplicationData"/>).
/// Concurrency strategy: one async <see cref="SemaphoreSlim"/> gate serializes all
/// reads/writes, and saves are atomic (temp file + move) so an abrupt exit can
/// never leave a half-written JSON file behind.
/// </summary>
public sealed class JsonSessionStorage : ISessionStorage, IDisposable
{
    private const string SessionsFileName = "sessions.json";
    private const string KnownHostsFileName = "known_hosts.json";

    // camelCase + indented output is part of the on-disk contract (docs/prompt/0.1.0/01);
    // case-insensitive reads tolerate hand-edited files.
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    // Single gate for both files: cheap, and prevents read-modify-write races
    // in SaveKnownHostAsync (load -> upsert -> save).
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _baseDirectory;

    /// <summary>Creates storage in the per-user application data directory.</summary>
    public JsonSessionStorage()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "CsSshClient"))
    {
    }

    /// <summary>
    /// Creates storage rooted at <paramref name="baseDirectory"/>.
    /// Exists so tests can use an isolated directory instead of the real %APPDATA%.
    /// </summary>
    /// <param name="baseDirectory">Directory that will contain the two JSON files.</param>
    public JsonSessionStorage(string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);
        _baseDirectory = baseDirectory;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<SessionProfile>> LoadProfilesAsync(CancellationToken ct = default)
        => LoadAsync<SessionProfile>(SessionsFileName, ct);

    /// <inheritdoc/>
    public Task SaveProfilesAsync(IEnumerable<SessionProfile> profiles, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        // Materialize once: the caller's enumerable may be lazy or mutable.
        return SaveAsync(SessionsFileName, profiles.ToList(), ct);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<HostFingerprint>> LoadKnownHostsAsync(CancellationToken ct = default)
        => LoadAsync<HostFingerprint>(KnownHostsFileName, ct);

    /// <inheritdoc/>
    public async Task SaveKnownHostAsync(HostFingerprint fingerprint, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fingerprint);

        // Hold the gate across the whole read-modify-write so concurrent
        // AcceptAndSave decisions cannot lose each other's entries.
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var knownHosts = await LoadCoreAsync<HostFingerprint>(KnownHostsFileName, ct).ConfigureAwait(false);

            // Upsert keyed by (host, port); host comparison is case-insensitive
            // because DNS names are case-insensitive.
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

    /// <summary>Gate-wrapped load shared by both files.</summary>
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

    /// <summary>Ungated load; callers must already hold <see cref="_gate"/>.</summary>
    private async Task<IReadOnlyList<T>> LoadCoreAsync<T>(string fileName, CancellationToken ct)
    {
        var path = Path.Combine(_baseDirectory, fileName);

        // First run: no file yet is a normal state, not an error.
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

        // A literal JSON `null` deserializes to null; treat it as an empty collection.
        return items ?? [];
    }

    /// <summary>Gate-wrapped save shared by both files.</summary>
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

    /// <summary>Ungated atomic save; callers must already hold <see cref="_gate"/>.</summary>
    private async Task SaveCoreAsync<T>(string fileName, IReadOnlyList<T> items, CancellationToken ct)
    {
        Directory.CreateDirectory(_baseDirectory);

        var path = Path.Combine(_baseDirectory, fileName);
        var tempPath = path + ".tmp";

        try
        {
            // Write-then-move (atomic replace): readers always see either the old
            // or the new complete file, never a partial write after a crash.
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
            // Best-effort cleanup of a leftover temp file after a failed/cancelled
            // save; the original file is untouched in that case. Cleanup failure
            // is deliberately ignored — a stale .tmp is harmless and must not
            // mask the original exception.
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (IOException)
            {
                // Temp file is locked (e.g. antivirus scan); it will be overwritten
                // by the next save. Swallowed intentionally.
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _gate.Dispose();
}
