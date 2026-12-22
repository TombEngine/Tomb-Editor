# CS-3: compiler sharing step 3, floor data and collision

Item: `docs/tomblib-architecture.md` section 8, step 3. Share how a sector is read (shape, splits, portals) and the
plane math between `LevelData/Compilers/FloorData.cs` (classic) and `LevelData/Compilers/TombEngine/FloorData.cs`;
the encoders stay per engine. Both files are in `TombLib/TombLib` (TL-22 moved the data layer, not the compilers).

No agent commands: the item is compiler code only.

## Commits

1. **Lock the TombEngine collision planes bit for bit** (tests only). Before touching the code I checked what the G4/G5
   goldens compare on Linux:
   - classic floor data words: written in full (`floor data:` section of `CompiledOutput.Portable`), every classic
     version including the TRX triangulation (`trx sector edits`). Compared on Linux. Nothing to add.
   - classic compiled sectors (floor/ceiling clicks, room below/above, floor data index): a checksum of the exact
     integers in the room lines. Compared on Linux.
   - TombEngine collision (`TombEngineRoomSector.FloorCollision` / `CeilingCollision`): in the room lines, but the
     planes are written with four decimals; their exact bits are only in the whole-file checksum, which is Windows only
     (and not committed yet). So a sharing step could change a plane in its last bits unseen on Linux.
   - New `Tests/TombLib.Tests/LevelData/Compilers/TombEngine/TombEngineCollisionGoldenTests.cs` with goldens
     `.../TombEngine/Goldens/<Level>.collision.txt`: for every compile level (14, including ImportedGeometry), every
     sector's floor and ceiling split angle, portals and both planes, floats written with `"R"` (shortest round-trip
     text, negative zero kept). Ran five times on Linux without a difference.
2. **Share how the compilers read a sector's floor and ceiling** (the sharing step; all goldens unchanged).
   New folder `TombLib/TombLib/LevelData/Compilers/Collision/` (namespace `TombLib.LevelData.Compilers.Collision`):
   - `RoomSectorShape`: the one shape type (was a nested copy in each compiler). Heights with the ghost block, split
     direction, which triangle is a portal or a wall, `DiagonalStepAtXn`/`DiagonalStepAtXp`, `StepHalfIsApproximated`,
     `Max`/`Min`/`IsFlat`/`IsSplit`, `HasPortal`, and `Read(room, position, rules)` that takes the traversable portal
     types of the floor and ceiling (the code both compilers and `Trx.GetTriangulation` repeated). The TombEngine plane
     math (`GetPlane` for an unsplit surface, `GetSplitPlane` per triangle, the plane-through-three-points helper) is on
     it, with the exact same float operations.
   - `SectorShapeRules` (abstract, `Classic` and `TombEngine` instances) names the two real differences:
     `ToEngineUnits` (clicks via `WorldToClicks` for classic, world units for TombEngine) and `ReadDiagonalStep` (the
     step half of a diagonal step). `ClassicSectorShapeRules` and `TombEngineSectorShapeRules` hold the code of the two
     copies unchanged (docs/diagonal-halves.md: TEN step half flat at its apex with a step per diagonal corner; classic
     one `DiagonalStep` for both corners, the diagonal-wall flattening and the approximation flag).
   - `ShapeHeights`: the small record the step rule returns.
   - Both compilers use `Sector.IsFullWall` for the full-wall test (it is the same expression they each spelled out).
   - The classic encoder reads its single step through a private `DiagonalStep(shape)` (both corners have the same
     step under the classic rules).
   - `Tests/Shared/ClassicFloorData.cs` (reflection, because TombEditor.Tests has no InternalsVisibleTo) and
     `DiagonalStepCollisionTests` follow the new type.
   - `TombLibLayeringTests` gets a placement rule for `LevelData/Compilers/Collision/` (no renderer, drawing or NLog).
3. **Docs and notes**: section 8 status line, `docs/tomblib.md` (where the shared reading lives),
   `docs/compiler-fixes.md` pointer, this file.

## What was not shared, and why

- **Plane math on the classic side.** The classic triangle encoding writes four shared corner values and two per-triangle
  offsets (`t00`/`t01`/`t10..t13`), and a quad tilt for unsplit surfaces; it never builds a plane. The only plane math
  in the two files was TombEngine's, so "sharing" it means it now lives on the shared shape, where the triangles are
  defined. The classic t-value arithmetic stays in the classic encoder.
- **The encoders**: classic floor data words (collision, flags, triggers, packing) and TombEngine collision planes,
  portals and split angles, as the item says.
- **Triggers.** `GetTriggerParameter` is word-for-word the same in both files, and `BuildTriggers` /
  the trigger part of `BuildFloorDataForSector` are close. They read the object tables of each compiler (moveables,
  AI objects, cameras, sinks, flybys, script ids); sharing them needs those tables in a shared place, which belongs to
  the compile-driver step (section 8, step 6). The trigger words themselves differ by engine (type numbers, NG data).
- **Full walls next to portals.** Classic looks for a ceiling portal over a wall (`isWallWithCeilingPortal`, with its
  own area test and ladder rules); TombEngine scans the 3x3 neighbours for a ceiling portal and the room corners for a
  wall portal. Different algorithms writing different formats; left per engine (see below).
- `docs/diagonal-halves.md` still cites the old line ranges of `RoomSectorShape` in the two FloorData files (it says its
  line numbers are from when it was written); not edited, to stay out of the half-selection lane.

## Disagreements between the copies (for the owner, not fixed)

- **Split direction from rounded heights.** Classic reads the split direction (`SplitDirectionIsXEqualsZ`, which depends
  on the heights) from the surface converted to clicks; TombEngine from world units. With heights that are not whole
  clicks the classic compiler can split along the other diagonal than the editor draws. Kept as the classic height
  unit rule (`ToEngineUnits`).
- **The ghost block does not change the split direction** in either compiler: the direction is read from the surface
  without the ghost block, the heights with it. Same in both, kept; noted because the collision could split along the
  other diagonal than the ghosted shape suggests.
- **Full walls with portals** (above): the classic and TombEngine compilers decide differently which neighbouring
  portal a full wall leads through. Not compared in depth; a candidate for the rooms/driver steps.
- The known classic approximation (a step half on a sector that slopes along the diagonal) is kept as the named rule
  and still warns, as before.

## Tests run on Linux

- Full solution build: 0 errors, 963 warnings (the same count as the base commit; none in touched files).
- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests` with the `Compilers`, `Architecture` and
  `TriggerReferenceDeletion` tests: all pass, including the classic and TombEngine compiled output goldens (G4/G5,
  ImportedGeometry level included), the new collision goldens, the pathfinding goldens, `DiagonalStepCollisionTests`,
  `TriangleCornerValueTests`, `FloordataSequenceTests` and the layering tests.
- `newfail.sh` over TombLib.Tests, TombEditor.Core.Tests, TombIDE.Core.Tests, WadTool.Tests: no failure outside the
  Linux baseline.

## To check on Windows

- `TombLib.Tests`: the `WindowsGolden` category (`TheCompiledFile...WhatTheWindowsGoldenSays` for classic and
  TombEngine). Those goldens are not committed yet, so they end inconclusive until written; when they are written, write
  them from the base commit and from this branch and compare, or write them here (the sharing step changed no byte on
  Linux).
- `TombEngineCollisionGoldenTests` was written on Linux. The plane math is IEEE single-precision arithmetic and
  `Plane.CreateFromVertices`; it should give the same bits on Windows x64. If it does not, the Windows run is
  authoritative (section 5.3): regenerate there with `TE_UPDATE_GOLDENS=1` and say so.
- `TombEditor.Tests` `TransformedRoomsFloorDataTests` (uses `Tests/Shared/ClassicFloorData.cs`, changed here; needs WPF,
  in the Linux baseline). The same helper is exercised on Linux by `TriggerReferenceDeletionTests`.
- No UI to open: compile a level with diagonal steps, diagonal walls, ghost blocks and floor/ceiling portals for TR4 and
  TombEngine in Tomb Editor and play it if you want an end-to-end check; the goldens cover those shapes.

## Library candidates (IDEKit)

None: the item is suite compiler code.
