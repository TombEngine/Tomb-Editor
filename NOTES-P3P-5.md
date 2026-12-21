# P3P-5: editing the diagonal halves (UX)

Item: docs/diagonal-halves.md section 10 phase 5 (arrow and half routing of section 8, Y/H/U/J, the Detach and Join
commands, 3D and 2D indicators, drag) with the owner decisions of 2026-12-21 (richer arrows on a selected half).
Branch `agents/P3P-5`, cut from `e566aae4a`.

## What was built

### Routing: the key picks the half, the arrow picks its corners (TombEditor.Core/SectorEditing/SectorArrowEdit.cs)

- `SectorArrowEdit.MovedCorners(arrow, split, half)`: the corners of the arrow that the half has. A split half has
  three corners (`SplitHalves.Corners`: its own corner and the two diagonal corners); a surface with no split has only
  the main half (Q/A/W/S move the arrow's corners as before, Y/H/U/J nothing).
- `SectorArrowEdit.Apply(room, x, z, arrow, vertical, increment, half, autoSwitchDiagonals)` (the half is now an
  argument instead of a flag):
  - whole face of an undetached split, and of a plain surface: the legacy `RaiseSectorStepWise`, unchanged (the drag
    tool still turns a step round there);
  - whole face of a detached half: the half moves whole, keeping its shape, until it meets the other half at a
    diagonal corner (no auto switch);
  - edge, corner and diagonal arrows: only the moved corners of the key's half; a step half that is not detached
    detaches first (both diagonal copies take the apex); the edit runs on a copy, so a step edit that moves nothing
    leaves the step joined; at a diagonal corner a half moves at most to the other half (a floor's step half stays at or
    below its main half, a ceiling's at or above) and never further toward it; the main half of an undetached diagonal
    wall is not limited, as before;
  - extra floor/ceiling splits (E/D, R/F) keep their old rule (no halves).
- `SectorArrowEdit.NamesAnyCorner(room, region, arrow, vertical, otherDiagonalHalf)`: the core of `geometry.raise`
  (`SectorServices.Raise`, after the halves are applied, without smooth) refuses a raise whose edge, corner or diagonal
  arrow names no corner of the moving half on any sector (`CommandRefusedException`, Info: "The arrow names only corners
  of the step halves ...", or "no corner of a step half ..."). The keys show it as a toast through `ReportOn`, an agent
  run ends as unavailable with the same words, and neither records an undo step. The whole face always takes part, so
  whole-face Y/H/U/J on a sector with no split still record an empty undo step without a message, as before
  (`RaiseYH1Click`); covering them too would change that golden and is the owner's call.
- `SectorArrowEdit.ForWholeSectors(arrow)`: smoothing (Alt), the shape tools and the height map read a diagonal arrow
  as the whole face (three one-line calls in EditorActions).
- `EditorActions.EditSectorGeometry` only routes: it passes `SurfaceHalf.Step` or `Main` from the part of the sector
  and the key (or the grabbed triangle for the drag). `geometry.raise` and `RaiseArguments` take every arrow with or
  without halves (the halves no longer require `entireFace`).

### New arrows and the arrows of a selected half

- `ArrowType.DiagonalNWSE` (corners xnZp and xpZn) and `ArrowType.DiagonalNESW` (xpZp and xnZn), appended at the end
  of the enum (TombLib/TombLib.Rendering/Rendering/ArrowType.cs). Whole sectors draw them with the existing
  `arrow_nw_se` / `arrow_sw_ne` tiles (`SectorTextureDefault.GetSelectionTexture`); walls show the corner arrow of the
  diagonal corner on that side.
- `SelectionArrowCycle.Next(current, clickedPart, corners)` (TombEditor.Core/Selection): a click inside a selected half
  steps through its two cardinal edges and then its diagonal, Ctrl+click through its three corners, each ending with the
  whole face; a whole sector keeps N, E, S, W and NW, NE, SE, SW exactly. Panel3DMouseUp only calls it.
- `SplitArrowPictures.Get(arrow, split, half)`: each half's tile shows what its key moves there (cross: nothing; no
  picture: the whole half; a corner arrow; a side arrow; for its diagonal edge the arrow from its own corner across the
  diagonal). Walls use the same rule as steps (the wall flag was dropped; the tile table keeps its wall tiles for the
  shader). `SelectionMask` keeps a selected half as the half with any arrow (it was widened for edge/corner arrows).
- Contact sheet: `/tmp/claude-0/s/848191500258/scratchpad/p3p5-arrows.png` (Lavapipe, from
  `SplitArrowRenderingTests` with `TOMBEDITOR_RENDER_DIR`): every arrow, the four splits as steps (top) and diagonal
  walls (bottom) with plain sectors between them, floor and ceiling, triangle and corner-square fit. **It awaits the
  owner's look.**

### Detach and Join commands (one undo step each)

- Pure logic: `DiagonalHalves.Detach(sector, surface, stepCorner)` and `DiagonalHalves.Join(sector, surface)`
  (TombLib/TombLib.Data/LevelData/SectorEditing/DiagonalHalves.cs, tested in TombLib.Data.Tests).
  - A split surface keeps its split; its step half takes the apex at both diagonal corners (`SetStepDiagonal`).
  - A surface with no split is cut along the diagonal it is drawn with; the step half is the triangle at `stepCorner`
    (only the two corners off that diagonal name one), else the lower triangle of a floor and the higher of a ceiling
    (the first on a tie). The diagonal heights are copied, so every triangle stays where it was; the two triangle
    textures are swapped where the split draws its faces the other way round (splits XnZp/XpZn), so every texture stays
    on its triangle. A flat plain surface (drawn as one quad) keeps its shape; its triangles then show the textures of
    `Floor`/`Floor_Triangle2` as any quad that becomes two triangles does.
  - Not detached: border walls, walls, a surface already detached, a plain surface with a portal on it.
    `DiagonalHalves.CanDetach` says so from the sector itself (its portals included) and `Detach` uses it.
  - Join: the step half becomes the flat step at its apex again (`CanJoin`: the step half is detached).
- Agent commands `geometry.detach-halves` (`DetachHalvesArguments`: room, area, surface, stepCorner, cells) and
  `geometry.join-halves` (`JoinHalvesArguments`: room, area, surface, cells) in `GeometryCommandContributor`, localized
  (`Geometry.DetachHalves`, `Geometry.JoinHalves` and their descriptions in TombEditor.json), on the agent allow-list.
  The answer is `SectorEditResult` with `halves` = the step half of each sector that changed. The core picks the sectors
  with `CanDetach` / `CanJoin` on the real sectors and is refused (`CommandRefusedException`, Info) when none is left,
  so no empty undo step; it then answers only the sectors whose edit returned true.
- Legacy commands (menu Transform, the 3D selection context menu, key-bindable, no default key, dimmed without a
  sector selection): `DetachFloorHalves`, `DetachCeilingHalves`, `JoinFloorHalves`, `JoinCeilingHalves`. With a corner
  arrow selected, Detach takes that corner as the step corner of plain sectors.
- Setting, rotating into or removing a split (`SetDiagonalFloorSplit`, `SetDiagonalCeilingSplit`, `SetDiagonalWall`,
  `SetWall`, `SetSurfaceWithoutUpdate`) now joins the step half first, so no stale detached heights come back with a
  later split.

### Indicators

- 3D: `HalfMarkers.Of(room, region, arrow)` (TombEditor.Core/SectorEditing, pure) lists the points that Q/A (W/S) and
  Y/H (U/J) would move on the split sectors of the selection for every arrow but the whole face (a selected half: the
  points of its surface; the solid half of a diagonal wall: none). `EditorGeometryRenderer` (new Vulkan renderer) draws
  them in the geometry mode as small wire boxes, cyan (raise keys, larger) and blue (other half keys, smaller), inset
  toward the sector middle, plus a blue outline of each step half at its own heights.
- 2D: `Panel2DGrid` tints the detached floor step halves and outlines the detached ceiling step halves
  (`HalfMarkers.DetachedStepCorners`).

## Decided behaviour changes (each on purpose)

- Edge and corner arrows on split floors and ceilings: they move per half now (Q/A the main half's corners, Y/H the
  step half's). Before, edges did nothing on a split surface and corners moved only the main corner with height
  early-outs, and the drag tool turned a step round for a corner arrow. The drag turn remains for the whole face only.
- A corner arrow at the open corner (apex) of a diagonal wall no longer moves its floor with Q/A; Y/H do (the open
  half is the step half). Q/A with an edge or corner arrow move the wall's own corners.
- Y/H/U/J with an edge, corner or diagonal arrow on a sector with no split do nothing and show the hint (they acted
  like Q/A); the whole-face Y/H on plain sectors was already a no-op (with an empty undo step and no message) and stays
  one (owner decision 1).
- A selected half keeps its half with edge and corner arrows (it was drawn and edited as the whole sector).
- `geometry.raise`: arrows `diagonalNWSE` and `diagonalNESW`; `halves` with any arrow; descriptions of `arrow`,
  `oppositeDiagonal`, `halves` and of the answer's `halves` updated; a raise whose arrow names no corner of the moving
  half is refused (see `NamesAnyCorner` above; the sentence is in the command description). The halves of a raise
  answer stay as given.
- Whole-face edits of undetached halves are unchanged, so the characterization goldens of the raise keys, the drag and
  the smart raise stay as they were (none was edited).

## Not verified (Linux only)

- No WPF code ran: the menu items, the context menu, the click cycle in Panel3D, the 2D tint, the toasts and the
  `TombEditor.Tests` WPF suites (Characterization, Composition, KeyBindings) are Windows checks.
- The markers were only seen in the Lavapipe renders of the arrow test (they are small there); their colours were
  picked so the arrow test's white-picture detector does not see them.
- Detach of a plain sector with a portal on its surface is refused, as the split of a portal sector is; whether the
  compilers (parallel lane) treat a detached flat half well in classic floordata is not checked here.

## Review fixes

- `geometry.detach-halves` decided which sectors change by trying the edit on `Sector.Clone()`, which does not copy
  `FloorPortal`/`CeilingPortal`. On an area holding a plain surface under a portal the trial said "changes", the real
  `Detach` returned false, and `GetApex()` of `DiagonalSplit.None` threw after an undo step was pushed and other sectors
  were detached. Fixed with `DiagonalHalves.CanDetach` / `CanJoin` read on the real sector (see above). Tested by
  `DiagonalHalvesTests.APlainSurfaceUnderAPortalIsNotDetached_AndCanDetachSaysSoFromTheSectorItself` (Linux) and
  `SectorGroupTests.DetachingHalvesSkipsTheSurfacesWithNoSplitUnderAPortal_AndRefusesAnAreaWithNothingToDetach`
  (Windows).
- The nothing-to-move check moved from the raise wrapper into the core (above), so an agent cannot record an empty undo
  step with `halves` and an arrow either. Tested by
  `SectorGroupTests.ARaiseByAnArrowThatNamesNoCornerOfTheMovingHalfIsRefused_WithNoStep` (Windows).
- `SectorGroupTable` lists `geometry.detach-halves` and `geometry.join-halves`; the Geometry count is 70; the cores
  include `geometry.detach-halves`, and the pairs `DetachFloorHalves` / `DetachCeilingHalves` compare the legacy
  commands with it. `SectorGroupTests.JoiningDetachedHalvesMakesEveryStepHalfFlatAgain_InOneUndoStepAndNamingTheSameHalves`
  covers the join itself, which the planned join goldens cannot (the fixture has no detached halves, so they only
  record the refusal toast).
- docs/diagonal-halves.md section 7 now says how Detach picks the step half as section 8 and the code do.

## Tests run

- Linux: `TombLib.Data.Tests` (85/85, including the new portal case and the `CanDetach` / `CanJoin` asserts) and the
  `SectorEditing` tests of `TombEditor.Core.Tests` (21/21).
  `TombEditor.Core.Tests` and `TombLib.Tests` were run by the first pass with no failure outside the baseline; this pass
  changed no code they cover.
- Windows only: everything in `TombEditor.Tests`, including the new and changed `SectorGroupTests`.

## Check on Windows

- Regenerate and review with `TE_UPDATE_GOLDENS=1` on a QWERTY machine: the new characterization goldens
  `Commands/DetachFloorHalves.txt`, `Commands/DetachCeilingHalves.txt`, `Commands/JoinFloorHalves.txt`,
  `Commands/JoinCeilingHalves.txt` (missing until then). Hand-edited on Linux and to confirm: `CommandCatalog.txt`
  (346 commands, the Transform menu entries, the context menu scan), the hotkey fixtures `default.*.expected.txt`, the
  KeyBindings `defaults.*.txt`, `Composition/Goldens/AgentCommands.txt` (written from the real catalog by a temporary
  switch in Tools/AgentReference, not committed; only the expected entries changed).
- Run `Characterization/*`, `KeyBindings/*`, `HotkeyMigrationTests`, `TombEditorAgentRulesTests`,
  `TombEditorAgentReferenceTests`, `SectorGroupTests` (the three new tests, the new table rows, cores and pairs, and the
  count of 70), `FirstLevelWalkthroughTests`, `UndoRoundTripTests`. No other golden should change. No shader changed.
- The sentence on the refused raise in the `geometry.raise` description was added by hand to `TombEditor.json` and
  `docs/agents/tombeditor-commands.md`; regenerate the reference with Tools/AgentReference and check that it matches.
- By hand, on the four splits of a floor and of a ceiling and on a diagonal wall:
  - a click inside a selected half steps through its two edges and its diagonal, Ctrl+click through its three corners;
    a whole sector keeps the four edges and four corners; the tiles match the contact sheet;
  - with an edge, corner or diagonal arrow, Q/A (W/S) move the main half's corners and Y/H (U/J) the step half's; the
    step half detaches on its first per-corner edit; the halves never cross; the cyan and blue boxes mark the points
    that move and a blue outline shows each step half;
  - a corner arrow at the corner of the other half shows the hint and changes nothing, with no undo step; Y/H/U/J on a
    plain sector do nothing (with an edge, corner or diagonal arrow they show the hint);
  - Transform menu and the 3D context menu: Detach / Join diagonal floor (ceiling) halves; detach keeps the look
    exactly (textures included) on a sloped plain sector and on a split sector; with a corner arrow the step half of a
    plain sector is the triangle at that corner; join flattens the step half at its apex; one Ctrl+Z each;
  - the 2D map tints detached floor step halves and outlines detached ceiling step halves;
  - setting, rotating or removing a split never leaves an old detached step half behind;
  - the Drag tool on a selected half with an edge or corner arrow moves that half's corners.

## Left out

- Y/H/U/J detaching a plain sector by themselves (owner decision 1: no).
- Per-vertex dragging with ghost-block style handles (section 8 item 6; not designed).
- Markers are not pickable; they only show what the keys move.
- The new arrows have no tiles of their own: the diagonal arrows reuse `arrow_nw_se` / `arrow_sw_ne` and the corner
  arrows.
- `sectors.get` does not show a detached step half's own heights (`SurfaceHeights` has no `StepHalf` yet; section 7
  puts it in phase 6). Until then an agent that detaches and tilts a step half reads back only the answer's `halves`,
  not the heights it made.

## Library candidates (IDEKit)

- None.
