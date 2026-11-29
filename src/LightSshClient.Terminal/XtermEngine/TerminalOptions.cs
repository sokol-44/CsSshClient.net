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
		// LightSshClient vendor edit: init setters so hosts can configure
		// scrollback/tab width via object initializers (upstream: ctor-only).
		public int? Scrollback { get; init; }
		public int? TabStopWidth { get; init; }
		// LightSshClient vendor edit: engine diagnostics (unknown CSI/ESC/OSC/
		// EXECUTE fallbacks) go to Console only when explicitly enabled. Default
		// off: hostile streams (e.g. /dev/urandom) trigger thousands of fallback
		// logs; synchronous Console writes under the parser lock stalled the
		// feed loop past 30 s in rig urandom-fuzz (0.1.1 T17 flake).
		public bool EnableLogging;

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
