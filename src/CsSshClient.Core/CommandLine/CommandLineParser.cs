using CsSshClient.Core.Models;

namespace CsSshClient.Core.CommandLine;

/// <summary>
/// OpenSSH/Dropbear-style CLI parser (docs/project-prompts/0.1.3-add-command-line.md),
/// BCL-only. Pure function: no environment, no I/O — Desktop's Program.Main
/// applies the result. Design decisions (recommended actions, user directive):
/// unsupported-but-recognized switches (-A -b -f -N -s -T -t) and unknown
/// switches FAIL FAST with a message (exit 2 in Desktop) instead of being
/// silently ignored — a typo'd flag must never look like it took effect.
/// 0.1.36 adds long-only <c>--no-tabs</c> (single connection); no short alias.
/// 0.1.34 adds the forwarding switches (-L/-R/-D/-g); their specs are validated
/// here (syntax/ranges) and executed by the Ssh layer. Arguments after the host
/// are rejected: this client has no
/// remote-exec support (architecture scope).
/// Precedence: explicit flags (-l/-p/-i/-c) override -o values regardless of
/// order; later -o wins over earlier -o; positional user@ overrides -o User
/// but not explicit -l.
/// </summary>
public static class CommandLineParser
{
    /// <summary>
    /// Spec switches recognized but NOT implemented (feature gaps). Mapping to
    /// the reason shown in the error; full register: Temporary-todo/CsSshClient.net-todo/todo-command-line.md.
    /// </summary>
    private static readonly Dictionary<string, string> UnsupportedSwitches = new(StringComparer.Ordinal)
    {
        ["-A"] = "agent forwarding (SSH agent support arrives in 0.1.4)",
        ["-b"] = "local bind address (use [bind:] inside -L/-R/-D instead)",
        ["-f"] = "background/fork mode (GUI client)",
        ["-N"] = "no-shell mode (GUI terminal always opens a shell)",
        ["-s"] = "subsystem request (no sftp/exec support)",
        ["-T"] = "PTY disable (GUI terminal always allocates a PTY)",
        ["-t"] = "PTY force (GUI terminal always allocates a PTY)",
    };

    /// <summary>-o keys accepted (ssh_config-style subset for implemented features).</summary>
    private static readonly HashSet<string> SupportedOptionKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "HostName", "Port", "User", "Cipher", "Ciphers", "KexAlgorithms", "MACs", "HostKeyAlgorithms",
        "IdentityFile", "IdentitiesOnly", "Compression", "StrictHostKeyChecking", "IdentityAgent",
        "KeepAlive", "ConnectTimeout", "Answerback", "ProxyJump", "ExitOnForwardFailure",
        "Proxy", "ProxyHost", "ProxyPort", "ProxyUser",
    };

    /// <summary>
    /// Parses <paramref name="args"/> into options or a human-readable error.
    /// Never throws; every failure path returns false with <paramref name="error"/> set.
    /// </summary>
    /// <param name="args">Process arguments (without the executable name).</param>
    /// <param name="options">Parsed options on success.</param>
    /// <param name="error">Failure reason on error; null on success.</param>
    /// <returns>True when the invocation is valid.</returns>
    public static bool TryParse(string[] args, out CommandLineOptions options, out string? error)
    {
        ArgumentNullException.ThrowIfNull(args);

        // 0.1.40 T1: -h/--help short-circuits EVERYTHING (even a bad switch or a
        // bad value after it) so `CsSshClient --help -Z` still prints usage and
        // exits 0. `--` ends switch scanning, so a literal host named "--help"
        // stays addressable after it.
        foreach (var candidate in args)
        {
            if (candidate == "--") break;
            if (candidate is "-h" or "--help")
            {
                options = new CommandLineOptions { ShowHelp = true };
                error = null;
                return true;
            }
        }

        options = new CommandLineOptions();
        error = null;

        string? host = null, user = null, identity = null;
        // 0.1.33: repeated -i accumulates in offer order (OpenSSH IdentityFile parity).
        var identities = new List<string>();
        var port = 22;
        var verbosity = 0;
        var showVersion = false;
        var noTabs = false;
        var ciphers = new List<string>();
        // Explicit-flag tracking implements the precedence rule (flags > -o).
        bool flagUser = false, flagPort = false, flagCipher = false;
        // -o accumulations applied only where no explicit flag exists.
        string? optHost = null, optUser = null;
        int? optPort = null;
        List<string>? optCiphers = null;
        // 0.1.33: algorithm preference lists (no explicit-flag counterpart; later -o wins).
        List<string>? optKex = null, optMacs = null, optHostKeys = null;
        // IdentityAgent: sentinel distinguishes "not given" from explicit default.
        string? optIdentityAgent = null;
        var identityAgentSet = false;
        string? optAnswerback = null;
        var answerbackSet = false;
        string? optProxyJump = null;
        var proxyJumpSet = false;
        // 0.1.33: IdentitiesOnly=yes limits auth to configured -i paths (no agent sweep).
        bool? optIdentitiesOnly = null;
        string? optCompression = null;
        var compressionSet = false;
        // 0.1.6: keepalive / connect-timeout overrides (null = profile default).
        int? optKeepAlive = null, optConnectTimeout = null;
        // 0.1.34: forwarding specs accumulate in declaration order; -g is a
        // boolean bind-policy flag, ExitOnForwardFailure a transport policy.
        var localForwards = new List<ForwardSpec>();
        var remoteForwards = new List<ForwardSpec>();
        var dynamicForwards = new List<ForwardSpec>();
        var gatewayPorts = false;
        bool? optExitOnForwardFailure = null;
        // 0.1.34 T3: proxy metadata (password is NEVER accepted here — argv is
        // world-readable; it is prompted at connect time instead).
        string? optProxy = null, optProxyHost = null, optProxyUser = null;
        int? optProxyPort = null;
        var endOfSwitches = false;
        // 0.1.38 T5: bounded self-dump and crash-dump are process diagnostics,
        // never part of SessionProfile (so never persisted to sessions.json).
        int? watchdogTimeout = null;
        var crashDump = false;
        // 0.1.40 T1: foreground console mode, persistent log, and the dev-only
        // synthetic crash selector. Same rule: process diagnostics only.
        var foreground = false;
        string? logFile = null;
        TestCrashKind? testCrash = null;
        // 0.2.6: diagnostics mode overrides.
        string? crashDumpMode = null;
        string? dumpDir = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];

            // After `--` or the positional host, only the host itself may remain.
            if (endOfSwitches || !arg.StartsWith('-') || arg == "-")
            {
                if (host is not null)
                {
                    // Only one positional target is allowed; extra args would be
                    // a remote command in OpenSSH — not supported here.
                    error = endOfSwitches
                        ? $"unexpected argument '{arg}' after '--' (one host only)"
                        : $"unexpected argument '{arg}' after host (remote commands are not supported; see Temporary-todo/CsSshClient.net-todo/todo-command-line.md)";
                    return false;
                }

                // Positional [user@]host — OpenSSH target syntax.
                var at = arg.LastIndexOf('@');
                if (at >= 0)
                {
                    host = arg[(at + 1)..];
                    // Positional user beats -o User but not explicit -l.
                    if (!flagUser)
                    {
                        user = arg[..at];
                    }
                    if (string.IsNullOrEmpty(user) && !flagUser)
                    {
                        error = "empty username in user@host";
                        return false;
                    }
                }
                else
                {
                    host = arg;
                }

                if (string.IsNullOrWhiteSpace(host))
                {
                    error = "empty host";
                    return false;
                }
                continue;
            }

            if (arg == "--")
            {
                endOfSwitches = true;
                continue;
            }

            // Recognized-but-unimplemented spec switches: explicit failure.
            if (UnsupportedSwitches.TryGetValue(arg, out var reason))
            {
                error = $"{arg} is not supported: {reason} (see Temporary-todo/CsSshClient.net-todo/todo-command-line.md)";
                return false;
            }

            switch (arg)
            {
                case "-V":
                    showVersion = true;
                    continue;

                case "--no-tabs":
                    // 0.1.36: boolean mode switch; repetition is idempotent.
                    noTabs = true;
                    continue;

                case "--crash-dump":
                    // 0.1.38 T5 / 0.2.6: dump state on an unhandled crash.
                    crashDump = true;
                    crashDumpMode ??= "managed";
                    continue;

                case "--dump-dir":
                    if (i + 1 >= args.Length)
                    {
                        error = "--dump-dir requires a path";
                        return false;
                    }
                    dumpDir = args[++i];
                    if (string.IsNullOrWhiteSpace(dumpDir))
                    {
                        error = "--dump-dir requires a non-empty path";
                        return false;
                    }
                    continue;

                case "--foreground":
                    // 0.1.40 T1: attach console + imply dump/log/verbosity.
                    foreground = true;
                    continue;

                case "--log-file":
                    // Bare form: resolve the timestamped default at startup.
                    logFile = CommandLineOptions.DefaultLogFileMarker;
                    continue;

                case "-v":
                case "-vv":
                case "-vvv":
                    // OpenSSH-style stacked verbosity; max wins.
                    verbosity = Math.Max(verbosity, arg.Length - 1);
                    continue;

                case "-l":
                case "-p":
                case "-i":
                case "-c":
                case "-o":
                case "-L":
                case "-R":
                case "-D":
                    // Value-taking switches: consume the next argument.
                    if (i + 1 >= args.Length)
                    {
                        error = $"{arg} requires a value";
                        return false;
                    }
                    var value = args[++i];
                    switch (arg)
                    {
                        case "-l":
                            if (string.IsNullOrWhiteSpace(value)) { error = "-l requires a non-empty username"; return false; }
                            user = value;
                            flagUser = true;
                            break;
                        case "-p":
                            if (!TryParsePort(value, out var p)) { error = $"invalid port '{value}' (must be 1-65535)"; return false; }
                            port = p;
                            flagPort = true;
                            break;
                        case "-i":
                            if (string.IsNullOrWhiteSpace(value)) { error = "-i requires a key file path"; return false; }
                            // 0.1.33: accumulate, do not overwrite (last-wins was 0.1.3 behavior).
                            identities.Add(value);
                            identity ??= value; // first path keeps the legacy single-key field/UI hint
                            break;
                        case "-c":
                            if (!TryParseCipherList(value, out var cs, out var cipherError)) { error = $"-c: {cipherError}"; return false; }
                            ciphers = cs;
                            flagCipher = true;
                            break;
                        // 0.1.34: forward specs are validated here (no I/O) and
                        // executed later by the Ssh layer after authentication.
                        case "-L":
                            if (!ForwardSpecParser.TryParse(value, ForwardKind.Local, out var local, out var localError))
                            {
                                error = $"-L: {localError}";
                                return false;
                            }
                            localForwards.Add(local);
                            break;
                        case "-R":
                            if (!ForwardSpecParser.TryParse(value, ForwardKind.Remote, out var remote, out var remoteError))
                            {
                                error = $"-R: {remoteError}";
                                return false;
                            }
                            remoteForwards.Add(remote);
                            break;
                        case "-D":
                            if (!ForwardSpecParser.TryParse(value, ForwardKind.Dynamic, out var dynamic, out var dynamicError))
                            {
                                error = $"-D: {dynamicError}";
                                return false;
                            }
                            dynamicForwards.Add(dynamic);
                            break;
                        case "-o":
                            if (!ApplyOption(value, ref optHost, ref optUser, ref optPort, ref optCiphers,
                                    ref optKex, ref optMacs, ref optHostKeys,
                                    ref identity, ref identities, ref optIdentitiesOnly,
                                    ref optIdentityAgent, ref identityAgentSet, ref optAnswerback, ref answerbackSet, ref optProxyJump, ref proxyJumpSet, ref optCompression, ref compressionSet, ref optKeepAlive, ref optConnectTimeout, ref optExitOnForwardFailure, ref optProxy, ref optProxyHost, ref optProxyPort, ref optProxyUser, out var optError))
                            {
                                error = $"-o {value}: {optError}";
                                return false;
                            }
                            break;
                    }
                    continue;

                case "-g":
                    // Gateway ports: allow non-loopback binds. Server policy can
                    // still refuse; the Ssh layer reports that via diagnostics.
                    gatewayPorts = true;
                    continue;

                default:
                    if (arg.StartsWith("--dump-dir=", StringComparison.Ordinal))
                    {
                        var dumpText = arg["--dump-dir=".Length..];
                        if (string.IsNullOrWhiteSpace(dumpText))
                        {
                            error = "--dump-dir requires a non-empty path";
                            return false;
                        }
                        dumpDir = dumpText;
                        continue;
                    }
                    if (arg.StartsWith("--crash-dump=", StringComparison.Ordinal))
                    {
                        var mode = arg["--crash-dump=".Length..];
                        var normalized = mode.Trim().ToLowerInvariant();
                        if (normalized is not ("off" or "managed" or "native" or "managed+native" or "native+managed" or "both"))
                        {
                            error = $"invalid --crash-dump '{mode}' (off|managed|native|managed+native)";
                            return false;
                        }
                        crashDump = normalized != "off";
                        crashDumpMode = normalized switch { "native+managed" => "managed+native", "both" => "managed+native", _ => normalized };
                        continue;
                    }
                    if (arg.StartsWith("--log-file=", StringComparison.Ordinal))
                    {
                        // 0.1.40 T1: explicit path. Empty is an error, not "off".
                        var logText = arg["--log-file=".Length..];
                        if (logText.Length == 0)
                        {
                            error = "--log-file requires a non-empty path";
                            return false;
                        }
                        logFile = logText;
                        continue;
                    }
                    if (arg.StartsWith("--test-crash=", StringComparison.Ordinal))
                    {
                        // 0.1.40 T1: dev-only synthetic crash source.
                        var crashText = arg["--test-crash=".Length..];
                        if (crashText.Equals("ui", StringComparison.OrdinalIgnoreCase))
                        {
                            testCrash = TestCrashKind.Ui;
                        }
                        else if (crashText.Equals("bg", StringComparison.OrdinalIgnoreCase))
                        {
                            testCrash = TestCrashKind.Background;
                        }
                        else if (crashText.Equals("task", StringComparison.OrdinalIgnoreCase))
                        {
                            testCrash = TestCrashKind.Task;
                        }
                        else
                        {
                            error = $"invalid --test-crash '{crashText}' (ui|bg|task)";
                            return false;
                        }
                        continue;
                    }
                    if (arg == "--test-crash")
                    {
                        // Missing '=' is the same class of error as a bad value.
                        error = "invalid --test-crash '' (ui|bg|task)";
                        return false;
                    }
                    if (arg.StartsWith("--watchdog-timeout=", StringComparison.Ordinal))
                    {
                        var watchdogText = arg["--watchdog-timeout=".Length..];
                        if (!int.TryParse(watchdogText, System.Globalization.NumberStyles.None,
                                System.Globalization.CultureInfo.InvariantCulture, out var watchdog)
                            || watchdog is < 1 or > 3600)
                        {
                            error = $"invalid --watchdog-timeout '{watchdogText}' (seconds, 1-3600)";
                            return false;
                        }
                        watchdogTimeout = watchdog;
                        continue;
                    }
                    error = $"unknown switch '{arg}' (see Temporary-todo/CsSshClient.net-todo/todo-command-line.md for supported switches)";
                    return false;
            }
        }

        // Precedence merge: explicit flags > positional/-o > defaults.
        host ??= optHost;
        user ??= optUser;
        if (!flagPort && optPort is { } op)
        {
            port = op;
        }
        if (!flagCipher && optCiphers is { } oc)
        {
            ciphers = oc;
        }

        // 0.1.34 T3: proxy consistency gate. Fail here (exit 2) rather than
        // letting SSH.NET throw mid-connect or silently ignore half a config.
        var proxyType = optProxy ?? "none";
        if (!string.Equals(proxyType, "none", StringComparison.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(optProxyHost))
            {
                error = "ProxyHost is required when Proxy is enabled";
                return false;
            }
            if (optProxyPort is null)
            {
                error = "ProxyPort is required when Proxy is enabled";
                return false;
            }
        }
        else if (optProxyHost is not null || optProxyPort is not null || optProxyUser is not null)
        {
            error = "ProxyHost/ProxyPort/ProxyUser require -o Proxy=Socks4|Socks5|Http";
            return false;
        }

        options = new CommandLineOptions
        {
            Host = host,
            Username = user,
            Port = port,
            IdentityFile = identity,
            IdentityFiles = identities,
            IdentitiesOnly = optIdentitiesOnly,
            Ciphers = ciphers,
            KexAlgorithms = optKex ?? [],
            MACs = optMacs ?? [],
            HostKeyAlgorithms = optHostKeys ?? [],
            IdentityAgent = identityAgentSet ? optIdentityAgent : null,
            KeepAliveInterval = optKeepAlive,
            Answerback = answerbackSet ? optAnswerback : null,
            ProxyJump = proxyJumpSet ? optProxyJump : null,
            Compression = compressionSet ? optCompression : null,
            ConnectTimeout = optConnectTimeout,
            LocalForwards = localForwards,
            RemoteForwards = remoteForwards,
            DynamicForwards = dynamicForwards,
            GatewayPorts = gatewayPorts,
            ExitOnForwardFailure = optExitOnForwardFailure,
            Proxy = proxyType,
            ProxyHost = optProxyHost,
            ProxyPort = optProxyPort,
            ProxyUser = optProxyUser,
            Verbosity = verbosity,
            ShowVersion = showVersion,
            NoTabs = noTabs,
            WatchdogTimeout = watchdogTimeout,
            CrashDump = crashDump,
            CrashDumpMode = crashDumpMode,
            DumpDir = dumpDir,
            Foreground = foreground,
            LogFile = logFile,
            TestCrash = testCrash,
        };
        return true;
    }

    /// <summary>Strict port parse: digits only, 1–65535 (no whitespace/signs).</summary>
    private static bool TryParsePort(string value, out int port)
    {
        port = 0;
        return int.TryParse(value, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out port) && port is >= 1 and <= 65535;
    }

    /// <summary>Comma-separated cipher list (OpenSSH -c syntax); rejects empty entries.</summary>
    private static bool TryParseCipherList(string value, out List<string> ciphers, out string? error)
        => TryParseAlgorithmList(value, "cipher", out ciphers, out error);

    /// <summary>
    /// Comma-separated algorithm preference list shared by <c>-c</c> and the 0.1.33
    /// <c>-o</c> keys. Syntax only — name validity is checked by the transport
    /// against the supported algorithm dictionaries before any TCP connect.
    /// </summary>
    private static bool TryParseAlgorithmList(string value, string label, out List<string> names, out string? error)
    {
        names = [];
        error = null;
        foreach (var part in value.Split(',', StringSplitOptions.TrimEntries))
        {
            if (part.Length == 0)
            {
                error = $"empty {label} name in list";
                return false;
            }
            names.Add(part);
        }
        if (names.Count == 0)
        {
            error = $"empty {label} list";
            return false;
        }
        return true;
    }

    /// <summary>
    /// Applies one ssh_config-style <c>Key=Value</c> (or <c>Key Value</c>) pair.
    /// Whitelist-only: unknown keys fail (explicit beats silent). Later -o
    /// values overwrite earlier ones (deterministic precedence, spec note 3).
    /// </summary>
    private static bool ApplyOption(string pair, ref string? host, ref string? user, ref int? port,
        ref List<string>? ciphers, ref List<string>? kex, ref List<string>? macs, ref List<string>? hostKeys,
        ref string? identity, ref List<string> identities, ref bool? identitiesOnly,
        ref string? identityAgent, ref bool identityAgentSet,
        ref string? answerback, ref bool answerbackSet,
        ref string? proxyJump, ref bool proxyJumpSet,
        ref string? compression, ref bool compressionSet,
        ref int? keepAlive, ref int? connectTimeout, ref bool? exitOnForwardFailure,
        ref string? proxy, ref string? proxyHost, ref int? proxyPort, ref string? proxyUser,
        out string? error)
    {
        error = null;
        var sep = pair.IndexOf('=');
        if (sep < 0)
        {
            // ssh_config also allows "Key Value" spacing inside one -o argument.
            sep = pair.IndexOf(' ');
        }
        if (sep <= 0 || sep == pair.Length - 1)
        {
            error = "expected Key=Value";
            return false;
        }

        var key = pair[..sep].Trim();
        var value = pair[(sep + 1)..].Trim();

        if (!SupportedOptionKeys.Contains(key))
        {
            error = $"unsupported option key '{key}' (see Temporary-todo/CsSshClient.net-todo/todo-command-line.md)";
            return false;
        }

        switch (key.ToLowerInvariant())
        {
            case "hostname":
                if (value.Length == 0) { error = "empty HostName"; return false; }
                host = value;
                return true;
            case "user":
                if (value.Length == 0) { error = "empty User"; return false; }
                user = value;
                return true;
            case "port":
                if (!TryParsePort(value, out var p)) { error = $"invalid port '{value}'"; return false; }
                port = p;
                return true;
            case "identityfile":
                // OpenSSH allows repeated IdentityFile lines; accumulate like -i.
                if (value.Length == 0) { error = "empty IdentityFile"; return false; }
                identities.Add(value);
                identity ??= value;
                return true;
            case "identitiesonly":
                // TOFU-adjacent auth policy: yes = only configured keys, no = agent sweep too.
                if (value.Equals("yes", StringComparison.OrdinalIgnoreCase))
                {
                    identitiesOnly = true;
                }
                else if (value.Equals("no", StringComparison.OrdinalIgnoreCase))
                {
                    identitiesOnly = false;
                }
                else
                {
                    error = "invalid IdentitiesOnly (yes|no)";
                    return false;
                }
                return true;
            case "cipher":
            case "ciphers":
                if (!TryParseCipherList(value, out var cs, out var ce)) { error = ce; return false; }
                ciphers = cs;
                return true;
            case "kexalgorithms":
                if (!TryParseAlgorithmList(value, "key exchange", out var kexList, out var kexErr)) { error = kexErr; return false; }
                kex = kexList;
                return true;
            case "macs":
                if (!TryParseAlgorithmList(value, "MAC", out var ma, out var me)) { error = me; return false; }
                macs = ma;
                return true;
            case "hostkeyalgorithms":
                if (!TryParseAlgorithmList(value, "host key", out var hka, out var hke)) { error = hke; return false; }
                hostKeys = hka;
                return true;
            case "identityagent":
                // OpenSSH IdentityAgent semantics (0.1.4): none = disabled,
                // SSH_AUTH_SOCK = default env resolution (mapped to null),
                // anything else = explicit endpoint path. Empty rejected.
                if (value.Length == 0) { error = "empty IdentityAgent"; return false; }
                identityAgentSet = true;
                identityAgent = value.Equals("SSH_AUTH_SOCK", StringComparison.OrdinalIgnoreCase) ? null : value;
                return true;
            case "answerback":
                answerbackSet = true;
                answerback = value;
                return true;
            case "proxyjump":
                proxyJumpSet = true;
                proxyJump = value;
                return true;
            case "proxy":
                // Canonicalize to SSH.NET's spelling so JSON/CLI agree.
                if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
                {
                    proxy = "none";
                }
                else if (value.Equals("socks4", StringComparison.OrdinalIgnoreCase))
                {
                    proxy = "socks4";
                }
                else if (value.Equals("socks5", StringComparison.OrdinalIgnoreCase))
                {
                    proxy = "socks5";
                }
                else if (value.Equals("http", StringComparison.OrdinalIgnoreCase))
                {
                    proxy = "http";
                }
                else
                {
                    error = "invalid Proxy (None|Socks4|Socks5|Http)";
                    return false;
                }
                return true;
            case "proxyhost":
                if (string.IsNullOrWhiteSpace(value)) { error = "empty ProxyHost"; return false; }
                proxyHost = value;
                return true;
            case "proxyport":
                if (!TryParsePort(value, out var pp)) { error = $"invalid ProxyPort '{value}'"; return false; }
                proxyPort = pp;
                return true;
            case "proxyuser":
                if (string.IsNullOrWhiteSpace(value)) { error = "empty ProxyUser"; return false; }
                proxyUser = value;
                return true;
            case "exitonforwardfailure":
                // 0.1.34: abort the connection when a requested forward cannot start.
                if (value.Equals("yes", StringComparison.OrdinalIgnoreCase))
                {
                    exitOnForwardFailure = true;
                }
                else if (value.Equals("no", StringComparison.OrdinalIgnoreCase))
                {
                    exitOnForwardFailure = false;
                }
                else
                {
                    error = "invalid ExitOnForwardFailure (yes|no)";
                    return false;
                }
                return true;
            case "keepalive":
                // 0.1.6: seconds; 0 disables keepalives. Strict digits, 0–3600.
                if (!int.TryParse(value, System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out var ka) || ka is < 0 or > 3600)
                {
                    error = $"invalid KeepAlive '{value}' (seconds, 0-3600; 0 = off)";
                    return false;
                }
                keepAlive = ka;
                return true;
            case "connecttimeout":
                // 0.1.6: seconds; strict digits, 1–3600 (0 would fail instantly).
                if (!int.TryParse(value, System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out var ct) || ct is < 1 or > 3600)
                {
                    error = $"invalid ConnectTimeout '{value}' (seconds, 1-3600)";
                    return false;
                }
                connectTimeout = ct;
                return true;
            case "compression":
                if (!value.Equals("none", StringComparison.OrdinalIgnoreCase) &&
                    !value.Equals("zlib@openssh.com", StringComparison.OrdinalIgnoreCase) &&
                    !value.Equals("zlib", StringComparison.OrdinalIgnoreCase))
                {
                    error = "invalid Compression (none | zlib@openssh.com | zlib)";
                    return false;
                }
                compressionSet = true;
                if (value.Equals("none", StringComparison.OrdinalIgnoreCase)) compression = "none";
                else if (value.Equals("zlib@openssh.com", StringComparison.OrdinalIgnoreCase)) compression = "zlib@openssh.com";
                else compression = "zlib";
                return true;
            case "stricthostkeychecking":
                // TOFU is the only host-key policy. 'no' would silently trust
                // unknown keys — a security regression, so reject explicitly.
                if (value.Equals("ask", StringComparison.OrdinalIgnoreCase)
                    || value.Equals("accept-new", StringComparison.OrdinalIgnoreCase))
                {
                    return true; // both map to the existing TOFU prompt behavior
                }
                error = "only StrictHostKeyChecking=ask|accept-new supported (TOFU policy; 'no' would disable host-key verification)";
                return false;
            default:
                error = $"unsupported option key '{key}'";
                return false;
        }
    }

    /// <summary>Usage text printed on parse errors (Desktop stderr, exit 2).</summary>
    public const string Usage =
        """
        Usage: CsSshClient [options] [user@]host
          -l <user>        login name
          -p <port>        TCP port (default 22)
          -i <keyfile>     OpenSSH or PuTTY .ppk identity file (repeatable)
          -c <ciphers>     comma-separated cipher preference list
          -L [bind:]lport:host:hport  local port forward (repeatable)
          -R [bind:]lport:host:hport  remote port forward (repeatable)
          -D [bind:]lport  dynamic (SOCKS) forward (repeatable)
          -g               gateway ports: allow non-loopback binds
          -o <Key=Value>   HostName, Port, User, IdentityFile, IdentitiesOnly=yes|no,
                           Ciphers, KexAlgorithms, MACs, HostKeyAlgorithms,
                           ExitOnForwardFailure=yes|no, Proxy=None|Socks4|Socks5|Http,
                           ProxyHost=<host>, ProxyPort=<1-65535>, ProxyUser=<user>,
                           Compression=none, StrictHostKeyChecking=ask|accept-new,
                           IdentityAgent=none|SSH_AUTH_SOCK|<pipe path>,
                           KeepAlive=<0-3600 s>, ConnectTimeout=<1-3600 s> (repeatable)
          -v / -vv / -vvv  debug verbosity (stderr + diagnostics window)
          -V               print version and exit
          -h, --help       print this usage and exit
          --no-tabs        single connection: hide tab strip, return to form on disconnect
          --crash-dump[=off|managed|native|managed+native]  write state dump on unhandled crash (diagnostics only)
          --dump-dir <path>  override diagnostics dump directory for this run
          --foreground     attach to the invoking console; implies -v level 1,
                           crash dump, and a session log
          --log-file[=<path>]  write a session log (default: <dump-dir>/session-<utc>-<pid>.log)
          --test-crash=ui|bg|task  dev-only: raise a synthetic crash from the UI
                           thread, a background thread, or a dropped Task
          --watchdog-timeout=<1-3600 s>  dump + exit if the process overruns the deadline
        --foreground and --test-crash imply crash dump + session log + -v level 1.
        Unsupported switches fail with an error; see Temporary-todo/CsSshClient.net-todo/todo-command-line.md.
        """;
}

