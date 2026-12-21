# P3P-6: agent arguments, Spatial SurfaceShape, reports and text views for detached step halves

Item: phase 6 of docs/diagonal-halves.md section 10, as section 7 "Agent commands and analysis" specifies it. Branch
`agents/P3P-6`, cut from `aeebe1902`. No command id was added: `geometry.detach-halves` and `geometry.join-halves` came
with P3P-5.

## What was built

### One value for the step half (TombLib/TombLib.Data/LevelData/Analysis/StepHalfHeights.cs)

- `StepHalfHeights(AtLowXEnd, AtHighXEnd)`: the heights of a detached step half at its two diagonal corners, lower X
  first, as `SectorSurface.GetStepDiagonal` gives them. `StepHalfHeights.Of(surface)` is `null` unless the step half is
  detached; `Offset(delta)` moves both into world heights. The same type is the Spatial value and the agent answer
  field (it carries the `Description`s, like `TextLayer` does), so there is no second DTO.

### Agent answers (Tomb Editor)

- `sectors.get` (`SurfaceHeights`, TombEditor/Commands/SectorCommandArguments.cs): optional `stepHalf`
  `{ atLowXEnd, atHighXEnd }`, in units relative to the room, read through `SectorSurface.GetStepDiagonal`. It is only
  in the answer while the step half is detached: the field has `JsonIgnore(WhenWritingNull)`, so the answer and the
  fingerprint of every other surface are byte for byte what they were. There is no command that sets the four corners
  of a surface, so there is no "set" side of `SurfaceHeights`; the heights are written by `geometry.detach-halves`, the
  arrows of `geometry.raise` and `geometry.join-halves`, and `sectors.get` reads them back.
- `geometry.raise` (`RaiseArguments.OppositeDiagonal`, `Arrow`): the six points were already reached with the rules of
  the keys since P3P-5 (`SectorServices.Raise` -> `EditorActions.EditSectorGeometry` -> `SectorArrowEdit.Apply`, and
  `ConnectedHalvesPlan` for the whole face). Nothing was reimplemented; the description of `arrow` now says that
  `sectors.get` answers the moved step half as `stepHalf`.
- `space.sector` (`SectorAnswer.Floor` / `Ceiling`, `HeightRange`): optional `stepHalf` in world heights, ghost blocks
  included, left out unless detached; `lowest` and `highest` count the step half's own corners.
- `rooms.map`, `rooms.section` (and every other answer with a `TextLayer`): optional `notes`, left out when empty.
- Descriptions of `sectors.get`, `space.sector`, `rooms.map` and `rooms.section` (TombEditor.json) name the new field.
  `docs/agents/tombeditor-commands.md` was regenerated with `dotnet run --project Tools/AgentReference -p:Platform=x64`
  and `--check` says it is current. `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt` was written from the
  real catalog (`TombEditorAgentReference.Create`, by a temporary switch in Tools/AgentReference that is not
  committed, the way P3P-5 did); only the expected entries changed (`space.sector`, `sectors.get`, `geometry.raise`,
  and the `notes` of the `TextLayer` answers: `rooms.map`, `rooms.section`, `rooms.build`, `pathfinding.map`,
  `lights.levels`).

### SurfaceShape (TombLib/TombLib.Data/LevelData/Analysis/SurfaceShape.cs)

- New positional `StepHalf` (`StepHalfHeights?`, default `null`): `Of(surface)` sets it only for a detached step half,
  so a shape of an undetached surface is the same value as before.
- `HeightAt`: a point in the step half is read on the plane of its apex and its two own heights (the existing plane
  formula on the surface with its diagonal corners replaced by the step half's; it picks the step triangle for a point
  on that side). An undetached step half still answers `FlatPartHeight` exactly.
- `IsSteep`: both halves; the step half is tested as the main half of the opposite split with `SectorSurface.IsSlide`,
  as `SectorSurface.HasSlope` does.
- `Min` / `Max` count the step half's corners (as `SectorSurface.Min` / `Max` do). `StepHalfRange` gives the lowest and
  highest corner of the step half (the apex alone while it is joined).
- `WithGhost` (`CollisionFloor` / `CollisionCeiling`): a detached step half gets the ghost offset of each diagonal
  corner, as both compilers do (`RoomSectorShape`: the step rises over the main corner, which carries the ghost).
- `HeightAt(..., diagonalOnStep)` was renamed `diagonalOnMainHalf`: "step" in the old wording was the sloped triangle,
  which the model of the halves calls the main half; the one caller (`RoomTextSection`) and a test were updated.
- `SurfaceShape.CornerOf` was removed: it was the same mapping as `DiagonalSplitExtensions.GetMainCorner`, which its two
  callers (`HeightAt`, `RoomCell.IsSolidAt`) now use.
- `StepHalfShape` (TombLib compilers) has a plane helper, but it is internal to `TombLib` and works on a
  `SectorSurface` in integer clicks per sector; `TombLib.Data` cannot reference it, and the shape's own plane formula
  already serves both halves, so nothing was moved.

### SectorReport and the text views

- `SectorReport` gains `FloorStepHalf` and `CeilingStepHalf` (world heights, `null` unless detached); `FloorLowest` and
  the other ranges follow `SurfaceShape.Min` / `Max`; `Slope` follows `IsSteep`.
- `rooms.map`: a sector whose floor (ceiling) has a detached step half gets a line `x X, z Z: step half: a/b` in the
  notes of the floor (ceiling) grid, in clicks, in the order of the cells (top row first). Its height cell counts the
  step half's corners (`-1~2` for a step half that dips below the rest); a diagonal wall's cell shows the range of its
  step half (`ClickText.Range`), the apex alone (as before) while it is joined.
- `rooms.section`: the profile reads the detached step half through `HeightAt`; a diagonal wall's column spans its step
  half; each sector of the cut with a detached floor or ceiling step half gets `x X, z Z: floor step half: a/b` (or
  `ceiling`) in the notes.
- `TextLayer.Notes` is `null` and not serialized when there is nothing to note, so the rows, legends and notes of
  every level without detached step halves are unchanged and no existing golden changed.

## Decided readings

- "Omitted means unchanged (or flat for a set)": no agent command takes `SurfaceHeights` as input, so the field is an
  answer field only, and "omitted" means "not detached".
- New answer fields use `JsonIgnore(WhenWritingNull)` instead of the suite's usual explicit `null`, so that the answers
  (and fingerprints) of existing levels stay exactly as they were, as the item asks. The schema still lists the field as
  optional, so the model knows it exists.
- A ghost block over an undetached step half: `SurfaceShape` keeps the step half flat at the apex plus the ghost offset
  of the apex, as before, although the compilers tilt it by the ghost offsets of the diagonal corners. Changing that
  would change the Spatial answers of existing levels with ghost blocks on diagonal steps whose corner offsets differ;
  it is left as it was.
- `RoomBlueprintPlanner` still reads `FlatPartHeight` (the apex) for diagonal walls; a blueprint that rewrites a
  diagonal wall's cell flattens a detached step half at its apex, as a blueprint flattens any surface it rewrites. A
  cell the blueprint leaves as `rooms.map` drew it keeps the detached half (the unchanged-cell rule).

## Tests

Linux (`Tools/CloudSession/run-tests-linux.sh`):

- TombLib.Tests, new:
  - `SurfaceShapeTests.EveryTriangleOfDetachedStepHalves_OfEverySplitOnFloorsAndCeilings_LiesOnTheSurfaceThatTheShapeReads`:
    every floor and ceiling triangle of the `DetachedHalves` compile level (each split, floor and ceiling: a kept step, a
    twisted step, a diagonal wall, a flat detached half, a ghost-block sector, two rooms through a diagonal portal) lies
    on `HeightAt` at its centroid, in both halves; at least 28 tilted step halves are checked.
  - `SurfaceShapeTests.ADetachedStepHalfIsSteepWhenItTiltsByMoreThanTwoClicks_OnFloorsAndCeilingsOfEverySplit` (and
    `Min` / `Max`, and agreement with `SectorSurface.HasSlope`).
  - `SurfaceShapeTests.AGhostBlockMovesBothCopiesOfADiagonalCorner_SoTheDetachedStepHalfThatLaraCollidesWithTiltsWithIt`.
  - `RoomTextMapTests.ADetachedStepHalfIsNotedUnderItsGrid_WithItsHeightsAtTheDiagonalCorners_AndCountsInTheRangeOfItsCell`
    (goldens of the floor and ceiling grids and notes of the four splits, a joined split and a detached diagonal wall)
    and `AGridWithNoDetachedStepHalf_HasNoNotes`.
  - `RoomTextSectionTests.ACutThroughDetachedStepHalvesReadsTheirOwnHeights_AndNotesThemSectorBySector`.
  - `MovementRulesTests.TheSectorReportGivesADetachedStepHalfInWorldHeights_AndOnlyThen`.
  - Test support: `RoomBuilder.StepHalf` (Tests/Shared) and `TextViewFixture.BuildDetachedHalves`.
- Ran TombLib.Tests (882 passed, 99 failed, all in the baseline), TombLib.Data.Tests (85/85), TombEditor.Core.Tests
  (234 passed, 49 skipped) and TombEditor.Tests (221 passed); the only failure outside
  `Tools/CloudSession/linux-test-baseline.txt` is the new Windows-only `AgentQueryTests` test below, which fails on
  Linux like its siblings (WindowsBase is missing). `RepositoryHygieneTests` pass.

Windows only:

- `AgentQueryTests.TheSectorQueriesAnswerTheStepHalfThatTheAgentDetachedAndMoved_OfEverySplit_AndLeaveItOutOnceJoined`
  (new): the round trip through the agent commands for each split: `geometry.detach-halves` -> `sectors.get` shows
  `stepHalf` at the apex, `geometry.raise` with the corner arrow of the lower X end and `oppositeDiagonal` -> only that
  corner of the step half moved, `space.sector` gives it in world heights, `geometry.join-halves` -> the raw JSON of
  `sectors.get` has no `stepHalf`.
- `TombEditorAgentRulesTests.TheListOfTheCommandsOfAnAgentIsPinned_...` (the hand-regenerated AgentCommands golden),
  `TombEditorAgentReferenceTests`, `FirstLevelWalkthroughTests`, `AgentQueryTests`, `SpatialQueryTests`,
  `TextViewQueryTests`, `BlueprintCommandTests`, `SectorGroupTests`: run them; only the first one reads a changed
  golden, and no other golden should change.

## Check on Windows

- Run the tests above. Nothing in the UI changed; no WPF code was touched.

## Left out

- A command that sets the four corners (and now the step half) of a surface directly does not exist; the item's "set"
  case has no command to attach to. If one is added, it should take `SurfaceHeights` with `stepHalf` omitted meaning a
  flat step half.
- The pathfinding preview, enemy zone map and light map grids never write notes (they have no step halves to show).

## Library candidates (IDEKit)

- None.
