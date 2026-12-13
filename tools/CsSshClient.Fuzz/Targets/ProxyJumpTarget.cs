using System.Text;
using CsSshClient.Core.Models;

namespace CsSshClient.Fuzz.Targets;

/// <summary>
/// Fuzz target: <see cref="ProxyJumpParser.TryParse"/> for hostile ProxyJump specs.
/// Contract: never throws; false => error; true => hops list is valid (non-empty only when spec non-empty, bounded, no loops).
/// </summary>
internal static class ProxyJumpTarget
{
    /// <summary>Parses one hostile ProxyJump spec.</summary>
    /// <param name="data">UTF-8 ProxyJump spec bytes.</param>
    public static void Run(ReadOnlySpan<byte> data)
    {
        var text = Encoding.UTF8.GetString(data);
        var ok = ProxyJumpParser.TryParse(text, out var hops, out var error);
        if (!ok)
        {
            if (string.IsNullOrEmpty(error))
                throw new FuzzAssertionException("ProxyJumpParser returned false without error");
            return;
        }

        if (error is not null)
            throw new FuzzAssertionException($"ProxyJumpParser returned true with error '{error}'");
        if (hops.Count > ProxyJumpParser.MaxHops)
            throw new FuzzAssertionException($"ProxyJumpParser exceeded MaxHops: {hops.Count}");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hop in hops)
        {
            if (string.IsNullOrWhiteSpace(hop.Host))
                throw new FuzzAssertionException("ProxyJumpParser produced empty host");
            if (hop.Port is < 1 or > 65535)
                throw new FuzzAssertionException($"ProxyJumpParser produced invalid port {hop.Port}");
            if (!seen.Add(hop.Host))
                throw new FuzzAssertionException($"ProxyJumpParser produced duplicate host '{hop.Host}'");
        }

        // Null/empty input means "no jump" => empty list.
        if (string.IsNullOrWhiteSpace(text) && hops.Count != 0)
            throw new FuzzAssertionException("Empty ProxyJump spec must produce empty hop list");
    }
}