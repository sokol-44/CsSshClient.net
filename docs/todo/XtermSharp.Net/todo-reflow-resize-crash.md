# Gap: narrow-resize reflow crashes on hostile content (`ReflowNarrower`)

Status: **open, deferred** (found while implementing 0.2.0 Task 7; pre-existing engine
defect, outside the extraction scope per
`docs/project-prompts/0.2.0-extract-terminal-library.md` §6 Non-Goals — "no fixing any
existing problems that don't stop library extraction").

## Symptom

`Terminal.Resize(cols, rows)` throws `System.IndexOutOfRangeException` inside
`ReflowNarrower` when the buffer holds content produced by certain hostile-output
streams. Two distinct sites were observed:

1. `ReflowNarrower.GetNewLineLengths` → `BufferLine.GetWidth(index)` with
   `index = srcCol - 1 == -1` (line ~242 of `ReflowNarrower.cs`, `BufferLine.cs` ~41):

   ```
   System.IndexOutOfRangeException
      at XtermSharp.Net.BufferLine.GetWidth(Int32 index)
      at XtermSharp.Net.ReflowNarrower.GetNewLineLengths(List<BufferLine> wrappedLines, Int32 oldCols, Int32 newCols)
      at XtermSharp.Net.ReflowNarrower.Reflow(Int32 newCols, Int32 newRows, Int32 oldCols, Int32 oldRows)
      at XtermSharp.Net.Buffer.Reflow(Int32 newCols, Int32 newRows)
      at XtermSharp.Net.Buffer.Resize(Int32 newCols, Int32 newRows)
      at XtermSharp.Net.BufferSet.Resize(Int32 newColumns, Int32 newRows)
      at XtermSharp.Net.Terminal.Resize(Int32 cols, Int32 rows)
   ```

2. `ReflowNarrower.Rearrange` → `CircularList<BufferLine>.set_Item` with a negative
   index after the insertion loop overruns the (clamped) line list:

   ```
   System.IndexOutOfRangeException
      at XtermSharp.Net.CircularList`1.set_Item(Int32 index, T value)
      at XtermSharp.Net.ReflowNarrower.Rearrange(List<InsertionSet> toInsert, Int32 countToInsert)
      at XtermSharp.Net.ReflowNarrower.Reflow(...)
   ```

Site 1 crashes on the committed minimal reproducer below; site 2 was observed on the
original 4485-byte blob during delta-debugging (minimization kept whichever variant
still threw), so a fix must cover both.

## Impact

- Library: resize is a normal host action (window drag, `SIGWINCH`); a crash here kills
  the host process. Not reachable through `Feed` alone — the parent's existing fuzz
  target never resized, which is why 0.1.5–0.1.40 campaigns missed it.
- Parent `CsSshClient.net` 0.1.40 ships the same vendored `ReflowNarrower`, so the
  shipped client is affected too (resize to a very narrow grid after a hostile stream).
- Not a security boundary issue: content must first be fed by the remote side, but any
  remote program/shell can emit it.

## Minimal reproducer (83 bytes)

The minimal input is 8-bit CSI (`0x9B`) plus invalid UTF-8 and wide/zero-width cells;
it only crashes when resized to a narrow grid (3 columns was the ddmin-derived value):

```
hex    C86236D2D65224D85DD072E52856BDA5A3B23451D1555C2D633E61E05E8CFC6449A9D13F5A9B9B702E4AA0BC4C989E3EA266CF65C82620AC288E4DE59B5A588EFCD172B535E42D2C9EA5947DC0C1E996B8F70A
escape \xc8b6\xd2\xd6R$\xd8]\xd0r\xe5(V\xbd\xa5\xa3\xb24Q\xd1U\-c>a\xe0^\x8c\xfcdI\xa9\xd1?Z\x9b\x9bp.J\xa0\xbcL\x98\x9e>\xa2f\xcfe\xc8& \xac(\x8eM\xe5\x9bZX\x8e\xfc\xd1r\xb55\xe4-,\x9e\xa5\x94}\xc0\xc1\xe9\x96\xb8\xf7\x0a
```

Reproduction (library `lib/net8.0` or `lib/net10.0`):

```csharp
var data = Convert.FromHexString("<hex above>");
var terminal = new Terminal(new TerminalDelegate(), new TerminalOptions()); // 80x25
terminal.Feed(data, data.Length);
terminal.Resize(3, 84);   // throws: GetWidth(-1) in ReflowNarrower.GetNewLineLengths
```

Resizing the same buffer to 80x25 or 40x25 does not throw — the failure needs
`newCols` narrow enough that `srcCol` underflows while stepping over wide cells.

## How it was found

`tools/XtermSharp.Net.Fuzz` (Task 7) temporarily exercised
`Resize(2 + data[0] % 199, 1 + data[1] % 99)` after each feed. 200 pseudo-random inputs
(seeded `12345`, 0–6000 bytes) produced one hit (`n=4485`), minimized to the 83 bytes
above with a ddmin chunk-removal + byte-zeroing loop. The resize step was removed from
the committed target so the harness matches the parent's coverage; re-add it once these
guards land.

## Fix direction

1. `GetNewLineLengths`: clamp `srcCol` before `GetWidth(srcCol - 1)` (`srcCol > 0`) and
   stop when `srcLine >= wrappedLines.Count`; treat a pending wide cell at a narrow
   boundary as `newCols - 1` only when it fits.
2. `Rearrange`: clamp the insertion loop (`i >= 0` before `Buffer.Lines[i--]`) and drop
   insertions that fall beyond `Math.Min(MaxLength, length + countToInsert)`.
3. Add regressions in `tests/XtermSharp.Net.Tests/Security/`: the 83-byte seed (and the
   original 4485-byte blob while site 2 is unfixed) then `Resize(3, 84)` must not throw;
   port the same guard test to the parent until it consumes the fixed package.

## Related

- Parent equivalent code: `src/CsSshClient.Terminal/XtermEngine/ReflowNarrower.cs`
  (deleted in 0.2.0 Task 14 once the package reference lands).
- 0.1.7 already hardened other vendored bounds bugs (DCH/DECRQCRA/REP/MatchColor) with
  committed crash artifacts; this one would follow the same pattern in 0.2.0+.
