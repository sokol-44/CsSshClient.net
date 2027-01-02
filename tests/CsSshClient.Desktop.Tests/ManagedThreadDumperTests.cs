#if DEBUG
using System.Text;
using CsSshClient.Desktop.Services;

namespace CsSshClient.Desktop.Tests;

/// <summary>0.2.41: managed thread dump always records thread-pool metadata.</summary>
public sealed class ManagedThreadDumperTests
{
    /// <summary>AppendManagedThreads writes the header and thread-pool counters.</summary>
    [Fact]
    public void AppendManagedThreads_WritesThreadPoolState()
    {
        var builder = new StringBuilder();

        ManagedThreadDumper.AppendManagedThreads(builder);

        var text = builder.ToString();
        Assert.Contains("--- Managed threads ---", text);
        Assert.Contains("threadpool_threads=", text);
        Assert.Contains("threadpool_pending=", text);
    }
}
#endif
