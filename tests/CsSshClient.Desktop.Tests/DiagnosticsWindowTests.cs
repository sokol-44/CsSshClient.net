using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using CsSshClient.Desktop.ViewModels;
using CsSshClient.Desktop.Views;

namespace CsSshClient.Desktop.Tests;

/// <summary>0.2.41: diagnostics window view handlers are safe fire-and-forget wrappers.</summary>
public sealed class DiagnosticsWindowTests
{
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Export bundle click invokes the safe async wrapper without throwing.</summary>
    [AvaloniaFact]
    public void ExportBundleClick_InvokesSafeHandler()
    {
        using var vm = new DiagnosticsViewModel();
        var window = new DiagnosticsWindow(vm);
        window.Show();
        try
        {
            RunDispatcher();
            var export = window.FindControl<Button>("ExportBundleButton");
            Assert.NotNull(export);

            var error = Record.Exception(() =>
            {
                export!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                RunDispatcher();
            });

            Assert.Null(error);
            Assert.NotNull(vm.StatusText);
        }
        finally
        {
            window.Close();
            RunDispatcher();
        }
    }
}
