# P3P-1: the model of independent diagonal halves

Item: phase 1 of docs/diagonal-halves.md section 10 (the model), following sections 3, 6, 7 and 9. Branch
`agents/P3P-1`, cut from `a03ba3ff7`. No geometry, render, compiler, UX or agent command change: those are phases 2-6.
No command ids were added.

## What was built

### Data model (TombLib/TombLib.Data/LevelData)

- `SectorEnums/SurfaceHalf`: `Main`, `Step`.
- `SectorEnums/Extensions/DiagonalSplitExtensions`: `GetMainCorner`, `GetApex`, `GetOwnCorner(half)` (the corner only
  that half has), `GetHalfOf(face)` (which half a floor or ceiling face draws), `GetDiagonalCorners` (lower X first),
  `IsDiagonalCorner`, `GetOpposite`. They throw for `DiagonalSplit.None`.
- `SectorStructs/SectorSurface` (now `partial`; the fields stay in `SectorSurface.cs`, the step-half API is in
  `SectorSurface.StepHalf.cs`):
  - a private flag in the padding after `DiagonalSplit` and two private ints after `XnZn`: the step half at the
    diagonal corners, lower X end first (20 -> 28 bytes, as section 6 option (a)).
  - `StepHalfDetached` (get only: the flag and a diagonal split); `GetHeight(corner, half)`;
    `SetHeight(corner, half, value)` (a step diagonal corner detaches first, copying the apex to both, so the other end
    keeps its place; the step apex and every main corner are the stored corners; the step half's main-only corner and
    a step half without a split throw); `GetStepDiagonal()`; `SetStepDiagonal(atLowXEnd, atHighXEnd)` (detaches; the
    values are positional, so a loader can set them before the split); `JoinStepHalf()` (flat at the apex again, the
    values zeroed so a joined surface equals the surface it was); `HalfOf(Direction)` (the two edges at the apex are
    the step half's); `HalfOf(SectorFace)` (Floor/Ceiling vs the `_Triangle2` faces, per split, as `RoomGeometry`
    draws them; delegates to `GetHalfOf`, and a surface without a split is all main half); `GetEdgeHeight(side, corner)`; `GetTriangle(half)` (three corners in the order XnZp, XpZp, XpZn, XnZn); `Offset(delta)` (moves
    the four corners and, while detached, the step half's own heights, so a whole-surface shift keeps both halves).
  - Existing members that now see a detached step half (an undetached one reads as the apex, so nothing changes for
    them): `Min`, `Max`, `HasSlope` (the step triangle is tested as the main triangle of the opposite split),
    `GetActualMin/Max` (rewritten through the step half, same results), `SetHeight(int)` (flattens the step half too),
    `WorldToClicks` (carries the flag and converts the values).
  - `Transform(RectTransformation)`: the corners, the split, the split toggle fix and the step half. The step half is
    spread into four corner slots, turned with `TransformValueDiagonalQuad` like the corners, and read back from the new
    diagonal corners. `TransformDiagonalSplit` moved here from `Sector` unchanged in behavior.
- `Sector.Transform` calls `Floor.Transform` / `Ceiling.Transform` (same order and behavior as before; the
  "REMOVE this when we have better diagonal steps" texture swaps stay).
- `Sector.FixHeight`: after the existing floor/ceiling clamp of a corner, a detached step half at a diagonal corner is
  clamped to its side of the main half (floor: at or below; ceiling: at or above), with the same snap. The main half is
  already between floor and ceiling there, so the step half is too. An undetached step half is never touched, so old
  levels (including steps whose apex is above the main half) fix exactly as before. Every edit path that ends in
  `FixHeights` (EditorActions, Room, blueprints, the quad converter) gets the clamp.
- `EditorActions.MergeRoomsHorizontally` moves the floor and ceiling of each copied sector into the merged room's height
  frame with `Offset`, so a detached step half moves with its main half (before, only the four corners moved). The
  extra splits still move corner by corner, over the union of the old and the new sector's verticals, as before (that
  union can add a split with a height near `int.MinValue` when the target sector has more extra splits than the copied
  one and the rooms differ in height; it is old behaviour and left as it was). `Room.NormalizeRoomY` has the same
  shift but was left alone: its only caller is the old PRJ importer, which cannot produce a detached half, and
  touching `Room.cs` would pull it into the nullable rule for no gain.
- Clone, `ReplaceGeometry`, undo (`GeometryUndoInstance` uses `Clone`, `TransformGhostBlockUndoInstance` copies the
  struct) carry the step half by value with no code change.

### One model of the halves (TombEditor.Core)

The editor already had `SplitHalf { Flat, Sloped }` and `SplitHalves.OffCorner/Of/ReadCorners` in
`TombEditor.Core/SectorEditing`. They named the same two triangles as `SurfaceHalf { Main, Step }`, with words that a
detached step half makes wrong ("flat"). `SplitHalf` is gone: the selection, arrows and renderer (`SectorHalf`,
`SectorArrowEdit`, `SelectionMask`, `LevelRenderer`, `SplitArrowPictures` and their tests) use `SurfaceHalf`
(`Flat` -> `Step`, `Sloped` -> `Main`), `OffCorner` became `GetOwnCorner`/`GetApex`/`GetMainCorner`, and `Of` became
`GetHalfOf`. `SplitHalves` (file renamed from `SplitHalf.cs`) keeps only `ReadCorners`, the stored corners that shape a
half for the corner-moving edits, now worded by main half and apex. The order of the halves in the split-arrow tile
table of `LevelRenderer` changed with the enum (Main first); the table is filled and read through the same function.
The agent command descriptions in `TombEditor/Commands/SectorCommandArguments.cs` still say "level half" and "sloped
half": they describe what the commands do today (no command makes a detached half yet) and change with phase 5/6.

### PRJ2 (TombLib/TombLib.Data/LevelData/IO)

- `Prj2Chunks.SectorFloorStepHalf = {11}` and `SectorCeilingStepHalf = {12}` inside `TeS`; payload: two LEB128 ints,
  lower-X diagonal corner first.
- The writer writes the chunk only when the split is set, the half is detached and a value differs from the apex. A
  level without detached halves therefore saves byte for byte as before (the G1 goldens pass unchanged).
- The loader sets the values and the flag with `SetStepDiagonal`, whatever the order of the sector's chunks.
- Older editors: `ChunkReader.ReadChunks` (TombLib.Data/IO/ChunkReader.cs) sees an id not in `Prj2Chunks.ChunkList`,
  sets `UnknownChunksFound`, the sector delegate returns `false` for the id, and the reader skips the chunk by its size
  and logs "Chunk not recognized". `Prj2Loader` copies the flag into `Settings.HasUnknownData`, and Tomb Editor then
  shows "This project was created in newer version of Tomb Editor ... read-only mode"
  (`LevelFileServices.NewerVersionWarning`, `RequireSavable`). The rest of the sector loads, and the step half is the
  old flat step. A test simulates this by renaming the chunk id in a saved file to one this version does not know.

### Clipboard (TombEditor/SectorsClipboardData.cs)

- After the sector flags: per surface a bool (detached) and, when set, the two ints. Not versioned (the format is
  short-lived, as the design says); paste goes through `ReplaceGeometry`, which copies the struct.

Tested by `Tests/TombEditor.Tests/StepHalfCarryTests.CopiedSectorsPasteWithTheirStepHalves` (runs on Linux).

### Test support

- `Tests/Shared/Characterization/LevelTextDump.FormatSurface` appends ` step=a/b` for a detached step half only, so
  every existing dump and golden is unchanged.

## Tests

New, all in `Tests/TombLib.Data.Tests` (net10.0, plain `dotnet test`, run on Linux, all pass):

- `LevelData/SectorStructs/SectorSurfaceTests`: undetached step = apex; extremes of undetached surfaces unchanged;
  setting a step diagonal corner detaches and moves nothing else; apex and main corners are the stored corners; the
  refusals; each cardinal edge reads its half (hand-written corner tables); `HalfOf(face)` and `GetTriangle` match
  the triangles `RoomGeometry` builds for floors and ceilings in all four splits; `Min/Max/HasSlope/GetActualMin/Max`
  with a raised and lowered step corner; join; `SetHeight(int)`; `WorldToClicks`; all 8 rotations/mirrors in all 4
  splits move the main and step heights to the geometric image of their corner (an independent corner-mapping
  oracle); 4 quarter turns and 2 mirrors are the identity.
- `LevelData/SectorTests`: the floor and ceiling no-criss-cross clamps, the QA-only fix leaves the ceiling, the snap,
  an undetached step above the main half is left as it was, `Sector.Transform` with `onlyFloor`, clone and
  `ReplaceGeometry`.
- `LevelData/SectorStructs/SectorSurfaceTests` (review round): `Offset` moves a detached step half with the corners and
  keeps a flat step flat (and an offset there and back is the identity); `GetOwnCorner` and `GetHalfOf` against hand
  tables and against `SectorSurface.HalfOf(face)`.
- `LevelData/IO/Prj2StepHalfTests`: detached halves round-trip (write, read, compare the sector dump and values); a
  half detached at its apex writes the same bytes as the flat step and a file without the chunk loads flat; an unknown
  step-half chunk id is skipped, `HasUnknownData` is set, and the rest of the sector and the other chunks load.

A mutation check (dropping the step-half transform) fails the two transform tests.

New in `Tests/TombEditor.Tests/StepHalfCarryTests`:

- `CopiedSectorsPasteWithTheirStepHalves`: `SectorsClipboardData` round trip of a sector with detached floor and ceiling
  step halves and of a plain sector. Needs no editor; passes on Linux.
- `MergingRoomsAtDifferentHeightsMovesTheStepHalvesWithTheirSectors`: merges two rooms 2 clicks apart and checks every
  corner of both halves of a copied sector moved by the room delta. It builds an `Editor`, which needs `user32.dll`:
  **Windows only, not run here**.

Run on Linux, no new failures against `Tools/CloudSession/linux-test-baseline.txt`:

- `dotnet test Tests/TombLib.Data.Tests -c Debug -p:Platform=x64`: 59/59 pass, including the G1 PRJ2 goldens.
- `TombLib.Tests` (run-tests-linux.sh): 0 new failures. Passing there: the compiled-sections goldens (G4/G5 sections,
  every classic version and TombEngine), the TombEngine collision goldens, the pathfinding goldens, the room geometry
  goldens, `RepositoryHygieneTests` and the layering tests.
- `TombEditor.Core.Tests`: 0 failures (90 pass, 48 skipped), the renamed `SectorHalf`, split-arrow and selection-half
  tests included.
- `TombEditor.Tests`: 0 new failures apart from the Windows-only merge test above and the
  `CommandEffectsTests.TheCommandDoesWhatTheGoldenSays` row `WidenHalfSelection` (needs `WindowsBase`; the row is newer
  than the baseline file and fails for the same reason as every other row of that test).

Full solution build: 0 errors. Warnings in the touched files: only the nullable ones listed below, and an old CS8073 at
`EditorActions.cs:1520` that this item does not touch.

## Not verified / check on Windows

- `TombLib.Tests`: the whole-file compile goldens (`TheCompiledFileIsWhatTheWindowsGoldenSays`,
  `TheCompiledFilesOfEveryClassicVersionAreWhatTheWindowsGoldenSays`) do not run on Linux; they must stay byte-identical
  (no level in them has a detached half and no compiler code changed).
- `TombEditor.Tests` as a whole (most of it needs WPF), in particular
  `StepHalfCarryTests.MergingRoomsAtDifferentHeightsMovesTheStepHalvesWithTheirSectors` and the `RoomStructureUndoTests`
  merge tests (the merge code changed).
- By hand: open a level with diagonal steps and walls, rotate and mirror a room (Room > Transform), copy and paste
  sectors with diagonal steps, save, reload; nothing must look different. No UI makes a detached half yet.

## Left for later phases (by design)

- Geometry (phase 2): `BuildDiagonalSplitFace`, `GetDiagonalWallData`, the cardinal-wall apex blocks, and the triangle
  normals/slope helpers of `Sector` (596-743) still use the apex. They can switch to `GetTriangle(Step)` and
  `GetEdgeHeight`.
- Compilers (phases 3-4): nothing under `Compilers/` changed. `WorldToClicks` already carries the step half, so the
  compilers can read it in clicks. The ghost-block arithmetic (`SectorSurface` operators `+`/`-`, used by
  `Room.cs` for ghost blocks) is unchanged: those operators already drop `DiagonalSplit`, so the step half has no
  meaning in their result; section 7 "Ghost blocks" belongs with the compilers.
- UX (phase 5): `SetDiagonalFloorStep`/`Ceiling`/`Wall` and "remove split" (EditorActions.cs) must call
  `JoinStepHalf()` when they create or remove a split. Until then a step half loaded from a file keeps its stale flag
  after its split is removed (it does not count, `StepHalfDetached` is false) and comes back if a split is set again
  (`FixHeights` then clamps it). No phase 1 UI can create a detached half, so this only matters for files saved by a
  later version. The detach and join commands, arrows, keys and indicators are phase 5.
- Agents and analysis (phase 6): `SurfaceHeights`, `SurfaceShape`, `SectorReport`.

## Deviations from the API sketch in section 4

- `StepHalfDetached` is a get-only property over a private field, so the flag cannot be set without values;
  `SetStepDiagonal`, `GetStepDiagonal` and `JoinStepHalf` were added to set, read and clear the pair.
- `HalfOf(Direction)` was added (the edge ownership that `GetEdgeHeight` and the edge arrows of phase 5 need).
- `GetHeight(corner, Step)` on the corner only the main half has (and on a surface with no split) reads the stored
  corner instead of throwing, so readers that walk all four corners stay simple; the setter refuses it.

## Nullability

`#nullable enable` is on every touched C# file in a project without nullable enabled: the new files, `SectorSurface.cs`,
and (review round) `Sector.cs`, `IO/Prj2Loader.cs` and `IO/Prj2Writer.cs` (`Prj2Chunks.cs` already had it;
`EditorActions.cs`, `SectorsClipboardData.cs` and the TombEditor.Core files already had it or a nullable project).

Fixed, with no change in behaviour: the `ElementAtOrDefault` locals of `Sector` (`SectorSplit?`); `Sector.Transform`'s
optional `oldFaceIsTriangle` is `Func<...>?`, and mirroring a sector with wall textures without it now throws
`ArgumentNullException` where it threw `NullReferenceException`; `Prj2Writer.Filter.RoomPredicate` is `required` (its
one user sets it) and the `filter` parameters are nullable; `as` casts that were dereferenced at once became casts or
patterns (`VolumeEventSet`, the volume shapes, `TriggerNodeCondition`); `t != null` after `is LevelTexture t` dropped;
the trigger parameter writer and reader take `ITriggerParameter?`; `LoadFromPrj2OnlyObjects` takes `Level?` (it checks
for null), `LoadLevelSettings` an `IProgressReporter?`, `LoadNode` a `TriggerNode?`; `TryGetOrDefault` on the loader's
id maps became `GetValueOrDefault` (same result, no nullability mismatch); the private `TryAdd<K, T>` got
`where K : notnull`.

Left, with the reason:

- `Sector.cs` 39-43, `= null` on `FloorPortal`, `WallPortal`, `CeilingPortal`, `GhostBlock`: these are null when there
  is none, so the right fix is `PortalInstance?`/`GhostBlockInstance?`. That changes a contract read across the suite
  and raises new warnings in nullable-enabled files elsewhere (`RoomStructureSnapshot.cs` and others); it belongs to the
  TombLib split, not to this item.
- `Prj2Loader.cs` 46-47: `LevelSettings settings = null` passed by `ref` to `LoadLevelSettings`, whose other caller passes
  the non-nullable `LoadedObjects.Settings` field; annotating it means reshaping `LoadedObjects`, a public struct.
- `Prj2Loader.cs` 92: `LoadObjects` takes a `Room` that is null when loading objects without a level; making it
  `Room?` raises warnings on every use in that 400-line method.
- `Prj2Loader.cs` 1203, 1219: the link actions are called with null for an id that is not in the file, by design;
  making them `Action<Room?>`/`Action<ObjectInstance?>` spreads through every link lambda of the loader.

## Review round

- Two models of the halves (should): fixed, see "One model of the halves".
- Whole-sector height shifts did not move the step half (should): fixed with `SectorSurface.Offset` in
  `MergeRoomsHorizontally`; `NormalizeRoomY` left alone, see the data model section.
- `#nullable enable` missing on `Sector.cs`, `Prj2Loader.cs`, `Prj2Writer.cs` (should): added, see "Nullability".
- Clipboard round trip untested (nit): `StepHalfCarryTests.CopiedSectorsPasteWithTheirStepHalves`, runs on Linux.
- Split removal without `JoinStepHalf()` (nit): left for phase 5 with the split-setting commands, as below; doing only
  the removal sites now would leave the set sites inconsistent.
- Design doc status line (nit): updated.
- The commit "Add the notes of the independent diagonal halves model" has no body (nit): history was not rewritten;
  give it a body if the branch is squashed.

## Library candidates (IDEKit)

None.
