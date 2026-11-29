using System.Text;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.6 T1: bridge search API — scrollback + screen coverage, wrap-around
/// next/prev, stale-snapshot invalidation on feed/resize/clear, scroll-into-view,
/// and culture-invariant matching (vendor OrdinalIgnoreCase edit).
/// No network: feeds bytes directly under the bridge lock.
/// </summary>
public sealed class TerminalBridgeSearchTests
{
    /// <summary>Feeds text synchronously under the terminal lock (no fake session needed).</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(Encoding.UTF8.GetBytes(text));
        }

        // Mirror the session feed path: content change invalidates search state.
        bridge.MarkBufferChanged();
    }

    /// <summary>Case-insensitive search finds matches on the visible screen.</summary>
    [Fact]
    public void SearchText_FindsMatches_CaseInsensitive()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "Alpha\r\nbeta ALPHA\r\ngamma");

        Assert.Equal(2, bridge.SearchText("alpha"));
        Assert.Equal(0, bridge.SearchText("")); // empty term: no matches
    }

    /// <summary>Search covers scrollback lines that left the viewport.</summary>
    [Fact]
    public void SearchText_CoversScrollback()
    {
        using var bridge = new TerminalBridge(new XtermSharp.TerminalOptions
        {
            Cols = 20, Rows = 4, Scrollback = 100, ConvertEol = false, TermName = "xterm-256color"
        });
        // 10 lines through a 4-row screen: early lines live only in scrollback.
        Feed(bridge, string.Join("\r\n", Enumerable.Range(0, 10).Select(i => $"needle{i}")));

        Assert.Equal(10, bridge.SearchText("needle"));
        var first = bridge.FindNext();
        Assert.NotNull(first);
        Assert.Equal(1, first.Value.Index);
        Assert.Equal(10, first.Value.Total);
        lock (bridge.AcquireLock())
        {
            // Match 0 is in scrollback: viewport must have scrolled up to show it.
            Assert.True(bridge.Terminal.Buffer.YDisp < bridge.Terminal.Buffer.YBase);
        }
    }

    /// <summary>Next/prev wrap around the result list in both directions.</summary>
    [Fact]
    public void FindNextPrevious_WrapAround()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "one\r\ntwo\r\none\r\nthree\r\none");
        Assert.Equal(3, bridge.SearchText("one"));

        Assert.Equal(1, bridge.FindNext()!.Value.Index);
        Assert.Equal(2, bridge.FindNext()!.Value.Index);
        Assert.Equal(3, bridge.FindNext()!.Value.Index);
        Assert.Equal(1, bridge.FindNext()!.Value.Index);   // wrap forward
        Assert.Equal(3, bridge.FindPrevious()!.Value.Index); // wrap backward
        Assert.Equal(2, bridge.FindPrevious()!.Value.Index);
    }

    /// <summary>No matches: next/prev return null instead of throwing.</summary>
    [Fact]
    public void FindNext_NoMatches_ReturnsNull()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "hello");
        Assert.Equal(0, bridge.SearchText("absent"));
        Assert.Null(bridge.FindNext());
        Assert.Null(bridge.FindPrevious());
    }

    /// <summary>Feed after a search hides stale highlights until re-search.</summary>
    [Fact]
    public void Feed_InvalidatesHighlights_UntilResearch()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "target line");
        bridge.SearchText("target");
        lock (bridge.AcquireLock())
        {
            Assert.NotEmpty(bridge.GetSearchHighlights());
        }

        Feed(bridge, "\r\nmore output");
        lock (bridge.AcquireLock())
        {
            Assert.Empty(bridge.GetSearchHighlights()); // stale: hidden, not mis-drawn
            Assert.Null(bridge.CurrentSearchMatch);
        }

        Assert.Equal(1, bridge.SearchText("target")); // re-search restores
        lock (bridge.AcquireLock())
        {
            Assert.NotEmpty(bridge.GetSearchHighlights());
        }
    }

    /// <summary>ClearSearch removes results and highlights.</summary>
    [Fact]
    public void ClearSearch_RemovesHighlights()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "findme");
        bridge.SearchText("findme");
        bridge.ClearSearch();

        lock (bridge.AcquireLock())
        {
            Assert.Empty(bridge.GetSearchHighlights());
            Assert.Null(bridge.CurrentSearchMatch);
        }
    }

    /// <summary>ClearScrollback invalidates the snapshot (line indices shift).</summary>
    [Fact]
    public void ClearScrollback_InvalidatesSearch()
    {
        using var bridge = new TerminalBridge(new XtermSharp.TerminalOptions
        {
            Cols = 20, Rows = 4, Scrollback = 100, ConvertEol = false, TermName = "xterm-256color"
        });
        Feed(bridge, string.Join("\r\n", Enumerable.Range(0, 10).Select(i => $"row{i}")));
        Assert.Equal(10, bridge.SearchText("row"));

        bridge.ClearScrollback();
        lock (bridge.AcquireLock())
        {
            Assert.Empty(bridge.GetSearchHighlights());
        }

        // Only the 4 visible rows survive the trim.
        Assert.Equal(4, bridge.SearchText("row"));
    }

    /// <summary>Match on the visible screen does not move the viewport.</summary>
    [Fact]
    public void FindNext_VisibleMatch_DoesNotScroll()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "visible match");
        bridge.SearchText("match");
        int ydisp;
        lock (bridge.AcquireLock())
        {
            ydisp = bridge.Terminal.Buffer.YDisp;
        }

        bridge.FindNext();
        lock (bridge.AcquireLock())
        {
            Assert.Equal(ydisp, bridge.Terminal.Buffer.YDisp);
        }
    }

    /// <summary>Highlight segments carry buffer coordinates within the grid.</summary>
    [Fact]
    public void Highlights_SegmentsAreInGridBounds()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "abc target def");
        bridge.SearchText("target");
        lock (bridge.AcquireLock())
        {
            var matches = bridge.GetSearchHighlights();
            Assert.Single(matches);
            var (row, start, end) = matches[0][0];
            Assert.Equal(0, row);
            Assert.Equal(4, start);
            Assert.Equal(10, end);
            Assert.True(end <= bridge.Terminal.Cols);
        }
    }
}