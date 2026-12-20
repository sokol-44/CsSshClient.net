using System.Collections.Concurrent;
using System.Text;

namespace CsSshClient.Core.Services;

/// <summary>
/// Process-wide diagnostic registry for active sessions (dump forensics).
/// Sessions register on creation and update a short teardown/state label.
/// </summary>
public static class SessionDiagnosticsRegistry
{
    private sealed class Entry
    {
        public string Name = "";
        public volatile string State = "created";
        public long UpdatedUtcTicks = DateTimeOffset.UtcNow.UtcTicks;
    }

    private static readonly ConcurrentDictionary<int, Entry> _entries = new();
    private static int _nextId;

    public static int Register(string name)
    {
        var id = Interlocked.Increment(ref _nextId);
        _entries[id] = new Entry { Name = name ?? "", State = "created", UpdatedUtcTicks = DateTimeOffset.UtcNow.UtcTicks };
        return id;
    }

    public static void Update(int id, string state)
    {
        if (id != 0 && _entries.TryGetValue(id, out var e))
        {
            e.State = state ?? "";
            Interlocked.Exchange(ref e.UpdatedUtcTicks, DateTimeOffset.UtcNow.UtcTicks);
        }
    }

    public static void Unregister(int id)
    {
        if (id != 0) _entries.TryRemove(id, out _);
    }

    public static void Append(StringBuilder sb)
    {
        var items = _entries.ToArray().OrderBy(kv => kv.Key).ToList();
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"sessions_tracked={items.Count}");
        foreach (var kv in items)
        {
            var e = kv.Value;
            var ticks = Interlocked.Read(ref e.UpdatedUtcTicks);
            var ageMs = (long)(DateTimeOffset.UtcNow - new DateTimeOffset(ticks, TimeSpan.Zero)).TotalMilliseconds;
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"session id={kv.Key} name={Redact(e.Name)} state={Redact(e.State)} age_ms={ageMs}");
        }
    }

    public sealed record SessionSnapshot(int Id, string Name, string State);

    public static IReadOnlyList<SessionSnapshot> Snapshot()
    {
        return _entries.ToArray()
            .OrderBy(kv => kv.Key)
            .Select(kv => new SessionSnapshot(kv.Key, Redact(kv.Value.Name), Redact(kv.Value.State)))
            .ToList();
    }

    private static string Redact(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return value.Replace('\n', ' ').Replace('\r', ' ');
    }
}
