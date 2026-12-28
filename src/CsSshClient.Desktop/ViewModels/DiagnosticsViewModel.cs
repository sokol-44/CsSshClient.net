using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using CsSshClient.Desktop.Services;
using CsSshClient.Ssh;

namespace CsSshClient.Desktop.ViewModels;

/// <summary>One read-only configured connection value shown on the second tab.</summary>
/// <param name="Label">Field name.</param>
/// <param name="Value">Configured value (never a secret or negotiated runtime value).</param>
public sealed record ConnectionField(string Label, string Value);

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

    /// <summary>Filtered view of log lines (0.2.28).</summary>
    public ObservableCollection<string> FilteredLines { get; } = new();

    /// <summary>Case-insensitive text filter for log lines (0.2.28).</summary>
    [ObservableProperty] private string _filterText = string.Empty;

    /// <summary>Verbosity selector items shown in the window (index = level).</summary>
    public IReadOnlyList<string> LevelNames { get; } = ["Off", "1 — Basic", "2 — Detailed", "3 — Trace"];

    /// <summary>Selected verbosity; changing it re-wires SSH.NET logging too.</summary>
    [ObservableProperty] private int _selectedLevel;

    /// <summary>Auto-scroll the view to the newest line (view binds to this).</summary>
    [ObservableProperty] private bool _autoScroll = true;

    /// <summary>0.2.6: last export/folder status for the toolbar.</summary>
    [ObservableProperty] private string _statusText = string.Empty;

    /// <summary>0.1.36: configured connection fields for the second tab.</summary>
    public ObservableCollection<ConnectionField> ConnectionFields { get; } = new();

    /// <summary>0.1.36: true when a terminal tab supplied readable connection metadata.</summary>
    [ObservableProperty] private bool _hasConnectionInfo;

    /// <summary>
    /// Creates the VM, subscribes the hub sink, starts the flush timer, and
    /// snapshots the selected tab's configured connection metadata.
    /// </summary>
    /// <param name="selectedTab">Selected tab at open time; only terminal tabs carry metadata.</param>
    public DiagnosticsViewModel(TabItemViewModel? selectedTab = null)
    {
        SetConnectionSnapshot(selectedTab);

        _selectedLevel = (int)DebugLog.Level;
        _sink = OnLogLine;
        DebugLog.AddSink(_sink);

        // Batched flush: SSH.NET can emit hundreds of lines per second during
        // KEX/auth; per-line Dispatcher.Post would flood the UI queue.
        _flushTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _flushTimer.Tick += (_, _) => Flush();
        _flushTimer.Start();
    }

    /// <summary>
    /// Refreshes the connection tab from a terminal tab. Only configured
    /// <see cref="SessionProfile"/> values are shown: negotiated algorithms and
    /// live bound ports are not exposed by the Ssh layer, and secrets are never
    /// read. A non-terminal selection hides the tab entirely.
    /// </summary>
    /// <param name="selectedTab">Currently selected tab, or null.</param>
    public void SetConnectionSnapshot(TabItemViewModel? selectedTab)
    {
        ConnectionFields.Clear();
        if (selectedTab is not TerminalViewModel terminal)
        {
            HasConnectionInfo = false;
            return;
        }

        HasConnectionInfo = true;
        var p = terminal.Profile;
        Add("Host", $"{p.Host}:{p.Port}");
        Add("Username", p.Username);
        Add("Compression", p.Compression);
        Add("Keepalive", p.KeepAliveInterval == 0 ? "off" : $"{p.KeepAliveInterval} s");
        Add("Connect timeout", $"{p.ConnectTimeout} s");
        Add("Auto reconnect", p.AutoReconnect ? "on" : "off");
        AddList("Ciphers", p.Ciphers);
        AddList("KEX", p.KexAlgorithms);
        AddList("MACs", p.MACs);
        AddList("Host keys", p.HostKeyAlgorithms);

        if (!string.Equals(p.Proxy, "none", StringComparison.OrdinalIgnoreCase))
        {
            Add("Proxy", $"{p.Proxy} {p.ProxyHost}:{p.ProxyPort}");
            Add("Proxy user", p.ProxyUser);
        }
        // Proxy password is prompted at connect time and never part of the profile.
        Add("ProxyJump", p.ProxyJump);
        AddForwards("Local forwards", p.LocalForwards);
        AddForwards("Remote forwards", p.RemoteForwards);
        AddForwards("Dynamic forwards", p.DynamicForwards);
        Add("Gateway ports", p.GatewayPorts ? "on" : "off");
        Add("Exit on forward failure", p.ExitOnForwardFailure ? "on" : "off");
    }

    /// <summary>Adds a configured value only when it is readable.</summary>
    private void Add(string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            ConnectionFields.Add(new ConnectionField(label, value!));
        }
    }

    /// <summary>Adds a configured list only when it has entries.</summary>
    private void AddList(string label, IEnumerable<string> values)
    {
        var text = string.Join(", ", values);
        if (!string.IsNullOrWhiteSpace(text))
        {
            ConnectionFields.Add(new ConnectionField(label, text));
        }
    }

    /// <summary>Adds configured forward specs only when any exist.</summary>
    private void AddForwards(string label, IEnumerable<ForwardSpec> forwards)
    {
        var text = string.Join(", ", forwards.Select(ToSpec));
        if (!string.IsNullOrWhiteSpace(text))
        {
            ConnectionFields.Add(new ConnectionField(label, text));
        }
    }

    /// <summary>Renders a forward spec in the same grammar as CLI -L/-R/-D.</summary>
    private static string ToSpec(ForwardSpec forward)
    {
        var prefix = string.IsNullOrEmpty(forward.BindHost) ? string.Empty : forward.BindHost + ":";
        return forward.Kind == ForwardKind.Dynamic
            ? $"{prefix}{forward.BoundPort}"
            : $"{prefix}{forward.BoundPort}:{forward.DestinationHost}:{forward.DestinationPort}";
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
        FilteredLines.Clear();
    }

    partial void OnFilterTextChanged(string value) => RebuildFilteredLines();

    /// <summary>
    /// Determines whether a log line matches the current filter.
    /// </summary>
    /// <param name="line">Log line to evaluate.</param>
    /// <returns><c>true</c> when the line matches; otherwise <c>false</c>.</returns>
    private bool MatchesFilter(string line)
    {
        if (string.IsNullOrWhiteSpace(FilterText))
        {
            return true;
        }

        return line.Contains(FilterText, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Rebuilds the filtered log line collection from the full log buffer.
    /// </summary>
    private void RebuildFilteredLines()
    {
        FilteredLines.Clear();
        foreach (var line in Lines)
        {
            if (MatchesFilter(line))
            {
                FilteredLines.Add(line);
            }
        }
    }

    /// <summary>0.2.6: exports a diagnostic bundle (zip) to the selected path.</summary>
    public async Task ExportBundleAsync(string? targetPath, bool includeNativeDumps)
    {
        if (string.IsNullOrWhiteSpace(targetPath)) return;
        StatusText = "Exporting diagnostic bundle...";
        try
        {
            var diag = DiagnosticsConfigLoader.Load();
            var sessions = SessionDiagnosticsRegistry.Snapshot()
                .Select(s => new DiagnosticBundleService.SessionDiagnosticSnapshot(s.Id, s.Name, s.State, s.Host, s.Username, s.Port, s.AuthMethod, s.HostFingerprint))
                .ToList();
            var result = await Task.Run(() => DiagnosticBundleService.Export(targetPath, new DiagnosticBundleService.ExportOptions
            {
                IncludeNativeDumps = includeNativeDumps,
                DumpDirectory = diag.DumpDirectory,
                LogDirectory = diag.LogDirectory,
                Diagnostics = diag,
                Sessions = sessions,
                RuntimeStage = RuntimeStage.Current,
                AppVersion = typeof(DiagnosticsViewModel).Assembly.GetName().Version?.ToString(),
            }));
            StatusText = "Exported: " + result.BundlePath;
        }
        catch (Exception ex)
        {
            StatusText = "Export failed: " + ex.Message;
        }
    }

    /// <summary>0.2.6: opens the diagnostics folder in the OS file manager.</summary>
    [RelayCommand]
    private void OpenDiagnosticsFolder()
    {
        try
        {
            var diag = DiagnosticsConfigLoader.Load();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = diag.DumpDirectory,
                UseShellExecute = true
            });
            StatusText = "Opened: " + diag.DumpDirectory;
        }
        catch (Exception ex)
        {
            StatusText = "Open folder failed: " + ex.Message;
        }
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
            if (MatchesFilter(line))
            {
                FilteredLines.Add(line);
            }
        }

        // Ring trim: drop from the front so the newest lines always survive.
        var trimmed = false;
        while (Lines.Count > MaxLines)
        {
            Lines.RemoveAt(0);
            trimmed = true;
        }

        if (trimmed)
        {
            RebuildFilteredLines();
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



