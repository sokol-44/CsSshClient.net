using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>Tests for <see cref="SshConfigParser"/> directives and port parsing.</summary>
public sealed class SshConfigParserTests
{
    /// <summary>Parses supported host directives and ignores invalid ports.</summary>
    [Fact]
    public void Parse_ReadsSupportedDirectives_AndIgnoresInvalidPort()
    {
        var entries = SshConfigParser.Parse(
            """
            Host web
              HostName web.example.com
              Port 2222
              User deploy
              IdentityFile ~/.ssh/id_ed25519

            Host broken
              HostName broken.example.com
              Port not-a-port
            """);

        Assert.Equal(2, entries.Count);
        Assert.Equal("web", entries[0].Pattern);
        Assert.Equal("web.example.com", entries[0].HostName);
        Assert.Equal(2222, entries[0].Port);
        Assert.Equal("deploy", entries[0].User);
        Assert.Equal(["~/.ssh/id_ed25519"], entries[0].IdentityFiles);
        Assert.Equal("broken.example.com", entries[1].HostName);
        Assert.Null(entries[1].Port);
    }
}
