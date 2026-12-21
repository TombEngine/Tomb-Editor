# P3P-1: the model of independent diagonal halves

Item: phase 1 of docs/diagonal-halves.md section 10 (the model), following sections 3, 6, 7 and 9. Branch
`agents/P3P-1`, cut from `a03ba3ff7`. No geometry, render, compiler, UX or agent command change: those are phases 2-6.
No command ids were added.

## What was built

### Data model (TombLib/TombLib.Data/LevelData)

- `SectorEnums/SurfaceHalf`: `Main`, `Step`.
- `SectorEnums/Extensions/DiagonalSplitExtensions`: `GetMainCorner`, `GetApex`, `GetDiagonalCorners` (lower X
  first), `IsDiagonalCorner`, `GetOpposite`. They throw for `DiagonalSplit.None`.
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
    draws them); `GetEdgeHeight(side, corner)`; `GetTriangle(half)` (three corners in the order XnZp, XpZp, XpZn, XnZn).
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
- Clone, `ReplaceGeometry`, undo (`GeometryUndoInstance` uses `Clone`, `TransformGhostBlockUndoInstance` copies the
  struct) carry the step half by value with no code change.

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
- `LevelData/IO/Prj2StepHalfTests`: detached halves round-trip (write, read, compare the sector dump and values); a
  half detached at its apex writes the same bytes as the flat step and a file without the chunk loads flat; an unknown
  step-half chunk id is skipped, `HasUnknownData` is set, and the rest of the sector and the other chunks load.

A mutation check (dropping the step-half transform) fails the two transform tests.

Run on Linux, no new failures against `Tools/CloudSession/linux-test-baseline.txt`:

- `dotnet test Tests/TombLib.Data.Tests -c Debug -p:Platform=x64`: 56/56 pass, including the G1 PRJ2 goldens.
- `TombLib.Tests` (run-tests-linux.sh): 0 new failures. Passing there: the compiled-sections goldens (G4/G5 sections,
  every classic version and TombEngine), the TombEngine collision goldens, the pathfinding goldens, the room geometry
  goldens, `RepositoryHygieneTests` and the layering tests.
- `TombEditor.Core.Tests`, `TombEditor.Tests`: 0 new failures.

Full solution build: 0 errors; no warnings in the touched files.

## Not verified / check on Windows

- `TombLib.Tests`: the whole-file compile goldens (`TheCompiledFileIsWhatTheWindowsGoldenSays`,
  `TheCompiledFilesOfEveryClassicVersionAreWhatTheWindowsGoldenSays`) do not run on Linux; they must stay byte-identical
  (no level in them has a detached half and no compiler code changed).
- `TombEditor.Tests` as a whole (most of it needs WPF).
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

`#nullable enable` was added to the new files and to `SectorSurface.cs` (`Prj2Chunks.cs` already had it). It was not
added to `Sector.cs`, `Prj2Loader.cs` and `Prj2Writer.cs`: enabling it there raises about 9, 20 and 14 warnings in
code this item does not touch, and annotating the portal and ghost-block properties of `Sector` as nullable spreads
new warnings into nullable-enabled files elsewhere (`RoomStructureSnapshot.cs` and others). That is a cleanup of its
own (the TombLib split work), not part of this item.

## Library candidates (IDEKit)

None.
