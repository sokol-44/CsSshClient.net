namespace LightSshClient.Core.Models;

public sealed record HostFingerprint(
    string Host,
    int Port,
    string KeyAlgorithm,
    string Sha256Fingerprint,
    DateTimeOffset TrustedAtUtc);
