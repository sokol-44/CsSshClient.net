#nullable enable
using System.Text;
using Avalonia.Input;

namespace LightSshClient.Terminal.Input;

/// <summary>
/// Translates Avalonia key events into VT100/Xterm byte sequences
/// (docs/prompt/0.1.0/03 §5 table). Pure static mapper — no UI or terminal dependency
/// beyond the DECCKM/application-keypad flags, so every sequence is unit-testable.
/// Clipboard shortcuts (Ctrl+Shift+C/V) are intercepted by the control, not mapped here.
/// </summary>
public static class KeyMapper
{
    /// <summary>
    /// Maps a key press to its VT sequence, or null when the key produces no
    /// terminal input (printable keys arrive via <see cref="MapTextInput"/>).
    /// </summary>
    /// <param name="e">Avalonia key event (Key + KeyModifiers).</param>
    /// <param name="applicationCursorKeys">DECCKM (CSI ?1h): arrows/Home/End use SS3 instead of CSI.</param>
    /// <param name="applicationKeypad">DECKPAM (ESC =): numeric keypad sends SS3 sequences.</param>
    public static byte[]? MapKey(KeyEventArgs e, bool applicationCursorKeys, bool applicationKeypad = false)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        // xterm modifier parameter: 1 + (shift=1 | alt=2 | ctrl=4). 0 means "no parameter".
        var mod = (shift ? 1 : 0) + (alt ? 2 : 0) + (ctrl ? 4 : 0);

        byte[]? bytes = e.Key switch
        {
            // Cursor keys: DECCKM switches CSI→SS3 only without modifiers (xterm behavior).
            Key.Up => CursorKey('A', mod, applicationCursorKeys),
            Key.Down => CursorKey('B', mod, applicationCursorKeys),
            Key.Right => CursorKey('C', mod, applicationCursorKeys),
            Key.Left => CursorKey('D', mod, applicationCursorKeys),
            Key.Home => CursorKey('H', mod, applicationCursorKeys),
            Key.End => CursorKey('F', mod, applicationCursorKeys),

            // Tilde-terminated keys: modifiers insert ";m" before "~".
            Key.Insert => TildeKey(2, mod),
            Key.Delete => TildeKey(3, mod),
            Key.PageUp => TildeKey(5, mod),
            Key.PageDown => TildeKey(6, mod),

            // Editing/control keys (docs/prompt/0.1.0/03 §5.2).
            Key.Back => ctrl ? new byte[] { 0x08 } : new byte[] { 0x7F }, // Ctrl+Backspace = BS, else DEL
            Key.Tab => shift ? Esc("[Z") : new byte[] { 0x09 },           // Shift+Tab = CBT
            Key.Return => new byte[] { 0x0D },                            // CR; remote PTY handles EOL
            Key.Escape => new byte[] { 0x1B },
            Key.Space => ctrl ? new byte[] { 0x00 } : null,               // Ctrl+Space = NUL; plain space via TextInput

            // F1–F4 use SS3; with modifiers xterm switches to CSI 1;m P..S.
            >= Key.F1 and <= Key.F4 => FunctionKeySs3((char)('P' + (e.Key - Key.F1)), mod),
            // F5–F12: 15,17,18,19,20,21,23,24 (16/22 historically unassigned).
            >= Key.F5 and <= Key.F12 => TildeKey(F5PlusCodes[e.Key - Key.F5], mod),

            // Ctrl+A..Z → 0x01..0x1A (docs/prompt/0.1.0/03 §5.3). Ctrl+Shift+C/V are handled by the control.
            >= Key.A and <= Key.Z when ctrl && !shift => new byte[] { (byte)(e.Key - Key.A + 1) },
            // Ctrl+[ \ ] ^ _ map to 0x1B, 0x1C, 0x1D, 0x1E, 0x1F per ASCII control layout.
            Key.OemOpenBrackets when ctrl => new byte[] { 0x1B },
            Key.OemBackslash when ctrl => new byte[] { 0x1C },
            Key.Oem6 when ctrl => new byte[] { 0x1D },
            Key.OemMinus when ctrl => new byte[] { 0x1F },

            // Application keypad (DECKPAM): SS3 p..y digits, SS3 M enter, etc.
            >= Key.NumPad0 and <= Key.NumPad9 when applicationKeypad
                => Esc("O" + (char)('p' + (e.Key - Key.NumPad0))),

            _ => null
        };

        // Alt prefixes ESC (docs/prompt/0.1.0/03 §5.3), except where Alt is already encoded as a CSI modifier.
        if (bytes is not null && alt && bytes.Length > 1 && bytes[0] == 0x1B && bytes[1] == '[')
        {
            return bytes; // modifier parameter already carries Alt
        }

        if (bytes is not null && alt && !(bytes.Length == 1 && bytes[0] == 0x1B))
        {
            var prefixed = new byte[bytes.Length + 1];
            prefixed[0] = 0x1B;
            bytes.CopyTo(prefixed, 1);
            return prefixed;
        }

        return bytes;
    }

    /// <summary>
    /// Maps printable text input (IME/dead-key safe) to UTF-8, applying Ctrl/Alt
    /// transformations (docs/prompt/0.1.0/03 §5.1, §5.3). Returns null when nothing should be sent.
    /// </summary>
    /// <param name="text">Composed text from Avalonia TextInput.</param>
    /// <param name="modifiers">Active modifiers; Ctrl (without AltGr) suppresses plain text.</param>
    public static byte[]? MapTextInput(string? text, KeyModifiers modifiers)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var ctrl = modifiers.HasFlag(KeyModifiers.Control);
        var alt = modifiers.HasFlag(KeyModifiers.Alt);

        // AltGr surfaces as Ctrl+Alt on Windows: treat it as plain text input.
        if (ctrl && !alt)
        {
            // Ctrl+letter already handled in MapKey; suppress the composed control char.
            return null;
        }

        var utf8 = Encoding.UTF8.GetBytes(text);
        if (alt && !(ctrl && alt))
        {
            // Alt+char: ESC prefix (Meta sends 8-bit-off ESC convention).
            var prefixed = new byte[utf8.Length + 1];
            prefixed[0] = 0x1B;
            utf8.CopyTo(prefixed, 1);
            return prefixed;
        }

        return utf8;
    }

    /// <summary>F5..F12 tilde codes (docs/prompt/0.1.0/03 §5.2; 16 and 22 are skipped by xterm).</summary>
    private static readonly int[] F5PlusCodes = { 15, 17, 18, 19, 20, 21, 23, 24 };

    /// <summary>Builds a cursor/Home/End sequence honoring DECCKM and modifiers.</summary>
    private static byte[] CursorKey(char final, int mod, bool applicationCursorKeys)
        => mod > 0 ? Esc($"[1;{mod + 1}{final}")
         : applicationCursorKeys ? Esc($"O{final}")
         : Esc($"[{final}");

    /// <summary>Builds a CSI n[;m]~ sequence (Insert/Delete/PgUp/PgDn/F5+).</summary>
    private static byte[] TildeKey(int code, int mod)
        => mod > 0 ? Esc($"[{code};{mod + 1}~") : Esc($"[{code}~");

    /// <summary>Builds F1–F4: SS3 without modifiers, CSI 1;m otherwise.</summary>
    private static byte[] FunctionKeySs3(char final, int mod)
        => mod > 0 ? Esc($"[1;{mod + 1}{final}") : Esc($"O{final}");

    /// <summary>ASCII helper: prefix ESC and encode the remainder as ASCII bytes.</summary>
    private static byte[] Esc(string suffix)
    {
        var bytes = new byte[suffix.Length + 1];
        bytes[0] = 0x1B;
        Encoding.ASCII.GetBytes(suffix, 0, suffix.Length, bytes, 1);
        return bytes;
    }
}