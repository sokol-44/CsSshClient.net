using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightSshClient.Core.Services;
using LightSshClient.Ssh;

namespace LightSshClient.Desktop.ViewModels;

/// <summary>
/// Read-only diagnostics window VM (PuTTY Event Log equivalent,
/// docs/project-prompts/0.1.2-debug.md §3). Subscribes a <see cref="DebugLog"/> sink and
/// batches lines onto the UI thread via a ~100 ms DispatcherTimer — never
/// one Post per line (threading rule: batch UI redraws). The visible buffer
/// is a ring of ≤ <see cref="MaxLines"/> entries; older lines are dropped.
/// Must be created and disposed on the UI thread.
/// </summary>
public sealed partial class DiagnosticsViewModel : ObservableObject, IDisposable
{
    /// <summary>Ring-buffer bound (spec: keep the window responsive under floods).</summary>
    public const int MaxLines = 5000;

    private readonly Action<int, string> _sink;
    private readonly DispatcherTimer _flushTimer;
    private readonly Queue<string> _pending = new();
    private readonly Lock _pendingLock = new();
    private bool _disposed;

    /// <summary>Visible log lines, oldest first (bound: <see cref="MaxLines"/>).</summary>
    public ObservableCollection<string> Lines { get; } = new();

    /// <summary>Verbosity selector items shown in the window (index = level).</summary>
    public IReadOnlyList<string> LevelNames { get; } = ["Off", "1 — Basic", "2 — Detailed", "3 — Trace"];

    /// <summary>Selected verbosity; changing it re-wires SSH.NET logging too.</summary>
    [ObservableProperty] private int _selectedLevel;

    /// <summary>Auto-scroll the view to the newest line (view binds to this).</summary>
    [ObservableProperty] private bool _autoScroll = true;

    /// <summary>Creates the VM, subscribes the hub sink, and starts the flush timer.</summary>
    public DiagnosticsViewModel()
    {
        _selectedLevel = (int)DebugLog.Level;
        _sink = OnLogLine;
        DebugLog.AddSink(_sink);

        // Batched flush: SSH.NET can emit hundreds of lines per second during
        // KEX/auth; per-line Dispatcher.Post would flood the UI queue.
        _flushTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _flushTimer.Tick += (_, _) => Flush();
        _flushTimer.Start();
    }

    /// <summary>Level selector change: route through the facade so SSH.NET follows.</summary>
    /// <param name="value">New level index (0–3).</param>
    partial void OnSelectedLevelChanged(int value)
    {
        if (value == 0)
        {
            SshDiagnostics.Disable();
        }
        else
        {
            SshDiagnostics.Enable((DiagnosticLevel)value);
        }
    }

    /// <summary>Clears the visible buffer and any pending lines.</summary>
    [RelayCommand]
    private void Clear()
    {
        lock (_pendingLock)
        {
            _pending.Clear();
        }
        Lines.Clear();
    }

    /// <summary>
    /// Hub sink callback — runs on the EMITTING thread (SSH.NET worker or UI).
    /// Enqueues only; the timer marshals to the UI thread in batches.
    /// </summary>
    private void OnLogLine(int level, string message)
    {
        lock (_pendingLock)
        {
            // Bound the pending queue too: if the UI thread is starved, drop
            // oldest pending lines rather than growing without limit.
            while (_pending.Count >= MaxLines)
            {
                _pending.Dequeue();
            }
            _pending.Enqueue($"debug{level}: {message}");
        }
    }

    /// <summary>UI-thread batch flush (timer tick). Internal for headless tests.</summary>
    internal void Flush()
    {
        string[] batch;
        lock (_pendingLock)
        {
            if (_pending.Count == 0)
            {
                return;
            }
            batch = _pending.ToArray();
            _pending.Clear();
        }

        foreach (var line in batch)
        {
            Lines.Add(line);
        }

        // Ring trim: drop from the front so the newest lines always survive.
        while (Lines.Count > MaxLines)
        {
            Lines.RemoveAt(0);
        }
    }

    /// <summary>Detaches the sink and stops the timer (window close / app shutdown).</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return; // idempotent close
        }
        _disposed = true;
        _flushTimer.Stop();
        DebugLog.RemoveSink(_sink);
    }
}
