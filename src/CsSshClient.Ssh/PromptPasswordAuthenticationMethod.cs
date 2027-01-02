using CsSshClient.Core.Services;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace CsSshClient.Ssh;

/// <summary>
/// Password authentication with a lazily prompted secret (Decorator pattern over
/// <see cref="PasswordAuthenticationMethod"/>). SSH.NET's stock password method
/// requires the password at construction time, which would force a UI prompt even
/// when an earlier method (public key) succeeds. This wrapper defers the prompt to
/// <c>Authenticate</c> — i.e. only when the server actually selects "password" —
/// and never persists the secret (Core storage contract).
/// Needed because many servers offer only <c>publickey,password</c> and no
/// keyboard-interactive method.
/// </summary>
internal sealed class PromptPasswordAuthenticationMethod : AuthenticationMethod
{
    private readonly string _username;
    private readonly Func<string, bool, Task<string?>> _promptCallback;
    private PasswordAuthenticationMethod? _inner;

    /// <summary>Creates the method; no prompt happens until the server selects it.</summary>
    /// <param name="username">Login user on the remote host.</param>
    /// <param name="promptCallback">UI secret prompt (text, isSecret) → answer or null on cancel.</param>
    public PromptPasswordAuthenticationMethod(string username, Func<string, bool, Task<string?>> promptCallback)
        : base(username)
    {
        _username = username;
        _promptCallback = promptCallback;
    }

    /// <summary>SSH method name; must be "password" for server method negotiation.</summary>
    public override string Name => "password";

    /// <summary>
    /// Prompts for the password (synchronously bridging the async UI callback,
    /// as required by SSH.NET's synchronous authentication contract) and
    /// delegates to the stock password method.
    /// </summary>
    /// <param name="session">The SSH session being authenticated.</param>
    /// <returns>The server's authentication result.</returns>
    public override AuthenticationResult Authenticate(Session session)
    {
        // Spec F (level 1): the server selected password auth. Only the fact is
        // logged — the password value never reaches DebugLog (redaction by construction).
        DebugLog.Emit(DiagnosticLevel.Basic, $"server selected password authentication for '{_username}'; prompting");

        // Runs on an SSH.NET worker thread; block on the UI callback deliberately.
#pragma warning disable VSTHRD002 // SSH.NET authentication callback contract is synchronous on a worker thread
        var password = _promptCallback($"Password for {_username}:", true)
            .ConfigureAwait(false).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002

        if (password is null)
        {
            // Spec F (level 1): cancellation is a lifecycle event worth logging.
            DebugLog.Emit(DiagnosticLevel.Basic, "password prompt cancelled by user");
            // User cancelled: fail authentication instead of sending an empty guess.
            throw new SshAuthenticationException("Password prompt was cancelled.");
        }

        _inner = new PasswordAuthenticationMethod(_username, password);
        return _inner.Authenticate(session);
    }

    /// <summary>Disposes the wrapped method when one was created.</summary>
    /// <param name="disposing">True when called from Dispose (not the finalizer).</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner?.Dispose();
            _inner = null;
        }

        base.Dispose(disposing);
    }
}