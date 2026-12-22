# NOTES: BUG-02 and BUG-03, collision compiler fixes

Two fixes in the level compilers, one commit each, both described in `docs/compiler-fixes.md`. No agent command is
involved and no command ids were added.

## BUG-02: corner values of triangulated surfaces clamp to 0..15

- `TombLib/TombLib/LevelData/Compilers/FloorData.cs`, `TriangleCollisionGetUnsigned`:
  `Math.Max(Math.Min(value, 0), 15)` (always 15) is now `Math.Clamp(value, 0, 15)`. The method is `internal` so the
  test can call it.
- Fact check against the engine (TRX, `src/trx/game/rooms/floor_data.c`, `src/trx/game/rooms/geometry.c`):
  - `Room_ReadTriangulation` reads the second word of a triangulation entry as four corner values,
    `tilts[i] = (tilt_data >> (i * 4)) & 0xF`, so each is 4-bit unsigned, 0 to 15 (negated afterwards for ceilings).
  - The first word holds the two per-triangle offsets, bits 5-9 and 10-14, 5-bit signed (`M_DecodeSplit` sign-extends
    bit 0x10 and shifts by 8, one click).
  - `M_GetSplitTilt` takes each triangle's slope on X and Z from differences of the corner values and its height from
    its own offset; `M_GetTiltShift` turns the slope into a height at a point.
  - So a value outside 0..15 must become 0 or 15, and the fix is right. The signed clamp of the offsets
    (`TriangleCollisionGetSigned`, -16..15) was already right.
- Effect on levels: none in practice. The compiler measures corner values from the lowest floor corner (the highest
  ceiling corner), so they are never negative, and values above 15 still become 15 with the existing warning.

## BUG-03: the flat half of a diagonal step gets flat collision (TombEngine/Tomb-Editor#805)

Cause (checked in code): `RoomGeometry.BuildDiagonalSplitFace` draws the step half of a diagonally split floor or
ceiling flat at its apex, but both compilers wrote its collision as the main half moved by one constant
`DiagonalStep` (the difference at one diagonal corner). When the main half's two diagonal corners differ, the step half
got the main half's slope along the diagonal. On a diagonal wall the main half is the wall triangle, so a tilted wall
subdivision tilted the visible floor in front of the wall. A sector is affected exactly when it has a diagonal split
and the main half's two corners on the diagonal differ.

- TombEngine (`Compilers/TombEngine/FloorData.cs`): `RoomSectorShape` keeps a step per diagonal corner
  (`DiagonalStepAtXn`, `DiagonalStepAtXp`) instead of one, so the step half's plane goes through its own three drawn
  corners. The plane building moved from `BuildFloorDataCollision` into `RoomSectorShape.GetSplitPlane` (same points,
  same order), and `GetPlane` is static. The struct is `internal` for the tests.
  - Engine check (TombEngine source): the loader reads two independent float planes per surface
    (`Specific/level.cpp` around 1120-1134, `ConvertFakePlaneToPlane`), and heights come from the plane of the
    triangle the point is in (`floordata.cpp`, `GetSurfaceTriangleID`, `GetSurfaceHeight`). `IsSurfaceDiagonalStep`
    (`floordata.cpp` around 107-130) needs the surface split and the two planes' heights at the sector middle to
    differ; on a diagonal wall the wall plane is `-float.MaxValue`, so it differs; on a plain step the flat step
    plane is at the apex and the main plane at the middle of its diagonal, which differ unless the step crosses the
    main half (the case the engine's TODO already names). So an affected plain step whose apex lies between the
    heights of the main half's two diagonal corners (for example XnZn split, XnZp = 0, XpZn = 4, apex XpZp = 2) is no
    longer classified as a diagonal step by the engine; before, the constant step made the planes differ at the
    middle. `docs/compiler-fixes.md` lists this under what changes in existing levels.
  - The portal planes (`TombEngine/Rooms.cs`) already used the apex for the step half and are unchanged.
- Classic (`Compilers/FloorData.cs`, TR3 to TR5, TRNG, TRX targets): the encoding shares the four corner values, so
  both triangles see the same values at the diagonal corners.
  - Diagonal wall over a tilted subdivision: the corner values now describe the walkable step half (apex plus ghost
    offsets, the wall corner on the same plane) with no step, so the step half is exact; the wall triangle is still
    raised out of reach by the existing wall offset.
  - Plain diagonal step (no wall) on a sector that slopes along the diagonal: not representable. The output is as
    before (main half exact) and `BuildFloorDataCollision` reports "Diagonal floor/ceiling step in room '...' at ...
    is on a sector that slopes along the diagonal ..." for games with triangles. On TR1/TR2 a plain step is unchanged
    and gets no warning.
- TR1 and TR2 (and the base floor data of TR1X and TR2X, which `BuildFloorDataForSector` builds for
  `GameVersion.Native()`): the diagonal-wall reshaping in `RoomSectorShape` runs for every game, so these change too.
  They write one quad slope per surface from the corner values; on a diagonal wall over a tilted subdivision the
  quad is now flat at the apex, as the walkable half is drawn, instead of the wall subdivision's tilt (for example a
  TR2 XnZn wall with floor corners 0 except XnZp = -2 wrote a tilt of -2 on X; it now writes a flat tilt), and the
  sector floor or ceiling height from `GetBalancedRealHeight` can change with it. This is kept on purpose: it is the
  same fix (the visible floor in front of the wall is flat), and gating it on games with triangles would leave a
  slope under a floor drawn flat.
  - `RoomSectorShape`, `BuildFloorDataCollision` and `GetBalancedRealHeight` are `internal` for the tests.
- Nullable: the touched structs sit in scoped `#nullable enable` / `#nullable restore` blocks, as BUG-01 did in these
  legacy files. The TombEngine `BuildFloorDataCollision` is outside the block: its only change is that it calls
  `GetSplitPlane`, and enabling nullable there would flag its existing `portal = null` flow.

### Unaffected sectors compile to the same bytes

Checked with a throwaway differential test (not committed, since it carried a copy of the old code): 400,000 random
sectors (random corner heights in whole and partial clicks, all five split values, both split directions, walls and
floors, every portal type, with and without a ghost block, floors and ceilings) through the old and the new
`RoomSectorShape` of both compilers. Every sector that is not affected (about 257,000 TombEngine and 300,000 classic)
gave equal fields (heights, steps, `IsSplit`, `IsFlat`, `Min`, `Max`, the split, wall and portal flags) and, for
TombEngine, bit-identical planes. As the classic collision words, the sector floor and ceiling heights and the wall
offsets are computed only from those fields, the classic floor data is identical too. There is no golden of compiled
level output in the repository, so no golden changed.

## Tests (run on Linux)

`Tools/CloudSession/run-tests-linux.sh TombLib.Tests`: 469 passed, 99 failed, 8 skipped; every failure is in
`Tools/CloudSession/linux-test-baseline.txt` (WPF or Windows). The 12 new tests below pass; none needs Windows. The
full solution builds on Linux with 0 errors and no new warnings in the touched files.

- `Tests/TombLib.Tests/LevelData/Compilers/TriangleCornerValueTests.cs` (BUG-02): in-range values are kept without a
  warning; above 15 clamps to 15 and below 0 to 0, each with a warning.
- `Tests/TombLib.Tests/LevelData/Compilers/DiagonalStepCollisionTests.cs` (BUG-03), for TombEngine and TR4, floors
  and ceilings, all four splits. Each builds a room in code, builds the editor geometry and checks every corner of
  every drawn floor and ceiling triangle of the sector against the collision: the TombEngine plane of the triangle the
  engine would pick, or the TR4 floor data read the way TRX reads it (`Infrastructure/ClassicSurfaceReader.cs`, a port
  of `Room_ReadTriangulation`, `M_GetSplitTilt`, `M_GetTiltShift` and the tilt entry).
  - A diagonal wall whose floor and ceiling subdivisions are tilted: the walkable half matches, no warnings. Also run
    for TR2, where the compiler writes one quad slope per surface.
  - A diagonal step on a sector sloping along the diagonal: TombEngine matches on both halves; TR4 matches on the
    main half and warns once for the floor and once for the ceiling, naming room and position.
  - A diagonal step on a level diagonal, and surfaces without a step (a level split, a quad slope, a surface folded
    along each diagonal): both halves match, no warnings.
  - With the old behavior put back (checked by hand), the wall test fails for TombEngine, TR4 and TR2, the sloped-step test
    fails for TombEngine, and the TR4 sloped-step test fails on the missing warnings.
- `Tests/TombLib.Tests/Infrastructure/CollectingProgressReporter.cs`: collects compiler warnings for the tests.

## Check by hand on Windows

- TombEngine: a level with a diagonal wall whose floor subdivision is tilted down at one end (Q/A on the wall's
  floor), as in issue #805. Before: Lara slides on the flat-looking floor in front of the wall. After: she stands
  still. Also check that she still slides off a real diagonal step (the engine's diagonal step deflection) and that a
  diagonal step with an ordinary flat main half behaves as before.
- TR4 (and TRNG if at hand): the same diagonal wall; Lara should no longer slide in front of it. Then a diagonal floor
  step (not a wall) whose main half slopes along the diagonal: compiling shows the new warning naming the room and
  sector, and the level plays as before.
- TR2: the same diagonal wall; the floor in front of it should be flat in game (before, it had the wall
  subdivision's tilt).
- A larger existing level of each engine with no such sectors: the compiled file should be byte-identical to one
  compiled before the change (for TombEngine, leave out bytes 8 to 11 of the header, the per-run machine name hash).

## Not verified

- No level was compiled or played; the apps cannot run on Linux.
- TR3, TR5 and TRNG engines were not read; the encoding check is against TRX, which shares the triangle code of the
  later engines. The test reader ports TRX.
- A diagonal wall sector with a ghost block: the step half takes the ghost offsets at its corners (as before for
  unaffected sectors), not checked in game.

## Left out

- Steps whose two halves cross along the diagonal, and any change to the render, pathfinding or the editor.
- TRX targets: the TRX triangulation path compiles only split surfaces, so an affected plain step that the old shape
  considered unsplit gets no warning there (it compiles as before).
