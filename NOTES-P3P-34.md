# P3P-34: compiling detached diagonal halves

Item: phases 3 and 4 of docs/diagonal-halves.md section 10, following sections 5, 7 and 9. Phase 3: the TombEngine
collision planes and portal planes of a detached step half, and the TombEngine pathfinding check. Phase 4: the classic
floor data of a detached step half (a step that is the same at both ends decodes exactly, a twisted step gives a warning
and the average), the TR1/TR2 tilt with a warning, and the unsigned clamp fix. Branch `agents/P3P-34`, cut from
`e566aae4a`. No UX (phase 5), no agent commands (phase 6), nothing in TombEditor. No command ids were added.

A step half "has heights of its own" when it is detached and its heights at the two diagonal corners are not both the
apex. A step half that is not detached, or detached at the height of its apex, reads as the flat step everywhere below,
so every level without a detached half compiles to the same bytes as before: the G4/G5 compiled-section goldens of
every classic version and TombEngine, the TombEngine collision goldens, the room vertex goldens, the texture packing
goldens, the object table goldens and the pathfinding goldens are unchanged at every commit (checked on Linux; a run
with `TE_UPDATE_GOLDENS=1` over all compile goldens rewrote every existing file with the same content).

## What was built

### Shared shape (TombLib/TombLib/LevelData/Compilers/Collision)

- `StepHalfShape` (new, static): `HasOwnHeights(surface)`; `RiseOverMainHalf(surface)`, how much higher the step half is
  than the main half at the two diagonal corners (lower X first); `Plane(surface)`, the step half's plane over the
  sector grid (height at the XnZn corner, rise per sector along X and Z), exact at its three corners and level for a
  flat step. All read `SectorSurface.GetHeight(corner, SurfaceHalf.Step)` and `GetStepDiagonal`, so an undetached half
  reads the apex.
- `StepHalfApproximation` (new enum): `None`, `SlopeOfMainHalf` (the old case: a flat step half on a main half that
  slopes along the diagonal), `AverageStep` (a twisted detached step). It replaces the bool
  `StepHalfIsApproximated` of `RoomSectorShape` and `ShapeHeights`.
- `RoomSectorShape` gains `StepHalfHasOwnHeights` and carries `StepHalfApproximation`. `ShapeHeights.Raise(corner,
  delta)` raises one corner.
- `TombEngineSectorShapeRules.ReadDiagonalStep`: one body for the four splits. The step at each diagonal end is the
  step half's own height there minus the main half's, so the second triangle (the step half when the split corner is on
  negative X, else the main half) gets the step half's real three corners. Ghost block offsets apply to both copies of a
  diagonal corner (the step is read without the ghost, the heights with it). The integer arithmetic is the same as the
  old per-split code for a flat step, so its planes are bit for bit the same.
- `ClassicSectorShapeRules.ReadDiagonalStep` (the named per-engine rule):
  - same step at both ends (and not a wall with own heights): written as before, exact;
  - a diagonal wall whose step half is not exact that way (a flat step on a main half sloped along the diagonal, as
    before, or any step half with heights of its own): the corner values describe the walkable half alone, now at its
    own three corners, with the wall corner on its plane; exact on every classic game, TR1/TR2 included;
  - a flat step on a main half sloped along the diagonal, not a wall: unchanged (the step taken at the end the compiler
    always took it from, `SlopeOfMainHalf`, the old warning);
  - a twisted detached step, not a wall: the rounded average of the two steps (`Math.Round`, away from zero), the main
    half exact, `AverageStep`.

### Classic floor data (Compilers/FloorData.cs)

- `ReportStepHalfApproximation` writes the warnings: the old one (unchanged text) for `SlopeOfMainHalf`; for
  `AverageStep` "Diagonal floor step in room 'R' at <x, z> has a step half that is not the same height above or below
  the other half at both ends of the diagonal. The engine writes one step for both ends, so its collision uses the
  average step."; and for TR1 and TR2, which write one tilt per surface, "... has a step half with heights of its own.
  The game writes one slope for the whole floor, so the collision of both halves is approximated." when the surface has
  a step half with heights of its own, is not a quad and is not a diagonal wall (whose tilt is the walkable half,
  exact). The TR1/TR2 warning reads the level's game version: TR1X and TR2X write the triangles in their TRX data, so
  their base floor data pass (compiled as TR1/TR2) does not warn.
- The tilt itself is unchanged code; for a detached step it is built from the shape heights as for a flat step.

### Portal planes (Compilers/Rooms.cs, Compilers/TombEngine/Rooms.cs)

- `ConvertFloorCeilingPortal` in both compilers: the four "flat at the apex" cases of a split surface became one case
  that takes `StepHalfShape.Plane`. A flat step gives the same plane as before (slopes 0, the apex); a detached one gives
  the step half's plane (the golden level below has a triangular floor portal through a tilted step half: its vertices
  follow the tilt).

### Pathfinding check (generator unchanged, preview stamp fixed)

- `PathfindingGenerator.GetHeight` reads the four stored corners of a floor (average and `IsSteep`), for every split, as
  the original tools did. The step half of a floor counts only through its apex, detached or not, so enemies see a
  detached floor step half as the flat step at its apex. A box has one height per sector; reading the halves would mean
  picking one height for two triangles and would change the boxes of every existing diagonal step too, so it was left
  as it is and documented as quirk 10 in docs/pathfinding.md. Diagonal walls are walls for the generator, so their
  tilted floor halves do not matter to it.
- The ceiling is read differently (found in review): `GetHeight` takes it from `SectorSurface.Max`
  (`PathfindingGenerator.cs:421`), and since P3P-1 `Max` includes a detached step half's own diagonal heights. It only
  decides where a water surface lies under a ceiling portal, but the generator does read it, so the preview cache stamp
  (`Pathfinding/Preview/PathfindingInputStamp.cs`) now hashes a surface's detached flag and, when detached, both values
  of `GetStepDiagonal()`. Before, changing only a detached ceiling's step half (the smart raise moves those heights)
  kept the stamp and the preview served stale boxes. Quirk 10 says so too. A stamp that changes more often than the
  output (a floor step half, a step half detached at its apex) only costs a rebuild.

### Unsigned clamp fix

- Already in the base: commit `496bf183c` ("Clamp triangle corner values of classic floor data to 0..15", BUG-02) made
  `TriangleCollisionGetUnsigned` use `Math.Clamp(value, 0, 15)`, with `TriangleCornerValueTests` and the entry in
  docs/compiler-fixes.md. Nothing was left to do, so there is no separate commit or golden change for it here. A
  detached step half cannot make a corner value negative: the values are still measured from the lowest corner of a
  floor (the highest of a ceiling).

### Nullability

- `#nullable enable` at the top of `Compilers/FloorData.cs` (its two `#nullable enable`/`restore` regions removed) and
  `Compilers/Rooms.cs`. Fixed with no change in behaviour: `Room? isWallWithCeilingPortal`, the trigger camera and the
  lights read with patterns, `TriggerParameterEncoder? _triggerParameters`, and the floor and ceiling portals of a
  sector read with `is PortalInstance` next to `HasPortal` (a traversable portal type always has the portal).
- `Compilers/TombEngine/Rooms.cs` (four lines changed in the portal switch, one `using`) was left without the directive:
  enabling it raises two warnings in the imported geometry code, where `Material.Texture` is nullable and is
  dereferenced (`texture.Texture.Image`); an imported material without a texture would throw there today, and the
  honest fix changes what such a level does. That belongs to its own change. No other warnings in the touched files.

## Tests

New, all in `Tests/TombLib.Tests` (run on Linux, all pass):

- `LevelData/Compilers/DiagonalStepCollisionTests` (extended; it reads the classic floor data back the way TRX does,
  through `Infrastructure/ClassicSurfaceReader`, and the TombEngine planes, and compares them with the drawn
  triangles). The item and section 9 name `FloordataSequenceTests` for this, but that file tests the packing of floor
  data sequences; the decoding against the render lives here, so the cases went here.
  - `ADetachedStepHalfWithTheSameStepAtBothEndsMatchesTheRender` (TombEngine, TR4): main half sloped along the
    diagonal, step half one click off at both ends, floor and ceiling, four splits: both halves exact, no warning.
  - `ATwistedStepHalfIsExactInTombEngineAndTakesTheAverageStepInTheClassicEngines` (TombEngine, TR4): TombEngine exact;
    TR4 keeps the main half exact, warns once for the floor and once for the ceiling, and writes the step half with the
    average step (checked at its three corners).
  - `TheTiltedDetachedFloorInFrontOfADiagonalWallMatchesTheRender` (TombEngine, TR4, TR2): exact, no warning.
  - `TR2WarnsThatItCannotWriteADetachedStepHalf`: a flat step has no warning, a detached one has one.
  - `AStepHalfDetachedAtTheHeightOfItsApexCompilesAsTheFlatStep` (TombEngine, TR4, TR2; steps and walls): the same floor
    data, planes and warnings as the flat step.
  - Mutation check: with `RiseOverMainHalf` reading the apex instead of the step half, 5 of these fail (the wall cases
    on classic read the step half through their own path and still pass).
- `LevelData/Compilers/Pathfinding/Preview/PathfindingPreviewTests.TheCacheBuildsAgainWhenOnlyTheStepHalfOfADetachedCeilingChanges`:
  changing only a detached ceiling step half's diagonal heights, and joining it to its apex, both rebuild the preview
  (failed before the stamp fix).
- `LevelData/Compilers/Collision/StepHalfShapeTests`: the portal plane holds the three corners of a detached step half,
  and is level at the apex for a flat one, all splits.
- A compile level `DetachedHalves` in `Tests/Shared/Characterization/CompileLevels.cs`: for each split a step with the
  same step at both ends over a main half sloped along the diagonal, a twisted step, a diagonal wall with tilted floor
  and ceiling halves, a step half detached at its apex, and a ghost block over a detached step; plus two rooms joined by
  a triangular floor portal through a diagonal wall whose open halves tilt alike. Being in `CompileLevels.Names`, it
  gets new goldens from the existing golden tests: `Goldens/DetachedHalves.classic.txt` (every classic version: floor
  data words, sectors, portals and the warnings), `TombEngine/Goldens/DetachedHalves.tombengine.txt`,
  `TombEngine/Goldens/DetachedHalves.collision.txt` (every plane, exact floats) and
  `Goldens/DetachedHalves.vertices.txt`. Reviewed by hand: the warnings are where expected (TR1/TR2 on the detached
  non-wall steps, the average warning on the twisted steps of TR3 to TRNGCE and the TRX targets, the old warning on the
  rows detached at their apex, none for TombEngine), and the floor portal of the room `Upper` rises one click along X.

Run on Linux:

- `dotnet test Tests/TombLib.Data.Tests -c Debug -p:Platform=x64`: 78/78 pass.
- `TombLib.Tests` with `run-tests-linux.sh`, filter `LevelData.Compilers|Architecture|TriggerReferenceDeletion|
  RepositoryHygiene|RoomBuilder`: 203 pass, 31 skipped (the Windows-only goldens), 0 fail.
- `newfail.sh` (failures outside `Tools/CloudSession/linux-test-baseline.txt`): TombLib.Tests 870/1008 pass, 0 new;
  TombEditor.Core.Tests 94/143 pass (the rest skipped without Vulkan), 0 new; TombEditor.Tests 220/1555 pass (most need
  WPF), 0 new. TombEditor.Core.Tests on Lavapipe with `TOMBEDITOR_VK_VALIDATION=1`: 143/143 pass, the render tests
  included.
- After the review fixes: `TombLib.Tests` filtered to `PathfindingPreviewTests|DiagonalStepCollision|StepHalfShape|Golden|
  Pathfinding`: 158 pass, 31 skipped (Windows-only goldens), 0 fail; with the stamp change turned off, the new cache
  test fails.
- Full solution build: 0 errors; no warnings in the touched files.

## Check on Windows

Tools on a bare Windows machine: git, and the .NET SDK named in `global.json` (10.0.100, or a later 10.0 feature
band; the SDK installer includes the Windows desktop runtime the WPF projects need). Then follow "How to run the checks"
in docs/windows-checks.md.

- `TombLib.Tests`, category `WindowsGolden` (`TheCompiledFile...WhatTheWindowsGoldenSays`, classic and TombEngine):
  the new `DetachedHalves` level adds a row; its Windows golden is written there for the first time
  (`TE_UPDATE_GOLDENS=1`). The other rows must not change (no level without a detached half compiles differently).
- `TombEngineCollisionGoldenTests` and `RoomVertexGoldenTests` for `DetachedHalves` were written on Linux (IEEE single
  precision; should match). If they differ on Windows, run the same test at the base commit for another level first; if
  that differs too, the Windows run is authoritative: regenerate there and say so.
- `TombEditor.Tests` `TransformedRoomsFloorDataTests` (uses `Tests/Shared/ClassicFloorData.cs` through the shared shape;
  needs WPF).
- In a game (section 11 of docs/diagonal-halves.md, not verifiable here): no UI makes a detached half yet (phase 5);
  build one with a test level or a level saved by a later build. Then:
  - TR4/TRNG: a detached step with the same step at both ends over a sloped main half: Lara stands on both halves where
    they are drawn; a twisted step: the compiler warns and the step half is at the average step; a diagonal wall with a
    tilted floor half: no sliding, the floor follows the tilt.
  - TR2: the warning, and the tilt.
  - TombEngine: both halves collide where drawn; Lara's deflection off a twisted or steep detached step
    (`IsSurfaceDiagonalStep` uses the plane heights at the sector centre); enemies near a detached step half, which the
    pathfinding sees as the flat step at its apex.
  - A floor portal through a tilted open half of two stacked diagonal walls: the rooms stay visible through it, from
    every camera angle (see the TombEngine portal normal below: a tilted floor or ceiling portal may be culled wrongly).
    Before this item every split floor or ceiling portal was level; now one through a tilted open half is tilted.

## Not verified, left out

- In-game behaviour (above). The classic "constant step decodes exactly" is checked against the TRX decoder port
  (`ClassicSurfaceReader`), not a TR4 engine; TR5 and TRNG are assumed to read the same layout.
- Pathfinding reads detached halves as the flat step (by decision, above).
- `Room.IsIllegalSlope` (an editor overlay, TombLib.Data) still compares with the apex next to a detached half; it is
  editor analysis, left for phases 5 and 6 with the rest of the editor side.
- UX (phase 5) and agent commands and reports (phase 6).
- Seen while working, not changed:
  - The private `PortalPlane.FastEquals` of both compilers compares 8 of the struct's 12 bytes (the two slopes, not the
    height), so portal sectors with the same tilt at different heights may merge into one plane (suggested as a
    separate task).
  - The TombEngine `ConvertFloorCeilingPortal` builds the portal normal as `(-SlopeX, +/-4, -SlopeZ)`, copied from the
    classic compiler, where the slopes are in clicks per sector. TombEngine's `PortalPlane` slopes are in world units
    per sector, so the normal of any tilted TombEngine floor or ceiling portal is badly skewed (its Y should be
    `Level.SectorSizeUnit`; the mirror plane `W` next to it also reads only Y). Found in review. It predates the item,
    and fixing it changes the compiled bytes of existing levels with tilted portals, so it belongs with the
    `FastEquals` follow-up. This item makes it reach more portals: one through a tilted open half was level before.
  - The TR1X and TR2X sections of the goldens list each triangle warning twice (the existing `Ceilings` golden shows
    it for the old warning too; not investigated).

## Review fixes

- should: the pathfinding preview stamp missed a detached ceiling step half (above, "Pathfinding check"). Fixed, with a
  test; quirk 10 of docs/pathfinding.md and this file corrected.
- nit: `ReportStepHalfApproximation` built its message prefix for every floor and ceiling; it is now a local function
  called only when a warning fires.
- nit: the TombEngine portal normal (above) is noted, not fixed, and added to the in-game portal check.

## Library candidates (IDEKit)

None: the item is suite compiler code.
