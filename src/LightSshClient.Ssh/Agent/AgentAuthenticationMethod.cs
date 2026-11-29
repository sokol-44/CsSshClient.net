using LightSshClient.Core.Services;
using Renci.SshNet;

namespace LightSshClient.Ssh.Agent;

/// <summary>
/// Publickey authentication backed by agent identities (0.1.4). Subclasses
/// SSH.NET's <see cref="PrivateKeyAuthenticationMethod"/> so ALL session
/// messaging stays in the library (no reflection into internal Session APIs).
/// The only addition: an agent failure while signing (key removed mid-auth,
/// confirmation denied, agent died) becomes <see cref="AuthenticationResult.Failure"/>
/// instead of aborting the whole connect — SSH.NET's ClientAuthentication does
/// NOT catch exceptions from auth methods, so an unguarded throw would kill
/// the fallback to keyfile/password auth (spec §4 graceful fallback).
/// Safety: the base class always calls Sign BEFORE SendMessage, so a thrown
/// sign request never leaves an in-flight USERAUTH reply that could confuse
/// the next authentication method.
/// </summary>
public sealed class AgentAuthenticationMethod : PrivateKeyAuthenticationMethod
{
    /// <summary>Creates agent publickey auth for the user.</summary>
    /// <param name="username">Remote login user.</param>
    /// <param name="source">Agent-backed key source (owned by the session, not by this method).</param>
    public AgentAuthenticationMethod(string username, AgentPrivateKeySource source)
        : base(username, source)
    {
    }

    /// <summary>
    /// Runs the base publickey flow; agent-side failures degrade to a normal
    /// auth failure so the next method (keyfile, keyboard-interactive,
    /// password) is tried.
    /// </summary>
    /// <param name="session">Connected SSH.NET session (library-driven).</param>
    public override AuthenticationResult Authenticate(Session session)
    {
        try
        {
            return base.Authenticate(session);
        }
        catch (SshAgentException ex)
        {
            // Spec §3 "handle agent-side rejections cleanly": log and let the
            // caller fall through. No secret material in agent errors.
            DebugLog.Emit(DiagnosticLevel.Basic, $"agent authentication failed: {ex.Message}");
            return AuthenticationResult.Failure;
        }
    }
}