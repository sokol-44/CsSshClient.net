namespace CsSshClient.Core.Models;

/// <summary>
/// A saved or ad-hoc SSH connection profile persisted as non-secret metadata in
/// <c>sessions.json</c> (see <c>docs/prompt/0.1.0/01-core-contracts.md</c>).
/// Immutable record so profiles can be shared across threads and edited via <c>with</c>-expressions.
/// Security invariant: never add password or passphrase fields — secrets are prompted
/// interactively at connect time and must never be persisted.
/// </summary>
public sealed record SessionProfile
{
    /// <summary>Stable identity used to match saved profiles across sessions.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>User-visible display name in the saved-sessions list.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Remote hostname or IP address.</summary>
    public string Host { get; init; } = string.Empty;

    /// <summary>TCP port of the SSH server; defaults to the standard SSH port.</summary>
    public int Port { get; init; } = 22;

    /// <summary>Login user on the remote host.</summary>
    public string Username { get; init; } = string.Empty;

    /// <summary>
    /// Optional path to an OpenSSH or PuTTY <c>.ppk</c> private key file.
    /// Only the path is stored, never the key material or its passphrase.
    /// </summary>
    public string? PrivateKeyPath { get; init; }

    /// <summary>
    /// Ordered list of identity (private key) file paths (0.1.9 multi-identity).
    /// When empty, falls back to <see cref="PrivateKeyPath"/> for backward compat.
    /// Only paths are stored, never key material.
    /// </summary>
    public IReadOnlyList<string> IdentityFiles { get; init; } = [];

    /// <summary>
    /// OpenSSH <c>IdentitiesOnly</c> semantics (0.1.9): when true, only the
    /// configured identities are offered (no agent sweep).
    /// </summary>
    public bool IdentitiesOnly { get; init; }

    /// <summary>
    /// Returns the effective ordered identity list, migrating the legacy single
    /// <see cref="PrivateKeyPath"/> when <see cref="IdentityFiles"/> is empty.
    /// </summary>
    public IReadOnlyList<string> EffectiveIdentityFiles
    {
        get
        {
            if (IdentityFiles is { Count: > 0 } list) return list;
            // Legacy single-key migration: an unset path yields an empty list.
            return string.IsNullOrWhiteSpace(PrivateKeyPath) ? [] : [PrivateKeyPath!];
        }
    }

    /// <summary>
    /// Cipher preference order (0.1.3 CLI <c>-c</c>/<c>-o Ciphers=</c>); empty =
    /// transport-library default order. Non-secret metadata (algorithm names
    /// only). The transport validates names against its supported set.
    /// </summary>
    public IReadOnlyList<string> Ciphers { get; init; } = [];

    /// <summary>
    /// Key exchange preference order (0.1.33 CLI <c>-o KexAlgorithms=</c>); empty =
    /// transport-library default order. Non-secret algorithm names only.
    /// </summary>
    public IReadOnlyList<string> KexAlgorithms { get; init; } = [];

    /// <summary>
    /// MAC preference order (0.1.33 CLI <c>-o MACs=</c>); empty = transport-library
    /// default order. Non-secret algorithm names only.
    /// </summary>
    public IReadOnlyList<string> MACs { get; init; } = [];

    /// <summary>
    /// Host key preference order (0.1.33 CLI <c>-o HostKeyAlgorithms=</c>); empty =
    /// transport-library default order. Non-secret algorithm names only.
    /// </summary>
    public IReadOnlyList<string> HostKeyAlgorithms { get; init; } = [];

    /// <summary>
    /// SSH agent endpoint selection (0.1.4, mirrors OpenSSH <c>IdentityAgent</c>):
    /// null = default resolution (SSH_AUTH_SOCK, else the Windows OpenSSH pipe);
    /// "none" = agent auth disabled; any other value = explicit endpoint path
    /// (named pipe or AF_UNIX socket). Non-secret metadata — a path, never keys.
    /// </summary>
    public string? IdentityAgent { get; init; }

    /// <summary>Comma-separated monospace font fallback chain for the terminal renderer.</summary>
    /// <summary>0.1.37: bundled OFL face is the default so rendering does not depend on host fonts.</summary>
    public string FontFamily { get; init; } = "Inconsolata";

    /// <summary>Terminal font size in typographical points (PuTTY-style; 1 pt = 1/72 in). Converted to DIPs at the terminal control boundary.</summary>
    public double FontSize { get; init; } = 14.0;

    /// <summary>Number of lines kept in the terminal scrollback buffer.</summary>
    public int ScrollbackLines { get; init; } = 5000;

    /// <summary>
    /// SSH keepalive interval in seconds (0.1.6); 0 disables keepalives.
    /// Prevents NAT/firewall idle drops on quiet sessions. Non-secret metadata.
    /// </summary>
    public int KeepAliveInterval { get; init; } = 15;

    /// <summary>
    /// TCP/SSH connect timeout in seconds (0.1.6). Bounds enforced at parse
    /// time (CLI) and by the transport (1–3600). Non-secret metadata.
    /// </summary>
    public int ConnectTimeout { get; init; } = 10;

    /// <summary>
    /// Opt-in automatic reconnect after a transport drop (0.1.6); default off.
    /// NEVER applies to authentication failures or host-key mismatches — trust
    /// decisions stay manual (TOFU security invariant).
    /// </summary>
    public bool AutoReconnect { get; init; }

    /// <summary>
    /// Allow remote OSC 52 clipboard WRITE (0.1.7); default DENY (PuTTY-style
    /// security gate — a remote program must not silently overwrite the local
    /// clipboard). Denials log one diagnostic line. Non-secret metadata.
    /// </summary>
    public bool AllowOsc52Write { get; init; }

    /// <summary>
    /// Allow remote OSC 52 clipboard READ (0.1.7); default ALLOW (querying is
    /// lower-risk than overwriting; denied queries get an empty-payload reply
    /// so waiting apps don't hang). Non-secret metadata.
    /// </summary>
    public bool AllowOsc52Read { get; init; } = true;

    /// <summary>
    /// Answerback string transmitted on ENQ (0x05, 0.1.8). Empty (default) means
    /// ENQ is ignored. Non-secret metadata.
    /// </summary>
    public string Answerback { get; init; } = string.Empty;

    /// <summary>
    /// ProxyJump spec (0.1.11): <c>[user@]host[:port]</c>, comma-separated for multi-hop.
    /// Non-secret metadata.
    /// </summary>
    public string? ProxyJump { get; init; }

    /// <summary>
    /// SSH transport compression (0.1.17): none | zlib@openssh.com | zlib.
    /// Default none (backward-compatible load).
    /// </summary>
    public string Compression { get; init; } = "none";

    /// <summary>
    /// Hyperlink handling (0.1.10): OSC 8 + plain-URL detection. Default on.
    /// </summary>
    public bool LinkHandling { get; init; } = true;

    /// <summary>
    /// Local port forwards (0.1.34), in declaration order. Non-secret metadata:
    /// listen/destination addresses and ports only, never credentials.
    /// </summary>
    public IReadOnlyList<ForwardSpec> LocalForwards { get; init; } = [];

    /// <summary>Remote port forwards (0.1.34), in declaration order. Non-secret metadata.</summary>
    public IReadOnlyList<ForwardSpec> RemoteForwards { get; init; } = [];

    /// <summary>Dynamic (SOCKS) port forwards (0.1.34), in declaration order. Non-secret metadata.</summary>
    public IReadOnlyList<ForwardSpec> DynamicForwards { get; init; } = [];

    /// <summary>
    /// Gateway ports (0.1.34): allow non-loopback bind addresses for forwards;
    /// subject to server policy. Default off (safe loopback-only binding).
    /// </summary>
    public bool GatewayPorts { get; init; }

    /// <summary>
    /// Abort the connection when a requested forward fails to start (0.1.34).
    /// Default off: a failed forward is reported but does not kill the shell.
    /// </summary>
    public bool ExitOnForwardFailure { get; init; }

    /// <summary>
    /// Proxy type (0.1.34): "none" | "socks4" | "socks5" | "http". Default none.
    /// Non-secret metadata; the proxy password is never stored on this record.
    /// </summary>
    public string Proxy { get; init; } = "none";

    /// <summary>Proxy hostname/IP (0.1.34); null when no proxy is configured.</summary>
    public string? ProxyHost { get; init; }

    /// <summary>Proxy TCP port (0.1.34); 0 when no proxy is configured.</summary>
    public int ProxyPort { get; init; }

    /// <summary>Proxy username (0.1.34); null = anonymous. No password field by design.</summary>
    public string? ProxyUser { get; init; }

    /// <summary>
    /// SFTP/SCP operation timeout in seconds (0.1.35). Finite by default so a
    /// stalled transfer cannot hang the UI; the service clamps to 1–3600.
    /// Non-secret metadata (no credentials are ever stored on this record).
    /// </summary>
    public int TransferTimeoutSeconds { get; init; } = 30;

    /// <summary>
    /// SFTP/SCP transfer buffer size in bytes (0.1.35). Defaults match SSH.NET
    /// (SFTP 32768 / SCP 16384); the service clamps to 1024–1048576.
    /// </summary>
    public int TransferBufferSize { get; init; } = 32768;

    /// <summary>Timestamp of the last successful use, for sorting recently used sessions.</summary>
    public DateTimeOffset LastUsedUtc { get; init; } = DateTimeOffset.UtcNow;
}
