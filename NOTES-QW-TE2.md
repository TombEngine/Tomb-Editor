# NOTES: QW-TE2, Tomb Editor quick-win bug fixes

Four fixes, one commit each: #1272, #882, #932 and the flyby undo fix from PR #1308. No agent commands were added or
changed, and no agent-bridge file was touched.

## #1272: double-sided faces drawn double-sided in Geometry mode

- Cause: `TombEditor.Core/Rendering/LevelRenderer.cs` adds a reversed copy of every triangle whose texture is
  double-sided, in both the count pass (`BuildRoomMesh`) and the vertex fill (`FillRoomVertices`), whatever the draw
  kind. Double-sided is a texture attribute, so the untextured geometry view (Geometry mode, and Object placement
  without brush textures) showed the back of those faces.
- Fix: one helper, `DrawsBackFace(texture, textured)`, used by both passes, so they stay consistent: only the
  textured and lighting draw kinds draw the back face. Picking is unchanged (it never used the flag).
- Test: `LevelRendererTests.OnlyDoubleSidedRoomFacesAreVisibleFromBelowAfterPainting_AndNeverInTheGeometryView`
  (TombEditor.Core.Tests). The old test pinned the bug (it expected the selection color from below in Geometry mode);
  it now expects the background in the geometry view, for a normal and an additive double-sided face. Ran on Linux on
  Lavapipe with validation: all 32 `LevelRendererTests` pass, and the changed test fails without the fix (it saw the
  green selection color from below).
- Check on Windows to close the issue: paint a floor, a wall and a ceiling with a double-sided texture, switch to
  Geometry mode and look at them from behind (under the floor, behind the wall): they are not drawn. In Face edit and
  Lighting mode they still show from both sides.

## #882: node editor nodes out of reach

- Cause: the issue asks for a "reset positions" button, but the real problem is that a node cannot be reached. The
  WPF canvas is exactly `GridSize * GridStep` pixels and the scroll viewer cannot go past it. `TriggerNode` keeps
  positions in 0..256 grid cells, and the drag clamp in `NodeViewModel` only kept the node's top-left corner in
  0..GridSize. A node stored at the right edge (X near 256) or the bottom edge (Y near 0, Y grows upwards), stored for
  a larger grid size than the configured one (`NodeEditor_Size` is 1..1024), or dragged to the corner while zoomed out
  so the mouse leaves the canvas, lay wholly outside the canvas.
- Fix: `TombEditor/Features/Dialogs/EventSetEditor/NodeCanvasBounds.cs` (pure, no WPF) clamps a node's top-left grid
  position so the node's whole width and height lie on the canvas. `NodeViewModel` shows the stored position clamped
  (`CanvasLeft`, `CanvasTop`, the link grips and hit tests follow), and writes a clamped position only when the node is
  moved. Opening an event therefore does not change the model, so the OK close pushes no undo step and does not mark
  the level changed. A node is re-clamped when its measured height changes.
- A new node (dropped, placed from the context menu or placed below the selected node) is stored clamped with the
  same rule, using its width and the estimated height of a fresh node, so its stored and shown positions agree
  (`NodeEditorViewModel.ToGridPosition`). Before, only its top-left corner was kept on the canvas.
- The optional "reset positions" command was not added: with the clamp every node is reachable, and a reset needs a
  layout rule, which is not trivial.
- Tests: `NodeCanvasBoundsTests` (TombEditor.Tests, 7 tests) run on Linux and pass. `NodeViewModelPlacementTests`
  (2 tests: an off-canvas node is shown on the canvas and the stored position is unchanged; a drag past the corner
  stops with the whole node on the canvas) need Windows (they build an `Editor`).
- Check on Windows to close the issue: open a level whose event has a node saved at the edge (or set
  `NodeEditor_Size` lower than where a node sits, for example 64), open the event in the event set editor: the node is
  drawn at the canvas edge and can be dragged. Close with OK without touching anything: no undo step appears and the
  level is not marked changed. Zoom out and drag a node past the bottom-right corner: it stops with its whole body on
  the canvas.

## #932: dialogs open on the wrong monitor or off-screen with two instances

- Cause (in `TombLib/TombLib.WPF/WindowConfiguration.cs`): every instance shares one configuration, and a remembered
  position (`Window_<key>_Position`) replaced the owner-centered start location, so a dialog opened where any
  instance last closed it. The position was saved as WPF `Left`/`Top`, in device-independent units that mean another
  place on a monitor of another scale (the reporter had 100% and 150%), and it was only clamped to the whole virtual
  screen in the units of the system DPI, so the Object (OCB) window could open off every monitor.
- Fix:
  - The position is saved and restored in the pixels of the virtual desktop with the toolkit's windowing extensions
    (`Window.GetBounds()`, `Window.GetOwnerBounds()`, `Window.FitToScreens()`). The apps are per-monitor DPI aware,
    so these pixels mean the same on every monitor. Old saved values are read as the new kind; no migration
    (nothing has shipped), and the result is always kept on a monitor.
  - An owned window keeps its position relative to the frame of its owner (`RememberedWindowPosition`, pure,
    TombLib.WPF): `Remember` stores the offset of the window from the owner's top-left corner, `Restore` adds it to
    the owner's frame. Each instance therefore opens a dialog beside its own main window, and a dialog that a user
    keeps on the monitor next to the main window opens there again. A window without an owner (the main windows)
    keeps its position on the desktop. Fitting to the monitors (the monitor the window covers most, else the one
    under its corner, else the primary; moved onto the work area) is left to the toolkit's `FitToScreens`, so the
    suite has no second fitting algorithm and no monitor enumeration of its own.
  - A window whose owner is minimized has no frame to measure from: its position is neither saved nor restored then.
    An owned window closed at exactly the offset (-1,-1) from its owner reads as "never moved" and opens at its start
    location.
  - A window configured before it is shown (both main windows, which call `ConfigureWindow` in their constructor)
    no longer gets its native handle created early: the position, and the maximized state after it, are applied in
    a one-shot `SourceInitialized` handler, which still runs before the window appears. Windows configured once
    shown (dialogs configured on `Loaded`, the dialog service) are moved at once, as before.
- Behavior change from the first version of this fix: it ignored a remembered position that was not on the owner's
  monitor, which broke a dialog kept on purpose on the other monitor (it re-centered over the owner every time). The
  owner-relative position keeps both cases working. A dialog now also follows its owner when the main window was
  moved between sessions, instead of opening at a fixed place on the desktop.
- Tests: `RememberedWindowPositionTests` (TombLib.Tests, 3 tests, run on Linux and pass): a dialog closed by an
  instance on one monitor opens beside the owner of an instance on the other monitor; a dialog kept on the monitor
  next to its owner opens there again; a window without an owner opens where it was closed. They run the result
  through the toolkit's `WindowFitPlanner`, as `FitToScreens` does.
- Not verified here: the WPF side (`WindowConfiguration`) needs Windows.
- Check on Windows to close the issue: two monitors, ideally of different scales (100% and 150%).
  - Two instances: open two Tomb Editor instances, one per monitor. In the instance on monitor 1, open and move the
    Object window ('O'), the trigger window and the color/settings dialogs, then close them. In the instance on
    monitor 2, open the same windows: they open beside that instance's main window, at the same offset, not on
    monitor 1.
  - One instance: move a dialog (Find textures, Search, Trigger, Object) to the monitor without the main window and
    close it; reopen it: it opens there again. Move the main window to the other monitor and reopen it: it opens at
    the same offset from the main window, kept on a monitor.
  - Start-up: close Tomb Editor and WadTool with their main window moved (and once maximized) on the second monitor
    and start them again: the main window opens there (maximized on that monitor), and the 3D viewports and docked
    panels come up as before.
  - Unplug or rearrange a monitor so a remembered position lies off-screen: the window opens on a monitor.
  - Run `DialogCenteringTests` in DarkUI.WPF.Tests and the TombEditor dialog tests.

## PR #1308, Undo.cs hunk: flyby camera undo drops the depth of field

- Cause: `ChangeObjectPropertyUndoInstance` in `TombEditor/Undo.cs` stored and restored the flyby camera's sequence,
  number, timer, flags, speed, FOV, roll and rotation, but not `DofDistance`, `DofRange`, `DofStrength` and `DofMode`.
- Fix: the hunk of PR #1308 by Stranger1992 applied as is (credited in the commit). The previous/next navigation of
  that PR was not ported.
- `Undo.cs` now has `#nullable enable` (the TombEditor project disables nullable). It revealed few warnings: the
  room of an undo instance and the parent room of an adjoining-room undo are nullable (`EditorUndoRedoBatch` and
  `MoveRoomsUndoInstance` pass `null`), and the validity check of an object add/remove undo treats a missing room
  as "cannot undo" instead of dereferencing it.
- Test: `FlybyCameraUndoTests` (TombEditor.Tests) needs Windows (it builds an `Editor`).
- Check on Windows: open a flyby camera, change its depth of field fields, OK, then undo: the old values return; redo
  applies the new ones.

## Tests run on Linux

- TombEditor.Core.Tests `LevelRendererTests` on Lavapipe with `TOMBEDITOR_VK_VALIDATION=1`: 32 of 32 pass.
- TombLib.Tests `RememberedWindowPositionTests`: 3 of 3 pass; the Architecture and RepositoryHygiene tests pass.
- TombEditor.Tests `NodeCanvasBoundsTests`: 7 of 7 pass.
- Need Windows: `NodeViewModelPlacementTests` and `FlybyCameraUndoTests` (TombEditor.Tests; they fail on Linux in
  `KeyboardLayoutDetector`, user32, like the other `Editor` tests in the baseline).

Full solution build: 0 errors; no new warnings in the touched files.

## Left out

- #882: the "reset node positions" command (see above).
- `TriggerNode.ScreenPosition` silently ignores values outside 0..256, while `NodeEditor_Size` allows up to 1024: with
  a grid larger than 256 a node cannot be moved past 256. Not part of these issues; left unchanged.

## Library candidates (IDEKit)

None. The first version of the #932 fix proposed a public screen list and a restore-on-owner's-screen call for
`Nickelony.Toolkit.Windowing.Wpf`; the owner-relative position needs neither. It uses only the public
`GetBounds`, `GetOwnerBounds`, `GetVisibleOwner`, `FitToScreens` and `WindowFitPlanner`, and the conversion to and
from an offset is two lines that do not justify library API.
