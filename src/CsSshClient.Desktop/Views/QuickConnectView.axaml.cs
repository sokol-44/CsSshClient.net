using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using CsSshClient.Core.Services;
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
    internal void OnAdvancedOptions(object? sender, RoutedEventArgs e)
        => _ = RunUiActionAsync(ShowAdvancedOptionsAsync);

    private async Task ShowAdvancedOptionsAsync()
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
    internal void OnKeyDownTunnel(object? sender, KeyEventArgs e)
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
            e.Handled = true;
            _ = RunUiActionAsync(() => vm.ConnectCommand.ExecuteAsync(null));
            return;
        }

        if (e.Key == Key.Delete && vm.SelectedProfile is not null && e.Source is ListBoxItem or ListBox)
        {
            e.Handled = true;
            _ = RunUiActionAsync(() => ConfirmAndDeleteAsync(vm));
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
    internal void OnBrowseKey(object? sender, RoutedEventArgs e)
        => _ = RunUiActionAsync(BrowseKeyAsync);

    private async Task BrowseKeyAsync()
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

    /// <summary>Runs an async UI event action and logs failures instead of crashing the process.</summary>
    internal static async Task RunUiActionAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            DebugLog.Emit(DiagnosticLevel.Basic, $"quick-connect UI action failed ({ex.GetType().Name}): {ex.Message}");
        }
    }
}

