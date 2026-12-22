# Implementation questions / choices - 0.2.16

Source: user request (2026-12-22) + XtermSharp.Net 0.2.19 NuGet publish confirmation.

## Q1 - Missing/unresolvable font validation scope

- Context: User requested "don't allow connection when you cannot load predefined font" and `(!)` for legacy fonts that cannot be found on system.
- Options:
  - [x] A. Block **Connect** when selected font is missing/unresolvable; show validation error + `(!)` status. (Save may also be blocked by same validation path if it uses shared form validation; prefer consistent invalid-state handling.)
  - [ ] B. Block **Connect and Save** explicitly.
  - [ ] C. Block Connect only but allow Save.
- Recommendation: A/B are safe; avoid persisting unusable profile silently. Need not over-design.
- Comment/Reason: User explicitly stated "don't allow connection..."; implemented as Connect-blocking validation at minimum. (Confirm if Save must also be blocked.)

## Q2 - Universal font metadata source

- Context: XtermSharp.Net 0.2.17+ provides `LibraryInfo.Get()/ToJson()` and `Fonts` metadata on `XtermSharp.Net.Fonts.Universal.LibraryInfo`.
- Options:
  - [x] A. Use XtermSharp.Net 0.2.19 `LibraryInfo` / Fonts metadata API directly.
  - [ ] B. Hardcode metadata in CsSshClient.net.
- Recommendation: A.
- Comment/Reason: 0.2.19 is published; API exists; avoids drift.

## Q3 - About popup detail presentation

- Context: User requested top generic info and bottom links to display details of every component used.
- Options:
  - [x] A. Top summary + bottom component list; selecting a component shows details panel (and keep external link buttons where relevant).
  - [ ] B. Single long scrollable list.
  - [ ] C. Separate modal per component only.
- Recommendation: A (simple, readable).
- Comment/Reason: Matches request ("links to display details of every component used") while keeping top generic info visible.
