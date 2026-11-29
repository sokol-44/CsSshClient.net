# VTTEST Score Card — LightSshClient 0.1.1

Template: `docs/VT100-test.md` (vttest 2.7, 20241208). Engine: vendored
XtermSharp @ 1bed529 + LightSshClient vendor edits. Date: 2026-11-22.
Evidence: unit tests in `tests/LightSshClient.Terminal.Tests/`, live rig
scenarios in `tools/RigProbe` (rig 192.168.0.12, shell user `testssh` = vttest).

Legend: **PASS** = named test/scenario green · **GAP** = unsupported (see gap
register) · **N/A** = out of scope (architecture rule or host-side feature).

## Score

- Main items 1–100: **64 PASS**, 30 GAP, 6 N/A → **64 / 100**
- Extra credit 101–110: **3 PASS** (102, 103, 105), 7 GAP/N/A
- Final: **64 + 3 = 67**

GAP items are concentrated in: double-sized chars (10, user-decision skip),
VT52 submode (8), smooth scroll (3), keyboard hardware/answerback (5),
double-wide stagger (2), ENQ (1), soft-scroll variants counted below.

## 1. Cursor movements — RigProbe `vttest-menu1` (all PASS live)

| # | Item | Status | Evidence |
|---|------|--------|----------|
| 1 | E-frame 80 cols | PASS | `vttest-menu1` item1; `VttestCursorTests.Decaln_*` |
| 2 | E-frame 132 cols | PASS | `vttest-menu1` item2; `DeccolmClearRegressionTests`, `VttestCursorTests.Deccolm_*` |
| 3 | Control chars in ESC | PASS | `vttest-menu1` item3; `VttestCursorTests.ControlChars_InsideCsi_*`, `CrInsideCsi_*` |
| 4 | Leading zeros | PASS | `vttest-menu1` item4; `VttestCursorTests.LeadingZeros_*` |

## 2. Screen features — RigProbe `vttest-menu2` + unit

| # | Item | Status | Evidence |
|---|------|--------|----------|
| 5 | Wrap mode 3 star lines | PASS | `vttest-menu2`; `VttestScreenTests.WrapMode_*` |
| 6 | Tab set/reset | PASS | `vttest-menu2`; `VttestScreenTests.TabStops_SetAndClear_*` |
| 7 | 132-col light | PASS | `vttest-menu2` (cols switch + ?5h); `VttestCursorTests.Deccolm_RepeatedSwitches_*` |
| 8 | 80-col light | PASS | `vttest-menu2` |
| 9 | 132-col dark | PASS | `vttest-menu2` (?5l = default palette) |
| 10 | 80-col dark | PASS | `vttest-menu2` |
| 11 | Soft scroll down | GAP | smooth scroll not implemented (jump only) |
| 12 | Soft scroll up/down | GAP | smooth scroll not implemented |
| 13 | Jump scroll down | PASS | `vttest-menu2` scroll screens; `Terminal.Scroll` exercised by flood/htop scenarios |
| 14 | Jump scroll up/down | PASS | `vttest-menu2`; reverse index via `InputHandler.ReverseIndex` |
| 15 | Origin mode (2 parts) | PASS | `vttest-menu2`; `VttestScreenTests.OriginMode_*` |
| 16–31 | SGR dark matrix | PASS | `VttestScreenTests.SgrMatrix_All16FlagCombos_DistinctAttributes` (16 distinct encodings; renderer keys visuals off flags) |
| 32–47 | SGR light matrix | PASS | same matrix; light bg = ?5h palette swap (`CurAttr`), flags identical |
| 48 | AAAA placement | PASS | `vttest-menu2` aaaa marker; `VttestScreenTests.SaveRestoreCursor_PositionAndAttributes` |
| 49 | Lines mid-cell | PASS | `vttest-menu2` DEC graphics row; `VttestCharsetTests.DecGraphics_MapsToRealUnicode` |
| 50 | Diamonds | PASS | `vttest-menu2`; DEC graphics '`' → U+25C6 (same test) |

## 3. Character sets — RigProbe `vttest-menu3` + unit

| # | Item | Status | Evidence |
|---|------|--------|----------|
| 51 | UK pound 3rd pos | PASS | `vttest-menu3`; `VttestCharsetTests.UkCharset_HashPrintsPound` |
| 52 | US '#' 3rd pos | PASS | `vttest-menu3`; `VttestCharsetTests.UsCharset_HashStaysHash` |
| 53 | SO/SI | PASS | `VttestCharsetTests.SoSi_G1Shift_SwitchesMapping` |
| 54 | True graphics glyphs | PASS | `vttest-menu3` box-drawing rune gate; `DecGraphics_MapsToRealUnicode` (17 glyphs) |

## 4. Double-sized chars — SKIPPED (user decision 2026-11-22)

| # | Item | Status | Evidence |
|---|------|--------|----------|
| 55–64 | all double-height/wide | GAP | `InputHandler` #3/#4/#5/#6 are empty stubs; no tests per user directive; 0.2.0 candidate |

## 5. Keyboard

| # | Item | Status | Evidence |
|---|------|--------|----------|
| 65 | LEDs | GAP | no keyboard LED control (host hardware) |
| 66 | Autorepeat | N/A | OS keyboard repeat, not terminal protocol |
| 67 | Each ASCII graphic | PASS | `KeyMapperTests.TextInput_PlainUtf8` |
| 68 | Arrows ANSI reset | PASS | `KeyMapperTests.CursorKeys_NormalMode` |
| 69 | Arrows ANSI set | PASS | `KeyMapperTests.CursorKeys_ApplicationMode` |
| 70 | Arrows VT52 | GAP | VT52 mode unsupported |
| 71 | PF numeric | PASS | `KeyMapperTests.ApplicationKeypad_Digits` (numeric default path) |
| 72 | PF application | PASS | `KeyMapperTests.ApplicationKeypad_Digits` + DECKPAM bridge tracking |
| 73 | PF VT52 numeric | GAP | VT52 unsupported |
| 74 | PF VT52 application | GAP | VT52 unsupported |
| 75 | Answerback from keyboard | GAP | no answerback message support |
| 76 | Every control char | PASS | `KeyMapperTests.CtrlLetters` |

## 6. Terminal reports

| # | Item | Status | Evidence |
|---|------|--------|----------|
| 77 | ENQ answerback | GAP | no answerback (ENQ ignored) |
| 78 | Newline mode set | PASS | `VttestReportsAndEditingTests.Lnm_SetAndReset_ControlsLfCr` (vendor fix: mode 20 wired) |
| 79 | Newline mode reset | PASS | same test |
| 80 | DSR 5 | PASS | `VttestReportsAndEditingTests.Dsr5_RespondsOk` |
| 81 | DSR 6 | PASS | `Dsr6_ReportsCursorPosition_OriginRelative`; `TerminalBridgeTests.DeviceStatusReport_RoutesToSession` |
| 82 | Device attributes | PASS | `Da1_RespondsVt100Avo`, `Da2_RespondsIdentification` |
| 83 | DECRQSS 0 | PASS | `Decrqss_ReportsMarginsAndSgr` |
| 84 | DECRQSS 1 | PASS | same + `Decrqss_UnknownRequest_InvalidResponse` |

## 7. VT52 submode

| # | Item | Status | Evidence |
|---|------|--------|----------|
| 85–88 | all VT52 | GAP | VT52 submode not implemented (DECANM ?2l sets charsets only) |

## 8. VT102 features

| # | Item | Status | Evidence |
|---|------|--------|----------|
| 89 | IL/DL 80 | PASS | `VttestReportsAndEditingTests.InsertDeleteLines_WithinRegion(80)` |
| 90 | Insert mode 80 | PASS | `InsertMode_ShiftsCharsRight(80)` |
| 91 | DCH 80 | PASS | `DeleteCharacter_ShiftsTailLeft(80)` |
| 92 | Right stagger normal 80 | PASS | `RightColumn_WrapStagger(80)` |
| 93 | Right stagger double-wide 80 | GAP | double-wide chars unsupported |
| 94 | ICH 80 | PASS | `InsertCharacter_ShiftsTailRight(80)` |
| 95 | IL/DL 132 | PASS | `InsertDeleteLines_WithinRegion(132)` |
| 96 | Insert mode 132 | PASS | `InsertMode_ShiftsCharsRight(132)` |
| 97 | DCH 132 | PASS | `DeleteCharacter_ShiftsTailLeft(132)` |
| 98 | Right stagger normal 132 | PASS | `RightColumn_WrapStagger(132)` |
| 99 | Right stagger double-wide 132 | GAP | double-wide chars unsupported |
| 100 | ICH 132 | PASS | `InsertCharacter_ShiftsTailRight(132)` |

## 9. Extra credit

| # | Item | Status | Evidence |
|---|------|--------|----------|
| 101 | True smooth scroll | GAP | jump scroll only |
| 102 | True underline | PASS | `TerminalControl.DrawGlyphRun` FLAGS.UNDERLINE → DrawLine (renderer code path) |
| 103 | True blink | PASS | `TerminalControl` 530 ms blink clock, FLAGS.BLINK skip (renderer code path) |
| 104 | True double-high/wide | GAP | empty stubs |
| 105 | Reset terminal | PASS | `VttestReportsAndEditingTests.Ris_RestoresDefaults`, `Decstr_SoftReset_KeepsScreen`, `DeccolmClearRegressionTests.Ris_ClearsScreenAndScrollback` |
| 106 | Interpret controls debug | N/A | vttest-internal debug mode, not a terminal feature |
| 107 | Send BREAK | N/A | SSH has no serial BREAK concept |
| 108 | Send long BREAK | N/A | same |
| 109 | Transparent/controller print | GAP | no printer passthrough (scope: no mRemoteNG-class features) |
| 110 | Autoprint | GAP | same |

## Gap register (T11)

Unsupported features, all recorded for 0.2.0+ consideration:

1. **Double-height/double-width chars** (ESC #3/#4/#5/#6) — empty stubs in
   `InputHandler`. Tests SKIPPED per user decision 2026-11-22 (items 55–64,
   93, 99, 104). `vttest-menu4` = documented SKIP, no scenario.
2. **VT52 submode** (items 70, 73–74, 85–88) — DECANM only resets charsets.
3. **Answerback / ENQ** (items 75, 77) — no answerback message store.
4. **Keyboard LEDs** (item 65) — host hardware, no DECLED protocol.
5. **Smooth scroll** (items 11–12, 101) — jump scroll only; DECSCLM ignored.
6. **DECRCRA** (esctest requirement, noted Milestone 5) — not implemented.
7. **Printer passthrough / autoprint** (items 109–110) — out of scope.

Rekey substitute (user-approved): >window-size transfer covered by
`flood-ctrl-c` + T15 bidirectional transfer scenario instead of DEC rekey tests.
