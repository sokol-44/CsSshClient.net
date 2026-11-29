namespace LightSshClient.Core.Models;

public sealed record HostKeyVerificationRequest(
    string Host,
    int Port,
    string KeyAlgorithm,
    string Sha256Fingerprint,
    bool IsKeyMismatch,
    string? PreviousFingerprint);

public enum HostKeyDecision
{
    Reject,
    AcceptOnce,
    AcceptAndSave
}
