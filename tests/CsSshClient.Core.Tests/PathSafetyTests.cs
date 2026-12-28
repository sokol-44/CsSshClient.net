using CsSshClient.Core.Services;
using Xunit;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.2.17 T4: path normalization rejects obvious unsafe forms.
/// </summary>
public sealed class PathSafetyTests
{
    /// <summary>Normalize Path Returns Full Path For Normal Directory.</summary>
    [Fact]
    public void NormalizePath_ReturnsFullPath_ForNormalDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "cssh-test-normal");
        var normalized = DiagnosticsFileSecurity.NormalizePath(path);
        Assert.Equal(Path.GetFullPath(path), normalized);
        Assert.True(Path.IsPathRooted(normalized));
    }

    /// <summary>Normalize Path Rejects Empty Or Nul.</summary>
    [Fact]
    public void NormalizePath_RejectsEmptyOrNul()
    {
        Assert.ThrowsAny<ArgumentException>(() => DiagnosticsFileSecurity.NormalizePath(""));
        Assert.ThrowsAny<ArgumentException>(() => DiagnosticsFileSecurity.NormalizePath("a\0b"));
    }

    /// <summary>Normalize Path Rejects Windows Device Prefix When On Windows.</summary>
    [Fact]
    public void NormalizePath_RejectsWindowsDevicePrefix_WhenOnWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.Throws<ArgumentException>(() => DiagnosticsFileSecurity.NormalizePath(@"\\?\C:\temp\cssh"));
        Assert.Throws<ArgumentException>(() => DiagnosticsFileSecurity.NormalizePath(@"\\.\C:\temp\cssh"));
    }

    /// <summary>Normalize Path Rejects Reserved Device Name When On Windows.</summary>
    [Fact]
    public void NormalizePath_RejectsReservedDeviceName_WhenOnWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.Throws<ArgumentException>(() => DiagnosticsFileSecurity.NormalizePath(@"C:\temp\CON"));
        Assert.Throws<ArgumentException>(() => DiagnosticsFileSecurity.NormalizePath(@"C:\temp\NUL.txt"));
    }
}
