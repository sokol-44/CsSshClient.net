using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using LightSshClient.Core.Models;

namespace LightSshClient.Desktop.Views;

/// <summary>
/// TOFU host-key confirmation dialog (docs/prompt/0.1.0/04 §2). Mismatch requests show a
/// security banner and hide the persist option (never silently re-trust).
/// Result: <see cref="HostKeyDecision"/>; closing the window = Reject.
/// </summary>
public partial class HostKeyDialog : Window
{
    /// <summary>Design-time / XAML constructor.</summary>
    public HostKeyDialog()
    {
        InitializeComponent();
    }

    /// <summary>Creates the dialog for one verification request.</summary>
    /// <param name="request">Fingerprint payload from the SSH layer.</param>
    public HostKeyDialog(HostKeyVerificationRequest request) : this()
    {
        this.FindControl<TextBlock>("HeaderText")!.Text = request.IsKeyMismatch
            ? $"The host key for {request.Host}:{request.Port} does not match the stored key."
            : $"The authenticity of {request.Host}:{request.Port} can't be established. Trust this key?";
        this.FindControl<TextBlock>("AlgorithmText")!.Text = $"Algorithm: {request.KeyAlgorithm}";
        this.FindControl<TextBlock>("FingerprintText")!.Text = request.Sha256Fingerprint;

        if (request.IsKeyMismatch)
        {
            this.FindControl<Border>("WarningBanner")!.IsVisible = true;
            var previous = this.FindControl<TextBlock>("PreviousText")!;
            previous.IsVisible = true;
            previous.Text = $"Stored: {request.PreviousFingerprint}";

            // Security rule: a changed key must not overwrite the trusted entry
            // from this dialog; only Reject or Accept-once are offered.
            this.FindControl<Button>("SaveButton")!.IsVisible = false;
        }

        // Closing the window without choosing = Reject (fail closed). Avalonia 12
        // Window has no DialogResult property; track the choice in a field and
        // default it on Closing so ShowDialog's result is never null-by-accident.
        Closing += (_, _) => _decision ??= HostKeyDecision.Reject;
    }

    private HostKeyDecision? _decision;

    /// <summary>XAML loader hook.</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <summary>Reject: abort the connection.</summary>
    private void OnReject(object? sender, RoutedEventArgs e) => Close(HostKeyDecision.Reject);

    /// <summary>Accept once: connect without persisting.</summary>
    private void OnOnce(object? sender, RoutedEventArgs e) => Close(HostKeyDecision.AcceptOnce);

    /// <summary>Accept and save: TOFU persist.</summary>
    private void OnSave(object? sender, RoutedEventArgs e) => Close(HostKeyDecision.AcceptAndSave);

    /// <summary>Records the decision, then closes with it as the ShowDialog result.</summary>
    private void Close(HostKeyDecision decision)
    {
        _decision = decision;
        Close((object?)decision);
    }
}