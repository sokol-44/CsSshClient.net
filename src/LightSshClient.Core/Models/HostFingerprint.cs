namespace LightSshClient.Core.Models;

/// <summary>
/// A trusted server host-key entry persisted in <c>known_hosts.json</c>.
/// Implements the storage side of the Trust-On-First-Use (TOFU) pattern:
/// the fingerprint is recorded the first time a host is accepted and compared
/// on every later connection to detect man-in-the-middle key changes.
/// </summary>
/// <param name="Host">Remote hostname or IP as entered by the user.</param>
/// <param name="Port">TCP port; part of the identity together with <paramref name="Host"/>.</param>
/// <param name="KeyAlgorithm">Host key algorithm, e.g. <c>ssh-ed25519</c>.</param>
/// <param name="Sha256Fingerprint">Base64 SHA-256 fingerprint prefixed with <c>SHA256:</c>.</param>
/// <param name="TrustedAtUtc">When the user first accepted (or last re-accepted) this key.</param>
public sealed record HostFingerprint(
    string Host,
    int Port,
    string KeyAlgorithm,
    string Sha256Fingerprint,
    DateTimeOffset TrustedAtUtc);
