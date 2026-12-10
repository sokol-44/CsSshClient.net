# Gap: Avalonia control consumes engine internals via `InternalsVisibleTo`

Status: **open, accepted for 0.2.0 Task 8** (deliberate deviation from the Task 8
acceptance criterion "`TerminalBridge` communicates solely through
`ITerminalTransport` / `ITerminalOutputSink` and `Terminal` public APIs").

## What the control layer uses that is not public

`XtermSharp.Net` grants `InternalsVisibleTo("XtermSharp.Net.Avalonia")` (see
`src/XtermSharp.Net/XtermSharp.Net.csproj`), and the control relies on it:

| Member | Where used | Why the public surface is not enough |
| --- | --- | --- |
| `Buffer` (concrete) | `TerminalControl.TerminalDrawOperation`, `TerminalBridge.ClearScrollback` | `Terminal.Buffer` is typed `ITerminalBuffer`, which is read-only and exposes no `Lines`, `YDisp`, `YBase` or `TrimStart`. The renderer needs line access by absolute index for the viewport window and scrollback trimming needs the mutable circular list. |
| `BufferLine` indexer / `CharData` | renderer passes | `IBufferLine` has no per-cell accessor, so background runs and glyph runs cannot be built. |
| `FLAGS` bitfield, `Renderer.DefaultColor` / `InvertedDefaultColor` | attribute decoding | `IBuffer`/`BufferCell` expose the packed attribute without the flag enum or the palette sentinels; decoding would hardcode magic numbers. |
| `RuneHelper.ConsoleWidth` | wide-glyph run splitting | No public width query; guessing widths breaks wide-character cells. |
| `SearchService.GetSnapshot()`, `SearchSnapshot.FindText/FindNext/FindPrevious`, `LastSearchResults`, `CurrentSearchResult` | `TerminalBridge` search | `SearchService` is public but exposes only `Invalidate` and the `Invalidated` event; the whole snapshot API is internal. |
| `Terminal.ScrollLines`, `SendEvent`, `SendMouseMotion`, `EncodeMouseButton`, `SendResponse` | input/scroll paths | These *are* public; listed for completeness. |

The alternative - rewriting the renderer against `ITerminalBuffer.GetCell`/`GetLine`
- was rejected for 0.2.0: it changes the hot path of a renderer that is already
verified by pixel tests, and the extraction task is behaviour-preserving by
contract.

## Consequence

- A host cannot reimplement `TerminalControl` against the published engine; only
  this package (and its tests) can. Third-party renderers must use the slower,
  public `ITerminalBuffer` view.
- The two packages are version-locked: an engine change to any internal member
  used above is a binary-breaking change for the control package without a
  SemVer signal. Release tooling must therefore publish both packages at the same
  version (already the plan) and treat engine internals as API.

## Planned resolution (post-0.1.0)

1. Add a public, immutable cell/line read model to the engine (e.g.
   `ITerminalBuffer.GetCell(column, row)` already exists - extend it with width
   and attribute helpers, plus `IBufferLine.GetCell(int)`), and a public
   `SearchService` snapshot API (`FindText`, `FindNext`, `FindPrevious`,
   `CurrentResult`, `Results`).
2. Move the renderer to the public surface, then remove the
   `InternalsVisibleTo("XtermSharp.Net.Avalonia")` grant.
3. Verify with the existing headless Skia pixel tests plus a byte-comparison of
   captured frames before/after the migration.
