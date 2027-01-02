using CsSshClient.Core.Services;
using System.Text;

namespace CsSshClient.Core.Tests;

/// <summary>
/// Regression coverage for SessionDiagnosticsRegistry (0.2.1 dump diagnostics):
/// register/update/unregister/snapshot must be safe under concurrency and redact newlines.
/// </summary>
public sealed class SessionDiagnosticsRegistryTests
{
    /// <summary>Register Update Unregister Append Reflects State.</summary>
    [Fact]
    public void RegisterUpdateUnregister_AppendReflectsState()
    {
        var id = SessionDiagnosticsRegistry.Register("host\nname");
        try
        {
            SessionDiagnosticsRegistry.Update(id, "connecting\r\nnow");
            var sb = new StringBuilder();
            SessionDiagnosticsRegistry.Append(sb);
            var text = sb.ToString();
            Assert.Contains("sessions_tracked=", text);
            Assert.Contains($"session id={id}", text);
            Assert.Contains("name=host name", text);
            Assert.Contains("state=connecting  now", text);
            Assert.DoesNotContain("\nnow\n", text.Replace("\r", ""));
        }
        finally
        {
            SessionDiagnosticsRegistry.Unregister(id);
        }

        var sb2 = new StringBuilder();
        SessionDiagnosticsRegistry.Append(sb2);
        Assert.DoesNotContain($"session id={id} ", sb2.ToString());
    }

    /// <summary>Concurrent Register Update Unregister Does Not Throw.</summary>
    /// <returns>The result.</returns>
    [Fact]
    public async Task ConcurrentRegisterUpdateUnregister_DoesNotThrow()
    {
        var tasks = Enumerable.Range(0, 16).Select(i => Task.Run(() =>
        {
            for (var j = 0; j < 200; j++)
            {
                var id = SessionDiagnosticsRegistry.Register($"s{i}-{j}");
                SessionDiagnosticsRegistry.Update(id, "connecting");
                SessionDiagnosticsRegistry.Update(id, "disposing:ssh-client");
                SessionDiagnosticsRegistry.Unregister(id);
            }
        })).ToArray();
        await Task.WhenAll(tasks).WaitAsync(TestContext.Current.CancellationToken);

        var sb = new StringBuilder();
        SessionDiagnosticsRegistry.Append(sb);
        Assert.Contains("sessions_tracked=", sb.ToString());
    }

    /// <summary>Update Unknown Id No Throw.</summary>
    [Fact]
    public void UpdateUnknownId_NoThrow()
    {
        var exception = Record.Exception(() =>
        {
            SessionDiagnosticsRegistry.Update(0, "x");
            SessionDiagnosticsRegistry.Update(-1, "x");
            SessionDiagnosticsRegistry.Unregister(0);
        });
        Assert.Null(exception);
    }

    /// <summary>Sets metadata snapshot and append expose safe fields.</summary>
    [Fact]
    public void SetMetadata_SnapshotAndAppendExposeSafeFields()
    {
        var id = SessionDiagnosticsRegistry.Register("sess1");
        try
        {
            SessionDiagnosticsRegistry.SetMetadata(id, new SessionDiagnosticsRegistry.SessionMetadata(
                Host: "example.com",
                Username: "alice",
                Port: 22,
                AuthMethod: "publickey",
                HostFingerprint: "abcd"));
            SessionDiagnosticsRegistry.Update(id, "connected");

            var snap = SessionDiagnosticsRegistry.Snapshot().Single(s => s.Id == id);
            Assert.Equal("example.com", snap.Host);
            Assert.Equal("alice", snap.Username);
            Assert.Equal(22, snap.Port);
            Assert.Equal("publickey", snap.AuthMethod);
            Assert.Equal("abcd", snap.HostFingerprint);

            var sb = new StringBuilder();
            SessionDiagnosticsRegistry.Append(sb);
            var text = sb.ToString();
            Assert.Contains("host=example.com", text);
            Assert.Contains("user=alice", text);
            Assert.Contains("port=22", text);
            Assert.Contains("auth=publickey", text);
            Assert.Contains("fp=abcd", text);
        }
        finally
        {
            SessionDiagnosticsRegistry.Unregister(id);
        }
    }
}
