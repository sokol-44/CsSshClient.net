using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.CommandLine;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.3 T3: CLI startup flow — ApplyStartupOptions pre-fills the initial
/// quick-connect form and auto-connects only when host+user are present;
/// cipher preference flows into the transport profile. Headless fakes, no
/// network. Parser happy/unhappy pairs live in Core CommandLineParserTests.
/// </summary>
public sealed class CliStartupTests
{
    /// <summary>Parses expecting success (Core parser is the source of truth).</summary>
    private static CommandLineOptions Parse(params string[] args)
    {
        Assert.True(CommandLineParser.TryParse(args, out var o, out var e), e);
        return o;
    }

    /// <summary>Drains posted dispatcher work so Post-based VM updates settle.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Happy: complete target pre-fills the form AND swaps to a terminal tab.</summary>
    [AvaloniaFact]
    public async Task CompleteTarget_AutoConnects()
    {
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse("-l", "alice", "-p", "2222", "-i", "key.ppk", "example.com"));
        // ConnectCommand is async fire-and-forget from ApplyStartupOptions; yield.
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        var terminal = Assert.IsType<TerminalViewModel>(vm.SelectedTab);
        Assert.Equal("alice@example.com", terminal.Title);
        var fake = Assert.Single(factory.Sessions);
        Assert.Equal(1, fake.ConnectCount);
        var profile = fake.LastProfile!;
        Assert.Equal("example.com", profile.Host);
        Assert.Equal(2222, profile.Port);
        Assert.Equal("alice", profile.Username);
        Assert.Equal("key.ppk", profile.PrivateKeyPath);
        await vm.ShutdownAsync();
    }

    /// <summary>Happy: host-only pre-fills but does NOT connect (never guess a user).</summary>
    [AvaloniaFact]
    public void HostOnly_PreFills_NoConnect()
    {
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse("-p", "2200", "example.com"));

        var form = Assert.IsType<QuickConnectViewModel>(vm.SelectedTab);
        Assert.Equal("example.com", form.Host);
        Assert.Equal(2200, form.Port);
        Assert.Equal(string.Empty, form.Username);
        Assert.Empty(factory.Sessions);
    }

    /// <summary>Happy: -c cipher list reaches the transport profile.</summary>
    [AvaloniaFact]
    public async Task Ciphers_FlowToProfile()
    {
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse("-c", "aes128-ctr,aes256-ctr", "u@h"));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        Assert.Equal(["aes128-ctr", "aes256-ctr"], factory.Sessions[0].LastProfile!.Ciphers);
        await vm.ShutdownAsync();
    }

    /// <summary>Happy: -o User/Port/HostName pre-fill identically to flags.</summary>
    [AvaloniaFact]
    public async Task OptionsOnlyTarget_AutoConnects()
    {
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse("-o", "HostName=h", "-o", "User=bob", "-o", "Port=2201"));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        var profile = factory.Sessions[0].LastProfile!;
        Assert.Equal("h", profile.Host);
        Assert.Equal("bob", profile.Username);
        Assert.Equal(2201, profile.Port);
        await vm.ShutdownAsync();
    }

    /// <summary>
    /// Unhappy: transport connect failure surfaces in the terminal tab's
    /// banner (DisconnectReason), not a crash — the form→terminal swap happens
    /// on validation, the connect result lands in TerminalViewModel.
    /// </summary>
    [AvaloniaFact]
    public async Task ConnectFailure_ShowsBanner()
    {
        var factory = new FakeSessionFactory
        {
            Created = s => s.ConnectError = new InvalidOperationException("auth failed")
        };
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse("u@h"));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        var terminal = Assert.IsType<TerminalViewModel>(vm.SelectedTab);
        Assert.Contains("auth failed", terminal.DisconnectReason);
        Assert.False(terminal.IsConnected);
        await vm.ShutdownAsync();
    }

    /// <summary>Unhappy: null options rejected (argument validation).</summary>
    [AvaloniaFact]
    public void NullOptions_Throws()
    {
        var vm = new MainWindowViewModel(new FakeStorage(), new FakeSessionFactory(), new FakeDialogs());
        Assert.Throws<ArgumentNullException>(() => vm.ApplyStartupOptions(null!));
    }

    /// <summary>Happy: no CLI target leaves the default empty form (unchanged behavior).</summary>
    [AvaloniaFact]
    public void EmptyOptions_FormUnchanged()
    {
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse());

        var form = Assert.IsType<QuickConnectViewModel>(vm.SelectedTab);
        Assert.Equal(string.Empty, form.Host);
        Assert.Empty(factory.Sessions);
    }

    /// <summary>Happy: -o IdentityAgent reaches the transport profile via the form.</summary>
    [AvaloniaFact]
    public async Task IdentityAgent_FlowsToProfile()
    {
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse("-o", "IdentityAgent=none", "u@h"));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        Assert.Equal("none", factory.Sessions[0].LastProfile!.IdentityAgent);
        await vm.ShutdownAsync();
    }

    /// <summary>Happy: selecting a saved profile restores its agent selection.</summary>
    [AvaloniaFact]
    public async Task SavedProfile_RestoresIdentityAgent()
    {
        var storage = new FakeStorage();
        storage.Profiles.Add(new CsSshClient.Core.Models.SessionProfile
        {
            Name = "rig",
            Host = "h",
            Username = "u",
            IdentityAgent = @"\\.\pipe\custom"
        });
        var vm = new MainWindowViewModel(storage, new FakeSessionFactory(), new FakeDialogs());
        var form = (QuickConnectViewModel)vm.SelectedTab!;
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        form.SelectedProfile = form.SavedProfiles.Single(p => p.Name == "rig");
        Assert.Equal(@"\\.\pipe\custom", form.IdentityAgent);
    }

    /// <summary>Happy: selecting a saved profile restores its cipher preference.</summary>
    [AvaloniaFact]
    public async Task SavedProfile_RestoresCiphers()
    {
        var storage = new FakeStorage();
        storage.Profiles.Add(new CsSshClient.Core.Models.SessionProfile
        {
            Name = "rig",
            Host = "h",
            Username = "u",
            Ciphers = ["aes256-ctr"]
        });
        var vm = new MainWindowViewModel(storage, new FakeSessionFactory(), new FakeDialogs());
        var form = (QuickConnectViewModel)vm.SelectedTab!;
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        form.SelectedProfile = form.SavedProfiles.Single(p => p.Name == "rig");
        Assert.Equal(["aes256-ctr"], form.Ciphers);
    }

    /// <summary>0.1.33: algorithm preference options reach the transport profile.</summary>
    [AvaloniaFact]
    public async Task AlgorithmPreferences_FlowToProfile()
    {
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse(
            "-o", "KexAlgorithms=curve25519-sha256",
            "-o", "MACs=hmac-sha2-256",
            "-o", "HostKeyAlgorithms=ssh-ed25519", "u@h"));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        var profile = factory.Sessions[0].LastProfile!;
        Assert.Equal(["curve25519-sha256"], profile.KexAlgorithms);
        Assert.Equal(["hmac-sha2-256"], profile.MACs);
        Assert.Equal(["ssh-ed25519"], profile.HostKeyAlgorithms);
        await vm.ShutdownAsync();
    }

    /// <summary>0.1.33: selecting a saved profile restores all three preference lists.</summary>
    [AvaloniaFact]
    public async Task SavedProfile_RestoresAlgorithmPreferences()
    {
        var storage = new FakeStorage();
        storage.Profiles.Add(new CsSshClient.Core.Models.SessionProfile
        {
            Name = "rig",
            Host = "h",
            Username = "u",
            KexAlgorithms = ["curve25519-sha256"],
            MACs = ["hmac-sha2-256"],
            HostKeyAlgorithms = ["ssh-ed25519"]
        });
        var vm = new MainWindowViewModel(storage, new FakeSessionFactory(), new FakeDialogs());
        var form = (QuickConnectViewModel)vm.SelectedTab!;
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        form.SelectedProfile = form.SavedProfiles.Single(p => p.Name == "rig");
        Assert.Equal(["curve25519-sha256"], form.KexAlgorithms);
        Assert.Equal(["hmac-sha2-256"], form.MACs);
        Assert.Equal(["ssh-ed25519"], form.HostKeyAlgorithms);
    }

    /// <summary>0.1.33: repeated -i and IdentitiesOnly reach the transport profile in order.</summary>
    [AvaloniaFact]
    public async Task MultiIdentity_FlowsToProfile()
    {
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse("-i", "k1.ppk", "-i", "k2", "-o", "IdentitiesOnly=yes", "u@h"));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        var profile = factory.Sessions[0].LastProfile!;
        Assert.Equal(["k1.ppk", "k2"], profile.IdentityFiles);
        Assert.Equal("k1.ppk", profile.PrivateKeyPath);
        Assert.True(profile.IdentitiesOnly);
        await vm.ShutdownAsync();
    }

    /// <summary>0.1.33: selecting a saved profile restores its identity list and policy.</summary>
    [AvaloniaFact]
    public async Task SavedProfile_RestoresIdentities()
    {
        var storage = new FakeStorage();
        storage.Profiles.Add(new CsSshClient.Core.Models.SessionProfile
        {
            Name = "rig",
            Host = "h",
            Username = "u",
            IdentityFiles = ["k1", "k2"],
            IdentitiesOnly = true
        });
        var vm = new MainWindowViewModel(storage, new FakeSessionFactory(), new FakeDialogs());
        var form = (QuickConnectViewModel)vm.SelectedTab!;
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        form.SelectedProfile = form.SavedProfiles.Single(p => p.Name == "rig");
        Assert.Equal(["k1", "k2"], form.IdentityFiles);
        Assert.True(form.IdentitiesOnly);
    }

    /// <summary>0.1.34: forwarding + proxy CLI metadata reaches the transport profile.</summary>
    [AvaloniaFact]
    public async Task ProxyAndForwards_FlowToProfile()
    {
        var factory = new FakeSessionFactory();
        var vm = new MainWindowViewModel(new FakeStorage(), factory, new FakeDialogs());

        vm.ApplyStartupOptions(Parse("-L", "8080:localhost:22", "-D", "1080", "-g",
            "-o", "Proxy=Socks5", "-o", "ProxyHost=proxy.example", "-o", "ProxyPort=1080",
            "-o", "ProxyUser=proxyuser", "-o", "ProxyJump=jump.example", "u@h"));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        RunDispatcher();

        var profile = factory.Sessions[0].LastProfile!;
        Assert.Single(profile.LocalForwards);
        Assert.Single(profile.DynamicForwards);
        Assert.True(profile.GatewayPorts);
        Assert.Equal("socks5", profile.Proxy);
        Assert.Equal("proxy.example", profile.ProxyHost);
        Assert.Equal(1080, profile.ProxyPort);
        Assert.Equal("proxyuser", profile.ProxyUser);
        Assert.Equal("jump.example", profile.ProxyJump);
        await vm.ShutdownAsync();
    }
}
