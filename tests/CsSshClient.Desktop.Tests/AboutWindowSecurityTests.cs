using CsSshClient.Desktop.Views;
using Xunit;

namespace CsSshClient.Desktop.Tests;

/// <summary>0.2.17 T5: external link launching is scheme-allowlisted.</summary>
public sealed class AboutWindowSecurityTests
{
    /// <summary>Attempts to get allowed external uri allows only http https.</summary>
    /// <param name="url">The url.</param>
    /// <param name="expected">The expected.</param>
    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("http://example.com/path?q=1", true)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("ms-msdt:/id", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,hi", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("not a uri", false)]
    public void TryGetAllowedExternalUri_AllowsOnlyHttpHttps(string? url, bool expected)
    {
        var ok = AboutWindow.TryGetAllowedExternalUri(url, out var uri);
        Assert.Equal(expected, ok);
        if (expected)
        {
            Assert.NotNull(uri);
            Assert.True(uri!.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
        }
        else
        {
            Assert.Null(uri);
        }
    }
}
