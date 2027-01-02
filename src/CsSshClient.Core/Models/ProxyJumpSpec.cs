namespace CsSshClient.Core.Models;

/// <summary>
/// One ProxyJump hop (0.1.34 T4): <c>[user@]host[:port]</c>. Non-secret metadata.
/// The username is null when omitted, in which case the destination profile's
/// username is used (OpenSSH parity).
/// </summary>
public sealed record JumpHop
{
    /// <summary>Login user on the jump host; null = use the destination username.</summary>
    public string? Username { get; init; }

    /// <summary>Jump host name or IP.</summary>
    public string Host { get; init; } = string.Empty;

    /// <summary>Jump host SSH port (default 22).</summary>
    public int Port { get; init; } = 22;
}

/// <summary>
/// BCL-only parser for <c>-o ProxyJump=</c> (0.1.11/0.1.34): comma-separated
/// <c>[user@]host[:port]</c> hops. Rejects empty entries, bad ports, loops, and
/// chains longer than <see cref="MaxHops"/>. No DNS or socket access.
/// </summary>
public static class ProxyJumpParser
{
    /// <summary>Maximum supported hop count (defensive bound against chain amplification).</summary>
    public const int MaxHops = 3;

    /// <summary>
    /// Parses a ProxyJump specification. Never throws; failures return false with
    /// a human-readable <paramref name="error"/>.
    /// </summary>
    /// <param name="spec">Comma-separated hop list; null/empty means no jump.</param>
    /// <param name="hops">Parsed hops in traversal order.</param>
    /// <param name="error">Failure reason on error; null on success.</param>
    /// <returns>True when the chain is valid.</returns>
    public static bool TryParse(string? spec, out IReadOnlyList<JumpHop> hops, out string? error)
    {
        hops = [];
        error = null;
        if (string.IsNullOrWhiteSpace(spec))
        {
            return true; // no ProxyJump configured
        }

        var parts = spec.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length > MaxHops)
        {
            error = $"ProxyJump supports at most {MaxHops} hops (got {parts.Length})";
            return false;
        }

        var parsed = new List<JumpHop>(parts.Length);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in parts)
        {
            if (!TryParseHop(part, out var hop, out error))
            {
                return false;
            }

            if (!seen.Add(hop.Host))
            {
                error = $"ProxyJump loop: host '{hop.Host}' appears more than once";
                return false;
            }

            parsed.Add(hop);
        }

        hops = parsed;
        return true;
    }

    /// <summary>
    /// Parses a single ProxyJump hop token.
    /// </summary>
    /// <param name="part">Hop token (<c>[user@]host[:port]</c>).</param>
    /// <param name="hop">Parsed hop on success.</param>
    /// <param name="error">Failure reason when parsing fails.</param>
    /// <returns><c>true</c> when the hop is valid; otherwise <c>false</c>.</returns>
    private static bool TryParseHop(string part, out JumpHop hop, out string? error)
    {
        hop = new JumpHop();
        error = null;
        if (part.Length == 0)
        {
            error = "empty ProxyJump hop";
            return false;
        }

        if (!TrySplitUser(part, out var user, out var remainder, out error))
        {
            return false;
        }

        if (!TryParseHostPort(remainder, out var host, out var port, out error))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(host))
        {
            error = $"empty ProxyJump host in '{part}'";
            return false;
        }

        hop = new JumpHop { Username = user, Host = host, Port = port };
        return true;
    }

    /// <summary>
    /// Splits an optional <c>user@</c> prefix from a hop token.
    /// </summary>
    /// <param name="part">Raw hop token.</param>
    /// <param name="user">Parsed user name, or <c>null</c> when omitted.</param>
    /// <param name="remainder">Remaining host/port portion.</param>
    /// <param name="error">Failure reason when the token is malformed.</param>
    /// <returns><c>true</c> when the token is syntactically valid; otherwise <c>false</c>.</returns>
    private static bool TrySplitUser(string part, out string? user, out string remainder, out string? error)
    {
        user = null;
        remainder = part;
        error = null;
        var at = part.LastIndexOf('@');
        if (at < 0)
        {
            return true;
        }

        if (at == 0 || at == part.Length - 1)
        {
            error = $"invalid ProxyJump hop '{part}' (empty user or host)";
            return false;
        }

        user = part[..at];
        remainder = part[(at + 1)..];
        return true;
    }

    /// <summary>
    /// Parses host and optional port from a hop remainder.
    /// </summary>
    /// <param name="remainder">Host/port portion after optional user split.</param>
    /// <param name="host">Parsed host name.</param>
    /// <param name="port">Parsed port (default 22 when omitted).</param>
    /// <param name="error">Failure reason when parsing fails.</param>
    /// <returns><c>true</c> when host/port are valid; otherwise <c>false</c>.</returns>
    private static bool TryParseHostPort(string remainder, out string host, out int port, out string? error)
    {
        host = remainder;
        port = 22;
        error = null;
        var colon = remainder.LastIndexOf(':');
        if (colon < 0)
        {
            return true;
        }

        // IPv6 literals are unsupported here (colon ambiguity), same
        // explicit rejection as the forward-spec parser (0.1.34 T1).
        if (remainder.Contains('[') || remainder.Contains(']') || (colon > 0 && remainder.AsSpan(0, colon).Contains(':')))
        {
            error = $"ambiguous ProxyJump host '{remainder}' (IPv6 is not supported)";
            return false;
        }

        host = remainder[..colon];
        var portText = remainder[(colon + 1)..];
        if (!int.TryParse(portText, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535)
        {
            error = $"invalid ProxyJump port '{portText}' (must be 1-65535)";
            return false;
        }

        return true;
    }
}
