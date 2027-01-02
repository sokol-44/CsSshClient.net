using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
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
        AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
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

    /// <summary>Keyboard shortcuts for the saved-sessions sidebar (0.2.28).</summary>
    private async void OnKeyDownTunnel(object? sender, KeyEventArgs e)
    {
        if (DataContext is not QuickConnectViewModel vm)
        {
            return;
        }

        if (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            this.FindControl<TextBox>("SessionFilterBox")?.Focus();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && vm.SelectedProfile is not null && !e.KeyModifiers.HasFlag(KeyModifiers.Control)
            && e.Source is ListBoxItem or ListBox)
        {
            // Avoid hijacking Enter from buttons/text inputs that already handle it.
            await vm.ConnectCommand.ExecuteAsync(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Delete && vm.SelectedProfile is not null && e.Source is ListBoxItem or ListBox)
        {
            await ConfirmAndDeleteAsync(vm);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Confirms and deletes the selected saved session.
    /// </summary>
    /// <param name="vm">Quick connect view model.</param>
    /// <returns>A task that completes when deletion flow finishes.</returns>
    private async Task ConfirmAndDeleteAsync(QuickConnectViewModel vm)
    {
        var profile = vm.SelectedProfile;
        if (profile is null || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var confirmed = await ShowDeleteConfirmationAsync(owner, profile.Name);
        if (confirmed && vm.SelectedProfile is not null)
        {
            await vm.DeleteProfileCommand.ExecuteAsync(vm.SelectedProfile);
        }
    }

    /// <summary>
    /// Shows a delete confirmation dialog for a saved session.
    /// </summary>
    /// <param name="owner">Owner window.</param>
    /// <param name="name">Session name.</param>
    /// <returns>A task that resolves to <c>true</c> when deletion is confirmed; otherwise <c>false</c>.</returns>
    private static Task<bool> ShowDeleteConfirmationAsync(Window owner, string name)
    {
        var tcs = new TaskCompletionSource<bool>();
        var yes = new Button { Content = "Delete", MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
        var no = new Button { Content = "Cancel", MinWidth = 80, IsDefault = true, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(no);
        buttons.Children.Add(yes);
        var dialog = new Window
        {
            Title = "Delete saved session",
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(16),
                Spacing = 12,
                Children =
                {
                    new TextBlock { Text = $"Delete saved session '{name}'?", TextWrapping = TextWrapping.Wrap },
                    buttons
                }
            }
        };
        yes.Click += (_, _) => { tcs.TrySetResult(true); dialog.Close(); };
        no.Click += (_, _) => { tcs.TrySetResult(false); dialog.Close(); };
        dialog.Closed += (_, _) => tcs.TrySetResult(false);
        _ = dialog.ShowDialog(owner);
        return tcs.Task;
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

