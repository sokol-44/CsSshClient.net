using System.Text;
using Avalonia.Input;
using LightSshClient.Terminal.Input;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// Gate 3: every KeyMapper sequence from docs/prompt/0.1.0/03 §5.2/§5.3, including DECCKM
/// (application cursor) mode, modifier parameters, Ctrl+letter control bytes,
/// and Alt ESC-prefixing. Pure-function tests — no Avalonia dispatcher needed.
/// </summary>
public sealed class KeyMapperTests
{
    /// <summary>Builds a KeyEventArgs with the given key/modifiers.</summary>
    private static KeyEventArgs Args(Key key, KeyModifiers mods = KeyModifiers.None)
        => new() { Key = key, KeyModifiers = mods };

    /// <summary>Maps and decodes the result as ASCII for readable assertions.</summary>
    private static string? Map(Key key, KeyModifiers mods = KeyModifiers.None, bool appCursor = false, bool appKeypad = false)
    {
        var bytes = KeyMapper.MapKey(Args(key, mods), appCursor, appKeypad);
        return bytes is null ? null : Encoding.ASCII.GetString(bytes);
    }

    /// <summary>Cursor keys in normal mode use CSI (docs/prompt/0.1.0/03 §5.2 row 1–6).</summary>
    [Theory]
    [InlineData(Key.Up, "\x1b[A")]
    [InlineData(Key.Down, "\x1b[B")]
    [InlineData(Key.Right, "\x1b[C")]
    [InlineData(Key.Left, "\x1b[D")]
    [InlineData(Key.Home, "\x1b[H")]
    [InlineData(Key.End, "\x1b[F")]
    public void CursorKeys_NormalMode(Key key, string expected)
        => Assert.Equal(expected, Map(key));

    /// <summary>DECCKM switches cursor keys to SS3.</summary>
    [Theory]
    [InlineData(Key.Up, "\x1bOA")]
    [InlineData(Key.Down, "\x1bOB")]
    [InlineData(Key.Right, "\x1bOC")]
    [InlineData(Key.Left, "\x1bOD")]
    [InlineData(Key.Home, "\x1bOH")]
    [InlineData(Key.End, "\x1bOF")]
    public void CursorKeys_ApplicationMode(Key key, string expected)
        => Assert.Equal(expected, Map(key, appCursor: true));

    /// <summary>Ctrl+cursor uses CSI 1;5 even in DECCKM mode (xterm behavior).</summary>
    [Theory]
    [InlineData(Key.Up, "\x1b[1;5A")]
    [InlineData(Key.Down, "\x1b[1;5B")]
    [InlineData(Key.Right, "\x1b[1;5C")]
    [InlineData(Key.Left, "\x1b[1;5D")]
    [InlineData(Key.Home, "\x1b[1;5H")]
    [InlineData(Key.End, "\x1b[1;5F")]
    public void CursorKeys_Ctrl(Key key, string expected)
    {
        Assert.Equal(expected, Map(key, KeyModifiers.Control));
        Assert.Equal(expected, Map(key, KeyModifiers.Control, appCursor: true));
    }

    /// <summary>Tilde keys with and without Ctrl (docs/prompt/0.1.0/03 §5.2).</summary>
    [Theory]
    [InlineData(Key.Insert, "\x1b[2~", "\x1b[2;5~")]
    [InlineData(Key.Delete, "\x1b[3~", "\x1b[3;5~")]
    [InlineData(Key.PageUp, "\x1b[5~", "\x1b[5;5~")]
    [InlineData(Key.PageDown, "\x1b[6~", "\x1b[6;5~")]
    public void TildeKeys(Key key, string normal, string ctrl)
    {
        Assert.Equal(normal, Map(key));
        Assert.Equal(ctrl, Map(key, KeyModifiers.Control));
    }

    /// <summary>Editing keys: DEL backspace, Ctrl+BS=BS, Shift+Tab=CBT, CR, ESC.</summary>
    [Fact]
    public void EditingKeys()
    {
        Assert.Equal("\x7f", Map(Key.Back));
        Assert.Equal("\x08", Map(Key.Back, KeyModifiers.Control));
        Assert.Equal("\t", Map(Key.Tab));
        Assert.Equal("\x1b[Z", Map(Key.Tab, KeyModifiers.Shift));
        Assert.Equal("\r", Map(Key.Return));
        Assert.Equal("\x1b", Map(Key.Escape));
    }

    /// <summary>F1–F4 use SS3; modifiers switch to CSI 1;m (docs/prompt/0.1.0/03 §5.2).</summary>
    [Theory]
    [InlineData(Key.F1, "\x1bOP", "\x1b[1;5P")]
    [InlineData(Key.F2, "\x1bOQ", "\x1b[1;5Q")]
    [InlineData(Key.F3, "\x1bOR", "\x1b[1;5R")]
    [InlineData(Key.F4, "\x1bOS", "\x1b[1;5S")]
    public void FunctionKeys_F1ToF4(Key key, string normal, string ctrl)
    {
        Assert.Equal(normal, Map(key));
        Assert.Equal(ctrl, Map(key, KeyModifiers.Control));
    }

    /// <summary>F5–F12 tilde codes skip 16 and 22 (xterm convention).</summary>
    [Theory]
    [InlineData(Key.F5, "\x1b[15~")]
    [InlineData(Key.F6, "\x1b[17~")]
    [InlineData(Key.F7, "\x1b[18~")]
    [InlineData(Key.F8, "\x1b[19~")]
    [InlineData(Key.F9, "\x1b[20~")]
    [InlineData(Key.F10, "\x1b[21~")]
    [InlineData(Key.F11, "\x1b[23~")]
    [InlineData(Key.F12, "\x1b[24~")]
    public void FunctionKeys_F5ToF12(Key key, string expected)
        => Assert.Equal(expected, Map(key));

    /// <summary>F5 with Ctrl inserts ;5 before the tilde.</summary>
    [Fact]
    public void FunctionKey_F5_Ctrl()
        => Assert.Equal("\x1b[15;5~", Map(Key.F5, KeyModifiers.Control));

    /// <summary>Ctrl+A..Z → 0x01..0x1A (docs/prompt/0.1.0/03 §5.3).</summary>
    [Theory]
    [InlineData(Key.A, 0x01)]
    [InlineData(Key.C, 0x03)]
    [InlineData(Key.D, 0x04)]
    [InlineData(Key.L, 0x0C)]
    [InlineData(Key.Z, 0x1A)]
    public void CtrlLetters(Key key, int expected)
    {
        var bytes = KeyMapper.MapKey(Args(key, KeyModifiers.Control), false);
        Assert.NotNull(bytes);
        Assert.Equal(new[] { (byte)expected }, bytes);
    }

    /// <summary>Ctrl+Shift+C/V are clipboard shortcuts — mapper must NOT emit bytes.</summary>
    [Fact]
    public void CtrlShiftC_NotMapped()
    {
        Assert.Null(KeyMapper.MapKey(Args(Key.C, KeyModifiers.Control | KeyModifiers.Shift), false));
        Assert.Null(KeyMapper.MapKey(Args(Key.V, KeyModifiers.Control | KeyModifiers.Shift), false));
    }

    /// <summary>Alt+arrow encodes Alt in the CSI modifier (1+2=3 → ;3).</summary>
    [Fact]
    public void AltArrow_UsesModifierParameter()
        => Assert.Equal("\x1b[1;3A", Map(Key.Up, KeyModifiers.Alt));

    /// <summary>Application keypad digits send SS3 p..y.</summary>
    [Fact]
    public void ApplicationKeypad_Digits()
    {
        Assert.Equal("\x1bOp", Map(Key.NumPad0, appKeypad: true));
        Assert.Equal("\x1bOy", Map(Key.NumPad9, appKeypad: true));
        // Normal keypad mode: no mapping (digits arrive via TextInput).
        Assert.Null(Map(Key.NumPad0));
    }

    /// <summary>Printable text passes through as UTF-8 (docs/prompt/0.1.0/03 §5.1).</summary>
    [Fact]
    public void TextInput_PlainUtf8()
    {
        Assert.Equal("abc"u8.ToArray(), KeyMapper.MapTextInput("abc", KeyModifiers.None));
        Assert.Equal("ł"u8.ToArray(), KeyMapper.MapTextInput("ł", KeyModifiers.None));
    }

    /// <summary>Alt+char prefixes ESC to the UTF-8 payload (docs/prompt/0.1.0/03 §5.3).</summary>
    [Fact]
    public void TextInput_AltPrefixesEsc()
    {
        var bytes = KeyMapper.MapTextInput("x", KeyModifiers.Alt);
        Assert.Equal(new byte[] { 0x1B, (byte)'x' }, bytes);
    }

    /// <summary>Ctrl (without AltGr) suppresses composed text; AltGr (Ctrl+Alt) passes it.</summary>
    [Fact]
    public void TextInput_CtrlSuppressed_AltGrPasses()
    {
        Assert.Null(KeyMapper.MapTextInput("c", KeyModifiers.Control));
        Assert.Equal("ą"u8.ToArray(), KeyMapper.MapTextInput("ą", KeyModifiers.Control | KeyModifiers.Alt));
    }

    /// <summary>Empty/null text produces nothing.</summary>
    [Fact]
    public void TextInput_Empty()
    {
        Assert.Null(KeyMapper.MapTextInput(null, KeyModifiers.None));
        Assert.Null(KeyMapper.MapTextInput("", KeyModifiers.None));
    }
}