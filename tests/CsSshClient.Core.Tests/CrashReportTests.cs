using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>Tests for crash report.</summary>
public sealed class CrashReportTests
{
    [Fact]
    /// <summary>Capture Includes Exception And Thread Context.</summary>
    public void Capture_IncludesExceptionAndThreadContext()
    {
        var ex = new InvalidOperationException("boom");
        var report = CrashReport.Capture(ex, isTerminating: false);

        Assert.Equal(typeof(InvalidOperationException).FullName, report.ExceptionType);
        Assert.Equal("boom", report.Message);
        Assert.Contains("boom", report.FullText);
        Assert.False(report.IsTerminating);
        Assert.True(report.ThreadId > 0);
        Assert.NotNull(report.CapturedStackTrace);
    }

    [Fact]
    /// <summary>Capture Aggregate Exception Uses Inner Details.</summary>
    public void Capture_AggregateException_UsesInnerDetails()
    {
        var ex = new AggregateException(new ArgumentException("a"), new InvalidOperationException("b"));
        var report = CrashReport.Capture(ex, isTerminating: true);

        Assert.Equal(typeof(ArgumentException).FullName, report.ExceptionType);
        Assert.Contains("a", report.Message);
        Assert.Contains("b", report.Message);
        Assert.True(report.IsTerminating);
    }
}
