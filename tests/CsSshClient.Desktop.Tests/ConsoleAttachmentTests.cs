using CsSshClient.Desktop.Services;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.40 T2: console attachment is best-effort and must never throw or leave
/// <see cref="Console.Out"/> unusable. The headless test host may or may not
/// own a console, so assertions stay host-independent.
/// </summary>
public sealed class ConsoleAttachmentTests
{
    /// <summary>Attach never throws and leaves the standard writers usable.</summary>
    [Fact]
    public void TryAttach_IsBestEffort()
    {
        var attached = ConsoleAttachment.TryAttach();
        Assert.IsType<bool>(attached);
        Assert.Equal(attached, ConsoleAttachment.Attached);

        // A broken attach must not poison Console.Out for later diagnostics.
        Console.Out.Write(string.Empty);
        Console.Error.Write(string.Empty);
    }

    /// <summary>The no-console fallback text documents every 0.1.40 switch.</summary>
    [Fact]
    public void UsageFallbackText_CoversSwitches()
    {
        var text = ConsoleAttachment.UsageFallbackText();
        Assert.Contains("--foreground", text);
        Assert.Contains("--log-file", text);
        Assert.Contains("--test-crash", text);
        Assert.Contains("--help", text);
    }
}
