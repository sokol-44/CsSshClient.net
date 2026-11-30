using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Views;

/// <summary>
/// Quick-connect form view (docs/prompt/0.1.0/04 §3). Code-behind only for platform services
/// the VM must not touch: file picker and double-tapped list gesture.
/// </summary>
public partial class QuickConnectView : UserControl
{
    /// <summary>Loads the XAML layout.</summary>
    public QuickConnectView()
    {
        InitializeComponent();
    }

    /// <summary>XAML loader hook.</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <summary>
    /// Opens the modal Advanced options dialog. The View owns window creation;
    /// all field state and validation stay in <see cref="AdvancedOptionsViewModel"/>.
    /// </summary>
    private async void OnAdvancedOptions(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not QuickConnectViewModel vm
            || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var dialog = new AdvancedOptionsWindow(new AdvancedOptionsViewModel(vm));
        await dialog.ShowDialog<bool?>(owner);
    }

    /// <summary>Double-click on a saved profile connects immediately (PuTTY behavior).</summary>
    private void OnProfileDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is QuickConnectViewModel vm && vm.SelectedProfile is not null)
        {
            vm.ConnectCommand.Execute(null);
        }
    }

    /// <summary>Opens the key-file picker filtered for common key formats (docs/prompt/0.1.0/04 §2).</summary>
    private async void OnBrowseKey(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not QuickConnectViewModel vm || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select private key",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("SSH private keys") { Patterns = new[] { "*.ppk", "*.pem", "id_*" } },
                FilePickerFileTypes.All
            }
        });

        if (files.Count > 0)
        {
            vm.PrivateKeyPath = files[0].TryGetLocalPath();
        }
    }
}