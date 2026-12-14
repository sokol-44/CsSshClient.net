using CsSshClient.Core.Models;

namespace CsSshClient.Core.CommandLine;

/// <summary>
/// Parsed command-line invocation (docs/project-prompts/0.1.3-add-command-line.md). Immutable
/// result of <see cref="CommandLineParser.TryParse"/>; BCL-only so the parser
/// is testable without Avalonia/SSH.NET. Only switches for already-implemented
/// features are accepted — everything else fails fast (see Temporary-todo/CsSshClient.net-todo/todo-command-line.md).
/// </summary>
public sealed record CommandLineOptions
{
    /// <summary>Target host from positional <c>[user@]host</c> or <c>-o HostName=</c>; null = open the GUI form.</summary>
    public string? Host { get; init; }

    /// <summary>Login user from <c>-l</c>, <c>user@host</c>, or <c>-o User=</c>.</summary>
    public string? Username { get; init; }

    /// <summary>TCP port from <c>-p</c> or <c>-o Port=</c>; default 22.</summary>
    public int Port { get; init; } = 22;

    /// <summary>First identity file from <c>-i</c> (OpenSSH or .ppk); null = interactive auth.</summary>
    public string? IdentityFile { get; init; }

    /// <summary>
    /// All identity files from repeated <c>-i</c>, in offer order (0.1.33).
    /// Replaces the previous last-wins behavior; empty when no <c>-i</c> was given.
    /// </summary>
    public IReadOnlyList<string> IdentityFiles { get; init; } = [];

    /// <summary>Cipher preference order from <c>-c</c>/<c>-o Ciphers=</c>; empty = library default order.</summary>
    public IReadOnlyList<string> Ciphers { get; init; } = [];

    /// <summary>Key exchange preference order from <c>-o KexAlgorithms=</c> (0.1.33); empty = library default.</summary>
    public IReadOnlyList<string> KexAlgorithms { get; init; } = [];

    /// <summary>MAC preference order from <c>-o MACs=</c> (0.1.33); empty = library default.</summary>
    public IReadOnlyList<string> MACs { get; init; } = [];

    /// <summary>Host key preference order from <c>-o HostKeyAlgorithms=</c> (0.1.33); empty = library default.</summary>
    public IReadOnlyList<string> HostKeyAlgorithms { get; init; } = [];

    /// <summary>
    /// Agent endpoint selection from <c>-o IdentityAgent=</c> (0.1.4):
    /// null = default (SSH_AUTH_SOCK → Windows pipe), "none" = disabled,
    /// other = explicit endpoint path. "SSH_AUTH_SOCK" literal maps to null.
    /// </summary>
    public string? IdentityAgent { get; init; }

    /// <summary>Verbosity from <c>-v/-vv/-vvv</c> (0 = off); feeds SshDiagnostics in Desktop.</summary>
    public int Verbosity { get; init; }

    /// <summary>
    /// Keepalive interval in seconds from <c>-o KeepAlive=</c> (0.1.6);
    /// null = profile default (15), 0 = keepalives off.
    /// </summary>
    public int? KeepAliveInterval { get; init; }

    /// <summary>
    /// Connect timeout in seconds from <c>-o ConnectTimeout=</c> (0.1.6);
    /// null = profile default (10).
    /// </summary>
    public int? ConnectTimeout { get; init; }

    /// <summary>
    /// Answerback string from <c>-o Answerback=</c> (0.1.8); null = profile default (empty).
    /// </summary>
    public string? Answerback { get; init; }

    /// <summary>
    /// Compression algorithm from <c>-o Compression=</c> (0.1.17): none | zlib@openssh.com | zlib.
    /// null = profile default (none).
    /// </summary>
    public string? Compression { get; init; }

    /// <summary>
    /// ProxyJump spec (0.1.11): <c>[user@]host[:port]</c>, comma-separated.
    /// </summary>
    public string? ProxyJump { get; init; }

    /// <summary>
    /// OpenSSH <c>IdentitiesOnly</c> from <c>-o IdentitiesOnly=</c> (0.1.33);
    /// null = profile default (agent sweep allowed), true = only configured keys.
    /// </summary>
    public bool? IdentitiesOnly { get; init; }

    /// <summary>Local forwards from repeated <c>-L</c> (0.1.34), in declaration order.</summary>
    public IReadOnlyList<ForwardSpec> LocalForwards { get; init; } = [];

    /// <summary>Remote forwards from repeated <c>-R</c> (0.1.34), in declaration order.</summary>
    public IReadOnlyList<ForwardSpec> RemoteForwards { get; init; } = [];

    /// <summary>Dynamic (SOCKS) forwards from repeated <c>-D</c> (0.1.34), in declaration order.</summary>
    public IReadOnlyList<ForwardSpec> DynamicForwards { get; init; } = [];

    /// <summary>
    /// Gateway ports from <c>-g</c> (0.1.34): allow non-loopback bind addresses.
    /// Server policy (<c>GatewayPorts</c>) still decides whether the bind succeeds.
    /// </summary>
    public bool GatewayPorts { get; init; }

    /// <summary>
    /// <c>-o ExitOnForwardFailure=</c> (0.1.34): abort the connection when a
    /// requested forward fails to start; null = profile default (false).
    /// </summary>
    public bool? ExitOnForwardFailure { get; init; }

    /// <summary>
    /// Proxy type from <c>-o Proxy=</c> (0.1.34): canonical "none" | "socks4" |
    /// "socks5" | "http". Default "none".
    /// </summary>
    public string Proxy { get; init; } = "none";

    /// <summary>Proxy hostname from <c>-o ProxyHost=</c>; null = no proxy.</summary>
    public string? ProxyHost { get; init; }

    /// <summary>Proxy TCP port from <c>-o ProxyPort=</c>; required when a proxy is enabled.</summary>
    public int? ProxyPort { get; init; }

    /// <summary>Proxy username from <c>-o ProxyUser=</c>; null = anonymous. Password is prompted, never CLI/persisted.</summary>
    public string? ProxyUser { get; init; }

    /// <summary><c>-V</c>: print the client version and exit without opening a window.</summary>
    public bool ShowVersion { get; init; }

    /// <summary>
    /// 0.1.36 long-only <c>--no-tabs</c>: hide the tab strip and keep exactly one
    /// connection form / terminal in the window. No short alias by design.
    /// </summary>
    public bool NoTabs { get; init; }

    /// <summary>
    /// 0.1.38 T5 / 0.2.6: seconds after startup at which the shared dump-and-exit
    /// handler fires; null = no watchdog. Diagnostic-only, never persisted.
    /// </summary>
    public int? WatchdogTimeout { get; init; }

    /// <summary>
    /// 0.1.38 T5: write a state dump on an unhandled exception before the
    /// process terminates. Diagnostic-only, never persisted.
    /// </summary>
    public bool CrashDump { get; init; }

    /// <summary>
    /// 0.2.6: crash dump mode override (off|managed|native|managed+native).
    /// Null means use config/default resolution.
    /// </summary>
    public string? CrashDumpMode { get; init; }

    /// <summary>
    /// 0.2.6: dump directory override for this run.
    /// </summary>
    public string? DumpDir { get; init; }

    /// <summary>
    /// 0.1.40 T1: <c>--foreground</c> attaches to the invoking console and turns
    /// on crash dumps + the persistent log at verbosity level 1. Diagnostic-only,
    /// never persisted.
    /// </summary>
    public bool Foreground { get; init; }

    /// <summary>
    /// 0.1.40 T1: <c>--log-file[=&lt;path&gt;]</c>. Null = no log file. A bare
    /// switch stores <see cref="DefaultLogFileMarker"/> (resolved to a
    /// timestamped name under the dump directory at startup, never by the
    /// parser); an explicit value is used verbatim. Empty is rejected by the
    /// parser, so the empty string never appears here.
    /// </summary>
    public string? LogFile { get; init; }

    /// <summary>
    /// 0.1.40 T1: dev-only <c>--test-crash=ui|bg|task</c>; null = off. Never
    /// persisted.
    /// </summary>
    public TestCrashKind? TestCrash { get; init; }

    /// <summary>
    /// 0.1.40 T1: <c>-h</c>/<c>--help</c> prints the usage text and exits 0
    /// before any validation or Avalonia bootstrap.
    /// </summary>
    public bool ShowHelp { get; init; }

    /// <summary>
    /// 0.1.40 T1: marker stored in <see cref="LogFile"/> for a bare
    /// <c>--log-file</c>. Uses a NUL prefix so it can never collide with a real
    /// path on any supported platform.
    /// </summary>
    public const string DefaultLogFileMarker = "\0default";

    /// <summary>
    /// True when crash handlers must be installed: explicit <c>--crash-dump</c>,
    /// or implied by <c>--foreground</c> / <c>--test-crash</c>.
    /// </summary>
    public bool EffectiveCrashDump => CrashDump || !string.IsNullOrWhiteSpace(CrashDumpMode) || Foreground || TestCrash is not null;

    /// <summary>
    /// True when a session log must be written: explicit <c>--log-file</c>, or
    /// implied by <c>--foreground</c> / <c>--test-crash</c>.
    /// </summary>
    public bool EffectiveLogFile => LogFile is not null || Foreground || TestCrash is not null;

    /// <summary>
    /// Diagnostics threshold actually applied: <c>-v</c>/<c>-vv</c>/<c>-vvv</c>,
    /// but never below level 1 while <c>--foreground</c> is active.
    /// </summary>
    public int EffectiveVerbosity => Math.Max(Verbosity, Foreground ? 1 : 0);

    /// <summary>
    /// True when enough target info exists to auto-connect (host AND user).
    /// Host-only invocations pre-fill the form and wait for the user.
    /// </summary>
    public bool CanAutoConnect => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(Username);

    /// <summary>
    /// Builds the connection profile for the transport layer (non-secret
    /// metadata only; secrets are prompted at connect time).
    /// </summary>
    public SessionProfile ToProfile() => new()
    {
        Host = Host ?? string.Empty,
        Port = Port,
        Username = Username ?? string.Empty,
        PrivateKeyPath = IdentityFile,
        IdentityFiles = IdentityFiles,
        IdentitiesOnly = IdentitiesOnly ?? false,
        Ciphers = Ciphers,
        KexAlgorithms = KexAlgorithms,
        MACs = MACs,
        HostKeyAlgorithms = HostKeyAlgorithms,
        IdentityAgent = IdentityAgent,
        // 0.1.6: null keeps the record defaults (15 s keepalive / 10 s timeout).
        KeepAliveInterval = KeepAliveInterval ?? 15,
        ConnectTimeout = ConnectTimeout ?? 10,
        Answerback = Answerback ?? string.Empty,
        ProxyJump = ProxyJump,
        Compression = Compression ?? "none",
        LocalForwards = LocalForwards,
        RemoteForwards = RemoteForwards,
        DynamicForwards = DynamicForwards,
        GatewayPorts = GatewayPorts,
        ExitOnForwardFailure = ExitOnForwardFailure ?? false,
        Proxy = Proxy,
        ProxyHost = ProxyHost,
        ProxyPort = ProxyPort ?? 0,
        ProxyUser = ProxyUser,
        Name = CanAutoConnect ? $"{Username}@{Host}" : string.Empty,
    };
}

