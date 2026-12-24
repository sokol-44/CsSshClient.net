using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.Services;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// Gate 4: quick-connect form behavior (docs/prompt/0.1.0/04 §2) — validation, profile
/// upsert/delete/selection, LastUsedUtc update on connect.
/// </summary>
public sealed class QuickConnectViewModelTests
{
    /// <summary>Drains posted dispatcher work.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Connect requires Host and Username; invalid port rejected.</summary>
    [AvaloniaFact]
    public async Task Connect_Validation()
    {
        var storage = new FakeStorage();
        var vm = new QuickConnectViewModel(storage);

        await vm.ConnectCommand.ExecuteAsync(null);
        Assert.NotNull(vm.ErrorMessage); // host/user missing

        vm.Host = "rig";
        vm.Username = "u";
        vm.Port = 0;
        await vm.ConnectCommand.ExecuteAsync(null);
        Assert.Contains("Port", vm.ErrorMessage);
    }

    /// <summary>Save upserts by name; defaults name to user@host; persists via storage.</summary>
    [AvaloniaFact]
    public async Task SaveProfile_UpsertsByName()
    {
        var storage = new FakeStorage();
        var vm = new QuickConnectViewModel(storage)
        {
            Host = "rig",
            Username = "testbash",
            Port = 2222,
            FontSize = 16
        };

        await vm.SaveProfileCommand.ExecuteAsync(null);
        var saved = Assert.Single(storage.Profiles);
        Assert.Equal("testbash@rig", saved.Name);
        Assert.Equal(2222, saved.Port);
        Assert.Equal(16, saved.FontSize);

        // Second save with the same name replaces, not appends.
        vm.FontSize = 18;
        await vm.SaveProfileCommand.ExecuteAsync(null);
        var updated = Assert.Single(storage.Profiles);
        Assert.Equal(18, updated.FontSize);
    }

    /// <summary>Selecting a saved profile populates the form fields.</summary>
    [AvaloniaFact]
    public async Task SelectProfile_PopulatesForm()
    {
        var storage = new FakeStorage();
        var vm = new QuickConnectViewModel(storage) { Host = "h1", Username = "u1", PrivateKeyPath = @"C:\keys\id_ed25519" };
        await vm.SaveProfileCommand.ExecuteAsync(null);
        RunDispatcher();

        var fresh = new QuickConnectViewModel(storage);
        RunDispatcher();
        fresh.SelectedProfile = Assert.Single(fresh.SavedProfiles);

        Assert.Equal("h1", fresh.Host);
        Assert.Equal("u1", fresh.Username);
        Assert.Equal(@"C:\keys\id_ed25519", fresh.PrivateKeyPath);
        Assert.Equal("u1@h1", fresh.SessionName);
    }

    /// <summary>Delete removes the profile from storage and the list.</summary>
    [AvaloniaFact]
    public async Task DeleteProfile_RemovesFromStorage()
    {
        var storage = new FakeStorage();
        var vm = new QuickConnectViewModel(storage) { Host = "h", Username = "u" };
        await vm.SaveProfileCommand.ExecuteAsync(null);
        RunDispatcher();

        await vm.DeleteProfileCommand.ExecuteAsync(Assert.Single(vm.SavedProfiles));

        Assert.Empty(storage.Profiles);
        Assert.Empty(vm.SavedProfiles);
    }

    /// <summary>Connecting a saved profile bumps LastUsedUtc and reuses its identity.</summary>
    [AvaloniaFact]
    public async Task Connect_SavedProfile_UpdatesLastUsed()
    {
        var storage = new FakeStorage();
        var old = DateTimeOffset.UtcNow.AddDays(-3);
        storage.Profiles.Add(new SessionProfile
        {
            Name = "rig",
            Host = "h",
            Username = "u",
            FontFamily = TerminalFontService.UniversalFontName,
            LastUsedUtc = old
        });

        var vm = new QuickConnectViewModel(storage);
        RunDispatcher();
        vm.SelectedProfile = Assert.Single(vm.SavedProfiles);

        SessionProfile? requested = null;
        vm.ConnectRequested += p => requested = p;
        await vm.ConnectCommand.ExecuteAsync(null);

        Assert.NotNull(requested);
        Assert.Equal(storage.Profiles[0].Id, requested!.Id);
        Assert.True(storage.Profiles[0].LastUsedUtc > old);
    }

    /// <summary>Ad-hoc connect passes trimmed form values without touching storage.</summary>
    [AvaloniaFact]
    public async Task Connect_AdHoc_DoesNotPersist()
    {
        var storage = new FakeStorage();
        var vm = new QuickConnectViewModel(storage) { Host = " rig ", Username = " u " };

        SessionProfile? requested = null;
        vm.ConnectRequested += p => requested = p;
        await vm.ConnectCommand.ExecuteAsync(null);

        Assert.Equal("rig", requested!.Host);
        Assert.Equal("u", requested.Username);
        Assert.Empty(storage.Profiles);
    }
}
