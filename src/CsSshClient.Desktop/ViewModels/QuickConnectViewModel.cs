using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.Services;

namespace CsSshClient.Desktop.ViewModels;

/// <summary>
/// PuTTY-style connection form + saved-session list (docs/prompt/0.1.0/04 §2).
/// On successful connect the owning <see cref="MainWindowViewModel"/> replaces
/// this tab with a <see cref="TerminalViewModel"/> (request via <see cref="ConnectSucceeded"/>).
/// </summary>
public sealed partial class QuickConnectViewModel : TabItemViewModel
{
    private readonly ISessionStorage _storage;

    /// <summary>Default TCP port used by new forms and by unusable stored values.</summary>
    private const int DefaultPort = 22;

    /// <summary>Default terminal font size in typographical points (PuTTY-style).</summary>
    private const double DefaultFontSize = 14.0;

    /// <summary>Default keepalive interval in seconds (0 = off).</summary>
    private const int DefaultKeepAlive = 15;

    /// <summary>Default compression preference for new forms (compression on).</summary>
    private const string DefaultCompression = "zlib@openssh.com";

    /// <summary>Form: saved-session display name.</summary>
    [ObservableProperty] private string _sessionName = string.Empty;

    /// <summary>Form: remote host or IP.</summary>
    [ObservableProperty] private string _host = string.Empty;

    /// <summary>
    /// Form: TCP port. Nullable so clearing the <see cref="NumericUpDown"/> text
    /// (which sets <c>Value</c> to null) round-trips without a cast failure;
    /// validated only on Connect/Save (0.1.39).
    /// </summary>
    [ObservableProperty] private int? _port = DefaultPort;

    /// <summary>Form: login user.</summary>
    [ObservableProperty] private string _username = string.Empty;

    /// <summary>Form: optional private key path (OpenSSH or .ppk).</summary>
    [ObservableProperty] private string? _privateKeyPath;

    /// <summary>
    /// Ordered identity paths (0.1.33 repeated <c>-i</c>); empty falls back to
    /// <see cref="PrivateKeyPath"/>. Not shown in the form UI — set from CLI/profile.
    /// </summary>
    public IReadOnlyList<string> IdentityFiles { get; set; } = [];

    /// <summary>OpenSSH <c>IdentitiesOnly</c> (0.1.33): true = no agent key sweep.</summary>
    public bool IdentitiesOnly { get; set; }

    /// <summary>
    /// Form: terminal font size in typographical points (PuTTY-style). Nullable for the same reason as
    /// <see cref="Port"/>; validated only on Connect/Save (0.1.39).
    /// </summary>
    [ObservableProperty] private double? _fontSize = DefaultFontSize;

    /// <summary>Default font selection: XtermSharp universal pack (DejaVu/Noto), no local font storage.</summary>
    private const string DefaultFontFamily = TerminalFontService.UniversalFontName;

    /// <summary>Form: terminal font face (0.2.16: universal default + installed system fonts).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FontStatusGlyph))]
    [NotifyPropertyChangedFor(nameof(FontStatusToolTip))]
    [NotifyPropertyChangedFor(nameof(IsFontStatusVisible))]
    private string _fontFamily = DefaultFontFamily;

    /// <summary>Font faces offered in the form (universal first, then installed system fonts).</summary>
    public ObservableCollection<string> FontFamilies { get; } = new(TerminalFontService.GetAvailableFonts());

    /// <summary>Status glyph near font name: (i) for universal, (!) for missing/unresolvable.</summary>
    public string FontStatusGlyph => TerminalFontService.GetStatusGlyph(FontFamily);

    /// <summary>Tooltip describing selected font source/license or missing-font problem.</summary>
    public string FontStatusToolTip => TerminalFontService.GetStatusToolTip(FontFamily);

    /// <summary>True when the font status glyph should be shown.</summary>
    public bool IsFontStatusVisible => TerminalFontService.IsStatusVisible(FontFamily);

    /// <summary>
    /// 0.1.36: compression preference from the Advanced options popup. New
    /// forms default to <c>zlib@openssh.com</c> (compression on); saved profiles
    /// keep their stored value through <see cref="OnSelectedProfileChanged"/>.
    /// </summary>
    public string Compression { get; set; } = DefaultCompression;

    /// <summary>
    /// 0.1.36: keepalive interval in seconds (0 = off) from Advanced options.
    /// </summary>
    public int KeepAliveInterval { get; set; } = DefaultKeepAlive;

    /// <summary>
    /// Cipher preference order (0.1.3 CLI -c / -o Ciphers=); empty = library
    /// default. Not shown in the form UI — set from the CLI or a saved profile.
    /// </summary>
    public IReadOnlyList<string> Ciphers { get; set; } = [];

    /// <summary>Key exchange preference order (0.1.33 CLI -o KexAlgorithms=); empty = library default.</summary>
    public IReadOnlyList<string> KexAlgorithms { get; set; } = [];

    /// <summary>MAC preference order (0.1.33 CLI -o MACs=); empty = library default.</summary>
    public IReadOnlyList<string> MACs { get; set; } = [];

    /// <summary>Host key preference order (0.1.33 CLI -o HostKeyAlgorithms=); empty = library default.</summary>
    public IReadOnlyList<string> HostKeyAlgorithms { get; set; } = [];

    /// <summary>
    /// Agent endpoint selection (0.1.4 CLI -o IdentityAgent=); null = default
    /// resolution, "none" = disabled, other = explicit path. Not in the form
    /// UI — set from the CLI or a saved profile (like Ciphers).
    /// </summary>
    public string? IdentityAgent { get; set; }

    /// <summary>Local port forwards (0.1.34 CLI -L); not shown in the form UI.</summary>
    public IReadOnlyList<ForwardSpec> LocalForwards { get; set; } = [];

    /// <summary>Remote port forwards (0.1.34 CLI -R); not shown in the form UI.</summary>
    public IReadOnlyList<ForwardSpec> RemoteForwards { get; set; } = [];

    /// <summary>Dynamic (SOCKS) forwards (0.1.34 CLI -D); not shown in the form UI.</summary>
    public IReadOnlyList<ForwardSpec> DynamicForwards { get; set; } = [];

    /// <summary>Gateway ports (0.1.34 CLI -g); not shown in the form UI.</summary>
    public bool GatewayPorts { get; set; }

    /// <summary>ExitOnForwardFailure (0.1.34); not shown in the form UI.</summary>
    public bool ExitOnForwardFailure { get; set; }

    /// <summary>Proxy type (0.1.34 CLI -o Proxy=); not shown in the form UI.</summary>
    public string Proxy { get; set; } = "none";

    /// <summary>Proxy host (0.1.34); not shown in the form UI.</summary>
    public string? ProxyHost { get; set; }

    /// <summary>Proxy port (0.1.34); not shown in the form UI.</summary>
    public int ProxyPort { get; set; }

    /// <summary>Proxy user (0.1.34); not shown in the form UI. No password field by design.</summary>
    public string? ProxyUser { get; set; }

    /// <summary>ProxyJump spec (0.1.11/0.1.34); not shown in the form UI.</summary>
    public string? ProxyJump { get; set; }

    /// <summary>Validation/connect error shown under the action bar.</summary>
    [ObservableProperty] private string? _errorMessage;

    /// <summary>True while a connect attempt is in flight (disables the form).</summary>
    [ObservableProperty] private bool _isConnecting;

    /// <summary>Saved profiles, most recently used first.</summary>
    public ObservableCollection<SessionProfile> SavedProfiles { get; } = new();

    /// <summary>Filtered profiles displayed by the sidebar (0.2.28).</summary>
    public ObservableCollection<SessionProfile> FilteredProfiles { get; } = new();

    /// <summary>Sidebar filter text (0.2.28).</summary>
    [ObservableProperty] private string _sessionFilter = string.Empty;

    /// <summary>List selection; populates the form on change.</summary>
    [ObservableProperty] private SessionProfile? _selectedProfile;

    /// <summary>
    /// Raised with the profile to connect when validation passed; the main VM
    /// performs the tab swap (keeps this VM free of tab-collection knowledge).
    /// </summary>
    public event Action<SessionProfile>? ConnectRequested;

    /// <summary>Creates the form VM and loads saved profiles.</summary>
    /// <param name="storage">Profile persistence.</param>
    public QuickConnectViewModel(ISessionStorage storage)
    {
        _storage = storage;
        Title = "New Connection";
        _ = LoadProfilesAsync();
    }

    /// <summary>Selecting a saved profile copies its fields into the form.</summary>
    partial void OnSelectedProfileChanged(SessionProfile? value)
    {
        if (value is null)
        {
            return;
        }

        SessionName = value.Name;
        Host = value.Host;
        Port = NormalizePort(value.Port);
        Username = value.Username;
        PrivateKeyPath = value.PrivateKeyPath;
        IdentityFiles = value.IdentityFiles;
        IdentitiesOnly = value.IdentitiesOnly;
        FontSize = NormalizeFontSize(value.FontSize);
        var font = NormalizeFontFamily(value.FontFamily);
        EnsureFontOptionPresent(font);
        FontFamily = font;
        Compression = NormalizeCompression(value.Compression);
        KeepAliveInterval = NormalizeKeepAlive(value.KeepAliveInterval);
        Ciphers = value.Ciphers;
        KexAlgorithms = value.KexAlgorithms;
        MACs = value.MACs;
        HostKeyAlgorithms = value.HostKeyAlgorithms;
        IdentityAgent = value.IdentityAgent;
        LocalForwards = value.LocalForwards;
        RemoteForwards = value.RemoteForwards;
        DynamicForwards = value.DynamicForwards;
        GatewayPorts = value.GatewayPorts;
        ExitOnForwardFailure = value.ExitOnForwardFailure;
        Proxy = value.Proxy;
        ProxyHost = value.ProxyHost;
        ProxyPort = value.ProxyPort;
        ProxyUser = value.ProxyUser;
        ProxyJump = value.ProxyJump;
    }

    /// <summary>Loads profiles sorted by LastUsedUtc descending (docs/prompt/0.1.0/04 §2).</summary>
    private async Task LoadProfilesAsync()
    {
        try
        {
            var profiles = await _storage.LoadProfilesAsync();
            SavedProfiles.Clear();
            foreach (var p in profiles.OrderByDescending(p => p.LastUsedUtc))
            {
                SavedProfiles.Add(p);
            }
            RefreshFilteredProfiles();
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
        {
            // Corrupt/locked storage must not kill the startup form; show inline.
            ErrorMessage = $"Could not load saved sessions: {ex.Message}";
        }
    }

    partial void OnSessionFilterChanged(string value) => RefreshFilteredProfiles();

    /// <summary>Rebuilds the sidebar list from saved profiles and the current filter (0.2.28).</summary>
    private void RefreshFilteredProfiles()
    {
        var filter = SessionFilter?.Trim();
        FilteredProfiles.Clear();
        foreach (var profile in SavedProfiles)
        {
            if (string.IsNullOrEmpty(filter)
                || profile.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || profile.Host.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || profile.Username.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                FilteredProfiles.Add(profile);
            }
        }
    }

    /// <summary>Upserts the form values as a saved profile (name defaults to user@host).</summary>
    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        // Save is an explicit user action, so it reports the same argument errors as Connect.
        if (ValidateForm() is { } error)
        {
            ErrorMessage = error;
            return;
        }

        var profile = BuildProfile() with
        {
            Name = string.IsNullOrWhiteSpace(SessionName) ? $"{Username}@{Host}" : SessionName
        };

        // Upsert by name: replace an existing saved session with the same name.
        var all = (await _storage.LoadProfilesAsync()).Where(p => p.Name != profile.Name).Append(profile).ToList();
        await _storage.SaveProfilesAsync(all);
        await LoadProfilesAsync();
        ErrorMessage = null;
    }

    /// <summary>Deletes a saved profile (list context menu).</summary>
    /// <param name="profile">Entry to remove.</param>
    [RelayCommand]
    private async Task DeleteProfileAsync(SessionProfile profile)
    {
        var all = (await _storage.LoadProfilesAsync()).Where(p => p.Id != profile.Id).ToList();
        await _storage.SaveProfilesAsync(all);
        await LoadProfilesAsync();
    }

    /// <summary>Validates and requests the tab swap to an active terminal session.</summary>
    [RelayCommand]
    private async Task ConnectAsync()
    {
        // Deferred validation (0.1.39): nothing is validated until the user asks
        // to connect, so an empty numeric field never raises a binding error.
        if (ValidateForm() is { } error)
        {
            ErrorMessage = error;
            return;
        }

        ErrorMessage = null;
        IsConnecting = true;
        try
        {
            var profile = BuildProfile();

            // Update LastUsedUtc for a saved profile (match by name). Storage
            // failure here must not block the connect (0.1.1): degrade to an
            // ad-hoc session — the transport does not need persisted metadata.
            try
            {
                var saved = (await _storage.LoadProfilesAsync()).FirstOrDefault(p => p.Name == SessionName && SessionName != string.Empty);
                if (saved is not null)
                {
                    var updated = saved with { LastUsedUtc = DateTimeOffset.UtcNow };
                    var all = (await _storage.LoadProfilesAsync()).Select(p => p.Id == saved.Id ? updated : p).ToList();
                    await _storage.SaveProfilesAsync(all);
                    profile = profile with { Id = saved.Id, Name = saved.Name };
                }
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
            {
                // Best-effort bookkeeping: corrupt/locked storage is already
                // surfaced by LoadProfilesAsync's inline error; connect anyway.
            }

            ConnectRequested?.Invoke(profile);
        }
        finally
        {
            IsConnecting = false;
        }
    }

    /// <summary>
    /// Validates the user-editable arguments. Returns the message to show, or
    /// null when the form may be used. Called only from the explicit Connect and
    /// Save commands (0.1.39) - never from property changes.
    /// </summary>
    private string? ValidateForm()
    {
        if (string.IsNullOrWhiteSpace(Host) || string.IsNullOrWhiteSpace(Username))
        {
            return "Host and Username are required.";
        }

        if (Port is null)
        {
            return "Port is required (1-65535).";
        }

        if (Port is < 1 or > 65535)
        {
            return "Port must be 1-65535.";
        }

        if (FontSize is null)
        {
            return "Font size is required (10-28).";
        }

        if (FontSize is < 10 or > 28)
        {
            return "Font size must be 10-28.";
        }

        if (TerminalFontService.Validate(FontFamily) is { } fontError)
        {
            return fontError;
        }

        return null;
    }

    /// <summary>
    /// Maps a persisted font value to a form value. 0.2.16: keeps legacy/system names so
    /// missing fonts are visible and blocked (no silent remap); empty maps to universal default.
    /// </summary>
    private static string NormalizeFontFamily(string? family)
        => TerminalFontService.NormalizeStoredValue(family);

    /// <summary>Ensures a missing/legacy font value is visible in the combo so status can be shown.</summary>
    private void EnsureFontOptionPresent(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (FontFamilies.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        var insertAt = FontFamilies.Count > 0 && TerminalFontService.IsUniversal(FontFamilies[0]) ? 1 : 0;
        FontFamilies.Insert(insertAt, value);
    }

    /// <summary>Stored port inside the valid range, otherwise the default.</summary>
    private static int? NormalizePort(int? port) => port is >= 1 and <= 65535 ? port : DefaultPort;

    /// <summary>Stored font size inside the valid range, otherwise the default.</summary>
    private static double? NormalizeFontSize(double? size)
        => size is not { } value || double.IsNaN(value) || value is < 10 or > 28 ? DefaultFontSize : size;

    /// <summary>Stored keepalive interval; negative values fall back to the default (0 = off stays valid).</summary>
    private static int NormalizeKeepAlive(int seconds) => seconds < 0 ? DefaultKeepAlive : seconds;

    /// <summary>Stored compression preference, or the default when empty.</summary>
    private static string NormalizeCompression(string? compression)
        => string.IsNullOrWhiteSpace(compression) ? DefaultCompression : compression;

    /// <summary>Snapshots the form into an immutable profile.</summary>
    private SessionProfile BuildProfile() => new()
    {
        Name = SessionName,
        Host = Host.Trim(),
        // ValidateForm guarantees non-null numerics; the fallbacks keep the
        // persisted record well-formed if a future caller bypasses validation.
        Port = Port ?? DefaultPort,
        Username = Username.Trim(),
        PrivateKeyPath = string.IsNullOrWhiteSpace(PrivateKeyPath) ? null : PrivateKeyPath.Trim(),
        IdentityFiles = IdentityFiles,
        IdentitiesOnly = IdentitiesOnly,
        FontSize = FontSize ?? DefaultFontSize,
        // 0.1.39: persist only a bundled face name; legacy system chains were
        // normalized when the profile was loaded into the form.
        FontFamily = NormalizeFontFamily(FontFamily),
        Compression = Compression,
        KeepAliveInterval = KeepAliveInterval,
        Ciphers = Ciphers,
        KexAlgorithms = KexAlgorithms,
        MACs = MACs,
        HostKeyAlgorithms = HostKeyAlgorithms,
        IdentityAgent = IdentityAgent,
        LocalForwards = LocalForwards,
        RemoteForwards = RemoteForwards,
        DynamicForwards = DynamicForwards,
        GatewayPorts = GatewayPorts,
        ExitOnForwardFailure = ExitOnForwardFailure,
        Proxy = Proxy,
        ProxyHost = ProxyHost,
        ProxyPort = ProxyPort,
        ProxyUser = ProxyUser,
        ProxyJump = ProxyJump
    };
}