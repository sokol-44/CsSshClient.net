using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

public sealed class CrashReportTests
{
    [Fact]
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