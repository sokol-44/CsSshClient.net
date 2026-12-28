using System.Collections.Concurrent;
using System.Text;

namespace CsSshClient.Core.Services;

/// <summary>
/// Process-wide diagnostic registry for active sessions (dump forensics).
/// Sessions register on creation and update a short teardown/state label.
/// </summary>
public static class SessionDiagnosticsRegistry
{
    /// <summary>Session Metadata.</summary>
    public sealed record SessionMetadata(
        string? Host = null,
        string? Username = null,
        int? Port = null,
        string? AuthMethod = null,
        string? HostFingerprint = null);

    /// <summary>Entry.</summary>
    private sealed class Entry
    {
        public string Name = "";
        public volatile string State = "created";
        public long UpdatedUtcTicks = DateTimeOffset.UtcNow.UtcTicks;
        public SessionMetadata Metadata = new();
    }

    private static readonly ConcurrentDictionary<int, Entry> _entries = new();
    private static int _nextId;

    /// <summary>Register.</summary>
    /// <param name="name">The name.</param>
    /// <param name="metadata">The metadata.</param>
    /// <returns>The result.</returns>
    public static int Register(string name, SessionMetadata? metadata = null)
    {
        var id = Interlocked.Increment(ref _nextId);
        _entries[id] = new Entry
        {
            Name = name ?? "",
            State = "created",
            UpdatedUtcTicks = DateTimeOffset.UtcNow.UtcTicks,
            Metadata = metadata ?? new SessionMetadata(),
        };
        return id;
    }

    /// <summary>Update.</summary>
    /// <param name="id">The id.</param>
    /// <param name="state">The state.</param>
    public static void Update(int id, string state)
    {
        if (id != 0 && _entries.TryGetValue(id, out var e))
        {
            e.State = state ?? "";
            Interlocked.Exchange(ref e.UpdatedUtcTicks, DateTimeOffset.UtcNow.UtcTicks);
        }
    }

    /// <summary>Set Metadata.</summary>
    /// <param name="id">The id.</param>
    /// <param name="metadata">The metadata.</param>
    public static void SetMetadata(int id, SessionMetadata metadata)
    {
        if (id != 0 && _entries.TryGetValue(id, out var e))
        {
            e.Metadata = metadata ?? new SessionMetadata();
            Interlocked.Exchange(ref e.UpdatedUtcTicks, DateTimeOffset.UtcNow.UtcTicks);
        }
    }

    /// <summary>Unregister.</summary>
    /// <param name="id">The id.</param>
    public static void Unregister(int id)
    {
        if (id != 0) _entries.TryRemove(id, out _);
    }

    /// <summary>Append.</summary>
    /// <param name="sb">The sb.</param>
    public static void Append(StringBuilder sb)
    {
        var items = _entries.ToArray().OrderBy(kv => kv.Key).ToList();
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"sessions_tracked={items.Count}");
        foreach (var kv in items)
        {
            var e = kv.Value;
            var ticks = Interlocked.Read(ref e.UpdatedUtcTicks);
            var ageMs = (long)(DateTimeOffset.UtcNow - new DateTimeOffset(ticks, TimeSpan.Zero)).TotalMilliseconds;
            var m = e.Metadata;
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture,
                $"session id={kv.Key} name={Redact(e.Name)} state={Redact(e.State)} age_ms={ageMs} host={Redact(m.Host ?? "")} user={Redact(m.Username ?? "")} port={m.Port?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? ""} auth={Redact(m.AuthMethod ?? "")} fp={Redact(m.HostFingerprint ?? "")}");
        }
    }

    /// <summary>Session Snapshot.</summary>
    public sealed record SessionSnapshot(
        int Id,
        string Name,
        string State,
        string? Host = null,
        string? Username = null,
        int? Port = null,
        string? AuthMethod = null,
        string? HostFingerprint = null);

    /// <summary>Snapshot.</summary>
    /// <returns>The result.</returns>
    public static IReadOnlyList<SessionSnapshot> Snapshot()
    {
        return _entries.ToArray()
            .OrderBy(kv => kv.Key)
            .Select(kv =>
            {
                var e = kv.Value;
                var m = e.Metadata;
                return new SessionSnapshot(
                    kv.Key,
                    Redact(e.Name) ?? string.Empty,
                    Redact(e.State) ?? string.Empty,
                    Redact(m.Host),
                    Redact(m.Username),
                    m.Port,
                    Redact(m.AuthMethod),
                    Redact(m.HostFingerprint));
            })
            .ToList();
    }

    /// <summary>Redact.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The result.</returns>
    private static string? Redact(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return value.Replace('\n', ' ').Replace('\r', ' ');
    }
}
