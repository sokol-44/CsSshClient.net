using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet.Common;

namespace CsSshClient.Ssh;

/// <summary>
/// Shared Trust-On-First-Use host-key decision for every SSH.NET transport
/// created for one session — the terminal shell (0.1.2), ProxyJump hops
/// (0.1.34) and the independent SFTP/SCP clients (0.1.35). Extracted so a
/// secondary transport can never bypass the terminal's trust decision.
/// </summary>
internal static class HostKeyDecisionHelper
{
    /// <summary>
    /// Applies the TOFU decision to one SSH.NET <see cref="HostKeyEventArgs"/>.
    /// Runs on an SSH.NET worker thread, so async UI decisions are awaited
    /// synchronously (same contract as the terminal's original handler).
    /// </summary>
    /// <param name="profile">Host/port used to key the known-hosts store.</param>
    /// <param name="e">SSH.NET event carrying the offered key.</param>
    /// <param name="verifier">TOFU verifier; null means callback-only.</param>
    /// <param name="callback">UI confirmation callback; null fails closed.</param>
    /// <param name="log">Diagnostic sink (default: <see cref="DebugLog"/>).</param>
    internal static void Apply(
        SessionProfile profile,
        HostKeyEventArgs e,
        KnownHostsVerifier? verifier,
        Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? callback,
        Action<DiagnosticLevel, string>? log = null)
    {
        var emit = log ?? ((level, message) => DebugLog.Emit(level, message));

        if (verifier is not null)
        {
            // SSH.NET host-key handler is synchronous and runs on a worker thread;
            // the UI callback is awaited there by SSH.NET contract.
#pragma warning disable VSTHRD002
            e.CanTrust = verifier
                .VerifyAsync(profile.Host, profile.Port, e, callback)
                .ConfigureAwait(false).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
            // Spec E (level 1): final decision (TOFU detail logged by the verifier).
            emit(DiagnosticLevel.Basic,
                $"{profile.Host}:{profile.Port} host key {e.HostKeyName}: {(e.CanTrust ? "accepted" : "REJECTED")}");
            return;
        }

        // No verifier: ask the UI directly (AcceptOnce semantics, nothing persisted).
        if (callback is null)
        {
            e.CanTrust = false; // fail closed: never trust silently without a decision path
            return;
        }

        var request = new HostKeyVerificationRequest(
            profile.Host,
            profile.Port,
            e.HostKeyName,
            $"SHA256:{Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(e.HostKey)).TrimEnd('=')}",
            IsKeyMismatch: false,
            PreviousFingerprint: null);

#pragma warning disable VSTHRD002 // SSH.NET host-key callback contract is synchronous on a worker thread
        var decision = callback(request).ConfigureAwait(false).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
        e.CanTrust = decision != HostKeyDecision.Reject;
        // Spec E (level 1): fingerprint + decision, no verifier configured.
        emit(DiagnosticLevel.Basic,
            $"{profile.Host}:{profile.Port} host key {e.HostKeyName} {request.Sha256Fingerprint}: {decision}");
    }
}
