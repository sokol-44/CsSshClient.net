using Microsoft.Extensions.Time.Testing;

namespace CsSshClient.Ssh.Tests;

public sealed class SshNetSessionViewportTests
{
    [Fact]
    public async Task ResizeBeforeShellReady_LatchesViewportAndCompletesWait()
    {
        var time = new FakeTimeProvider();
        var session = new SshNetSession(time, TimeSpan.FromMilliseconds(50));

        var waitTask = session.WaitForInitialViewportForTestAsync(CancellationToken.None);
        session.ResizeTerminal(132, 43, 1056, 688);

        await waitTask; // should complete without advancing time

        Assert.True(session.HasViewportForTest);
        Assert.Equal((132u, 43u, 1056u, 688u), session.LatestViewportForTest);
    }

    [Fact]
    public async Task ResolveStartViewport_UsesLatchedViewport_WhenPresent()
    {
        var time = new FakeTimeProvider();
        var session = new SshNetSession(time, TimeSpan.FromMilliseconds(50));

        session.ResizeTerminal(140, 45, 1120, 720);
        var start = session.ResolveStartViewportForTest(80, 24);

        Assert.Equal((140u, 45u, 1120u, 720u), start);
        Assert.Equal(start, session.AppliedViewportForTest);
    }

    [Fact]
    public async Task ResolveStartViewport_FallsBackToRequestedSize_WhenNoViewport()
    {
        var time = new FakeTimeProvider();
        var session = new SshNetSession(time, TimeSpan.FromMilliseconds(50));

        var start = session.ResolveStartViewportForTest(80, 24);

        Assert.Equal((80u, 24u, 0u, 0u), start);
    }

    [Fact]
    public async Task WaitTimesOut_WhenNoViewportArrives()
    {
        var time = new FakeTimeProvider();
        var session = new SshNetSession(time, TimeSpan.FromMilliseconds(50));

        var waitTask = session.WaitForInitialViewportForTestAsync(CancellationToken.None);
        time.Advance(TimeSpan.FromMilliseconds(51));

        await waitTask; // timeout fallback, no throw

        Assert.False(session.HasViewportForTest);
        Assert.Null(session.LatestViewportForTest);
    }

    [Fact]
    public async Task LateViewportAfterTimeout_IsConsumedAsReplay()
    {
        var time = new FakeTimeProvider();
        var session = new SshNetSession(time, TimeSpan.FromMilliseconds(50));

        var waitTask = session.WaitForInitialViewportForTestAsync(CancellationToken.None);
        time.Advance(TimeSpan.FromMilliseconds(51));
        await waitTask;

        var start = session.ResolveStartViewportForTest(80, 24);
        Assert.Equal((80u, 24u, 0u, 0u), start);

        // Real control arranges later.
        session.ResizeTerminal(120, 40, 960, 640);
        var replay = session.ConsumeReplayForTest(start);

        Assert.Equal((120u, 40u, 960u, 640u), replay);
        Assert.Equal(replay, session.AppliedViewportForTest);
    }

    [Fact]
    public void ConsumeReplay_ReturnsNull_WhenSizeUnchanged()
    {
        var time = new FakeTimeProvider();
        var session = new SshNetSession(time, TimeSpan.FromMilliseconds(50));

        session.ResizeTerminal(132, 43, 1056, 688);
        var start = session.ResolveStartViewportForTest(80, 24);
        var replay = session.ConsumeReplayForTest(start);

        Assert.Null(replay);
    }

    [Fact]
    public void Resize_IgnoresZeroSizedViewport()
    {
        var time = new FakeTimeProvider();
        var session = new SshNetSession(time, TimeSpan.FromMilliseconds(50));

        session.ResizeTerminal(0, 24, 0, 0);
        session.ResizeTerminal(80, 0, 0, 0);

        Assert.False(session.HasViewportForTest);
        Assert.Null(session.LatestViewportForTest);
    }

    [Fact]
    public void DuplicateSameSizeResize_DoesNotCreateReplay()
    {
        var session = new SshNetSession(new FakeTimeProvider(), TimeSpan.FromMilliseconds(50));

        session.ResizeTerminal(132, 43, 1056, 688);
        session.ResizeTerminal(132, 43, 1056, 688);

        var start = session.ResolveStartViewportForTest(80, 24);
        var replay = session.ConsumeReplayForTest(start);

        Assert.Equal((132u, 43u, 1056u, 688u), start);
        Assert.Null(replay);
        Assert.Equal((132u, 43u, 1056u, 688u), session.AppliedViewportForTest);
    }
}