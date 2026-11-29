# Color & clipboard OSC gap register (0.1.7)

Implemented in 0.1.7: OSC 4/104 (palette set/reset/query), OSC 10/11/12 +
110/111/112 (default fg/bg/cursor set/reset/query), OSC 52 (security-gated
clipboard write/read). Deliberate deviation from xterm: RIS **and** DECSTR
restore theme colors (spec §4 mandate).

## Not implemented (documented gaps)

| Item | Reason / notes |
| --- | --- |
| X11 color names (`red`, `rgb:i/…` intensity forms beyond hex) | Spec forms `rgb:R/G/B` (hex) + `#RGB/#RRGGBB/#RRRRGGGGBBBB` only; names need the X11 rgb.txt table (~750 entries) — deferred. Malformed/unknown specs are skipped safely. |
| OSC 5/6 (special-color set/reset, xterm legacy) | Silent no-op (kept from 0.1.1). |
| OSC 13–19 (mouse/highlight/tektronix colors) | Silent no-op; no highlight-color UI in scope. |
| OSC 105/106/113–116 (reset variants, tektronix) | Silent no-op. |
| OSC 52 selection targets | c/p/q/s/0–7 all map to the single system clipboard (Windows has no primary selection); unknown targets ignored. |
| OSC 52 write/read UI toggles | Profile flags only (`AllowOsc52Write`/`AllowOsc52Read` in sessions.json); no Quick Connect checkbox yet — candidate for 0.1.9 identity/schema work. |
| OSC 52 non-text clipboard formats | Text only (strict base64 + UTF-8); images/files ignored. |
| OSC 4 index > 255 (dynamic colors 256+) | Out of range → skipped (xterm dynamic-color OSCs are a separate feature). |
| Color persistence across reconnect | Colors are per-session engine state; reconnect resets to theme (same as xterm). |

## Security invariants (do not regress)

- OSC 52 write default **DENY**; denial logs exactly one `debug1:` line.
- OSC 52 read deny → empty-payload response (apps must not hang).
- Caps: 1 400 000 base64 chars / 1 048 576 decoded bytes; strict UTF-8.
- Pair/index counts capped (MaxPairs=256) — 0.1.5 count-amplification lesson.
- Engine never touches the system clipboard (parser thread); events → bridge
  → host posts to the UI thread.

## Vendored-parser fix shipped with 0.1.7

`EscapeSequenceParser.OscPut` dropped the first payload byte of EVERY OSC
(block started at i+1 while the dispatcher does not re-inject the triggering
byte). Titles silently lost their first character since 0.1.0; color OSCs
were misrouted to identifier 0. Fixed: block = data[i..j), i = j-1 so the
terminator runs its OscEnd transition. Regression coverage: ColorOscTests,
Osc52ClipboardTests, NcursesRegressionTests (text-flow contract).