using CsSshClient.Desktop.Services;

namespace CsSshClient.Desktop.Tests;

/// <summary>0.2.41: transport adapter observes faulted sends instead of leaking tasks.</summary>
public sealed class SshTerminalTransportAdapterTests
{
    /// <summary>Successful sends still reach the underlying session.</summary>
    [Fact]
    public void Send_ForwardsData_ToSession()
    {
        var session = new FakeSession();
        var adapter = new SshTerminalTransportAdapter(session);

        adapter.Send([1, 2, 3]);

        Assert.Single(session.Sent);
        Assert.Equal([1, 2, 3], session.Sent[0]);
    }

    /// <summary>Expected transport send failures are observed and logged.</summary>
    [Fact]
    public void Send_SwallowsExpectedSendFailures()
    {
        Exception[] failures =
        [
            new IOException("send failed"),
            new ObjectDisposedException("session"),
            new InvalidOperationException("not connected"),
            new OperationCanceledException()
        ];

        foreach (var failure in failures)
        {
            var session = new FakeSession { SendError = failure };
            var adapter = new SshTerminalTransportAdapter(session);

            var error = Record.Exception(() => adapter.Send([1, 2, 3]));

            Assert.Null(error);
            Assert.Empty(session.Sent);
        }
    }
}
