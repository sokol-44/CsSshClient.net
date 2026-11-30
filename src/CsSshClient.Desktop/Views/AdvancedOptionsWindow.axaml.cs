using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Views;

/// <summary>
/// 0.1.36: modal Advanced options dialog. Owns no state beyond its VM; Apply
/// validates and commits, Cancel discards. Returns true only on a successful
/// Apply so the caller never has to re-read a half-valid form.
/// </summary>
public partial class AdvancedOptionsWindow : Window
{
    private AdvancedOptionsViewModel? _vm;

    /// <summary>Design-time constructor.</summary>
    public AdvancedOptionsWindow()
    {
        InitializeComponent();
    }

    /// <summary>Creates the dialog over a VM pre-loaded from the quick-connect form.</summary>
    /// <param name="vm">Dialog state VM.</param>
    public AdvancedOptionsWindow(AdvancedOptionsViewModel vm) : this()
    {
        _vm = vm;
        DataContext = vm;
    }

    /// <summary>Commits validated edits and closes with a success result.</summary>
    private void OnApply(object? sender, RoutedEventArgs e)
    {
        if (_vm?.Apply() == true)
        {
            Close(true);
        }
    }

    /// <summary>Discards edits and closes with a cancellation result.</summary>
    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    /// <summary>XAML loader hook (source-generated partial).</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
