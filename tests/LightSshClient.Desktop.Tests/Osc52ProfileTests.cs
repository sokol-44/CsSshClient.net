using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using LightSshClient.Core.Models;
using LightSshClient.Desktop.Services;
using LightSshClient.Desktop.ViewModels;
using LightSshClient.Desktop.Views;

namespace LightSshClient.Desktop.Tests;

/// <summary>
/// 0.1.7 T5: OSC 52 profile gates — SessionFactory passes AllowOsc52Write/Read
/// into TerminalOptions; TerminalView wires bridge clipboard events to the
/// system clipboard on the UI thread (write + query-answer round trip).
/// Fake transport; real bridge; headless clipboard.
/// </summary>
public sealed class Osc52ProfileTests
{
    private static readonly SessionProfile Profile = new() { Host = "rig", Username = "testbash", Name = "rig-session" };

    /// <summary>Drains posted dispatcher work.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Factory defaults: write denied, read allowed.</summary>
    [Fact]
    public void Factory_DefaultGates_WriteDeny_ReadAllow()
    {
        var factory = new SessionFactory(new FakeStorage());
        var bundle = factory.Create(Profile);
        lock (bundle.Bridge.AcquireLock())
        {
            Assert.False(bundle.Bridge.Terminal.Options.AllowOsc52Write);
            Assert.True(bundle.Bridge.Terminal.Options.AllowOsc52Read);
        }
    }

    /// <summary>Profile flags flow into the engine options (opt-in write, opt-out read).</summary>
    [Fact]
    public void Factory_ProfileGates_PassedToOptions()
    {
        var factory = new SessionFactory(new FakeStorage());
        var bundle = factory.Create(Profile with { AllowOsc52Write = true, AllowOsc52Read = false });
        lock (bundle.Bridge.AcquireLock())
        {
            Assert.True(bundle.Bridge.Terminal.Options.AllowOsc52Write);
            Assert.False(bundle.Bridge.Terminal.Options.AllowOsc52Read);
        }
    }

    /// <summary>OSC 52 write with the gate open lands on the headless clipboard via the view wiring.</summary>
    [AvaloniaFact]
    public async Task View_WriteAllowed_TextReachesClipboard()
    {
        var factory = new FakeSessionFactory();
        var vm = new TerminalViewModel(Profile with { AllowOsc52Write = true }, factory, new FakeDialogs());
        RunDispatcher();

        var view = new TerminalView { DataContext = vm };
        var window = new Window { Content = view, Width = 400, Height = 300 };
        window.Show();
        RunDispatcher();

        // Gate lives on the engine options; the fake factory builds default
        // options, so enable the write gate directly for this wiring test.
        lock (vm.Bridge.AcquireLock()) vm.Bridge.Terminal.Options.AllowOsc52Write = true;

        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes("osc52 clipboard text"));
        factory.Sessions[0].Emit(Encoding.UTF8.GetBytes($"\x1b]52;c;{payload}\x07"));
        RunDispatcher();
        await Task.Yield(); // clipboard SetDataAsync continuation
        RunDispatcher();

        var clipboard = window.Clipboard;
        Assert.NotNull(clipboard);
        using var transfer = await clipboard!.TryGetDataAsync();
        var text = transfer is null ? null : await transfer.TryGetTextAsync();
        Assert.Equal("osc52 clipboard text", text);

        window.Close();
        await vm.DisposeAsync();
    }

    /// <summary>OSC 52 query answers with the clipboard content, base64-encoded, to the remote.</summary>
    [AvaloniaFact]
    public async Task View_Query_AnswersWithClipboardText()
    {
        var factory = new FakeSessionFactory();
        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());
        RunDispatcher();

        var view = new TerminalView { DataContext = vm };
        var window = new Window { Content = view, Width = 400, Height = 300 };
        window.Show();
        RunDispatcher();

        // Seed the clipboard.
        var seed = new DataTransfer();
        seed.Add(DataTransferItem.CreateText("query answer"));
        await window.Clipboard!.SetDataAsync(seed);

        factory.Sessions[0].Emit(Encoding.UTF8.GetBytes("\x1b]52;c;?\x07"));
        RunDispatcher();
        await Task.Yield(); // clipboard read + response continuation
        RunDispatcher();

        var sent = Encoding.UTF8.GetString(factory.Sessions[0].Sent.SelectMany(b => b).ToArray());
        Assert.Contains($"52;c;{Convert.ToBase64String(Encoding.UTF8.GetBytes("query answer"))}", sent);

        window.Close();
        await vm.DisposeAsync();
    }

    /// <summary>Write denied by default: clipboard untouched, no crash.</summary>
    [AvaloniaFact]
    public async Task View_WriteDenied_ClipboardUntouched()
    {
        var factory = new FakeSessionFactory();
        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());
        RunDispatcher();

        var view = new TerminalView { DataContext = vm };
        var window = new Window { Content = view, Width = 400, Height = 300 };
        window.Show();
        RunDispatcher();

        var seed = new DataTransfer();
        seed.Add(DataTransferItem.CreateText("original"));
        await window.Clipboard!.SetDataAsync(seed);

        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes("hostile overwrite"));
        factory.Sessions[0].Emit(Encoding.UTF8.GetBytes($"\x1b]52;c;{payload}\x07"));
        RunDispatcher();
        await Task.Yield();
        RunDispatcher();

        using var transfer = await window.Clipboard!.TryGetDataAsync();
        var text = transfer is null ? null : await transfer.TryGetTextAsync();
        Assert.Equal("original", text);

        window.Close();
        await vm.DisposeAsync();
    }
}