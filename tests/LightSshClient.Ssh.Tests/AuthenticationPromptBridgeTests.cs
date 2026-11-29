using Renci.SshNet.Common;

namespace LightSshClient.Ssh.Tests;

/// <summary>
/// Tests for the keyboard-interactive prompt bridge (password/OTP UX):
/// secret masking, cancel semantics, and fail-closed behavior when no UI
/// callback exists. Uses publicly constructible SSH.NET event args —
/// no live SSH server required.
/// </summary>
public class AuthenticationPromptBridgeTests
{
    /// <summary>Hidden server prompts (IsEchoed=false) must be flagged as secrets to the UI.</summary>
    [Fact]
    public void PasswordPrompt_IsMarkedSecret_AndAnswered()
    {
        var e = new AuthenticationPromptEventArgs(
            "alice", instruction: "", language: "",
            prompts: [new AuthenticationPrompt(id: 0, isEchoed: false, request: "Password: ")]);

        string? seenText = null;
        var seenSecret = false;

        AuthenticationPromptBridge.Respond(e, (text, isSecret) =>
        {
            seenText = text;
            seenSecret = isSecret;
            return Task.FromResult<string?>("s3cret");
        });

        Assert.Equal("Password: ", seenText);
        Assert.True(seenSecret);
        Assert.Equal("s3cret", e.Prompts[0].Response);
    }

    /// <summary>Echoed prompts (e.g. confirmations) are plain text, not secrets.</summary>
    [Fact]
    public void EchoedPrompt_IsNotSecret()
    {
        var e = new AuthenticationPromptEventArgs(
            "alice", "", "",
            [new AuthenticationPrompt(0, isEchoed: true, request: "Continue? ")]);

        AuthenticationPromptBridge.Respond(e, (_, isSecret) =>
        {
            Assert.False(isSecret);
            return Task.FromResult<string?>("yes");
        });

        Assert.Equal("yes", e.Prompts[0].Response);
    }

    /// <summary>Multiple prompts (e.g. password + OTP) are answered in order.</summary>
    [Fact]
    public void MultiplePrompts_AreAnsweredInOrder()
    {
        var e = new AuthenticationPromptEventArgs(
            "alice", "", "",
            [
                new AuthenticationPrompt(0, false, "Password: "),
                new AuthenticationPrompt(1, false, "OTP: ")
            ]);

        var answers = new Queue<string>(["pw", "123456"]);
        AuthenticationPromptBridge.Respond(e, (_, _) => Task.FromResult<string?>(answers.Dequeue()));

        Assert.Equal("pw", e.Prompts[0].Response);
        Assert.Equal("123456", e.Prompts[1].Response);
    }

    /// <summary>User cancel (null) becomes an empty answer → server-side auth failure.</summary>
    [Fact]
    public void CancelledPrompt_BecomesEmptyResponse()
    {
        var e = new AuthenticationPromptEventArgs(
            "alice", "", "",
            [new AuthenticationPrompt(0, false, "Password: ")]);

        AuthenticationPromptBridge.Respond(e, (_, _) => Task.FromResult<string?>(null));

        Assert.Equal(string.Empty, e.Prompts[0].Response);
    }

    /// <summary>Without a UI callback the bridge fails closed instead of answering blindly.</summary>
    [Fact]
    public void NoCallback_ThrowsAuthenticationException()
    {
        var e = new AuthenticationPromptEventArgs(
            "alice", "", "",
            [new AuthenticationPrompt(0, false, "Password: ")]);

        Assert.Throws<SshAuthenticationException>(() => AuthenticationPromptBridge.Respond(e, null));
    }
}