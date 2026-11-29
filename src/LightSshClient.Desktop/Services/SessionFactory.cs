using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Ssh;
using LightSshClient.Terminal.Bridge;
using XtermSharp;

namespace LightSshClient.Desktop.Services;

/// <summary>
/// Factory seam between Desktop and the transport/terminal layers (composition
/// root helper). Keeps ViewModel constructors free of concrete Ssh/Terminal
/// types so headless tests can substitute fakes.
/// </summary>
public interface ISessionFactory
{
    /// <summary>Creates one connected-lifecycle bundle: SSH session + bridge wired to storage-backed TOFU.</summary>
    /// <param name="profile">Connection metadata (host/port/user/key path).</param>
    SessionBundle Create(SessionProfile profile);
}

/// <summary>
/// One session's transport + terminal engine pair. The ViewModel owns disposal
/// (session first is NOT required — bridge detaches events, then session disposes).
/// </summary>
/// <param name="Session">SSH transport; callbacks must be set before ConnectAsync.</param>
/// <param name="Bridge">Terminal engine adapter, already attached to <paramref name="Session"/>.</param>
public sealed record SessionBundle(ISshSession Session, TerminalBridge Bridge);

/// <summary>
/// Production factory (composition root): SshNetSession + KnownHostsVerifier +
/// TerminalBridge with profile-derived terminal options.
/// </summary>
public sealed class SessionFactory : ISessionFactory
{
    private readonly ISessionStorage _storage;

    /// <summary>Creates the factory over the shared JSON storage.</summary>
    /// <param name="storage">Profile/known-hosts persistence.</param>
    public SessionFactory(ISessionStorage storage) => _storage = storage;

    /// <inheritdoc/>
    public SessionBundle Create(SessionProfile profile)
    {
        var session = new SshNetSession
        {
            HostKeyVerifier = new KnownHostsVerifier(_storage)
        };
        var bridge = new TerminalBridge(new TerminalOptions
        {
            Cols = 80,
            Rows = 24,
            Scrollback = profile.ScrollbackLines,
            ConvertEol = false,
            TermName = "xterm-256color",
            // 0.1.7: per-profile OSC 52 security gates (write default deny).
            AllowOsc52Write = profile.AllowOsc52Write,
            AllowOsc52Read = profile.AllowOsc52Read,
            // 0.1.8: answerback string (ENQ).
            Answerback = profile.Answerback,
            LinkHandling = profile.LinkHandling
        });
        bridge.Attach(session);
        return new SessionBundle(session, bridge);
    }
}