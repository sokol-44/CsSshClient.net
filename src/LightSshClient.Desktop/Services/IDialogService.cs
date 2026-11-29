using LightSshClient.Core.Models;

namespace LightSshClient.Desktop.Services;

/// <summary>
/// UI dialog port (dependency inversion): ViewModels request host-key decisions
/// and secrets without knowing about windows. Implemented by the Desktop view
/// layer; headless tests provide scripted answers.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Shows the TOFU host-key confirmation (or mismatch security warning).
    /// </summary>
    /// <param name="request">Fingerprint payload from the SSH layer.</param>
    Task<HostKeyDecision> ConfirmHostKeyAsync(HostKeyVerificationRequest request);

    /// <summary>
    /// Prompts for a password/passphrase; returns null when cancelled.
    /// </summary>
    /// <param name="prompt">Prompt text from the server or key loader.</param>
    /// <param name="isSecret">True → mask input.</param>
    Task<string?> PromptSecretAsync(string prompt, bool isSecret);
}