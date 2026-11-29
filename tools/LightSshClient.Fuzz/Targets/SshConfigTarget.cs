using System.Text;
using LightSshClient.Core.Services;

namespace LightSshClient.Fuzz.Targets;

/// <summary>
/// Fuzz target: hostile <c>~/.ssh/config</c> document bytes through the
/// production <see cref="SshConfigParser.Parse"/> (read-only host-block parser).
/// Input = UTF-8 bytes of a config document (Host patterns, key/value pairs,
/// comments, CRLF line endings, malformed UTF-8). Contract: NO exception may
/// escape (robustness clause, docs/prompt/0.1.0/06) — the parser is pure string
/// handling, no IO. Unsupported directives are collected per host (never silently
/// applied), so any crash in pattern/kv/id parsing is a finding.
/// NEVER uses <see cref="SshConfigParser.ParseFile"/> here (no real
/// ~/.ssh/config IO in fuzz).
/// </summary>
internal static class SshConfigTarget
{
    /// <summary>Parses one hostile ssh-config document.</summary>
    /// <param name="data">UTF-8 bytes of a config file body.</param>
    public static void Run(ReadOnlySpan<byte> data)
    {
        // UTF-8 decode: invalid sequences become U+FFFD (replacement), which is
        // still a legal string for the parser — the no-throw contract covers it.
        var text = Encoding.UTF8.GetString(data);
        var entries = SshConfigParser.Parse(text);

        // Materialize host-entry fields for coverage: pattern/kv/id extraction
        // happens inside Parse, but touch the result shape so lazy/defensive
        // paths are still accounted for by the instrumentation.
        foreach (var entry in entries)
        {
            _ = entry.Pattern;
            _ = entry.HostName;
            _ = entry.Port;
            _ = entry.User;
            _ = entry.IdentityFiles;
            _ = entry.IdentityAgent;
            _ = entry.Unsupported;
        }
    }
}
