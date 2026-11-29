namespace LightSshClient.Core.Models;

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
    /// Cipher preference order (0.1.3 CLI <c>-c</c>/<c>-o Ciphers=</c>); empty =
    /// transport-library default order. Non-secret metadata (algorithm names
    /// only). The transport validates names against its supported set.
    /// </summary>
    public IReadOnlyList<string> Ciphers { get; init; } = [];

    /// <summary>
    /// SSH agent endpoint selection (0.1.4, mirrors OpenSSH <c>IdentityAgent</c>):
    /// null = default resolution (SSH_AUTH_SOCK, else the Windows OpenSSH pipe);
    /// "none" = agent auth disabled; any other value = explicit endpoint path
    /// (named pipe or AF_UNIX socket). Non-secret metadata — a path, never keys.
    /// </summary>
    public string? IdentityAgent { get; init; }

    /// <summary>Comma-separated monospace font fallback chain for the terminal renderer.</summary>
    public string FontFamily { get; init; } = "Cascadia Mono, Consolas, Monospace";

    /// <summary>Terminal font size in device-independent pixels.</summary>
    public double FontSize { get; init; } = 14.0;

    /// <summary>Number of lines kept in the terminal scrollback buffer.</summary>
    public int ScrollbackLines { get; init; } = 5000;

    /// <summary>Timestamp of the last successful use, for sorting recently used sessions.</summary>
    public DateTimeOffset LastUsedUtc { get; init; } = DateTimeOffset.UtcNow;
}
