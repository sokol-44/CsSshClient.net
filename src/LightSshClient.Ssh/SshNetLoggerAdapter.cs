using LightSshClient.Core.Services;
using Microsoft.Extensions.Logging;

namespace LightSshClient.Ssh;

/// <summary>
/// Adapter (Adapter pattern) routing SSH.NET's internal <see cref="ILogger"/>
/// output into the Core <see cref="DebugLog"/> hub. Installed only via
/// <see cref="SshDiagnostics.Enable"/>; the mapping is:
/// Information → level 1, Debug → level 2, Trace → level 3,
/// Warning/Error/Critical → level 1 (failures must surface at any enabled level).
/// Only <c>Renci.SshNet.*</c> categories pass (the hub is SSH-scoped).
/// </summary>
internal sealed class SshNetLoggerFactory : ILoggerFactory
{
    /// <summary>Creates the adapter factory (stateless; loggers are cached per category).</summary>
    public SshNetLoggerFactory() { }

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName) => new SshNetLogger(categoryName);

    /// <summary>No additional providers — this factory IS the provider.</summary>
    /// <param name="provider">Ignored.</param>
    public void AddProvider(ILoggerProvider provider)
    {
        // Intentionally a no-op: SSH.NET never adds providers to the factory we
        // hand it, and accepting foreign sinks would bypass the level mapping.
    }

    /// <summary>Nothing to release (loggers hold no unmanaged resources).</summary>
    public void Dispose() { }

    /// <summary>One category's logger; forwards mapped levels to DebugLog.</summary>
    private sealed class SshNetLogger(string categoryName) : ILogger
    {
        /// <summary>Scopes are unused — the hub is a flat line log.</summary>
        /// <typeparam name="TState">Scope state type.</typeparam>
        /// <param name="state">Scope state (ignored).</param>
        /// <returns>A no-op disposable.</returns>
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        /// <summary>Enabled when the category is SSH.NET's and diagnostics are on.</summary>
        /// <param name="logLevel">Level being probed.</param>
        /// <returns>True when a matching Emit would pass the hub filter.</returns>
        public bool IsEnabled(LogLevel logLevel)
            => categoryName.StartsWith("Renci.SshNet", StringComparison.Ordinal)
               && DebugLog.Level != DiagnosticLevel.Off
               && Map(logLevel) is not null;

        /// <summary>Renders the structured template and emits at the mapped level.</summary>
        /// <typeparam name="TState">Log state type.</typeparam>
        /// <param name="logLevel">SSH.NET's severity.</param>
        /// <param name="eventId">Event id (unused by the flat hub).</param>
        /// <param name="state">Structured message state.</param>
        /// <param name="exception">Optional exception; appended as type+message (SSH.NET messages are secret-free).</param>
        /// <param name="formatter">Template renderer supplied by ILogger.Log.</param>
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            var mapped = Map(logLevel);
            if (mapped is null)
            {
                return; // LogLevel.None
            }

            var message = formatter(state, exception);
            if (exception is not null)
            {
                message += $" ({exception.GetType().Name}: {exception.Message})";
            }

            DebugLog.Emit(mapped.Value, message);
        }

        /// <summary>Severity mapping (spec docs/0.1.2-debug.md §1); null = drop.</summary>
        private static DiagnosticLevel? Map(LogLevel logLevel) => logLevel switch
        {
            LogLevel.Trace => DiagnosticLevel.Trace,
            LogLevel.Debug => DiagnosticLevel.Detailed,
            LogLevel.Information => DiagnosticLevel.Basic,
            // Failures surface at level ≥1 regardless of verbosity.
            LogLevel.Warning or LogLevel.Error or LogLevel.Critical => DiagnosticLevel.Basic,
            _ => null,
        };
    }

    /// <summary>Shared no-op scope (BeginScope contract).</summary>
    private sealed class NullScope : IDisposable
    {
        /// <summary>Singleton instance.</summary>
        public static readonly NullScope Instance = new();

        /// <summary>Nothing to dispose.</summary>
        public void Dispose() { }
    }
}
