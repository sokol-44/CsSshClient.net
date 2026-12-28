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

        if (IsHelpRequested(args))
        {
            options = new CommandLineOptions { ShowHelp = true };
            error = null;
            return true;
        }

        var state = new ParseState();
        if (!state.ParseArgs(args, out error))
        {
            options = default!;
            return false;
        }

        return state.TryBuild(out options, out error);
    }

    /// <summary>
    /// -h/--help short-circuits EVERYTHING (even a bad switch or a bad value after it)
    /// so `CsSshClient --help -Z` still prints usage and exits 0. `--` ends switch
    /// scanning, so a literal host named "--help" stays addressable after it.
    /// </summary>
    private static bool IsHelpRequested(string[] args)
    {
        foreach (var candidate in args)
        {
            if (candidate == "--")
            {
                return false;
            }

            if (candidate is "-h" or "--help")
            {
                return true;
            }
        }

        return false;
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

    /// <summary>Mutable parse state for a single TryParse invocation.</summary>
    private sealed class ParseState
    {
        private string? _host;
        private string? _user;
        private string? _identity;
        private readonly List<string> _identities = [];
        private int _port = 22;
        private int _verbosity;
        private bool _showVersion;
        private bool _noTabs;
        private List<string> _ciphers = [];
        private bool _flagUser;
        private bool _flagPort;
        private bool _flagCipher;
        private string? _optHost;
        private string? _optUser;
        private int? _optPort;
        private List<string>? _optCiphers;
        private List<string>? _optKex;
        private List<string>? _optMacs;
        private List<string>? _optHostKeys;
        private string? _optIdentityAgent;
        private bool _identityAgentSet;
        private string? _optAnswerback;
        private bool _answerbackSet;
        private string? _optProxyJump;
        private bool _proxyJumpSet;
        private bool? _optIdentitiesOnly;
        private string? _optCompression;
        private bool _compressionSet;
        private int? _optKeepAlive;
        private int? _optConnectTimeout;
        private readonly List<ForwardSpec> _localForwards = [];
        private readonly List<ForwardSpec> _remoteForwards = [];
        private readonly List<ForwardSpec> _dynamicForwards = [];
        private bool _gatewayPorts;
        private bool? _optExitOnForwardFailure;
        private string? _optProxy;
        private string? _optProxyHost;
        private string? _optProxyUser;
        private int? _optProxyPort;
        private bool _endOfSwitches;
        private int? _watchdogTimeout;
        private bool _crashDump;
        private string? _crashDumpMode;
        private string? _dumpDir;
        private bool _foreground;
        private string? _logFile;
        private TestCrashKind? _testCrash;

        /// <summary>
        /// Parses CLI arguments into mutable parse state.
        /// </summary>
        /// <param name="args">Process arguments (without executable name).</param>
        /// <param name="error">Failure reason when parsing fails.</param>
        /// <returns><c>true</c> when arguments were parsed successfully; otherwise <c>false</c>.</returns>
        public bool ParseArgs(string[] args, out string? error)
        {
            error = null;
            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                if (_endOfSwitches || !arg.StartsWith('-') || arg == "-")
                {
                    if (!TrySetPositionalHost(arg, out error))
                    {
                        return false;
                    }
                    continue;
                }

                if (arg == "--")
                {
                    _endOfSwitches = true;
                    continue;
                }

                if (UnsupportedSwitches.TryGetValue(arg, out var reason))
                {
                    error = $"{arg} is not supported: {reason} (see Temporary-todo/CsSshClient.net-todo/todo-command-line.md)";
                    return false;
                }

                if (!TryHandleSwitch(args, ref i, arg, out error))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Parses and stores the single positional <c>[user@]host</c> target.
        /// </summary>
        /// <param name="arg">Positional argument.</param>
        /// <param name="error">Failure reason when the argument is invalid or duplicated.</param>
        /// <returns><c>true</c> when the host was accepted; otherwise <c>false</c>.</returns>
        private bool TrySetPositionalHost(string arg, out string? error)
        {
            error = null;
            if (_host is not null)
            {
                // Only one positional target is allowed; extra args would be
                // a remote command in OpenSSH — not supported here.
                error = _endOfSwitches
                    ? $"unexpected argument '{arg}' after '--' (one host only)"
                    : $"unexpected argument '{arg}' after host (remote commands are not supported; see Temporary-todo/CsSshClient.net-todo/todo-command-line.md)";
                return false;
            }

            // Positional [user@]host — OpenSSH target syntax.
            var at = arg.LastIndexOf('@');
            if (at >= 0)
            {
                _host = arg[(at + 1)..];
                // Positional user beats -o User but not explicit -l.
                if (!_flagUser)
                {
                    _user = arg[..at];
                }
                if (string.IsNullOrEmpty(_user) && !_flagUser)
                {
                    error = "empty username in user@host";
                    return false;
                }
            }
            else
            {
                _host = arg;
            }

            if (string.IsNullOrWhiteSpace(_host))
            {
                error = "empty host";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Dispatches a parsed switch token to the appropriate handler.
        /// </summary>
        /// <param name="args">All CLI arguments.</param>
        /// <param name="index">Current argument index; advanced when a switch consumes a value.</param>
        /// <param name="arg">Current switch token.</param>
        /// <param name="error">Failure reason when the switch is invalid.</param>
        /// <returns><c>true</c> when the switch was handled; otherwise <c>false</c>.</returns>
        private bool TryHandleSwitch(string[] args, ref int index, string arg, out string? error)
        {
            error = null;
            switch (arg)
            {
                case "-V":
                    _showVersion = true;
                    return true;
                case "--no-tabs":
                    // 0.1.36: boolean mode switch; repetition is idempotent.
                    _noTabs = true;
                    return true;
                case "--crash-dump":
                    // 0.1.38 T5 / 0.2.6: dump state on an unhandled crash.
                    _crashDump = true;
                    _crashDumpMode ??= "managed";
                    return true;
                case "--foreground":
                    // 0.1.40 T1: attach console + imply dump/log/verbosity.
                    _foreground = true;
                    return true;
                case "--log-file":
                    // Bare form: resolve the timestamped default at startup.
                    _logFile = CommandLineOptions.DefaultLogFileMarker;
                    return true;
                case "-v":
                case "-vv":
                case "-vvv":
                    // OpenSSH-style stacked verbosity; max wins.
                    _verbosity = Math.Max(_verbosity, arg.Length - 1);
                    return true;
                case "-g":
                    // Gateway ports: allow non-loopback binds. Server policy can
                    // still refuse; the Ssh layer reports that via diagnostics.
                    _gatewayPorts = true;
                    return true;
                case "-l":
                case "-p":
                case "-i":
                case "-c":
                case "-o":
                case "-L":
                case "-R":
                case "-D":
                case "--dump-dir":
                    return TryHandleValueSwitch(args, ref index, arg, out error);
                default:
                    return TryHandleLongOption(arg, out error);
            }
        }

        /// <summary>
        /// Handles switches that consume a required value argument.
        /// </summary>
        /// <param name="args">All CLI arguments.</param>
        /// <param name="index">Current argument index; incremented when a value is consumed.</param>
        /// <param name="arg">Current switch token.</param>
        /// <param name="error">Failure reason when the value is missing or invalid.</param>
        /// <returns><c>true</c> when the switch and its value were accepted; otherwise <c>false</c>.</returns>
        private bool TryHandleValueSwitch(string[] args, ref int index, string arg, out string? error)
        {
            error = null;
            if (index + 1 >= args.Length)
            {
                error = $"{arg} requires a {(arg == "--dump-dir" ? "path" : "value")}";
                return false;
            }

            var value = args[++index];
            switch (arg)
            {
                case "-l":
                    if (string.IsNullOrWhiteSpace(value)) { error = "-l requires a non-empty username"; return false; }
                    _user = value;
                    _flagUser = true;
                    return true;
                case "-p":
                    if (!TryParsePort(value, out var p)) { error = $"invalid port '{value}' (must be 1-65535)"; return false; }
                    _port = p;
                    _flagPort = true;
                    return true;
                case "-i":
                    if (string.IsNullOrWhiteSpace(value)) { error = "-i requires a key file path"; return false; }
                    // 0.1.33: accumulate, do not overwrite (last-wins was 0.1.3 behavior).
                    _identities.Add(value);
                    _identity ??= value; // first path keeps the legacy single-key field/UI hint
                    return true;
                case "-c":
                    if (!TryParseCipherList(value, out var cs, out var cipherError)) { error = $"-c: {cipherError}"; return false; }
                    _ciphers = cs;
                    _flagCipher = true;
                    return true;
                case "-L":
                    if (!ForwardSpecParser.TryParse(value, ForwardKind.Local, out var local, out var localError))
                    {
                        error = $"-L: {localError}";
                        return false;
                    }
                    _localForwards.Add(local);
                    return true;
                case "-R":
                    if (!ForwardSpecParser.TryParse(value, ForwardKind.Remote, out var remote, out var remoteError))
                    {
                        error = $"-R: {remoteError}";
                        return false;
                    }
                    _remoteForwards.Add(remote);
                    return true;
                case "-D":
                    if (!ForwardSpecParser.TryParse(value, ForwardKind.Dynamic, out var dynamic, out var dynamicError))
                    {
                        error = $"-D: {dynamicError}";
                        return false;
                    }
                    _dynamicForwards.Add(dynamic);
                    return true;
                case "-o":
                    if (!ApplyOption(value, out var optError))
                    {
                        error = $"-o {value}: {optError}";
                        return false;
                    }
                    return true;
                case "--dump-dir":
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        error = "--dump-dir requires a non-empty path";
                        return false;
                    }
                    _dumpDir = value;
                    return true;
                default:
                    error = $"unknown switch '{arg}' (see Temporary-todo/CsSshClient.net-todo/todo-command-line.md for supported switches)";
                    return false;
            }
        }

        /// <summary>
        /// Handles long-form options (for example <c>--version</c>, <c>--no-tabs</c>, <c>--watchdog-timeout</c>).
        /// </summary>
        /// <param name="arg">Current long-option token.</param>
        /// <param name="error">Failure reason when the option is unknown or invalid.</param>
        /// <returns><c>true</c> when the option was handled; otherwise <c>false</c>.</returns>
        private bool TryHandleLongOption(string arg, out string? error)
        {
            error = null;
            if (arg.StartsWith("--dump-dir=", StringComparison.Ordinal))
            {
                var dumpText = arg["--dump-dir=".Length..];
                if (string.IsNullOrWhiteSpace(dumpText))
                {
                    error = "--dump-dir requires a non-empty path";
                    return false;
                }
                _dumpDir = dumpText;
                return true;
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
                _crashDump = normalized != "off";
                _crashDumpMode = normalized switch { "native+managed" => "managed+native", "both" => "managed+native", _ => normalized };
                return true;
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
                _logFile = logText;
                return true;
            }

            if (arg.StartsWith("--test-crash=", StringComparison.Ordinal))
            {
                // 0.1.40 T1: dev-only synthetic crash source.
                var crashText = arg["--test-crash=".Length..];
                if (crashText.Equals("ui", StringComparison.OrdinalIgnoreCase))
                {
                    _testCrash = TestCrashKind.Ui;
                }
                else if (crashText.Equals("bg", StringComparison.OrdinalIgnoreCase))
                {
                    _testCrash = TestCrashKind.Background;
                }
                else if (crashText.Equals("task", StringComparison.OrdinalIgnoreCase))
                {
                    _testCrash = TestCrashKind.Task;
                }
                else
                {
                    error = $"invalid --test-crash '{crashText}' (ui|bg|task)";
                    return false;
                }
                return true;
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
                _watchdogTimeout = watchdog;
                return true;
            }

            error = $"unknown switch '{arg}' (see Temporary-todo/CsSshClient.net-todo/todo-command-line.md for supported switches)";
            return false;
        }

        /// <summary>
        /// Applies one ssh_config-style <c>Key=Value</c> (or <c>Key Value</c>) pair.
        /// Whitelist-only: unknown keys fail (explicit beats silent). Later -o
        /// values overwrite earlier ones (deterministic precedence, spec note 3).
        /// </summary>
        private bool ApplyOption(string pair, out string? error)
        {
            error = null;
            if (!TrySplitOption(pair, out var key, out var value, out error))
            {
                return false;
            }

            if (!SupportedOptionKeys.Contains(key))
            {
                error = $"unsupported option key '{key}' (see Temporary-todo/CsSshClient.net-todo/todo-command-line.md)";
                return false;
            }

            return TryApplyOptionValue(key.ToLowerInvariant(), value, out error);
        }

        /// <summary>
        /// Splits an <c>-o</c> pair into key and value.
        /// </summary>
        /// <param name="pair">Raw option pair.</param>
        /// <param name="key">Parsed option key.</param>
        /// <param name="value">Parsed option value.</param>
        /// <param name="error">Failure reason when the pair is malformed.</param>
        /// <returns><c>true</c> when the pair was split successfully; otherwise <c>false</c>.</returns>
        private static bool TrySplitOption(string pair, out string key, out string value, out string? error)
        {
            key = string.Empty;
            value = string.Empty;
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

            key = pair[..sep].Trim();
            value = pair[(sep + 1)..].Trim();
            return true;
        }

        /// <summary>
        /// Applies a validated <c>-o</c> key/value pair to parse state.
        /// </summary>
        /// <param name="key">Normalized option key.</param>
        /// <param name="value">Option value.</param>
        /// <param name="error">Failure reason when the value is invalid.</param>
        /// <returns><c>true</c> when the option was applied; otherwise <c>false</c>.</returns>
        private bool TryApplyOptionValue(string key, string value, out string? error)
        {
            error = null;
            switch (key)
            {
                case "hostname":
                    return TrySetNonEmpty(value, "HostName", v => _optHost = v, out error);
                case "user":
                    return TrySetNonEmpty(value, "User", v => _optUser = v, out error);
                case "port":
                    return TryApplyPortOption(value, out error);
                case "identityfile":
                    return TryApplyIdentityFileOption(value, out error);
                case "identitiesonly":
                    return TryApplyYesNoOption(value, "IdentitiesOnly", v => _optIdentitiesOnly = v, out error);
                case "cipher":
                case "ciphers":
                    if (!TryParseCipherList(value, out var cs, out var ce)) { error = ce; return false; }
                    _optCiphers = cs;
                    return true;
                case "kexalgorithms":
                    if (!TryParseAlgorithmList(value, "key exchange", out var kexList, out var kexErr)) { error = kexErr; return false; }
                    _optKex = kexList;
                    return true;
                case "macs":
                    if (!TryParseAlgorithmList(value, "MAC", out var ma, out var me)) { error = me; return false; }
                    _optMacs = ma;
                    return true;
                case "hostkeyalgorithms":
                    if (!TryParseAlgorithmList(value, "host key", out var hka, out var hke)) { error = hke; return false; }
                    _optHostKeys = hka;
                    return true;
                case "identityagent":
                    return TryApplyIdentityAgentOption(value, out error);
                case "answerback":
                    _answerbackSet = true;
                    _optAnswerback = value;
                    return true;
                case "proxyjump":
                    _proxyJumpSet = true;
                    _optProxyJump = value;
                    return true;
                case "proxy":
                    return TryApplyProxyOption(value, out error);
                case "proxyhost":
                    return TrySetNonEmpty(value, "ProxyHost", v => _optProxyHost = v, out error);
                case "proxyport":
                    return TryApplyProxyPortOption(value, out error);
                case "proxyuser":
                    return TrySetNonEmpty(value, "ProxyUser", v => _optProxyUser = v, out error);
                case "exitonforwardfailure":
                    return TryApplyYesNoOption(value, "ExitOnForwardFailure", v => _optExitOnForwardFailure = v, out error);
                case "keepalive":
                    return TryApplyIntRangeOption(value, "KeepAlive", 0, 3600, "seconds, 0-3600; 0 = off", v => _optKeepAlive = v, out error);
                case "connecttimeout":
                    return TryApplyIntRangeOption(value, "ConnectTimeout", 1, 3600, "seconds, 1-3600", v => _optConnectTimeout = v, out error);
                case "compression":
                    return TryApplyCompressionOption(value, out error);
                case "stricthostkeychecking":
                    return TryApplyStrictHostKeyCheckingOption(value, out error);
                default:
                    error = $"unsupported option key '{key}'";
                    return false;
            }
        }

        /// <summary>
        /// Validates that an option value is non-empty before assigning it.
        /// </summary>
        /// <param name="value">Raw option value.</param>
        /// <param name="label">Option label used in error messages.</param>
        /// <param name="assign">Assignment callback invoked for valid values.</param>
        /// <param name="error">Failure reason when the value is empty.</param>
        /// <returns><c>true</c> when the value was accepted; otherwise <c>false</c>.</returns>
        private static bool TrySetNonEmpty(string value, string label, Action<string> assign, out string? error)
        {
            error = null;
            if (value.Length == 0) { error = $"empty {label}"; return false; }
            assign(value);
            return true;
        }

        /// <summary>
        /// Parses and stores the <c>-o Port</c> value.
        /// </summary>
        /// <param name="value">Port value.</param>
        /// <param name="error">Failure reason when the port is invalid.</param>
        /// <returns><c>true</c> when the port was accepted; otherwise <c>false</c>.</returns>
        private bool TryApplyPortOption(string value, out string? error)
        {
            error = null;
            if (!TryParsePort(value, out var p)) { error = $"invalid port '{value}'"; return false; }
            _optPort = p;
            return true;
        }

        /// <summary>
        /// Parses and stores an <c>-o IdentityFile</c> value.
        /// </summary>
        /// <param name="value">Identity file path value.</param>
        /// <param name="error">Failure reason when the value is invalid.</param>
        /// <returns><c>true</c> when the value was accepted; otherwise <c>false</c>.</returns>
        private bool TryApplyIdentityFileOption(string value, out string? error)
        {
            error = null;
            // OpenSSH allows repeated IdentityFile lines; accumulate like -i.
            if (value.Length == 0) { error = "empty IdentityFile"; return false; }
            _identities.Add(value);
            _identity ??= value;
            return true;
        }

        /// <summary>
        /// Parses a yes/no option value and applies it.
        /// </summary>
        /// <param name="value">Raw option value.</param>
        /// <param name="label">Option label used in error messages.</param>
        /// <param name="assign">Assignment callback invoked for parsed values.</param>
        /// <param name="error">Failure reason when the value is invalid.</param>
        /// <returns><c>true</c> when the value was accepted; otherwise <c>false</c>.</returns>
        private static bool TryApplyYesNoOption(string value, string label, Action<bool> assign, out string? error)
        {
            error = null;
            if (value.Equals("yes", StringComparison.OrdinalIgnoreCase))
            {
                assign(true);
                return true;
            }
            if (value.Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                assign(false);
                return true;
            }
            error = $"invalid {label} (yes|no)";
            return false;
        }

        /// <summary>
        /// Parses and stores the <c>-o IdentityAgent</c> value.
        /// </summary>
        /// <param name="value">Identity agent value.</param>
        /// <param name="error">Failure reason when the value is invalid.</param>
        /// <returns><c>true</c> when the value was accepted; otherwise <c>false</c>.</returns>
        private bool TryApplyIdentityAgentOption(string value, out string? error)
        {
            error = null;
            // OpenSSH IdentityAgent semantics (0.1.4): none = disabled,
            // SSH_AUTH_SOCK = default env resolution (mapped to null),
            // anything else = explicit endpoint path. Empty rejected.
            if (value.Length == 0) { error = "empty IdentityAgent"; return false; }
            _identityAgentSet = true;
            _optIdentityAgent = value.Equals("SSH_AUTH_SOCK", StringComparison.OrdinalIgnoreCase) ? null : value;
            return true;
        }

        /// <summary>
        /// Parses and stores <c>-o Proxy</c> values (scheme/host/user forms).
        /// </summary>
        /// <param name="value">Proxy option value.</param>
        /// <param name="error">Failure reason when the value is invalid.</param>
        /// <returns><c>true</c> when the value was accepted; otherwise <c>false</c>.</returns>
        private bool TryApplyProxyOption(string value, out string? error)
        {
            error = null;
            // Canonicalize to SSH.NET's spelling so JSON/CLI agree.
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                _optProxy = "none";
            }
            else if (value.Equals("socks4", StringComparison.OrdinalIgnoreCase))
            {
                _optProxy = "socks4";
            }
            else if (value.Equals("socks5", StringComparison.OrdinalIgnoreCase))
            {
                _optProxy = "socks5";
            }
            else if (value.Equals("http", StringComparison.OrdinalIgnoreCase))
            {
                _optProxy = "http";
            }
            else
            {
                error = "invalid Proxy (None|Socks4|Socks5|Http)";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Parses and stores the <c>-o ProxyPort</c> value.
        /// </summary>
        /// <param name="value">Proxy port value.</param>
        /// <param name="error">Failure reason when the port is invalid.</param>
        /// <returns><c>true</c> when the port was accepted; otherwise <c>false</c>.</returns>
        private bool TryApplyProxyPortOption(string value, out string? error)
        {
            error = null;
            if (!TryParsePort(value, out var pp)) { error = $"invalid ProxyPort '{value}'"; return false; }
            _optProxyPort = pp;
            return true;
        }

        /// <summary>
        /// Parses an integer option value and enforces an inclusive range.
        /// </summary>
        /// <param name="value">Raw integer value.</param>
        /// <param name="label">Option label used in error messages.</param>
        /// <param name="min">Minimum allowed value.</param>
        /// <param name="max">Maximum allowed value.</param>
        /// <param name="rangeText">Human-readable range text for errors.</param>
        /// <param name="assign">Assignment callback invoked for valid values.</param>
        /// <param name="error">Failure reason when parsing or validation fails.</param>
        /// <returns><c>true</c> when the value was accepted; otherwise <c>false</c>.</returns>
        private static bool TryApplyIntRangeOption(string value, string label, int min, int max, string rangeText, Action<int> assign, out string? error)
        {
            error = null;
            if (!int.TryParse(value, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsed) || parsed < min || parsed > max)
            {
                error = $"invalid {label} '{value}' ({rangeText})";
                return false;
            }
            assign(parsed);
            return true;
        }

        /// <summary>
        /// Parses and stores the <c>-o Compression</c> value.
        /// </summary>
        /// <param name="value">Compression option value.</param>
        /// <param name="error">Failure reason when the value is invalid.</param>
        /// <returns><c>true</c> when the value was accepted; otherwise <c>false</c>.</returns>
        private bool TryApplyCompressionOption(string value, out string? error)
        {
            error = null;
            if (!value.Equals("none", StringComparison.OrdinalIgnoreCase) &&
                !value.Equals("zlib@openssh.com", StringComparison.OrdinalIgnoreCase) &&
                !value.Equals("zlib", StringComparison.OrdinalIgnoreCase))
            {
                error = "invalid Compression (none | zlib@openssh.com | zlib)";
                return false;
            }
            _compressionSet = true;
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase)) _optCompression = "none";
            else if (value.Equals("zlib@openssh.com", StringComparison.OrdinalIgnoreCase)) _optCompression = "zlib@openssh.com";
            else _optCompression = "zlib";
            return true;
        }

        /// <summary>
        /// Validates the <c>-o StrictHostKeyChecking</c> value accepted by this client.
        /// </summary>
        /// <param name="value">Strict host key checking value.</param>
        /// <param name="error">Failure reason when the value is unsupported.</param>
        /// <returns><c>true</c> when the value is accepted; otherwise <c>false</c>.</returns>
        private static bool TryApplyStrictHostKeyCheckingOption(string value, out string? error)
        {
            error = null;
            // TOFU is the only host-key policy. 'no' would silently trust
            // unknown keys — a security regression, so reject explicitly.
            if (value.Equals("ask", StringComparison.OrdinalIgnoreCase)
                || value.Equals("accept-new", StringComparison.OrdinalIgnoreCase))
            {
                return true; // both map to the existing TOFU prompt behavior
            }
            error = "only StrictHostKeyChecking=ask|accept-new supported (TOFU policy; 'no' would disable host-key verification)";
            return false;
        }

        /// <summary>
        /// Builds immutable <see cref="CommandLineOptions"/> from parsed state.
        /// </summary>
        /// <param name="options">Built options on success.</param>
        /// <param name="error">Failure reason when required state is missing or invalid.</param>
        /// <returns><c>true</c> when options were built; otherwise <c>false</c>.</returns>
        public bool TryBuild(out CommandLineOptions options, out string? error)
        {
            error = null;
            options = default!;

            // Precedence merge: explicit flags > positional/-o > defaults.
            var host = _host ?? _optHost;
            var user = _user ?? _optUser;
            var port = _flagPort ? _port : (_optPort ?? _port);
            var ciphers = _flagCipher ? _ciphers : (_optCiphers ?? _ciphers);

            // 0.1.34 T3: proxy consistency gate. Fail here (exit 2) rather than
            // letting SSH.NET throw mid-connect or silently ignore half a config.
            var proxyType = _optProxy ?? "none";
            if (!string.Equals(proxyType, "none", StringComparison.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(_optProxyHost))
                {
                    error = "ProxyHost is required when Proxy is enabled";
                    return false;
                }
                if (_optProxyPort is null)
                {
                    error = "ProxyPort is required when Proxy is enabled";
                    return false;
                }
            }
            else if (_optProxyHost is not null || _optProxyPort is not null || _optProxyUser is not null)
            {
                error = "ProxyHost/ProxyPort/ProxyUser require -o Proxy=Socks4|Socks5|Http";
                return false;
            }

            options = new CommandLineOptions
            {
                Host = host,
                Username = user,
                Port = port,
                IdentityFile = _identity,
                IdentityFiles = _identities,
                IdentitiesOnly = _optIdentitiesOnly,
                Ciphers = ciphers,
                KexAlgorithms = _optKex ?? [],
                MACs = _optMacs ?? [],
                HostKeyAlgorithms = _optHostKeys ?? [],
                IdentityAgent = _identityAgentSet ? _optIdentityAgent : null,
                KeepAliveInterval = _optKeepAlive,
                Answerback = _answerbackSet ? _optAnswerback : null,
                ProxyJump = _proxyJumpSet ? _optProxyJump : null,
                Compression = _compressionSet ? _optCompression : null,
                ConnectTimeout = _optConnectTimeout,
                LocalForwards = _localForwards,
                RemoteForwards = _remoteForwards,
                DynamicForwards = _dynamicForwards,
                GatewayPorts = _gatewayPorts,
                ExitOnForwardFailure = _optExitOnForwardFailure,
                Proxy = proxyType,
                ProxyHost = _optProxyHost,
                ProxyPort = _optProxyPort,
                ProxyUser = _optProxyUser,
                Verbosity = _verbosity,
                ShowVersion = _showVersion,
                NoTabs = _noTabs,
                WatchdogTimeout = _watchdogTimeout,
                CrashDump = _crashDump,
                CrashDumpMode = _crashDumpMode,
                DumpDir = _dumpDir,
                Foreground = _foreground,
                LogFile = _logFile,
                TestCrash = _testCrash,
            };
            return true;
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
