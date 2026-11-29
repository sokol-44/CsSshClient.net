using System.IO;
using System.Linq;

namespace LightSshClient.Core.Services;

/// <summary>
/// Read-only parser for a subset of <c>~/.ssh/config</c> (0.1.9): Host blocks
/// exposing HostName/Port/User/IdentityFile/IdentityAgent. Unsupported directives
/// are collected per host and reported, never silently applied.
/// </summary>
public static class SshConfigParser
{
    /// <summary>One imported host entry.</summary>
    public sealed record HostEntry
    {
        public string Pattern { get; init; } = string.Empty;
        public string? HostName { get; init; }
        public int? Port { get; init; }
        public string? User { get; init; }
        public IReadOnlyList<string> IdentityFiles { get; init; } = [];
        public string? IdentityAgent { get; init; }
        public IReadOnlyList<string> Unsupported { get; init; } = [];
    }

    private sealed class Block
    {
        public List<string> Patterns { get; } = new();
        public Dictionary<string, string> Kv { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Unsupported { get; } = new();
        public List<string> Ids { get; } = new();
        public void Reset() { Patterns.Clear(); Kv.Clear(); Unsupported.Clear(); Ids.Clear(); }
    }

    public static IReadOnlyList<HostEntry> Parse(string text)
    {
        var result = new List<HostEntry>();
        var cur = new Block();
        bool inHost = false;
        void Flush()
        {
            if (!inHost) return;
            result.Add(new HostEntry
            {
                Pattern = string.Join(" ", cur.Patterns),
                HostName = cur.Kv.TryGetValue("hostname", out var h) ? h : null,
                Port = cur.Kv.TryGetValue("port", out var p) && int.TryParse(p, out var pi) ? pi : null,
                User = cur.Kv.TryGetValue("user", out var u) ? u : null,
                IdentityFiles = cur.Ids.Count > 0 ? cur.Ids.ToArray() : [],
                IdentityAgent = cur.Kv.TryGetValue("identityagent", out var a) ? a : null,
                Unsupported = cur.Unsupported.ToArray(),
            });
            cur.Reset();
            inHost = false;
        }

        foreach (var rawLine in (text ?? string.Empty).Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            var key = parts[0];
            var value = parts.Length > 1 ? string.Join(" ", parts.Skip(1)) : string.Empty;

            if (key.Equals("Host", StringComparison.OrdinalIgnoreCase))
            {
                Flush();
                inHost = true;
                foreach (var pat in parts.Skip(1)) cur.Patterns.Add(pat);
                continue;
            }
            if (!inHost) continue;

            switch (key.ToLowerInvariant())
            {
                case "hostname": cur.Kv["hostname"] = value; break;
                case "port": cur.Kv["port"] = value; break;
                case "user": cur.Kv["user"] = value; break;
                case "identityfile": cur.Ids.Add(value); break;
                case "identityagent": cur.Kv["identityagent"] = value; break;
                default:
                    cur.Unsupported.Add(key);
                    break;
            }
        }
        Flush();
        return result;
    }

    public static IReadOnlyList<HostEntry> ParseFile(string? path = null)
    {
        var p = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh", "config");
        if (!File.Exists(p)) return [];
        return Parse(File.ReadAllText(p));
    }
}