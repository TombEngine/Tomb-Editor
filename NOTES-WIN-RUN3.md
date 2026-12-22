# NOTES: fixes of the third Windows run

The failures of `docs/windows-report-3.md` (run on `365e39355`), by its item numbers. No golden changed.

## Product

- **6.14, the Anim commands window marks the animation changed.** Closing the window put its backup back and announced
  `AnimationChangedMessage`, and its closed callback announced it again; the animation editor marks itself unsaved on
  that message. Taking a preview back now announces `AnimCommandsPreviewedMessage` (the timeline draws again), and
  nothing when the preview changed nothing; the callback is gone (OK and Apply announce the change themselves). Cancel
  of the State changes window had the same fault: it now takes back and announces only what was saved into the
  animation while it was open.
- **6.12, a `JsonException` in the log at each wad open.** `ConversionResultReporter` read the value of every completed
  run as a `ConversionResult` before it looked at the command. It now looks at the command first.
- **3.3.6, the undo of a trigger edit changes the order of the triggers of a sector.** A trigger that is moved leaves
  its sectors and joins the end of their lists again. The undo and the redo now restore the place on every sector
  (`SectorTriggerPlaces`, which the split of a trigger used to do in place).

## Document

- **3.3.7, the walkthrough.** `docs/first-level-walkthrough.md` held the `level.playability` step twice after a merge;
  the first copy ran before Lara and the medipack were placed, so an empty answer was right. The first copy is gone.

## Tests that were wrong

- **3.3.1**: the line that names the executable path starts with "Also executable path" when the compile filled in
  something before it; the test reads it in either case.
- **3.3.2**: a new portal reflects everything, so the tests of the portal window that set a reflection to true changed
  nothing. They set it to false. The window and its undo step were right.
- **3.3.3**: the two answers hold lists, which records compare by reference; they are compared as JSON.
- **3.3.4**: the statue of the fixture has the OCB 2, which no flag names and the edit keeps: 2 + 4 + 1024.
- **3.3.5**: `textures.get-tile-maps` has a run in the table. It was the only id of the list without one.
- **3.3.8**: the test showed the tool windows without an owner, so the dialog service made the windows of the second
  editor belong to a window of the first, and Windows closes owned windows with their owner. The program always passes
  the editor's window as the owner. Each editor of the test has an owner window now.
- **3.3.9**: the mesh list search is bound to `Tree.SearchCommand` since the mesh editor was split into parts.
- **3.3.10**: at a fractional display scale the layout rounds the separator to device pixels; the test allows less than
  one device pixel then, and nothing at 100 percent.
- **3.3.11**: the test read the Hide item once, before its template was applied again; it now waits for the drawn icon.

## Checked on Linux

New tests that run on Linux: `ConversionResultReporterTests`, `AnimationToolWindowDiscardTests` (WadTool.Tests) and
`SectorTriggerPlacesTests` (TombEditor.Tests). The tests of the list above need Windows; see `docs/windows-checks.md`.
