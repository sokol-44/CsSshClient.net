using CsSshClient.Core.CommandLine;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.3 T1: CLI parser happy/unhappy pairs (docs/project-prompts/0.1.3-add-command-line.md
/// item 1: every happy path coupled with unhappy tests). Pure parser — no
/// environment or I/O. Precedence rules: explicit flags &gt; -o &gt; defaults;
/// later -o wins; positional user@ beats -o User but not -l.
/// </summary>
public sealed class CommandLineParserTests
{
    /// <summary>Parses expecting success.</summary>
    private static CommandLineOptions Ok(params string[] args)
    {
        Assert.True(CommandLineParser.TryParse(args, out var options, out var error), error);
        Assert.Null(error);
        return options;
    }

    /// <summary>Parses expecting failure; returns the error message.</summary>
    private static string Bad(params string[] args)
    {
        Assert.False(CommandLineParser.TryParse(args, out _, out var error));
        Assert.NotNull(error);
        return error!;
    }

    /// <summary>Happy: no args = plain GUI startup.</summary>
    [Fact]
    public void NoArgs_Defaults()
    {
        var o = Ok();
        Assert.Null(o.Host);
        Assert.Equal(22, o.Port);
        Assert.False(o.CanAutoConnect);
        Assert.False(o.ShowVersion);
    }

    /// <summary>Happy: positional user@host splits; host-only leaves user null.</summary>
    [Fact]
    public void Positional_UserAtHost()
    {
        var o = Ok("alice@example.com");
        Assert.Equal("example.com", o.Host);
        Assert.Equal("alice", o.Username);
        Assert.True(o.CanAutoConnect);

        var hostOnly = Ok("example.com");
        Assert.Null(hostOnly.Username);
        Assert.False(hostOnly.CanAutoConnect);
    }

    /// <summary>Unhappy: empty user/host in positional target.</summary>
    [Fact]
    public void Positional_EmptyParts_Rejected()
    {
        Assert.Contains("empty username", Bad("@host"));
        Assert.Contains("empty host", Bad("user@"));
    }

    /// <summary>Happy: -l/-p/-i map to profile fields.</summary>
    [Fact]
    public void Flags_LPI_MapToProfile()
    {
        var o = Ok("-l", "bob", "-p", "2222", "-i", @"C:\keys\id_ed25519", "host");
        var profile = o.ToProfile();
        Assert.Equal("bob", profile.Username);
        Assert.Equal(2222, profile.Port);
        Assert.Equal(@"C:\keys\id_ed25519", profile.PrivateKeyPath);
        Assert.Equal("host", profile.Host);
    }

    /// <summary>Unhappy: missing values, empty values, bad ports.</summary>
    [Theory]
    [InlineData(new[] { "-l" }, "requires a value")]
    [InlineData(new[] { "-p" }, "requires a value")]
    [InlineData(new[] { "-i" }, "requires a value")]
    [InlineData(new[] { "-c" }, "requires a value")]
    [InlineData(new[] { "-o" }, "requires a value")]
    [InlineData(new[] { "-l", "" }, "non-empty username")]
    [InlineData(new[] { "-i", " " }, "key file path")]
    [InlineData(new[] { "-p", "abc" }, "invalid port")]
    [InlineData(new[] { "-p", "0" }, "invalid port")]
    [InlineData(new[] { "-p", "65536" }, "invalid port")]
    [InlineData(new[] { "-p", "-1" }, "invalid port")]
    [InlineData(new[] { "-p", " 22" }, "invalid port")]
    public void Flags_Unhappy(string[] args, string expected)
        => Assert.Contains(expected, Bad(args));

    /// <summary>Happy: -c comma list (OpenSSH syntax), trimmed.</summary>
    [Fact]
    public void CipherList_Parsed()
    {
        var o = Ok("-c", "aes256-ctr, aes128-ctr", "host");
        Assert.Equal(["aes256-ctr", "aes128-ctr"], o.Ciphers);
    }

    /// <summary>Unhappy: empty entries in cipher list.</summary>
    [Fact]
    public void CipherList_EmptyEntry_Rejected()
    {
        Assert.Contains("empty cipher name", Bad("-c", "aes256-ctr,,aes128-ctr", "host"));
        Assert.Contains("empty cipher", Bad("-c", "", "host"));
    }

    /// <summary>Happy: -v/-vv/-vvv verbosity; max wins when stacked.</summary>
    [Fact]
    public void Verbosity_Levels()
    {
        Assert.Equal(1, Ok("-v").Verbosity);
        Assert.Equal(2, Ok("-vv").Verbosity);
        Assert.Equal(3, Ok("-vvv").Verbosity);
        Assert.Equal(3, Ok("-v", "-vvv", "-v").Verbosity);
    }

    /// <summary>Happy: -V sets ShowVersion (Desktop exits before window).</summary>
    [Fact]
    public void ShowVersion_Flag()
        => Assert.True(Ok("-V").ShowVersion);

    /// <summary>0.1.36: --no-tabs is long-only, idempotent, and does not consume the target.</summary>
    [Fact]
    public void NoTabs_LongOnly_Idempotent()
    {
        Assert.False(Ok().NoTabs);
        var o = Ok("--no-tabs", "--no-tabs", "alice@example.com");
        Assert.True(o.NoTabs);
        Assert.Equal("example.com", o.Host);
        Assert.Equal("alice", o.Username);
        Assert.Contains("--no-tabs", CommandLineParser.Usage);
        Assert.Contains("unknown switch '-S'", Bad("-S"));
        Assert.Contains("unknown switch '--single'", Bad("--single"));
    }

    /// <summary>0.1.38 T5: diagnostics flags parse but never reach SessionProfile/JSON.</summary>
    [Fact]
    public void DiagnosticsFlags_ParseWithoutProfileImpact()
    {
        var o = Ok("--watchdog-timeout=45", "--crash-dump", "alice@example.com");
        Assert.Equal(45, o.WatchdogTimeout);
        Assert.True(o.CrashDump);
        var json = System.Text.Json.JsonSerializer.Serialize(o.ToProfile());
        Assert.DoesNotContain("Watchdog", json, StringComparison.Ordinal);
        Assert.DoesNotContain("CrashDump", json, StringComparison.Ordinal);
        Assert.Contains("--watchdog-timeout", CommandLineParser.Usage);
        Assert.Contains("--crash-dump", CommandLineParser.Usage);
    }

    /// <summary>0.1.38 T5: watchdog timeout is strict seconds, 1-3600.</summary>
    [Theory]
    [InlineData("--watchdog-timeout=0")]
    [InlineData("--watchdog-timeout=3601")]
    [InlineData("--watchdog-timeout=abc")]
    [InlineData("--watchdog-timeout=")]
    public void Watchdog_InvalidValuesFail(string flag)
        => Assert.Contains("invalid --watchdog-timeout", Bad(flag));

    /// <summary>Happy: -o supported keys, Key=Value and Key Value forms; later wins.</summary>
    [Fact]
    public void Option_SupportedKeys_LaterWins()
    {
        var o = Ok("-o", "Port=2200", "-o", "Port=2201", "-o", "User=carol",
            "-o", "HostName=opt.example", "-o", "Compression=none",
            "-o", "StrictHostKeyChecking=accept-new", "-o", "Ciphers=aes128-ctr");
        Assert.Equal(2201, o.Port);
        Assert.Equal("carol", o.Username);
        Assert.Equal("opt.example", o.Host);
        Assert.Equal(["aes128-ctr"], o.Ciphers);

        var spaced = Ok("-o", "Port 2222");
        Assert.Equal(2222, spaced.Port);
    }

    /// <summary>Unhappy: malformed -o, unknown keys, unsupported values.</summary>
    [Theory]
    [InlineData("Port", "expected Key=Value")]
    [InlineData("Port=", "expected Key=Value")]
    [InlineData("=22", "expected Key=Value")]
    [InlineData("ForwardAgent=yes", "unsupported option key")]
    [InlineData("Port=abc", "invalid port")]
    [InlineData("Compression=yes", "invalid Compression")]
    [InlineData("StrictHostKeyChecking=no", "TOFU policy")]
    [InlineData("User=", "expected Key=Value")]
    public void Option_Unhappy(string pair, string expected)
        => Assert.Contains(expected, Bad("-o", pair));

    /// <summary>Precedence: explicit flags beat -o regardless of order.</summary>
    [Fact]
    public void Precedence_FlagsBeatOptions()
    {
        var o = Ok("-o", "Port=9999", "-p", "22", "-o", "User=optuser", "-l", "flaguser",
            "-o", "Ciphers=aes128-ctr", "-c", "aes256-ctr", "host");
        Assert.Equal(22, o.Port);
        Assert.Equal("flaguser", o.Username);
        Assert.Equal(["aes256-ctr"], o.Ciphers);
    }

    /// <summary>Precedence: positional user@ beats -o User; -l beats positional.</summary>
    [Fact]
    public void Precedence_PositionalUser()
    {
        var o = Ok("-o", "User=optuser", "posuser@host");
        Assert.Equal("posuser", o.Username);
        var withFlag = Ok("-l", "flaguser", "posuser@host");
        Assert.Equal("flaguser", withFlag.Username);
    }

    /// <summary>Happy: -- ends switch scanning; a dash-leading host still parses.</summary>
    [Fact]
    public void EndOfSwitches_DoubleDash()
    {
        var o = Ok("--", "-weird-host");
        Assert.Equal("-weird-host", o.Host);
    }

    /// <summary>Unhappy: trailing args after host (no remote exec); args after --.</summary>
    [Fact]
    public void TrailingArgs_Rejected()
    {
        Assert.Contains("remote commands are not supported", Bad("host", "ls", "-la"));
        Assert.Contains("after '--'", Bad("--", "host", "-x"));
    }

    /// <summary>Unhappy: every recognized-but-unimplemented spec switch fails naming the gap doc.</summary>
    [Theory]
    [InlineData("-A")]
    [InlineData("-b")]
    [InlineData("-f")]
    [InlineData("-N")]
    [InlineData("-s")]
    [InlineData("-T")]
    [InlineData("-t")]
    public void UnsupportedSwitches_FailExplicitly(string sw)
    {
        var error = Bad(sw);
        Assert.Contains("not supported", error);
        Assert.Contains("todo-command-line.md", error);
    }

    /// <summary>Unhappy: unknown switches fail (never silently ignored).</summary>
    [Fact]
    public void UnknownSwitch_Rejected()
        => Assert.Contains("unknown switch '-Z'", Bad("-Z"));

    /// <summary>Happy: full realistic invocation round-trips into a profile.</summary>
    [Fact]
    public void FullInvocation_ToProfile()
    {
        var o = Ok("-v", "-l", "testbash", "-p", "22", "-i", "key.ppk",
            "-c", "aes128-ctr", "-o", "Compression=none", "192.168.0.12");
        Assert.True(o.CanAutoConnect);
        var p = o.ToProfile();
        Assert.Equal("testbash@192.168.0.12", p.Name);
        Assert.Equal(["aes128-ctr"], p.Ciphers);
        Assert.Equal(1, o.Verbosity);
    }

    /// <summary>Happy: -o IdentityAgent values map per OpenSSH semantics; later wins.</summary>
    [Fact]
    public void IdentityAgent_Values()
    {
        Assert.Null(Ok("host").IdentityAgent);
        Assert.Equal("none", Ok("-o", "IdentityAgent=none", "host").IdentityAgent);
        Assert.Null(Ok("-o", "IdentityAgent=SSH_AUTH_SOCK", "host").IdentityAgent);
        Assert.Equal(@"\\.\pipe\custom", Ok("-o", @"IdentityAgent=\\.\pipe\custom", "host").IdentityAgent);
        // Later -o wins, including reset to default.
        Assert.Equal("none", Ok("-o", @"IdentityAgent=\\.\pipe\x", "-o", "IdentityAgent=none", "host").IdentityAgent);
        Assert.Null(Ok("-o", "IdentityAgent=none", "-o", "IdentityAgent=SSH_AUTH_SOCK", "host").IdentityAgent);
        // Flows into the profile.
        Assert.Equal("none", Ok("-o", "IdentityAgent=none", "u@h").ToProfile().IdentityAgent);
    }

    /// <summary>Unhappy: empty IdentityAgent value rejected.</summary>
    [Fact]
    public void IdentityAgent_Empty_Rejected()
        => Assert.Contains("empty IdentityAgent", Bad("-o", "IdentityAgent= "));

    /// <summary>Usage text mentions every implemented switch (docs parity).</summary>
    [Fact]
    public void Usage_CoversImplementedSwitches()
    {
        foreach (var sw in new[] { "-l", "-p", "-i", "-c", "-L", "-R", "-D", "-g", "-o", "-v", "-V" })
        {
            Assert.Contains(sw, CommandLineParser.Usage);
        }
        foreach (var key in new[] { "KexAlgorithms", "MACs", "HostKeyAlgorithms" })
        {
            Assert.Contains(key, CommandLineParser.Usage);
        }
    }

    /// <summary>0.1.33: algorithm preference -o keys parse and flow into the profile.</summary>
    [Fact]
    public void AlgorithmOptions_ParsedAndMapped()
    {
        var o = Ok("-o", "KexAlgorithms=curve25519-sha256,ecdh-sha2-nistp256",
            "-o", "MACs=hmac-sha2-256,hmac-sha1",
            "-o", "HostKeyAlgorithms=ssh-ed25519,rsa-sha2-512", "u@h");
        Assert.Equal(["curve25519-sha256", "ecdh-sha2-nistp256"], o.KexAlgorithms);
        Assert.Equal(["hmac-sha2-256", "hmac-sha1"], o.MACs);
        Assert.Equal(["ssh-ed25519", "rsa-sha2-512"], o.HostKeyAlgorithms);

        var p = o.ToProfile();
        Assert.Equal(o.KexAlgorithms, p.KexAlgorithms);
        Assert.Equal(o.MACs, p.MACs);
        Assert.Equal(o.HostKeyAlgorithms, p.HostKeyAlgorithms);
    }

    /// <summary>0.1.33: later -o wins per key; explicit -c still beats -o Ciphers.</summary>
    [Fact]
    public void AlgorithmOptions_LaterWins()
    {
        var o = Ok("-o", "KexAlgorithms=curve25519-sha256", "-o", "KexAlgorithms=ecdh-sha2-nistp256",
            "-o", "MACs=hmac-sha1", "-o", "HostKeyAlgorithms=ssh-ed25519",
            "-o", "Ciphers=aes128-ctr", "-c", "aes256-ctr", "u@h");
        Assert.Equal(["ecdh-sha2-nistp256"], o.KexAlgorithms);
        Assert.Equal(["hmac-sha1"], o.MACs);
        Assert.Equal(["ssh-ed25519"], o.HostKeyAlgorithms);
        Assert.Equal(["aes256-ctr"], o.Ciphers);
    }

    /// <summary>0.1.33: empty entries in any preference list fail fast (syntax gate).</summary>
    [Theory]
    [InlineData("KexAlgorithms=curve25519-sha256,,ecdh-sha2-nistp256", "empty key exchange name")]
    [InlineData("MACs=hmac-sha2-256,", "empty MAC name")]
    [InlineData("HostKeyAlgorithms=", "expected Key=Value")]
    public void AlgorithmOptions_Unhappy(string pair, string expected)
        => Assert.Contains(expected, Bad("-o", pair));

    /// <summary>0.1.33: repeated -i accumulates in offer order; first path keeps the legacy field.</summary>
    [Fact]
    public void RepeatedIdentity_AccumulatesInOrder()
    {
        var o = Ok("-i", "k1.ppk", "-i", "k2", "-i", "k3", "u@h");
        Assert.Equal("k1.ppk", o.IdentityFile);
        Assert.Equal(["k1.ppk", "k2", "k3"], o.IdentityFiles);
        Assert.Equal(o.IdentityFiles, o.ToProfile().IdentityFiles);
        Assert.Equal("k1.ppk", o.ToProfile().PrivateKeyPath);
    }

    /// <summary>0.1.33: -o IdentityFile accumulates with -i; later -o IdentitiesOnly wins.</summary>
    [Fact]
    public void IdentityOptions_AccumulateAndMap()
    {
        var o = Ok("-i", "k1", "-o", "IdentityFile=k2", "-o", "IdentitiesOnly=yes", "u@h");
        Assert.Equal(["k1", "k2"], o.IdentityFiles);
        Assert.True(o.IdentitiesOnly);
        var p = o.ToProfile();
        Assert.Equal(["k1", "k2"], p.IdentityFiles);
        Assert.True(p.IdentitiesOnly);

        Assert.False(Ok("-o", "IdentitiesOnly=no", "u@h").ToProfile().IdentitiesOnly);
    }

    /// <summary>0.1.33: invalid IdentitiesOnly and empty IdentityFile fail fast.</summary>
    [Theory]
    [InlineData("IdentitiesOnly=maybe", "invalid IdentitiesOnly")]
    [InlineData("IdentityFile=", "expected Key=Value")]
    public void IdentityOptions_Unhappy(string pair, string expected)
        => Assert.Contains(expected, Bad("-o", pair));

    /// <summary>0.1.40 T1: new diagnostic switches default to off and imply nothing.</summary>
    [Fact]
    public void Diagnostics40_Defaults()
    {
        var o = Ok();
        Assert.False(o.Foreground);
        Assert.Null(o.LogFile);
        Assert.Null(o.TestCrash);
        Assert.False(o.ShowHelp);
        Assert.False(o.EffectiveCrashDump);
        Assert.False(o.EffectiveLogFile);
        Assert.Equal(0, o.EffectiveVerbosity);
    }

    /// <summary>0.1.40 T1: --foreground implies dump + log + verbosity level 1, and never lowers -vv.</summary>
    [Fact]
    public void Foreground_ImpliesDiagnostics()
    {
        var o = Ok("--foreground", "u@h");
        Assert.True(o.Foreground);
        Assert.True(o.EffectiveCrashDump);
        Assert.True(o.EffectiveLogFile);
        Assert.Equal(1, o.EffectiveVerbosity);

        Assert.Equal(2, Ok("--foreground", "-vv").EffectiveVerbosity);
        // Repetition is idempotent.
        Assert.True(Ok("--foreground", "--foreground").Foreground);
    }

    /// <summary>0.1.40 T1: --log-file bare stores the startup-resolved marker; explicit paths win over it.</summary>
    [Fact]
    public void LogFile_BareAndExplicit()
    {
        var bare = Ok("--log-file");
        Assert.Equal(CommandLineOptions.DefaultLogFileMarker, bare.LogFile);
        Assert.True(bare.EffectiveLogFile);

        var explicitPath = Ok("--log-file=/x/y.log", "--foreground");
        Assert.Equal("/x/y.log", explicitPath.LogFile);
        Assert.Equal(1, explicitPath.EffectiveVerbosity);
        Assert.True(explicitPath.EffectiveCrashDump);
    }

    /// <summary>0.1.40 T1: empty --log-file and bad --test-crash values fail fast.</summary>
    [Theory]
    [InlineData("--log-file=", "--log-file requires a non-empty path")]
    [InlineData("--test-crash", "invalid --test-crash")]
    [InlineData("--test-crash=", "invalid --test-crash")]
    [InlineData("--test-crash=zzz", "invalid --test-crash 'zzz' (ui|bg|task)")]
    public void Diagnostics40_InvalidValuesFail(string flag, string expected)
        => Assert.Contains(expected, Bad(flag));

    /// <summary>0.1.40 T1: --test-crash kinds parse case-insensitively and imply dump + log.</summary>
    [Fact]
    public void TestCrash_Kinds()
    {
        var ui = Ok("--test-crash=ui");
        Assert.Equal(TestCrashKind.Ui, ui.TestCrash);
        Assert.True(ui.EffectiveCrashDump);
        Assert.True(ui.EffectiveLogFile);
        Assert.Equal(TestCrashKind.Background, Ok("--test-crash=BG").TestCrash);
        Assert.Equal(TestCrashKind.Task, Ok("--test-crash=Task").TestCrash);
    }

    /// <summary>0.1.40 T1: -h/--help wins over an invalid switch and exits successfully.</summary>
    [Fact]
    public void Help_ShortCircuitsEverything()
    {
        Assert.True(Ok("--help").ShowHelp);
        Assert.True(Ok("-h").ShowHelp);
        var mixed = Ok("--help", "-Z", "--test-crash=bogus");
        Assert.True(mixed.ShowHelp);
        // `--` still ends switch scanning, so a literal "--help" host is addressable.
        Assert.Equal("--help", Ok("--", "--help").Host);
    }

    /// <summary>0.1.40 T1: diagnostics switches never reach SessionProfile/JSON.</summary>
    [Fact]
    public void Diagnostics40_DoNotReachProfile()
    {
        var o = Ok("--foreground", "--log-file=/tmp/x.log", "--test-crash=task", "u@h");
        var json = System.Text.Json.JsonSerializer.Serialize(o.ToProfile());
        Assert.DoesNotContain("Foreground", json, StringComparison.Ordinal);
        Assert.DoesNotContain("LogFile", json, StringComparison.Ordinal);
        Assert.DoesNotContain("TestCrash", json, StringComparison.Ordinal);
        Assert.DoesNotContain("EffectiveCrashDump", json, StringComparison.Ordinal);
        Assert.DoesNotContain("EffectiveLogFile", json, StringComparison.Ordinal);
        Assert.DoesNotContain("EffectiveVerbosity", json, StringComparison.Ordinal);
    }

    /// <summary>0.1.40 T1: usage text documents the new switches.</summary>
    [Fact]
    public void Usage_CoversDiagnostics40Switches()
    {
        foreach (var sw in new[] { "-h", "--help", "--foreground", "--log-file", "--test-crash" })
        {
            Assert.Contains(sw, CommandLineParser.Usage);
        }
    }
}
