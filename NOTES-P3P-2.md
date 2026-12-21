# P3P-2: the geometry of detached diagonal halves

Item: phase 2 of docs/diagonal-halves.md section 10 (geometry), following section 7 "Geometry". Branch `agents/P3P-2`, cut from
`82c4905d1` (phase 1, P3P-1, merged). No compiler, UX, command or agent change: those are phases 3-6. No command ids were added. No
shader changed, so no `.spv` was rebuilt.

An undetached step half reads as the apex at all three of its corners (`SectorSurface.GetHeight(corner, SurfaceHalf.Step)`), so every
change below gives the same numbers as before for every existing level: the room geometry goldens, the compiled-section, collision and
pathfinding goldens and the Lavapipe render tests pass unchanged.

## What was built (TombLib/TombLib.Data/LevelData)

- `RoomGeometry.BuildDiagonalSplitFace` draws the step triangle at the step half's own heights, corner by corner, with the vertex order,
  UVs and faces it had (`Floor`/`Floor_Triangle2` per split as before). It takes the `SectorSurface` instead of four heights and a split;
  `BuildFloorOrCeilingFace` does too. The design says "from `GetTriangle(Step)`": the builder reads the same heights through
  `GetHeight(corner, Step)` per vertex, because `GetTriangle` returns the corners in a fixed order and each split draws its triangle in its
  own vertex order, which the goldens pin.
- `RoomExtensionMethods` (SectorGeometry):
  - The four cardinal wall builders read the edge heights through `SectorSurface.GetEdgeHeight` for the sector, its neighbour and the
    adjoining sector across a wall portal. The sixteen "apex at both ends" blocks (sector and neighbour, floor and ceiling, per
    direction) and the eight portal ones are gone. The order the old blocks gave is kept: a step half of the sector keeps its own heights on
    its edges even when the sector has a wall portal (`HalfOf(side) == Main` guards the portal heights).
  - `GetDiagonalWallData` is one body instead of four copies: a switch gives the two diagonal corners (start and end of the wall, in the
    old order) and everything else reads them. The far side of the wall is the step half at each end (`GetStepHeight`), so the wall is a
    triangle where the halves meet at one end, and disappears where they meet at both. On a diagonal wall the other surface's step half is
    read with the floor's split, and a surface whose split differs (not made by the editor) reads its stored apex of that split, as before.
    A call for a surface without a split now throws `ArgumentException`; before it was built as if the split were `XpZp`. The only caller
    (`RoomGeometry.TryAddDiagonalFaces`) never does that.
  - `SectorWallData.Normalize` needed no change: it compares the ends one by one.
- `Sector` floor triangle helpers:
  - `GetFloorTriangleNormals` and `GetTriangleMinimumFloorPoint` share one triangle table (`GetFloorTriangles`, the corners in the order
    the planes were made before, so the floats are bit for bit the same). With a detached step half the triangles are cut along the split's
    diagonal and the step triangle takes the step half's heights; otherwise nothing changes (stored corners, `SplitDirectionIsXEqualsZ`).
  - `GetFloorTriangleSlopeDirections`: the per-plane tilt rule moved into `GetSlopeDirection` unchanged. With a detached step half each face
    (`Floor`, `Floor_Triangle2`) takes the slide direction of its own half's plane; without one, the old index swaps per split still run
    (the step face never slides).
- `#nullable enable` on `RoomGeometry.cs` and `RoomExtensionMethods.cs` (TombLib.Data has nullable off). Fixed: `adjoiningSector` and the
  `CanOverdraw` parameter are `Sector?`; `out List<int>? list`; `AddFace` reads `P3`/`UV3` with a pattern instead of `.Value` and
  `IsXEqualYDiagonal == true` (a triangle always has it). The four old CS8625 warnings of `Sector.cs` (the portal and ghost-block
  `= null` properties, listed in NOTES-P3P-1.md) are the only warnings left in the touched files.
- Picking needed no change: `RoomGeometry.RayIntersectsGeometry` walks the built triangles. A test confirms it.
- docs/diagonal-halves.md: the status line says phase 2 is built.

## Tests

New, in `Tests/TombLib.Data.Tests` (net10.0, plain `dotnet test`, run on Linux, all pass):

- `LevelData/RoomGeometryTests`: the step triangle of a detached half is drawn at its own three heights (hand-written per corner) and the
  main half where it was, floor and ceiling, all four splits; picking a point of a tilted step half hits the `Floor` face at the height of
  its plane (-1.75 clicks, where the flat step was at -1).
- `LevelData/SectorGeometry/RoomExtensionMethodsTests`:
  - the walls on the four edges of a sector with a detached half (floor raised above, ceiling hanging below its neighbours) end at the
    heights its floor or ceiling triangles are drawn at, and those heights are all four of main, apex and the two own corners;
  - the same for the neighbours' walls when the sector lies below (floor) or above (ceiling) them;
  - the diagonal wall face is a triangle (3 vertices) when the halves meet at one end, with the right heights at each end, and a quad
    (6 vertices) when they are apart at both, floor (`Wall_Diagonal_QA`) and ceiling (`Wall_Diagonal_WS`), all splits;
  - a diagonal wall with a tilted detached floor half: the floor triangle is at the own heights, there is no step face between it and the
    wall, and the foot of the wall's middle face is at the own heights.
  All checks read the drawn geometry (walls against floors), not the builders.
- `LevelData/SectorTests`: a detached step half tilted four clicks slides down its own face (both slope modes) and the flat main half does
  not, through four quarter turns of the sector; the lowest points of the two triangles; a flat detached half does not slide and both
  normals point up.

Mutation checks: with the three source files reverted, 6 of the new tests fail; with only `RoomExtensionMethods.cs` reverted, the 4 wall
tests fail.

New Lavapipe render test, `Tests/TombEditor.Core.Tests/Rendering/DetachedHalvesRenderingTests` (Vulkan category):

- A row of diagonal steps, one per split, on the floor and the ceiling of the same sectors, drawn in perspective from above (floors) and
  from below (ceilings) in the texture view: steps whose detached halves meet the main half along the whole diagonal are pixel for pixel
  the same picture as plain sectors with the same six heights cut along the same diagonal, and they differ from the same steps joined
  (flat at the apex). The geometry view is not compared: it dims the step half of a split, so a plain sector is coloured differently.
- It writes `detached-halves.png` to `TOMBEDITOR_RENDER_DIR`: the geometry view of both rows (meeting halves, and halves one click apart at
  the end with the higher X, which shows the triangular diagonal walls), floors from above and ceilings from below. A 2x copy is at
  `/tmp/claude-0/s/848191500258/scratchpad/p3p2-detached.png` (not in the repository).

Run on Linux:

- `dotnet test Tests/TombLib.Data.Tests -c Debug -p:Platform=x64`: 67/67 pass.
- `TombLib.Tests` (run-tests-linux.sh): 0 new failures against the baseline. Passing there: the room geometry goldens
  (`TheRoomVerticesAreWhatTheGoldenSays`, all fixtures, `TheGeometryOfTheFixtureLevelIsWhatTheGoldenSays`, the legacy and ceiling-shape
  geometry goldens), the compiled-sections goldens of every classic version and TombEngine, the collision and pathfinding goldens, the
  diagonal step collision tests, the layering and hygiene tests.
- `TombEditor.Core.Tests` with `VK_DRIVER_FILES=.../lvp_icd.json TOMBEDITOR_VK_VALIDATION=1`: 139/139 pass, the new render test and every
  existing render test included, no validation errors.
- `TombEditor.Tests`: 0 new failures against the baseline (most of it needs WPF).

Full solution build: 0 errors.

## Not verified / check on Windows

- `TombLib.Tests`: the whole-file compile goldens (`TheCompiledFileIsWhatTheWindowsGoldenSays`,
  `TheCompiledFilesOfEveryClassicVersionAreWhatTheWindowsGoldenSays`) do not run on Linux; no compiler code changed and they must stay
  byte-identical.
- `TombEditor.Tests` as a whole.
- By hand: open a level with diagonal steps, diagonal walls and slide-direction / illegal-slope overlays on; nothing must look different.
  No UI makes a detached half yet; a level saved by a later version with detached halves (or one made by a test) should show tilted step
  triangles, triangular diagonal walls where the halves meet, and cardinal walls that close against the step half.

## Left for later phases, or out of this item

- Compilers (phases 3-4): nothing under `Compilers/` changed, so a detached step half still compiles as the flat step.
- `Room.IsIllegalSlope` (an editor check, not geometry) still reads stored corners and copies one apex corner of a neighbouring diagonal
  step; with a detached half next door it compares against the apex. It belongs with the compilers' or the analysis' phase.
- The lighting ray tracer in `RoomGeometry` (`RayTraceX/Z`, `RayTraceCheckFloorCeiling`) reads the stored corners and ignores diagonal
  steps altogether, as before.
- Editor drawing on top of the room (phase 5): the selection outline of split surfaces (`EditorGeometryRenderer.EmitSplitSurface`), the
  split arrows, the 2D grid and the step-half indicators.
- `LegacyWallGeometry` (PRJ import only) is untouched; a PRJ file has no detached halves.

## Library candidates (IDEKit)

None.
