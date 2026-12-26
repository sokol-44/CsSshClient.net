using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace CsSshClient.Desktop.Views;

/// <summary>
/// Modal password/passphrase prompt (docs/prompt/0.1.0/04 §2). Result: entered string or
/// null on cancel/close. Never persists the secret (Core storage invariant).
/// </summary>
public partial class SecretPromptDialog : Window
{
    /// <summary>Design-time / XAML constructor.</summary>
    public SecretPromptDialog()
    {
        InitializeComponent();
    }

    /// <summary>Creates the prompt with text and masking.</summary>
    /// <param name="prompt">Server/key-loader prompt text.</param>
    /// <param name="isSecret">True → mask input characters.</param>
    public SecretPromptDialog(string prompt, bool isSecret) : this()
    {
        this.FindControl<TextBlock>("PromptText")!.Text = prompt;
        var input = this.FindControl<TextBox>("Input")!;
        input.PasswordChar = isSecret ? '●' : '\0';
        if (isSecret)
        {
            input.Classes.Add("revealPasswordButton");
        }
        input.AttachedToVisualTree += (_, _) => input.Focus();

        // Esc cancels (returns null result).
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close(null);
            }
        };
    }

    /// <summary>XAML loader hook.</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <summary>OK: return the entered value (empty string allowed — server decides).</summary>
    private void OnOk(object? sender, RoutedEventArgs e)
        => Close(this.FindControl<TextBox>("Input")!.Text ?? string.Empty);

    /// <summary>Cancel: null signals user abort to the auth layer.</summary>
    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
