using System.Security.Cryptography;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet.Common;

namespace CsSshClient.Ssh;

/// <summary>
/// Trust-On-First-Use (TOFU) host-key verifier backed by <see cref="ISessionStorage"/>
/// (<c>known_hosts.json</c>). Decision matrix (docs/prompt/0.1.0/02 §3):
/// known + matching fingerprint → trust silently;
/// known + different fingerprint → MITM warning, trust only on explicit acceptance;
/// unknown host → first-use prompt, persist on AcceptAndSave.
/// Thread-safe: storage serializes its own I/O; this class keeps an in-memory
/// cache guarded by a lock so repeated connections skip disk reads.
/// </summary>
public sealed class KnownHostsVerifier(ISessionStorage storage)
{
    private readonly Lock _cacheLock = new();
    private Dictionary<(string Host, int Port), HostFingerprint>? _cache;

    /// <summary>
    /// Verifies a server host key during the SSH key exchange. Thin SSH.NET adapter:
    /// extracts algorithm + fingerprint from the event args and delegates to the
    /// transport-agnostic overload (which is also the unit-test seam).
    /// Called from <c>SshClient.HostKeyReceived</c> on an SSH.NET thread.
    /// </summary>
    /// <param name="host">Host being connected to (as entered by the user).</param>
    /// <param name="port">TCP port of the server.</param>
    /// <param name="e">SSH.NET event args carrying the offered host key.</param>
    /// <param name="userCallback">
    /// UI decision callback for unknown or changed keys. When null, unknown and
    /// mismatched keys are rejected (fail closed).
    /// </param>
    /// <returns><c>true</c> when the connection may proceed.</returns>
    public Task<bool> VerifyAsync(string host, int port, HostKeyEventArgs e,
        Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? userCallback)
        => VerifyAsync(host, port, e.HostKeyName, ComputeFingerprint(e.HostKey), userCallback);

    /// <summary>
    /// Transport-agnostic TOFU decision (docs/prompt/0.1.0/02 §3): compares the offered
    /// fingerprint against <c>known_hosts.json</c> and consults the UI on first
    /// contact or key change. Kept free of SSH.NET types so it is unit-testable
    /// without a live server or real key-exchange objects.
    /// </summary>
    /// <param name="host">Host being connected to (as entered by the user).</param>
    /// <param name="port">TCP port of the server.</param>
    /// <param name="keyAlgorithm">Offered host key algorithm, e.g. <c>ssh-ed25519</c>.</param>
    /// <param name="sha256Fingerprint">Fingerprint of the offered key (<c>SHA256:...</c>).</param>
    /// <param name="userCallback">UI decision callback; null fails closed on unknown/changed keys.</param>
    /// <returns><c>true</c> when the connection may proceed.</returns>
    public async Task<bool> VerifyAsync(string host, int port, string keyAlgorithm, string sha256Fingerprint,
        Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? userCallback)
    {
        var stored = await FindAsync(host, port).ConfigureAwait(false);

        // Case 1: known host, key unchanged — silent trust, no prompt.
        if (stored is not null && string.Equals(stored.Sha256Fingerprint, sha256Fingerprint, StringComparison.Ordinal))
        {
            // Spec E (level 1): known_hosts match outcome.
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"{host}:{port} host key {keyAlgorithm} {sha256Fingerprint}: known_hosts match, trusted");
            return true;
        }

        // Case 2/3: MITM warning (stored differs) or first contact (nothing stored).
        // Without a UI decision path we must fail closed.
        if (userCallback is null)
        {
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"{host}:{port} host key {keyAlgorithm}: {(stored is null ? "unknown" : "MISMATCH")}, no decision path — rejected");
            return false;
        }

        // Spec E (level 1): first-use vs mismatch, with both fingerprints on mismatch.
        DebugLog.Emit(DiagnosticLevel.Basic, stored is null
            ? $"{host}:{port} host key {keyAlgorithm} {sha256Fingerprint}: first use, prompting"
            : $"{host}:{port} host key {keyAlgorithm} {sha256Fingerprint}: MISMATCH (stored {stored.Sha256Fingerprint}), prompting");

        var request = new HostKeyVerificationRequest(
            host,
            port,
            keyAlgorithm,
            sha256Fingerprint,
            IsKeyMismatch: stored is not null,
            PreviousFingerprint: stored?.Sha256Fingerprint);

        var decision = await userCallback(request).ConfigureAwait(false);
        // Spec E (level 1): the user's TOFU decision.
        DebugLog.Emit(DiagnosticLevel.Basic, $"{host}:{port} host key decision: {decision}");

        switch (decision)
        {
            case HostKeyDecision.AcceptAndSave:
                // Persist the new trust anchor (upsert by host+port) and refresh the cache.
                var entry = new HostFingerprint(host, port, keyAlgorithm, sha256Fingerprint, DateTimeOffset.UtcNow); // DevSkim: ignore DS197836 - hashes key fingerprint bytes, not time value
                await storage.SaveKnownHostAsync(entry).ConfigureAwait(false);
                lock (_cacheLock)
                {
                    _cache?[Key(host, port)] = entry;
                }

                return true;

            case HostKeyDecision.AcceptOnce:
                // Trust for this connection only; deliberately not persisted.
                return true;

            // Reject (and any unknown decision): deny the connection.
            default:
                return false;
        }
    }

    /// <summary>
    /// Computes the OpenSSH-style SHA-256 fingerprint:
    /// <c>SHA256:</c> + unpadded base64 of the raw host key hash.
    /// </summary>
    public static string ComputeFingerprint(byte[] hostKey)
        => $"SHA256:{Convert.ToBase64String(SHA256.HashData(hostKey)).TrimEnd('=')}";

    /// <summary>Looks up a stored fingerprint, loading the cache from disk on first use.</summary>
    private async Task<HostFingerprint?> FindAsync(string host, int port)
    {
        lock (_cacheLock)
        {
            if (_cache is not null)
            {
                return _cache.GetValueOrDefault(Key(host, port));
            }
        }

        // Load outside the lock (async I/O must never run under a Lock).
        var knownHosts = await storage.LoadKnownHostsAsync().ConfigureAwait(false);

        lock (_cacheLock)
        {
            // Another caller may have populated the cache meanwhile; keep theirs.
            _cache ??= knownHosts.ToDictionary(entry => Key(entry.Host, entry.Port));
            return _cache.GetValueOrDefault(Key(host, port));
        }
    }

    /// <summary>Cache key: DNS names are case-insensitive, port is part of identity.</summary>
    private static (string, int) Key(string host, int port)
        => (host.ToLowerInvariant(), port);
}
