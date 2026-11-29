using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using LightSshClient.Core.Models;
using LightSshClient.Desktop.Views;

namespace LightSshClient.Desktop.Services;

/// <summary>
/// Window-backed <see cref="IDialogService"/> (Adapter). SSH callbacks arrive on
/// worker threads; every dialog is marshalled to the UI thread and awaited via
/// ShowDialog, so the SSH worker blocks until the user answers (SSH.NET's
/// synchronous auth contract).
/// </summary>
public sealed class DialogService : IDialogService
{
    /// <summary>Resolves the owner window from the desktop lifetime.</summary>
    private static Window? Owner =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    /// <inheritdoc/>
    public Task<HostKeyDecision> ConfirmHostKeyAsync(HostKeyVerificationRequest request)
        => Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Owner is not { } owner)
            {
                return HostKeyDecision.Reject; // no UI: fail closed
            }

            var result = await new HostKeyDialog(request).ShowDialog<object?>(owner);
            return result as HostKeyDecision? ?? HostKeyDecision.Reject;
        });

    /// <inheritdoc/>
    public Task<string?> PromptSecretAsync(string prompt, bool isSecret)
        => Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Owner is not { } owner)
            {
                return null; // no UI: cancel auth
            }

            return await new SecretPromptDialog(prompt, isSecret).ShowDialog<string?>(owner);
        });
}