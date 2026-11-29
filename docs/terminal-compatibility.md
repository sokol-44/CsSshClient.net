# LightSshClient Terminal Compatibility

Template: `VT100-test.md` (vttest 2.7 VT100/VT102 score sheet). This sheet shows
what LightSshClient's vendored XtermSharp engine + Skia renderer implement.
Detailed per-item evidence: `prompt/0.1.1/vttest-scorecard.md` (rig + unit tests).

Legend:
- `[x]` implemented / test passed · `[ ]` not implemented (gap) · `[—]` N/A (host-side or SSH has no such concept)
- `(**)` Features above vttest implemented by LightSshClient (marked with double asterisk).

Program and version: LightSshClient **0.1.7** · Date: 2026-11-23

Score: **64** + Extra credit: **3** = Final score: **67** (vttest items 1–110,
as measured 0.1.1; later versions added the `(**)` features below).

## 1. Test of cursor movements

[x]   1. Text inside frame of E's inside frame of *'s and +'s, 80 columns
[x]   2. Text inside frame of E's inside frame of *'s and +'s, 132 columns
[x]   3. Cursor-control chars inside ESC sequences
[x]   4. Leading 0's in ESC sequences

## 2. Test of screen features

[x]   5. Three identical lines of *'s (test of wrap mode)
[x]   6. Test of tab setting/resetting
[x]   7. 132-column mode, light background
[x]   8. 80-column mode, light background
[x]   9. 132-column mode, dark background
[x]  10. 80-column mode, dark background
[ ]  11. Soft scroll down (jump scroll only)
[ ]  12. Soft scroll up / down (jump scroll only)
[x]  13. Jump scroll down
[x]  14. Jump scroll up / down
[x]  15. Origin mode test (2 parts)

     Graphic Rendition test pattern, dark background

[x]  16. Normal ("vanilla")
[x]  17. Normal underlined distinct from normal
[x]  18. Normal blink distinct from all above
[x]  19. Normal underline blink distinct from all above
[x]  20. Normal reverse ("negative") distinct from all above
[x]  21. Normal underline reverse distinct from all above
[x]  22. Normal blink reverse distinct from all above
[x]  23. Normal underline blink reverse distinct from all above
[x]  24. Bold distinct from all above
[x]  25. Bold underlined distinct from all above
[x]  26. Bold blink distinct from all above
[x]  27. Bold underline blink distinct from all above
[x]  28. Bold reverse ("negative") distinct from all above
[x]  29. Bold underline reverse distinct from all above
[x]  30. Bold blink reverse distinct from all above
[x]  31. Bold underline blink reverse distinct from all above

     Graphic Rendition test pattern, light background

[x]  32. Normal ("vanilla")
[x]  33. Normal underlined distinct from normal
[x]  34. Normal blink distinct from all above
[x]  35. Normal underline blink distinct from all above
[x]  36. Normal reverse ("negative") distinct from all above
[x]  37. Normal underline reverse distinct from all above
[x]  38. Normal blink reverse distinct from all above
[x]  39. Normal underline blink reverse distinct from all above
[x]  40. Bold distinct from all above
[x]  41. Bold underlined distinct from all above
[x]  42. Bold blink distinct from all above
[x]  43. Bold underline blink distinct from all above
[x]  44. Bold reverse ("negative") distinct from all above
[x]  45. Bold underline reverse distinct from all above
[x]  46. Bold blink reverse distinct from all above
[x]  47. Bold underline blink reverse distinct from all above

     Save/Restore Cursor

[x]  48. AAAA's correctly placed
[x]  49. Lines correctly rendered (middle of character cell)
[x]  50. Diamonds correctly rendered

## 3. Test of character sets

[x]  51. UK/National shows Pound Sterling sign in 3rd position
[x]  52. US ASCII shows number sign in 3rd position
[x]  53. SO/SI works (right columns identical with left columns)
[x]  54. True special graphics & line drawing chars, not simulated by ASCII

## 4. Test of double-sized chars — GAP (user decision 2026-11-22; 0.1.8 §4 needs approval)

[ ]  55. Left margin correct (80-col test 1)
[ ]  56. Width correct (80-col test 1)
[ ]  57. Left margin correct (80-col test 2)
[ ]  58. Width correct (80-col test 2)
[ ]  59. Left margin correct (132-col test 1)
[ ]  60. Width correct (132-col test 1)
[ ]  61. Left margin correct (132-col test 2)
[ ]  62. Width correct (132-col test 2)
[ ]  63. "The man programmer strikes again" test pattern
[ ]  64. "Exactly half the box should remain"

## 5. Test of keyboard

[ ]  65. LEDs (host hardware, no DECLED protocol)
[—]  66. Autorepeat (OS keyboard repeat, not terminal protocol)
[x]  67. "Press each key" (ability to send each ASCII graphic char)
[x]  68. Arrow keys (ANSI/Cursor key mode reset)
[x]  69. Arrow keys (ANSI/Cursor key mode set)
[ ]  70. Arrow keys VT52 mode
[x]  71. PF keys numeric mode
[x]  72. PF keys application mode
[ ]  73. PF keys VT52 numeric mode
[ ]  74. PF keys VT52 application mode
[ ]  75. Send answerback message from keyboard
[x]  76. Ability to send every control character

## 6. Test of Terminal Reports

[ ]  77. Respond to ENQ with answerback
[x]  78. Newline mode set
[x]  79. Newline mode reset
[x]  80. Device status report 5
[x]  81. Device status report 6
[x]  82. Device attributes report
[x]  83. Request terminal parameters 0
[x]  84. Request terminal parameters 1

## 7. Test of VT52 submode — GAP

[ ]  85. Centered rectangle
[ ]  86. Normal character set
[ ]  87. Graphics character set
[ ]  88. Identify query

## 8. VT102 Features

[x]  89. Insert/delete line, 80 columns
[x]  90. Insert (character) mode, 80 columns
[x]  91. Delete character, 80 columns
[x]  92. Right column staggered by 1 (normal chars), 80 columns
[ ]  93. Right column staggered by 1 (double-wide chars), 80 columns
[x]  94. ANSI insert character, 80 columns
[x]  95. Insert/delete line, 132 columns
[x]  96. Insert (character) mode, 132 columns
[x]  97. Delete character, 132 columns
[x]  98. Right column staggered by 1 (normal chars), 132 columns
[ ]  99. Right column staggered by 1 (double-wide chars), 132 columns
[x] 100. ANSI insert character, 132 columns

## 9. Extra credit

[ ] 101. True soft (smooth) scroll
[x] 102. True underline
[x] 103. True blink
[ ] 104. True double-high/wide lines, not simulated
[x] 105. Reset terminal (*)
[—] 106. Interpret controls (debug mode) (*) — vttest-internal, not a terminal feature
[—] 107. Send BREAK (250 msec) (*) — SSH has no serial BREAK concept
[—] 108. Send Long BREAK (1.5 sec) (*) — same
[ ] 109. Host-controlled transparent / controller print (*) — out of scope
[ ] 110. Host-controlled autoprint (*) — out of scope

(*) Features of VT100 not tested by vttest.

## 10. (**) Features above vttest implemented by LightSshClient

Beyond the VT100/VT102 sheet — xterm/modern-terminal compatibility shipped
through 0.1.7. Gap registers: `todo-color-osc.md`,
`prompt/0.1.1/vttest-scorecard.md`.

### Color & rendition (engine + Skia renderer)

- (**) 256-color palette — SGR 38;5 / 48;5, full 16 + 216-cube + 24-gray ramp.
- (**) 24-bit "truecolor" SGR 38;2 / 48;2 — matched to the nearest palette
  entry (`Terminal.MatchColor`); not a separate true-RGB framebuffer.
- (**) Italic (SGR 3), dim (SGR 2), invisible (SGR 8) + their resets.
- (**) OSC 4 / 104 — set / reset / query 256-color palette entries
  (`rgb:R/G/B` hex 1–4 digits, `#RGB/#RRGGBB/#RRRRGGGGBBBB`; no X11 names).
- (**) OSC 10 / 11 / 12 + 110 / 111 / 112 — default fg / bg / cursor color
  set / reset / query; RIS and DECSTR restore theme colors.
- (**) OSC 52 — remote clipboard write/read, security-gated (write default
  DENY, read default ALLOW; ~1 MiB caps, strict base64 + UTF-8).

### Editing & modes (VT220+ / xterm)

- (**) Left/right margins — DECLRMM (?69h) + DECSLRM (CSI s); DECIC / DECDC.
- (**) DECSCUSR (CSI Ps SP q) — cursor style block / underline / bar, blink.
- (**) Scroll up/down (CSI S / T), ECH (CSI X), CHA (CSI G), VPA/CNL/CPL,
  REP (CSI b), CHT/CBT — all count-clamped (0.1.5 hardening).
- (**) Alternate screen buffer (?1049h/l) — vim/htop/tmux scenario-verified.
- (**) Window title OSC 0 / 1 / 2 (+ 20/21t report) → tab title.
- (**) UTF-8 default + `ESC % G` / `ESC % @` charset selection; strict
  decoder (stray bytes → U+FFFD, raw 0x80–0x9F never act as C1).
- (**) CJK wide glyphs — 2-cell entries + spacer cells (rig `wide-chars`).
- (**) DECCRA / DECRQCRA — rectangular copy / checksum (bounded).

### Input & UI (KeyMapper + TerminalControl)

- (**) xterm mouse reporting — X10, VT200, button-event, any-event tracking;
  SGR 1006 extended coordinates; Shift bypasses to local selection.
- (**) Bracketed paste (?2004h) — paste wrapped in ESC[200~ / ESC[201~.
- (**) Mouse text selection + clipboard — Ctrl+Shift+C / Ctrl+Shift+V,
  context menu; scrollback wheel scrolling.
- (**) Scrollback search (Ctrl+Shift+F, 0.1.6) — wrap-around next/previous,
  highlight overlay.
- (**) Font zoom (Ctrl+= / Ctrl+- / Ctrl+0, 6–72 pt, persisted per profile).
- (**) Tabbed sessions, saved profiles, TOFU known-hosts, SSH agent
  (Windows OpenSSH pipe), auto-reconnect (transport-drop only).

### Robustness (fuzz-verified, 0.1.5 + 0.1.7)

- (**) Hostile-stream hardening — libFuzzer + SharpFuzz campaigns over the
  parser; CAN/SUB abort cleanly from any state; all count loops clamped;
  DSR recovery probe after every hostile stream.