namespace LightSshClient.Core.Models;

/// <summary>
/// Payload passed to <c>ISshSession.VerifyHostKeyCallback</c> when the UI must
/// confirm an unknown host key (TOFU first contact) or warn about a changed key
/// (possible man-in-the-middle attack).
/// </summary>
/// <param name="Host">Remote hostname or IP being connected to.</param>
/// <param name="Port">TCP port of the SSH server.</param>
/// <param name="KeyAlgorithm">Offered host key algorithm, e.g. <c>ssh-ed25519</c>.</param>
/// <param name="Sha256Fingerprint">Fingerprint of the key the server presented.</param>
/// <param name="IsKeyMismatch">
/// <c>true</c> when a previously trusted key exists but differs — the UI must show a
/// security warning rather than a routine first-connect prompt.
/// </param>
/// <param name="PreviousFingerprint">The stored fingerprint, when one exists.</param>
public sealed record HostKeyVerificationRequest(
    string Host,
    int Port,
    string KeyAlgorithm,
    string Sha256Fingerprint,
    bool IsKeyMismatch,
    string? PreviousFingerprint);

/// <summary>
/// The user's decision for a <see cref="HostKeyVerificationRequest"/>.
/// </summary>
public enum HostKeyDecision
{
    /// <summary>Abort the connection; do not trust the key.</summary>
    Reject,

    /// <summary>Allow this connection only; do not persist the fingerprint.</summary>
    AcceptOnce,

    /// <summary>Allow the connection and persist the fingerprint via <c>ISessionStorage</c> (TOFU).</summary>
    AcceptAndSave
}
