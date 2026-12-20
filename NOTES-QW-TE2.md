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
  - The position is now saved and restored in the pixels of the virtual desktop with the toolkit's windowing
    extensions (`Window.GetBounds()`, `Window.GetOwnerBounds()`, `Window.FitToScreens()`), as the toolkit documents.
    The apps are per-monitor DPI aware, so these pixels mean the same on every monitor. Old saved values in DIPs are
    read as pixels; no migration (nothing has shipped), and the result is always kept on a monitor.
  - `RememberedWindowPosition.Plan` (pure, TombLib.WPF) decides: an owned window ignores a remembered position that is
    not on the monitor of its owner (or covers no monitor) and keeps its start location, so a CenterOwner dialog
    centers over its owner; any other remembered position is moved onto the work area of the monitor it covers most,
    or the nearest one when it covers none, keeping the size (a window larger than the work area starts at its
    top-left corner). Without a known monitor the start location is kept.
  - `MonitorWorkAreas` reads the work areas through `EnumDisplayMonitors`/`GetMonitorInfo`.
- Tests: `RememberedWindowPositionTests` (TombLib.Tests, 8 tests) run on Linux and pass.
- Not verified here: the WPF side (`RestorePosition` in `WindowConfiguration`) needs Windows. A window that calls
  `ConfigureWindow` before it is shown (both MainWindows) now gets its native handle created early through
  `GetBounds()`, as `FitToScreens` does anyway; watch the main window start for a regression.
- Check on Windows to close the issue: two monitors, ideally of different scales (100% and 150%). Open two Tomb
  Editor instances, one per monitor. In the instance on monitor 1, open and move the Object window ('O'), the trigger
  window and the color/settings dialogs, then close them. In the instance on monitor 2, open the same windows: they
  open centered over that instance, not on monitor 1. Move one on monitor 2 and close it; reopen it there: it opens
  where it was closed. Unplug or rearrange a monitor so a remembered position lies off-screen: the window opens on a
  monitor. Run `DialogCenteringTests` in DarkUI.WPF.Tests and the TombEditor dialog tests.

## PR #1308, Undo.cs hunk: flyby camera undo drops the depth of field

- Cause: `ChangeObjectPropertyUndoInstance` in `TombEditor/Undo.cs` stored and restored the flyby camera's sequence,
  number, timer, flags, speed, FOV, roll and rotation, but not `DofDistance`, `DofRange`, `DofStrength` and `DofMode`.
- Fix: the hunk of PR #1308 by Stranger1992 applied as is (credited in the commit). The previous/next navigation of
  that PR was not ported.
- Test: `FlybyCameraUndoTests` (TombEditor.Tests) needs Windows (it builds an `Editor`).
- Check on Windows: open a flyby camera, change its depth of field fields, OK, then undo: the old values return; redo
  applies the new ones.

## Tests run on Linux

- TombEditor.Core.Tests `LevelRendererTests` on Lavapipe with `TOMBEDITOR_VK_VALIDATION=1`: 32 of 32 pass.
- TombLib.Tests `RememberedWindowPositionTests`: 8 of 8 pass; the Architecture and RepositoryHygiene tests pass.
- TombEditor.Tests `NodeCanvasBoundsTests`: 7 of 7 pass.
- Need Windows: `NodeViewModelPlacementTests` and `FlybyCameraUndoTests` (TombEditor.Tests; they fail on Linux in
  `KeyboardLayoutDetector`, user32, like the other `Editor` tests in the baseline).

Full solution build: 0 errors; no new warnings in the touched files.

## Left out

- #882: the "reset node positions" command (see above).
- `TriggerNode.ScreenPosition` silently ignores values outside 0..256, while `NodeEditor_Size` allows up to 1024: with
  a grid larger than 256 a node cannot be moved past 256. Not part of these issues; left unchanged.

## Library candidates (IDEKit)

- `Nickelony.Toolkit.Windowing.Wpf`: a public way to list the screens, for example `WindowExtensions.GetScreens()`
  returning the `IReadOnlyList<ScreenDescriptor>` that the internal `WindowsInterop.GetScreens()` already builds for
  `FitToScreens`. Any app that restores a window and needs to know which monitor a rectangle or an owner is on wants
  it; the suite now has three copies of the same `EnumDisplayMonitors` code (`TombIDE/TombIDE/Hosting/ScreenList.cs`,
  `DarkUI/DarkUI.WPF/AvalonDock/FloatingWindowRescuer.cs`, `TombLib/TombLib.WPF/MonitorWorkAreas.cs`).
- Better still, a remembered-placement call on top of it, for example
  `WindowExtensions.TryRestoreOnOwnerScreen(this Window window, int x, int y)`: keep the remembered position when it
  is on the monitor of the visible owner (fitted to its working area), otherwise leave the window to its start
  location and return `false`. This is general (any multi-instance app with a shared settings file has the problem)
  and would replace `MonitorWorkAreas`, `RememberedWindowPosition` and `RestorePosition` in `WindowConfiguration`.
  `WindowFitPlanner` could take the rule as an option of `WindowFitRequest` (for example `RequireScreenOf`), which
  reshapes its existing API slightly.
