using LightSshClient.Core.Services;
using Microsoft.Extensions.Logging;
using Renci.SshNet;

namespace LightSshClient.Ssh.Tests;

/// <summary>
/// 0.1.2 T3: SSH.NET ILogger bridge — level mapping (Information→1, Debug→2,
/// Trace→3, Warning/Error/Critical→1), category filter, Enable/Disable
/// idempotence, structured-template rendering. Uses the real adapter factory
/// handed to SSH.NET (internal, InternalsVisibleTo). Serialized via the
/// assembly-wide CollectionBehavior (DebugLog is process-wide static).
/// </summary>
[Collection("SshDebugLog")]
public sealed class SshDiagnosticsTests : IDisposable
{
    private readonly List<(int Level, string Message)> _lines = [];
    private readonly Action<int, string> _sink;

    /// <summary>Captures hub output into an isolated sink per test.</summary>
    public SshDiagnosticsTests()
    {
        _sink = (n, m) => { lock (_lines) _lines.Add((n, m)); };
        DebugLog.AddSink(_sink);
    }

    /// <summary>Detaches diagnostics + sink; restores hub defaults.</summary>
    public void Dispose()
    {
        SshDiagnostics.Disable();
        DebugLog.RemoveSink(_sink);
        DebugLog.Reset();
    }

    /// <summary>Creates a logger from the same adapter factory SSH.NET receives.</summary>
    private static ILogger Logger(string category = "Renci.SshNet.Session")
        => new SshNetLoggerFactory().CreateLogger(category);

    /// <summary>Snapshot of captured lines.</summary>
    private List<(int Level, string Message)> Captured()
    {
        lock (_lines) return [.. _lines];
    }

    /// <summary>Information→debug1, Debug→debug2, Trace→debug3 at full verbosity.</summary>
    [Fact]
    public void LevelMapping_InformationDebugTrace()
    {
        SshDiagnostics.Enable(DiagnosticLevel.Trace);
        var log = Logger();
        log.LogInformation("Server version '{ServerIdentification}'.", "SSH-2.0-OpenSSH_10.0");
        log.LogDebug("Performing {KeyExchangeAlgorithm} key exchange.", "curve25519-sha256");
        log.LogTrace("packet detail");

        var lines = Captured();
        Assert.Equal(3, lines.Count);
        Assert.Equal((1, "Server version 'SSH-2.0-OpenSSH_10.0'."), lines[0]);
        Assert.Equal((2, "Performing curve25519-sha256 key exchange."), lines[1]);
        Assert.Equal((3, "packet detail"), lines[2]);
    }

    /// <summary>Warning/Error/Critical surface at level 1 even at Basic verbosity.</summary>
    [Fact]
    public void Failures_SurfaceAtLevelOne()
    {
        SshDiagnostics.Enable(DiagnosticLevel.Basic);
        var log = Logger();
        log.LogWarning("Error sending keepalive message");
        log.LogError("boom");
        log.LogCritical("fatal");
        // Debug/Trace are filtered out at Basic.
        log.LogDebug("hidden");
        log.LogTrace("hidden");

        var lines = Captured();
        Assert.Equal(3, lines.Count);
        Assert.All(lines, l => Assert.Equal(1, l.Level));
    }

    /// <summary>Exceptions are appended as type+message (SSH.NET messages are secret-free).</summary>
    [Fact]
    public void Exception_AppendedToMessage()
    {
        SshDiagnostics.Enable(DiagnosticLevel.Basic);
        Logger().LogError(new InvalidOperationException("kex failed"), "Key exchange error");
        var line = Assert.Single(Captured());
        Assert.Contains("Key exchange error (InvalidOperationException: kex failed)", line.Message);
    }

    /// <summary>Non-SSH.NET categories are dropped (the hub is SSH-scoped).</summary>
    [Fact]
    public void ForeignCategory_Dropped()
    {
        SshDiagnostics.Enable(DiagnosticLevel.Trace);
        var foreign = Logger("Some.Other.Library");
        Assert.False(foreign.IsEnabled(LogLevel.Information));
        foreign.LogInformation("noise");
        Assert.Empty(Captured());
    }

    /// <summary>Disable detaches the hub filter; repeated Enable/Disable are idempotent.</summary>
    [Fact]
    public void EnableDisable_Idempotent_Detaches()
    {
        SshDiagnostics.Enable(DiagnosticLevel.Trace);
        SshDiagnostics.Enable(DiagnosticLevel.Detailed); // re-enable swaps threshold
        Assert.Equal(DiagnosticLevel.Detailed, DebugLog.Level);

        SshDiagnostics.Disable();
        SshDiagnostics.Disable(); // second disable is a no-op
        Assert.Equal(DiagnosticLevel.Off, DebugLog.Level);

        // A logger created earlier must now emit nothing (IsEnabled reads the hub live).
        var log = Logger();
        Assert.False(log.IsEnabled(LogLevel.Information));
        log.LogInformation("after-disable");
        Assert.Empty(Captured());
    }

    /// <summary>Enable(Off) behaves like Disable.</summary>
    [Fact]
    public void EnableOff_EqualsDisable()
    {
        SshDiagnostics.Enable(DiagnosticLevel.Trace);
        SshDiagnostics.Enable(DiagnosticLevel.Off);
        Assert.Equal(DiagnosticLevel.Off, DebugLog.Level);
        Logger().LogInformation("nothing");
        Assert.Empty(Captured());
    }

    /// <summary>
    /// SSH.NET actually received our factory: after Enable, the internal
    /// configuration resolves a non-null logger for an SSH.NET category
    /// (reflection — the property is internal to SSH.NET).
    /// </summary>
    [Fact]
    public void InitializeLogging_WiredIntoSshNet()
    {
        SshDiagnostics.Enable(DiagnosticLevel.Trace);
        var prop = typeof(SshNetLoggingConfiguration).GetProperty("LoggerFactory",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        Assert.NotNull(prop);
        var factory = prop!.GetValue(null);
        Assert.IsType<SshNetLoggerFactory>(factory);

        SshDiagnostics.Disable();
        factory = prop.GetValue(null);
        Assert.IsNotType<SshNetLoggerFactory>(factory); // NullLoggerFactory restored
    }
}
