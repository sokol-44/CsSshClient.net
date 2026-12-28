using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CsSshClient.Core.Models;

namespace CsSshClient.Desktop.ViewModels;

/// <summary>
/// 0.1.36: state and validation for the Advanced options dialog. Edits stay in
/// this VM until Apply passes parser validation; only then are non-secret
/// fields written back to the owning <see cref="QuickConnectViewModel"/>.
/// Proxy passwords are never represented here — they remain prompt-only.
/// </summary>
public sealed partial class AdvancedOptionsViewModel : ObservableObject
{
    private readonly QuickConnectViewModel _form;

    /// <summary>Compression choices (OpenSSH/SSH.NET spelling).</summary>
    public IReadOnlyList<string> CompressionOptions { get; } = ["none", "zlib@openssh.com", "zlib"];

    /// <summary>Proxy type choices; "none" disables the proxy.</summary>
    public IReadOnlyList<string> ProxyTypeOptions { get; } = ["none", "socks4", "socks5", "http"];

    /// <summary>Forward-kind labels shown in each row.</summary>
    public IReadOnlyList<string> ForwardKindOptions { get; } = ["Local", "Remote", "Dynamic"];

    /// <summary>Compression preference to apply.</summary>
    [ObservableProperty] private string _compression;

    /// <summary>True when SSH keepalives are enabled.</summary>
    [ObservableProperty] private bool _keepAliveEnabled;

    /// <summary>Keepalive interval in seconds (used only when enabled).</summary>
    [ObservableProperty] private int _keepAliveInterval;

    /// <summary>Proxy type (canonical lower-case spelling).</summary>
    [ObservableProperty] private string _proxy = "none";

    /// <summary>Proxy hostname; empty when no proxy is selected.</summary>
    [ObservableProperty] private string? _proxyHost;

    /// <summary>Proxy TCP port; 0 when no proxy is selected.</summary>
    [ObservableProperty] private int _proxyPort;

    /// <summary>Optional proxy username; the password is never persisted.</summary>
    [ObservableProperty] private string? _proxyUser;

    /// <summary>Comma-separated ProxyJump chain.</summary>
    [ObservableProperty] private string? _proxyJump;

    /// <summary>Allow non-loopback forward bind addresses.</summary>
    [ObservableProperty] private bool _gatewayPorts;

    /// <summary>Abort the connection when a requested forward fails to start.</summary>
    [ObservableProperty] private bool _exitOnForwardFailure;

    /// <summary>Validation message shown after a rejected Apply.</summary>
    [ObservableProperty] private string? _validationError;

    /// <summary>Editable forward rows, one per requested tunnel.</summary>
    public ObservableCollection<ForwardRowViewModel> Forwards { get; } = new();

    /// <summary>
    /// Copies the current form values into editable dialog state.
    /// </summary>
    /// <param name="form">Quick-connect form whose advanced fields are edited.</param>
    public AdvancedOptionsViewModel(QuickConnectViewModel form)
    {
        _form = form;
        _compression = NormalizeCompression(form.Compression);
        _keepAliveInterval = form.KeepAliveInterval;
        _keepAliveEnabled = form.KeepAliveInterval > 0;
        _proxy = NormalizeProxy(form.Proxy);
        _proxyHost = form.ProxyHost;
        _proxyPort = form.ProxyPort;
        _proxyUser = form.ProxyUser;
        _proxyJump = form.ProxyJump;
        _gatewayPorts = form.GatewayPorts;
        _exitOnForwardFailure = form.ExitOnForwardFailure;

        foreach (var forward in form.LocalForwards)
        {
            Forwards.Add(new ForwardRowViewModel(nameof(ForwardKind.Local), ToSpec(forward)));
        }
        foreach (var forward in form.RemoteForwards)
        {
            Forwards.Add(new ForwardRowViewModel(nameof(ForwardKind.Remote), ToSpec(forward)));
        }
        foreach (var forward in form.DynamicForwards)
        {
            Forwards.Add(new ForwardRowViewModel(nameof(ForwardKind.Dynamic), ToSpec(forward)));
        }
    }

    /// <summary>Appends an empty local-forward row.</summary>
    [RelayCommand]
    private void AddForward()
        => Forwards.Add(new ForwardRowViewModel(nameof(ForwardKind.Local), "8080:127.0.0.1:80")); // DevSkim: ignore DS162092 - example/default local forward target

    /// <summary>Removes the selected row.</summary>
    /// <param name="row">Row to remove; null is a no-op.</param>
    [RelayCommand]
    private void RemoveForward(ForwardRowViewModel? row)
    {
        if (row is not null)
        {
            Forwards.Remove(row);
        }
    }

    /// <summary>
    /// Validates every advanced field, then commits all values atomically.
    /// No form field is modified when validation fails.
    /// </summary>
    /// <returns>True when the edits were applied.</returns>
    public bool Apply()
    {
        if (!CompressionOptions.Contains(Compression))
        {
            ValidationError = "Invalid compression choice.";
            return false;
        }

        var proxyType = NormalizeProxy(Proxy);
        if (!TryValidateProxy(proxyType, out var error))
        {
            ValidationError = error;
            return false;
        }

        if (!string.IsNullOrWhiteSpace(ProxyJump)
            && !ProxyJumpParser.TryParse(ProxyJump, out _, out var jumpError))
        {
            ValidationError = $"ProxyJump: {jumpError}";
            return false;
        }

        if (!TryParseForwardRows(out var locals, out var remotes, out var dynamics, out error))
        {
            ValidationError = error;
            return false;
        }

        ApplyValidated(proxyType, locals, remotes, dynamics);
        ValidationError = null;
        return true;
    }

    /// <summary>
    /// Validates proxy settings for the selected proxy type.
    /// </summary>
    /// <param name="proxyType">Selected proxy type.</param>
    /// <param name="error">Validation error message when invalid.</param>
    /// <returns><c>true</c> when proxy settings are valid; otherwise <c>false</c>.</returns>
    private bool TryValidateProxy(string proxyType, out string? error)
    {
        error = null;
        if (proxyType != "none")
        {
            if (string.IsNullOrWhiteSpace(ProxyHost))
            {
                error = "ProxyHost is required when a proxy is enabled.";
                return false;
            }
            if (ProxyPort is < 1 or > 65535)
            {
                error = "ProxyPort must be 1–65535 when a proxy is enabled.";
                return false;
            }
            return true;
        }

        if (!string.IsNullOrWhiteSpace(ProxyHost) || ProxyPort != 0 || !string.IsNullOrWhiteSpace(ProxyUser))
        {
            error = "ProxyHost/ProxyPort/ProxyUser require a proxy type other than none.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Parses forwarding rows into validated forward specifications.
    /// </summary>
    /// <param name="locals">Parsed local forwards.</param>
    /// <param name="remotes">Parsed remote forwards.</param>
    /// <param name="dynamics">Parsed dynamic forwards.</param>
    /// <param name="error">Validation error message when parsing fails.</param>
    /// <returns><c>true</c> when all rows are valid; otherwise <c>false</c>.</returns>
    private bool TryParseForwardRows(out List<ForwardSpec> locals, out List<ForwardSpec> remotes, out List<ForwardSpec> dynamics, out string? error)
    {
        locals = new List<ForwardSpec>();
        remotes = new List<ForwardSpec>();
        dynamics = new List<ForwardSpec>();
        error = null;

        // Parse ALL rows before touching the form: a partial write on bad input
        // would leave the connection profile in a state the user never approved.
        foreach (var row in Forwards)
        {
            if (!Enum.TryParse(row.Kind, ignoreCase: true, out ForwardKind kind))
            {
                error = $"Invalid forward kind '{row.Kind}'.";
                return false;
            }
            if (!ForwardSpecParser.TryParse(row.Spec, kind, out var forward, out var forwardError))
            {
                error = $"{row.Kind} forward: {forwardError}";
                return false;
            }
            switch (kind)
            {
                case ForwardKind.Local: locals.Add(forward); break;
                case ForwardKind.Remote: remotes.Add(forward); break;
                case ForwardKind.Dynamic: dynamics.Add(forward); break;
            }
        }

        return true;
    }

    /// <summary>
    /// Applies validated advanced options back to the profile.
    /// </summary>
    /// <param name="proxyType">Validated proxy type.</param>
    /// <param name="locals">Validated local forwards.</param>
    /// <param name="remotes">Validated remote forwards.</param>
    /// <param name="dynamics">Validated dynamic forwards.</param>
    private void ApplyValidated(string proxyType, List<ForwardSpec> locals, List<ForwardSpec> remotes, List<ForwardSpec> dynamics)
    {
        _form.Compression = Compression;
        // Disabled keepalives map to 0; enabled with a cleared/zero value falls
        // back to the finite default (15 s) instead of an unbounded zero interval.
        var keepAlive = 0;
        if (KeepAliveEnabled)
        {
            keepAlive = KeepAliveInterval > 0 ? KeepAliveInterval : 15;
        }
        _form.KeepAliveInterval = keepAlive;
        _form.Proxy = proxyType;
        _form.ProxyHost = string.IsNullOrWhiteSpace(ProxyHost) ? null : ProxyHost.Trim();
        _form.ProxyPort = proxyType == "none" ? 0 : ProxyPort;
        _form.ProxyUser = string.IsNullOrWhiteSpace(ProxyUser) ? null : ProxyUser.Trim();
        _form.ProxyJump = string.IsNullOrWhiteSpace(ProxyJump) ? null : ProxyJump.Trim();
        _form.GatewayPorts = GatewayPorts;
        _form.ExitOnForwardFailure = ExitOnForwardFailure;
        _form.LocalForwards = locals;
        _form.RemoteForwards = remotes;
        _form.DynamicForwards = dynamics;
    }

    /// <summary>Keeps unknown legacy values out of the combo selection.</summary>
    private static string NormalizeCompression(string? value)
        => value is "none" or "zlib@openssh.com" or "zlib" ? value : "none";

    /// <summary>Maps legacy/mixed-case proxy spellings to the canonical set.</summary>
    private static string NormalizeProxy(string? value)
    {
        var lower = value?.ToLowerInvariant();
        return lower is "socks4" or "socks5" or "http" ? lower : "none";
    }

    /// <summary>Renders a persisted forward back into CLI grammar for editing.</summary>
    private static string ToSpec(ForwardSpec forward)
    {
        var prefix = string.IsNullOrEmpty(forward.BindHost) ? string.Empty : forward.BindHost + ":";
        return forward.Kind == ForwardKind.Dynamic
            ? $"{prefix}{forward.BoundPort}"
            : $"{prefix}{forward.BoundPort}:{forward.DestinationHost}:{forward.DestinationPort}";
    }
}
