using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;
using CsSshClient.Desktop.Views;

namespace CsSshClient.Desktop.Tests;

/// <summary>0.2.41: quick-connect view handlers run through the safe UI action wrapper.</summary>
public sealed class QuickConnectViewActionTests
{
    /// <summary>Advanced options without a top-level window returns safely.</summary>
    [AvaloniaFact]
    public void AdvancedOptions_WithoutTopLevel_NoThrow()
    {
        var view = new QuickConnectView();
        var error = Record.Exception(() => view.OnAdvancedOptions(view, new RoutedEventArgs()));
        Assert.Null(error);
    }

    /// <summary>Browse key without a top-level window returns safely.</summary>
    [AvaloniaFact]
    public void BrowseKey_WithoutTopLevel_NoThrow()
    {
        var view = new QuickConnectView { DataContext = new QuickConnectViewModel(new FakeStorage()) };
        var error = Record.Exception(() => view.OnBrowseKey(view, new RoutedEventArgs()));
        Assert.Null(error);
    }

    /// <summary>Enter on a selected profile starts the async connect action.</summary>
    [AvaloniaFact]
    public async Task KeyDown_EnterSelectedProfile_RunsConnectAction()
    {
        var storage = new FakeStorage();
        var profile = new SessionProfile { Name = "rig", Host = "rig", Username = "u" };
        storage.Profiles.Add(profile);
        var vm = new QuickConnectViewModel(storage) { SelectedProfile = profile };
        var view = new QuickConnectView { DataContext = vm };
        var args = KeyArgs(Key.Enter);

        view.OnKeyDownTunnel(view, args);
        await Task.Delay(20, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        Assert.True(args.Handled);
    }

    /// <summary>Delete on a selected profile starts the async delete action safely.</summary>
    [AvaloniaFact]
    public void KeyDown_DeleteSelectedProfile_StartsDeleteActionWithoutTopLevel()
    {
        var storage = new FakeStorage();
        var profile = new SessionProfile { Name = "rig", Host = "rig", Username = "u" };
        storage.Profiles.Add(profile);
        var vm = new QuickConnectViewModel(storage) { SelectedProfile = profile };
        var view = new QuickConnectView { DataContext = vm };
        var args = KeyArgs(Key.Delete);

        view.OnKeyDownTunnel(view, args);

        Assert.True(args.Handled);
    }

    /// <summary>A failing UI action is logged and never escapes the wrapper.</summary>
    [Fact]
    public async Task RunUiActionAsync_SwallowsActionFailure()
    {
        var ran = false;
        var error = await Record.ExceptionAsync(() => QuickConnectView.RunUiActionAsync(() =>
        {
            ran = true;
            return Task.FromException(new InvalidOperationException("boom"));
        }));

        Assert.Null(error);
        Assert.True(ran);
    }

    private static KeyEventArgs KeyArgs(Key key) => new()
    {
        RoutedEvent = InputElement.KeyDownEvent,
        Key = key,
        Source = new ListBox()
    };
}
