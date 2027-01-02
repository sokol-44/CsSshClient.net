using System.Globalization;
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
        /// <summary>Host pattern from the <c>Host</c> block.</summary>
        public string Pattern { get; init; } = string.Empty;
        /// <summary>Configured target host name (<c>HostName</c>), if present.</summary>
        public string? HostName { get; init; }
        /// <summary>Configured port (<c>Port</c>), if present and valid.</summary>
        public int? Port { get; init; }
        /// <summary>Configured user name (<c>User</c>), if present.</summary>
        public string? User { get; init; }
        /// <summary>Configured identity file paths (<c>IdentityFile</c> entries).</summary>
        public IReadOnlyList<string> IdentityFiles { get; init; } = [];
        /// <summary>Configured identity agent (<c>IdentityAgent</c>), if present.</summary>
        public string? IdentityAgent { get; init; }
        /// <summary>Unsupported directive names encountered in the block.</summary>
        public IReadOnlyList<string> Unsupported { get; init; } = [];
    }

    /// <summary>
    /// Mutable parse state for the current <c>Host</c> block.
    /// </summary>
    private sealed class Block
    {
        /// <summary>Host patterns declared by the current block.</summary>
        public List<string> Patterns { get; } = new();
        /// <summary>Supported key/value directives keyed by lower-case directive name.</summary>
        public Dictionary<string, string> Kv { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Unsupported directive names encountered in the block.</summary>
        public List<string> Unsupported { get; } = new();
        /// <summary>Identity file values in declaration order.</summary>
        public List<string> Ids { get; } = new();

        /// <summary>
        /// Clears the block state for reuse.
        /// </summary>
        public void Reset()
        {
            Patterns.Clear();
            Kv.Clear();
            Unsupported.Clear();
            Ids.Clear();
        }

        /// <summary>
        /// Converts the mutable block state into an immutable host entry.
        /// </summary>
        /// <returns>Immutable host entry snapshot.</returns>
        public HostEntry ToEntry()
        {
            return new HostEntry
            {
                Pattern = string.Join(" ", Patterns),
                HostName = Kv.TryGetValue("hostname", out var h) ? h : null,
                Port = Kv.TryGetValue("port", out var p) && int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pi) ? pi : null,
                User = Kv.TryGetValue("user", out var u) ? u : null,
                IdentityFiles = Ids.Count > 0 ? Ids.ToArray() : [],
                IdentityAgent = Kv.TryGetValue("identityagent", out var a) ? a : null,
                Unsupported = Unsupported.ToArray(),
            };
        }
    }

    /// <summary>
    /// Parses OpenSSH config text into host entries.
    /// </summary>
    /// <param name="text">Raw config text.</param>
    /// <returns>Parsed host entries.</returns>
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

    /// <summary>
    /// Appends the current block to results when a host block is active.
    /// </summary>
    /// <param name="result">Destination result list.</param>
    /// <param name="current">Current mutable block.</param>
    /// <param name="inHost">Whether the parser is currently inside a host block.</param>
    private static void FlushCurrent(List<HostEntry> result, Block current, bool inHost)
    {
        if (!inHost)
        {
            return;
        }

        result.Add(current.ToEntry());
    }

    /// <summary>
    /// Applies a supported directive to the current block or records it as unsupported.
    /// </summary>
    /// <param name="block">Current mutable block.</param>
    /// <param name="key">Directive name.</param>
    /// <param name="value">Directive value.</param>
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

    /// <summary>
    /// Reads and parses an OpenSSH config file.
    /// </summary>
    /// <param name="path">Optional config path; defaults to the current user's <c>~/.ssh/config</c>.</param>
    /// <returns>Parsed host entries, or an empty list when the file does not exist.</returns>
    public static IReadOnlyList<HostEntry> ParseFile(string? path = null)
    {
        var p = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh", "config");
        if (!File.Exists(p)) return [];
        return Parse(File.ReadAllText(p));
    }
}
