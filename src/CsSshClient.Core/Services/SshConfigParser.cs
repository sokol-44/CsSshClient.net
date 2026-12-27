using System.IO;
using System.Linq;

namespace CsSshClient.Core.Services;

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

        public void Reset()
        {
            Patterns.Clear();
            Kv.Clear();
            Unsupported.Clear();
            Ids.Clear();
        }

        public HostEntry ToEntry()
        {
            return new HostEntry
            {
                Pattern = string.Join(" ", Patterns),
                HostName = Kv.TryGetValue("hostname", out var h) ? h : null,
                Port = Kv.TryGetValue("port", out var p) && int.TryParse(p, out var pi) ? pi : null,
                User = Kv.TryGetValue("user", out var u) ? u : null,
                IdentityFiles = Ids.Count > 0 ? Ids.ToArray() : [],
                IdentityAgent = Kv.TryGetValue("identityagent", out var a) ? a : null,
                Unsupported = Unsupported.ToArray(),
            };
        }
    }

    public static IReadOnlyList<HostEntry> Parse(string text)
    {
        var result = new List<HostEntry>();
        var current = new Block();
        var inHost = false;

        foreach (var rawLine in (text ?? string.Empty).Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                continue;
            }

            var key = parts[0];
            var value = parts.Length > 1 ? string.Join(" ", parts.Skip(1)) : string.Empty;

            if (key.Equals("Host", StringComparison.OrdinalIgnoreCase))
            {
                FlushCurrent(result, current, inHost);
                inHost = true;
                current.Reset();
                current.Patterns.AddRange(parts.Skip(1));
                continue;
            }

            if (!inHost)
            {
                continue;
            }

            ApplyDirective(current, key, value);
        }

        FlushCurrent(result, current, inHost);
        return result;
    }

    private static void FlushCurrent(List<HostEntry> result, Block current, bool inHost)
    {
        if (!inHost)
        {
            return;
        }

        result.Add(current.ToEntry());
    }

    private static void ApplyDirective(Block block, string key, string value)
    {
        switch (key.ToLowerInvariant())
        {
            case "hostname":
                block.Kv["hostname"] = value;
                break;
            case "port":
                block.Kv["port"] = value;
                break;
            case "user":
                block.Kv["user"] = value;
                break;
            case "identityfile":
                block.Ids.Add(value);
                break;
            case "identityagent":
                block.Kv["identityagent"] = value;
                break;
            default:
                block.Unsupported.Add(key);
                break;
        }
    }

    public static IReadOnlyList<HostEntry> ParseFile(string? path = null)
    {
        var p = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh", "config");
        if (!File.Exists(p)) return [];
        return Parse(File.ReadAllText(p));
    }
}
