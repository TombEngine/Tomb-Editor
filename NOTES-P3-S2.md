# P3-S2: selection mask, the foundation (SectorRegion, Region on SectorSelection, cells for agents)

Item: docs/selection-mask.md section 7 item 1 (sections 2, 3.1, 3.2, 3.4). Branch `agents/P3-S2`, cut from `8d05dcd5e`.
No command was added; no new command ids. The sector commands below gained an optional `cells` argument and answer field.

## What was built

- `TombLib/TombLib/LevelData/SectorRegion.cs` (new file, nothing else in TombLib touched): an immutable
  `readonly struct`, equality by content. Storage is `Bounds` plus `ulong[]? _bits` (one bit per sector of the bounds,
  `null` = the whole rectangle), with a cached count and hash for masks. One form only: tight bounds, and a full shape
  is stored as a rectangle, so `IsWholeRectangle` is true exactly when the sectors form a rectangle. Members: `Empty`,
  the implicit conversion from `RectangleInt2` (no conversion back), `Bounds`, `IsWholeRectangle`, `IsEmpty`, `Count`,
  `Contains`, `TryGetRectangle`, `SectorsWidened()` (row by row), `ToRectangles()` (disjoint rectangles, runs of equal
  rows merged, ordered by Z then X), `FromRectangles`, `With`, `Without`, `Union`, `Except`, `Intersect`, `Translate`.
  There are no halves: the struct has room for a sparse half table next to the bits (design 2.2, Whole or Half only),
  and `SectorPart`, `PartAt`, `Cells` and `Resolve(room)` come with it.
- `TombEditor.Core/EditorState.cs`, `SectorSelection`: `Area` (get and set) is removed. New `Region` (get/set) and
  get-only `Bounds`. A plain selection is the rectangle between `Start` and `End`, as before; setting `Region` to a
  shape keeps the shape and puts `Start`/`End` on the corners of its bounds; setting `Start` or `End` afterwards makes
  the selection the rectangle between the corners again (documented on the members). Equality and hash include the
  region content, so a changed shape in the same bounds is announced by the selection service. `ClampToRoom` clamps
  the corners as before and, for a shape, keeps the sectors of the shape inside the clamped bounds (`null` when none).
- Every `.Area` site of section 1 is re-pointed (the compiler found them all):
  - Per-sector `EditorActions` take `SectorRegion` and skip sectors outside it: `EditSectorGeometry` (non-smooth
    loop), `FlipFloorSplit`, `FlipCeilingSplit`, `SetDiagonalFloorSplit`, `SetDiagonalCeilingSplit`, `SetDiagonalWall`,
    `RotateSectors`, `SetWall`, `SetFloor`, `SetCeiling`, `SetSurfaceWithoutUpdate`, `ToggleSectorFlag` (the "at once"
    prevalence counts `region.Count`), `ToggleForceFloorSolid`, `SharpRandom`, `AverageSectors`, `GridWalls`,
    `GridWallsSquares`, `FlattenRoomArea`, `RealignToStepHeight`, `ConvertAreaToQuads` (one call of the TombLib
    converter per rectangle of the region), `SmoothArea`, `TexturizeAll`, `AddGhostBlocks` / `IObjectServices.AddGhostBlocks`.
    Undo pushes and `SmartBuildGeometry` keep using the bounds (a superset).
  - Shape tools compute over the bounds and write only to the sectors of the region: `ShapeGroup`, `ApplyHeightmap`
    (through a private `ModifyCornerHeight`, which calls `Room.ModifyHeightThroughPortal` with the rectangle for a
    whole rectangle and once per selected sector around the corner otherwise; `Room.cs` is not touched),
    `SmoothRandom` (one noise field over the bounds). `TexturizeGroup` keeps the UVs over the bounds and filters by
    `workArea.Region`.
  - A smooth `EditSectorGeometry` needs a whole rectangle (it throws `ArgumentException` otherwise); the agent core
    refuses first.
  - Rectangle-only operations refuse a non-rectangle through the new `TombEditor/Commands/RectangularRegion.cs`
    (`Require` throws `CommandRefusedException`, `TryRequire` shows the same text as a toast): copy sectors, add trigger
    (both commands and the trigger paste), add portal (wrapper), split room, create adjoining room (wrapper and
    `CreateAdjoiningRoomOrRefuse`, so the portal digger too), split sector object, smooth raise. Text:
    "<operation> needs a rectangle of sectors, not a selection of another shape."
  - Box volume, crop room and the context menu crop act on `Bounds`. The crop cleanup intersects and translates the
    region; when nothing of the selection is left in the cropped room the selection becomes `None` (before, an
    inverted rectangle was stored and read back as a garbage rectangle).
  - Paste anchors at `Bounds.Start` and clips by `Region.Contains`. `SectorsClipboardData` now takes the room and the
    rectangle instead of reading the editor.
  - Membership readers use `Region.Contains`: `SelectObjectsInArea`, `ToolHandler.Process`, the 3D mouse handlers
    (click inside, flip/rotate zone, context menu choice), the object brush constraint (`SectorRegion?` in
    `ObjectBrush/Helper.cs` and `Actions.cs`; fill computes over the bounds), the trigger list.
  - Rendering (3D `selectionArea`/`highlightArea`, the 2D grid outline, `LevelLookRenderer`) and the status bar
    heights/coordinates read `Bounds`. The status bar size adds "(N sectors)" only for a non-rectangle, so the text for
    rectangles is unchanged.
  - Select All, navigation, room services, building, blueprints, texturing services, context menus set `Region`.
  - Move Lara goes to `Start` when it is selected, else to the first sector of the region.
- Agents (`TombEditor/Commands`): `SectorRect.MaxCells` (256), `SectorRect.CellsOf(region)` and
  `SectorRect.ToRegion(area, cells, slot, room)`. Optional `Cells` (`IReadOnlyList<SectorRect>?`, described for the
  model) on `RaiseArguments`, `RandomizeArguments`, `SurfaceStepArguments`, `FlipSplitArguments`,
  `GridWallsArguments`, `FlattenArguments`, `ResetGeometryArguments`, `SetSectorKindArguments`,
  `SetSectorFlagArguments`, `SetDiagonalArguments`, `SectorAreaArguments`; the area must be the bounds of the cells
  (invalid arguments otherwise; cells without an area, an empty list, more than 256 rectangles, or a rectangle outside
  the room are invalid too). `SectorEditResult` answers `Cells` (the cells as they were given, so the answer is never
  longer than the arguments; null when they make a whole rectangle) and its `Area` is the bounds. `Room`, `Area` and
  `Cells` of the answer are all described for the model. Commands whose schema changed: `geometry.raise`, `geometry.randomize`,
  `geometry.realign`, `geometry.convert-to-quads`, `geometry.smooth`, `geometry.average`, `geometry.flip-split`,
  `geometry.grid-walls`, `geometry.flatten`, `geometry.reset`, `sectors.set-kind`, `sectors.set-flag`,
  `sectors.set-diagonal`, `sectors.toggle-force-floor-solid` (arguments and answer) and `geometry.add-portal`
  (answer only: it shares `SectorEditResult`). The legacy wrappers fill `Cells` from the selection region (null for a
  rectangle, so keyboard and menu arguments are unchanged for rectangles).
- `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt`: produced, not typed. I added a temporary
  `--golden <path>` switch to `Tools/AgentReference/Program.cs` (reverted, not committed) that writes the golden format
  of `TombEditorAgentRulesTests` from the same catalog, checked that every other line matched the committed golden
  byte for byte, and copied the 29 changed lines (14 argument schemas, 15 answer schemas). The review fixes changed
  the 15 answer schemas again, produced the same way. `docs/agents/tombeditor-commands.md`
  regenerated with `dotnet run --project Tools/AgentReference -p:Platform=x64`.
- Nullable: `#nullable enable` added to the touched legacy files `Panel3DMouseMove.cs`, `ObjectBrush/Actions.cs`,
  `ObjectBrush/Helper.cs`, `SectorsClipboardData.cs`. The older inner `#nullable enable` / `#nullable restore` pairs
  of the two brush files are removed, so the directive covers each whole file (`restore` had switched the analysis off
  again for the rest of the file). The warnings it showed are fixed (in the brush helper: `chosenItems`,
  `processedObjects` and the object of `GetItemBoundingBox` are nullable parameters) (`_gizmo?.`, a nullable picking
  local, `CreateObjectInstance` returns nullable and the brush throws `ArgumentException` for an object it cannot place
  where it threw a `NullReferenceException`, `[NotNullWhen(true)]` on `TryPlaceObject`, a null texture file name is
  written as an empty string instead of throwing, the dead null check in `GetSectors` removed). The solution builds
  with 0 errors and the same set of warnings (file and code) as the base commit.
- `docs/selection-mask.md`: status line.
- `SectorRegion.ToRectangles` keeps the open run in an `int?`, so a region at negative coordinates (after `Translate`)
  splits into rectangles without losing sectors. `default(SectorRegion)` is the single sector at (0, 0), not `Empty`
  (documented). Setting `SectorSelection.Region` to an empty region gives the corners of `SectorSelection.None`.
- The Alt drag of the Drag tool smooths only a rectangle; a shape is dragged without smoothing instead of reaching the
  `ArgumentException` of `EditSectorGeometry` (no gesture makes a shape yet).
- The description of `geometry.smooth` (English texts, `TombEditor.json`) and the remarks of `ISectorServices` say that
  smoothing moves the corners shared with the sectors around, so with cells the sectors between the cells can change.

## Tests

Run on Linux (after the full build):

- `TombLib.Tests`: new `LevelData/SectorRegionTests.cs` (10 tests: rectangle round trip, checkerboard Count/Contains/order,
  bounds shrink, filling holes gives the rectangle, equality and hash by content, `ToRectangles` disjoint and rebuilds
  the region, a shape at negative coordinates splits and rebuilds, run merging, crop as Intersect + Translate, empty
  region). All pass. `RepositoryHygieneTests` pass. Whole project: 824 passed, 99
  failed, no failure outside the baseline.
- `TombEditor.Core.Tests`: new `SectorSelectionTests.cs` (8 tests: drag rectangle, shape keeps sectors and corners,
  whole-rectangle region equals the corner selection, an empty region selects nothing, setting a corner drops the
  shape, equality includes the shape, `ClampToRoom` on shapes). All pass; whole project 40 passed, 45 skipped
  (Vulkan), 0 failed.
- `TombEditor.Tests`: no new failures outside the baseline except the new WPF-bound test below (it fails to load
  WindowsBase on Linux like its siblings and is added to `Tools/CloudSession/linux-test-baseline.txt`).

Need Windows (WPF):

- `SectorGroupTests.ACoreGivenCellsLeavesTheSectorsOfTheAreaOutsideTheCellsAsTheyWere` (new, 12 cores: the two outer
  columns of the area as cells leave the two middle columns of the level dump untouched, and the answer echoes the
  bounds and the cells) and the new rows of `ACoreThatIsGivenWrongArgumentsOrCannotRunEndsWithoutAnyBox` (bounds that
  do not match, an empty list, a cell outside the room, cells without an area, a smooth raise of a non-rectangle).
- `TombEditorAgentRulesTests.TheListOfTheCommandsOfAnAgentIsPinned_...` against the regenerated golden,
  `Agent/FirstLevelWalkthroughTests` (reads the golden schemas), `Characterization/*` (CommandEffectsTests goldens must
  stay green: rectangles behave as before), `SectorGroupTests` (legacy vs core pairs), `RoomGroupTests`,
  `Surfaces/*`, `RoomStructureUndo/*`, `NavigationCommandTests`, `LookCommandTests`, `TexturingCommandTests`,
  `ObjectsCommandTests` (ghost blocks).

## Check by hand on Windows

Nothing visible should change. In Tomb Editor: select rectangles in 3D and in the 2D sector grid; raise/lower with the
keys (Q/A, W/S, smooth with the modifier), drag/shape/terrain tools, Alt-click flip and Shift-click rotate, fill and
group texturing, grid paint, ghost blocks, set wall/floor, flags, diagonal steps, flatten/reset/cut, copy/paste
sectors, add trigger (and paste a trigger), add portal, split room, crop room (also with a selection partly outside the
crop), create adjoining rooms and the portal digger, box volume, Move Lara, object brush with a sector selection, the
status bar text, the trigger list. The refusal toasts are unreachable from the UI until a gesture makes a shape.

## Not verified

- Every path above runs on Windows only; on Linux only the TombLib and Core logic ran.
- The mask paths of the EditorActions (sectors outside the region untouched) are covered on Windows by the cells test
  of the agent cores; the shape tools (`ShapeGroup`, `ApplyHeightmap`, `SmoothRandom` with a mask) have no test: no
  core or gesture passes them a mask yet.

## Left out, and why

- Halves (`SectorPart`, `PartAt`, `Cells`, `HasHalves`, `Resolve(room)`, `SectorHalf.FromFace`): phase 3 of the design.
- Gestures that make a shape (2D Ctrl-click/drag, 3D Ctrl+Shift), the exact-modifier fixes, and rendering a mask (2D
  fill/outline, 3D per-room mask in the shader): phase 2. Rendering reads `Bounds` until then.
- The smooth drag on a mask (the ring of unselected neighbours): phase 2; until then a smooth edit of a non-rectangle
  throws in `EditSectorGeometry`, the core refuses it and the Drag tool drags a shape without smoothing.
- A selection whose region splits into more than 256 rectangles would make the legacy wrappers pass more than
  `SectorRect.MaxCells` cells, which the core rejects as invalid arguments (an error box, not a toast). Unreachable
  now; phase 2 should decide the limit for the keys (a toast in the wrappers, or a higher limit for the wrappers).
- `sectors.get` takes no cells (it reads a rectangle of at most 256 sectors; reading a shape is several calls).
- The predicate overload of `Room.ModifyHeightThroughPortal` (design 3.2) is not added, because TombLib is being
  relocated in parallel and only a new file may be added there; `EditorActions.ModifyCornerHeight` gets the same
  result through the rectangle overload. Switch to the overload when TombLib can be edited again.
- The readers that still go through the `Editor` forwarders (`editor.SelectedSectors`) were not moved to
  `ISectorSelectionService`; this item changes what they read, not where from (no new `Editor` members or
  `Editor.Instance` uses were added).

## Library candidates (IDEKit)

None: nothing here is a capability of the command framework.
