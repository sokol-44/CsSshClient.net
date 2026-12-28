namespace CsSshClient.Core.Models;

/// <summary>
/// Kind of SSH port forward (0.1.34). Mirrors OpenSSH <c>-L</c>/<c>-R</c>/<c>-D</c>.
/// </summary>
public enum ForwardKind
{
    /// <summary>Listen on the client; the server opens the destination connection.</summary>
    Local,

    /// <summary>Listen on the server; the client opens the destination connection.</summary>
    Remote,

    /// <summary>Client-side SOCKS-style listener; destination is chosen per request.</summary>
    Dynamic,
}

/// <summary>
/// One port-forward request (0.1.34). Non-secret connection metadata persisted in
/// <c>sessions.json</c>; no credentials or key material. <see cref="BindHost"/> empty means
/// loopback-only (the safe default); a non-loopback bind needs <c>-g</c> and server policy.
/// </summary>
public sealed record ForwardSpec
{
    /// <summary>Local, remote, or dynamic forward.</summary>
    public ForwardKind Kind { get; init; }

    /// <summary>Listen address; empty = loopback (OpenSSH default).</summary>
    public string BindHost { get; init; } = string.Empty;

    /// <summary>Port to listen on; 0 asks the OS/server to allocate one.</summary>
    public int BoundPort { get; init; }

    /// <summary>Destination host for local/remote forwards; empty for dynamic.</summary>
    public string DestinationHost { get; init; } = string.Empty;

    /// <summary>Destination port for local/remote forwards; unused for dynamic.</summary>
    public int DestinationPort { get; init; }
}

/// <summary>
/// BCL-only parser for OpenSSH-style forward specifications (0.1.34 T1):
/// <c>[bind:]port:host:hostport</c> for <c>-L</c>/<c>-R</c> and <c>[bind:]port</c> for
/// <c>-D</c>. Syntax and range validation only — no DNS or socket access. IPv6
/// bracket literals are rejected explicitly (ambiguous colon split) rather than
/// being mis-parsed; a recommended follow-up is a dedicated bracket-aware grammar.
/// </summary>
public static class ForwardSpecParser
{
    /// <summary>
    /// Parses one forward specification. Never throws; every failure returns false
    /// with a human-readable <paramref name="error"/>.
    /// </summary>
    /// <param name="spec">OpenSSH forward specification text.</param>
    /// <param name="kind">Local, remote, or dynamic (decides field count).</param>
    /// <param name="forward">Parsed specification on success.</param>
    /// <param name="error">Failure reason on error; null on success.</param>
    /// <returns>True when the specification is valid.</returns>
    public static bool TryParse(string spec, ForwardKind kind, out ForwardSpec forward, out string? error)
    {
        forward = new ForwardSpec();
        error = null;

        if (string.IsNullOrWhiteSpace(spec))
        {
            error = "empty forward specification";
            return false;
        }

        // Detect IPv6 bracket literals before the colon split so the error names
        // the real limitation instead of a confusing field-count failure.
        if (spec.Contains('[') || spec.Contains(']'))
        {
            error = $"ambiguous bind address in '{spec}' (IPv6 bracket literals are not supported)";
            return false;
        }

        var parts = spec.Split(':');
        return kind == ForwardKind.Dynamic
            ? TryParseDynamicSpec(spec, parts, out forward, out error)
            : TryParseEndpointSpec(spec, kind, parts, out forward, out error);
    }

    /// <summary>
    /// Parses a dynamic (<c>-D</c>) forward specification.
    /// </summary>
    /// <param name="spec">Original specification string.</param>
    /// <param name="parts">Colon-split specification parts.</param>
    /// <param name="forward">Parsed forward on success.</param>
    /// <param name="error">Failure reason when parsing fails.</param>
    /// <returns><c>true</c> when the specification is valid; otherwise <c>false</c>.</returns>
    private static bool TryParseDynamicSpec(string spec, string[] parts, out ForwardSpec forward, out string? error)
    {
        forward = new ForwardSpec();
        error = null;

        // -D takes [bind:]port only; extra fields would be a silent truncation.
        if (parts.Length is < 1 or > 2)
        {
            error = $"invalid dynamic forward '{spec}' (expected [bind:]port)";
            return false;
        }

        var bind = parts.Length == 2 ? parts[0] : string.Empty;
        var listenPortText = parts.Length == 2 ? parts[1] : parts[0];
        if (!TryValidateBindAndListenPort(bind, listenPortText, out var listenPort, out error))
        {
            return false;
        }

        forward = new ForwardSpec { Kind = ForwardKind.Dynamic, BindHost = bind, BoundPort = listenPort };
        return true;
    }

    /// <summary>
    /// Parses a local/remote (<c>-L</c>/<c>-R</c>) forward specification.
    /// </summary>
    /// <param name="spec">Original specification string.</param>
    /// <param name="kind">Forward kind (local or remote).</param>
    /// <param name="parts">Colon-split specification parts.</param>
    /// <param name="forward">Parsed forward on success.</param>
    /// <param name="error">Failure reason when parsing fails.</param>
    /// <returns><c>true</c> when the specification is valid; otherwise <c>false</c>.</returns>
    private static bool TryParseEndpointSpec(string spec, ForwardKind kind, string[] parts, out ForwardSpec forward, out string? error)
    {
        forward = new ForwardSpec();
        error = null;

        // Three fields = implicit loopback bind; four = explicit bind first.
        if (parts.Length is not (3 or 4))
        {
            error = $"invalid forward '{spec}' (expected [bind:]port:host:hostport)";
            return false;
        }

        var bind = parts.Length == 4 ? parts[0] : string.Empty;
        var listenPortText = parts.Length == 4 ? parts[1] : parts[0];
        var destinationHost = parts[^2];
        var destinationPortText = parts[^1];

        if (!TryValidateBindAndListenPort(bind, listenPortText, out var listenPort, out error))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(destinationHost))
        {
            error = $"empty destination host in '{spec}'";
            return false;
        }

        // A destination port of 0 has no useful meaning for a fixed tunnel.
        if (!TryParsePort(destinationPortText, out var destinationPort) || destinationPort == 0)
        {
            error = $"invalid destination port '{destinationPortText}' (must be 1-65535)";
            return false;
        }

        forward = new ForwardSpec
        {
            Kind = kind,
            BindHost = bind,
            BoundPort = listenPort,
            DestinationHost = destinationHost,
            DestinationPort = destinationPort,
        };
        return true;
    }

    /// <summary>
    /// Validates bind address and parses the listen port.
    /// </summary>
    /// <param name="bind">Bind host/address value (empty means loopback default).</param>
    /// <param name="listenPortText">Listen port text.</param>
    /// <param name="listenPort">Parsed listen port.</param>
    /// <param name="error">Failure reason when validation fails.</param>
    /// <returns><c>true</c> when bind and port are valid; otherwise <c>false</c>.</returns>
    private static bool TryValidateBindAndListenPort(string bind, string listenPortText, out int listenPort, out string? error)
    {
        listenPort = 0;
        if (!ValidateBind(bind, out error))
        {
            return false;
        }

        if (!TryParsePort(listenPortText, out listenPort))
        {
            error = $"invalid listen port '{listenPortText}' (must be 0-65535)";
            return false;
        }

        return true;
    }

    /// <summary>Strict port parse: digits only, 0–65535. Listen port 0 = OS-assigned.</summary>
    private static bool TryParsePort(string value, out int port)
        => int.TryParse(value, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out port) && port is >= 0 and <= 65535;

    /// <summary>
    /// Empty bind is valid (loopback default); anything else must be a plain
    /// hostname/IP without whitespace, brackets, or colon (IPv6 ambiguity).
    /// </summary>
    private static bool ValidateBind(string bind, out string? error)
    {
        error = null;
        if (bind.Length == 0) return true;
        if (bind.Contains(':') || bind.Contains('[') || bind.Contains(']'))
        {
            error = $"ambiguous bind address '{bind}' (IPv6 bracket literals are not supported)";
            return false;
        }
        if (bind.Any(char.IsWhiteSpace))
        {
            error = $"invalid bind address '{bind}' (whitespace)";
            return false;
        }
        if (bind.All(char.IsDigit))
        {
            error = $"ambiguous bind address '{bind}' (use a hostname or IP; a bare number is the listen port)";
            return false;
        }
        return true;
    }
}
