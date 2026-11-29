namespace LightSshClient.Ssh.Agent;

/// <summary>Agent IPC transport kind (docs/project-prompts/0.1.4-add-agents.md §1–2).</summary>
public enum AgentTransportKind
{
    /// <summary>Win32 named pipe (Windows OpenSSH ssh-agent service, KeeAgent, …).</summary>
    NamedPipe,

    /// <summary>AF_UNIX domain socket (Linux/macOS agents; Windows 10+ OpenSSH port).</summary>
    UnixSocket,
}

/// <summary>
/// Resolved agent endpoint (spec §1 discovery). Pure value object produced by
/// <see cref="TryResolve"/>; no environment access happens here so the
/// precedence rules are unit-testable on any OS.
/// </summary>
public sealed record AgentEndpoint
{
    /// <summary>Windows OpenSSH default named pipe (service or compatible agent).</summary>
    public const string WindowsDefaultPipe = @"\\.\pipe\openssh-ssh-agent";

    /// <summary>IPC transport to use.</summary>
    public required AgentTransportKind Kind { get; init; }

    /// <summary>Pipe path (<c>\\.\pipe\name</c>) or AF_UNIX socket file path.</summary>
    public required string Path { get; init; }

    /// <summary>
    /// Resolves the endpoint per spec §1: <c>SSH_AUTH_SOCK</c> wins when set;
    /// otherwise Windows falls back to <see cref="WindowsDefaultPipe"/>.
    /// Environment isolation (spec §1): Cygwin/MSYS <c>SSH_AUTH_SOCK</c> values
    /// point at emulated socket FILES that are not AF_UNIX sockets — those are
    /// rejected with an actionable error instead of a hang.
    /// </summary>
    /// <param name="sshAuthSock">Raw <c>SSH_AUTH_SOCK</c> value (null/empty = unset).</param>
    /// <param name="isWindows">True on Windows (caller passes OperatingSystem.IsWindows()).</param>
    /// <param name="endpoint">Resolved endpoint on success.</param>
    /// <param name="error">Actionable failure reason; null on success.</param>
    /// <returns>True when an endpoint could be resolved.</returns>
    public static bool TryResolve(string? sshAuthSock, bool isWindows, out AgentEndpoint? endpoint, out string? error)
    {
        endpoint = null;
        error = null;

        if (!string.IsNullOrWhiteSpace(sshAuthSock))
        {
            var value = sshAuthSock.Trim();

            // Both Win32 (\\.\pipe\) and NT-object (//./pipe/) spellings occur
            // in the wild; normalize to the Win32 form the pipe client needs.
            if (value.StartsWith(@"\\.\pipe\", StringComparison.OrdinalIgnoreCase))
            {
                endpoint = new AgentEndpoint { Kind = AgentTransportKind.NamedPipe, Path = value };
                return true;
            }
            if (value.StartsWith("//./pipe/", StringComparison.OrdinalIgnoreCase))
            {
                endpoint = new AgentEndpoint
                {
                    Kind = AgentTransportKind.NamedPipe,
                    Path = @"\\.\pipe\" + value["//./pipe/".Length..],
                };
                return true;
            }

            if (isWindows)
            {
                // Cygwin/MSYS ssh-agent exports a socket-file path here; Windows
                // AF_UNIX cannot talk to it. Fail with guidance, not a hang.
                error = $"SSH_AUTH_SOCK='{value}' is not a Windows named pipe. " +
                        "Cygwin/MSYS agent sockets are not compatible with Windows OpenSSH; " +
                        "unset SSH_AUTH_SOCK to use the native agent pipe, or set it to a \\\\.\\pipe\\ path.";
                return false;
            }

            endpoint = new AgentEndpoint { Kind = AgentTransportKind.UnixSocket, Path = value };
            return true;
        }

        if (isWindows)
        {
            endpoint = new AgentEndpoint { Kind = AgentTransportKind.NamedPipe, Path = WindowsDefaultPipe };
            return true;
        }

        error = "SSH_AUTH_SOCK is not set (no agent endpoint on this platform).";
        return false;
    }
}