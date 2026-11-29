using System;
namespace XtermSharp {
	public enum CursorStyle {
		BlinkBlock, SteadyBlock, BlinkUnderline, SteadyUnderline, BlinkingBar, SteadyBar
	}

	public class TerminalOptions {
		public int Cols, Rows;
		public bool ConvertEol = true, CursorBlink;
		public string TermName;
		public CursorStyle CursorStyle;
		public bool ScreenReaderMode;
		// CsSshClient vendor edit: init setters so hosts can configure
		// scrollback/tab width via object initializers (upstream: ctor-only).
		public int? Scrollback { get; init; }
		public int? TabStopWidth { get; init; }
		// CsSshClient vendor edit: engine diagnostics (unknown CSI/ESC/OSC/
		// EXECUTE fallbacks) go to Console only when explicitly enabled. Default
		// off: hostile streams (e.g. /dev/urandom) trigger thousands of fallback
		// logs; synchronous Console writes under the parser lock stalled the
		// feed loop past 30 s in rig urandom-fuzz (0.1.1 T17 flake).
		public bool EnableLogging;
		// CsSshClient vendor edit (0.1.7): OSC 52 clipboard security gates
		// (PuTTY-style). Write default DENIED (remote can overwrite the user's
		// clipboard); read default allowed (query responses are opt-out).
		public bool AllowOsc52Write;
		public bool AllowOsc52Read = true;
		// CsSshClient vendor edit (0.1.8): answerback string transmitted on ENQ (0x05).
		// Empty (default) => ENQ is ignored, matching xterm default.
		public string Answerback = string.Empty;
		// 0.1.10: hyperlink handling (OSC 8 + plain URL detection).
		public bool LinkHandling = true;

		public TerminalOptions ()
		{
			Cols = 80;
			Rows = 25;
			TermName = "xterm";
			Scrollback = 1000;
			TabStopWidth = 8;
		}
	}
}
