using CsSshClient.Core.Services;
using Renci.SshNet.Common;

namespace CsSshClient.Ssh;

/// <summary>
/// Bridges SSH.NET keyboard-interactive authentication prompts to the UI's
/// <c>ISshSession.PromptSecretCallback</c> (Adapter pattern). Extracted from
/// <see cref="SshNetSession"/> as an internal static helper so the prompt
/// semantics (secret masking, cancel behavior) are unit-testable without a
/// live SSH server — SSH.NET's prompt event args are publicly constructible.
/// </summary>
internal static class AuthenticationPromptBridge
{
    /// <summary>
    /// Upper bound on a single server prompt shown to the UI (checklist §7
    /// DoS limits). A hostile server could send megabytes of prompt text;
    /// truncate for display — the answer is still sent in full.
    /// </summary>
    internal const int MaxPromptLength = 4096;

    /// <summary>
    /// Answers every prompt in <paramref name="e"/> by invoking the UI callback.
    /// Runs on an SSH.NET worker thread, so the async callback is awaited
    /// synchronously (the SSH.NET event contract is synchronous).
    /// </summary>
    /// <param name="e">Prompts sent by the server (password, OTP, etc.).</param>
    /// <param name="callback">UI prompt callback; arguments are prompt text and isSecret.</param>
    /// <exception cref="SshAuthenticationException">
    /// No callback is configured — fail closed rather than answering blindly.
    /// </exception>
    public static void Respond(AuthenticationPromptEventArgs e, Func<string, bool, Task<string?>>? callback)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (callback is null)
        {
            throw new SshAuthenticationException("No prompt callback configured for interactive authentication.");
        }

        foreach (var prompt in e.Prompts)
        {
            // IsEchoed=false means the server wants hidden input (password/OTP);
            // the UI must mask it. Echoed prompts (e.g. "confirm username") are plain text.
            // Bound the displayed text (DoS limit); truncation is display-only.
            var request = prompt.Request.Length > MaxPromptLength
                ? prompt.Request[..MaxPromptLength] + "…"
                : prompt.Request;

            // Spec F (level 2): prompt text (bounded like the UI display) + count.
            // Server prompt text is public information; the user's RESPONSE is
            // never logged at any level (redaction by construction).
            DebugLog.Emit(DiagnosticLevel.Detailed,
                $"keyboard-interactive: {e.Prompts.Count} prompt(s): {request}");
            // SSH.NET keyboard-interactive event contract is synchronous on a worker thread.
#pragma warning disable VSTHRD002
            var response = callback(request, !prompt.IsEchoed)
                .ConfigureAwait(false).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002

            // A null response (user cancelled) becomes an empty answer, which the
            // server treats as an authentication failure — the desired cancel behavior.
            // Secrets are never persisted anywhere (Core storage contract).
            prompt.Response = response ?? string.Empty;
        }
    }
}