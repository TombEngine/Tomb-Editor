# CF-PP: floor and ceiling portal planes merged by slope only

Item: `docs/compiler-fixes.md`, CF-PP. Floor and ceiling portal planes were merged by slope only, ignoring their
height, in both the classic and the TombEngine compiler.

No agent commands: the item is compiler code only.

## Finding

It is a bug, a regression, not a design choice.

- History: `PortalPlane` came in with a21c13171 (2017, "Improve portal code generation for floor and ceiling to
  handle none flat portals") as `short SlopeX; short SlopeZ; int Height` under `Pack = 2`: eight bytes, so
  `FastEquals` (`*(ulong*)&first == *(ulong*)&second`) compared the whole plane. d91eb6400 (2024-01-26, "short ->
  int", the switch of sector heights to 32 bits) widened the slopes to `int` and left the struct layout and
  `FastEquals` as they were. From then on the eight bytes are `SlopeX` and `SlopeZ` only, and `Height` is never
  compared. The TombEngine compiler had the same struct and got the same change in the same commit.
- Effect: `AddPortalPlane` puts every portal sector whose plane has the same slopes as an earlier one into that
  plane's rectangle, and `ConvertFloorCeilingPortal` evaluates the quad corners from the first plane's height. Flat
  sectors at two heights in one floor or ceiling portal therefore got one quad at the height of the first sector
  (row by row from negative Z); sloped sectors with the same tilt at different heights likewise.
- How the engines use the quads: each room portal is its own entry (adjoining room, normal, four vertices), and the
  compilers already write several for one portal of the editor (one per plane), so the engines need no single
  bounding plane per portal. The classic engines (and TRX) test a portal for facing the camera with its normal and
  its first vertex, then clip the room beyond to the screen rectangle of its four vertices. A quad above or below its
  sectors can therefore fail the facing test or give a clip rectangle that cuts off the room beyond. TombEngine joins
  all quads of one adjoining room and direction into one flat box (`MergePortals`: the lowest point of a floor
  portal, the highest of a ceiling portal), so there the wrong heights moved the box.

## Commits

1. **Share the portal plane of the room compilers** (move only). The two identical private `PortalPlane` structs
   become one internal `TombLib/TombLib/LevelData/Compilers/Geometry/PortalPlane.cs` (namespace
   `TombLib.LevelData.Compilers.Geometry`), members unchanged; the classic `Rooms.cs` loses its now unused
   `System.Runtime.InteropServices` using. Goldens byte-identical (checked: only the new tests of commit 2 failed).
2. **Compare floor and ceiling portal planes by height too** (the fix). `PortalPlane` is a `readonly record struct`
   with value equality over `SlopeX`, `SlopeZ` and `Height`; no `StructLayout`, no unsafe code. `AddPortalPlane` in
   each compiler compares with `==` (a one-line change in each file; the call sites are unchanged). New test
   `Tests/TombLib.Tests/LevelData/Compilers/FloorCeilingPortalPlaneTests.cs` and a new entry in
   `docs/compiler-fixes.md`.

3. **Keep one TombEngine mirror plane per tilt of a floor or ceiling portal** (review fix). The TombEngine compiler
   made a classic mirror for each quad. With quads per height, a mirror with a step in it would get a mirror plane per
   height. In the TombEngine source, `Renderer::CollectMirrors` (`RendererFrame.cpp`) takes every enabled mirror of
   the camera's or Lara's room, and `DoRenderPass` (`RendererDraw.cpp`) draws the reflected Lara, moveables, statics
   and sprites once per mirror with only a reflection matrix (`Matrix::CreateReflection` of the plane,
   `level.cpp` `LoadMirrors`), with no clip to the mirror's area: each reflection would show once per height. The
   mirrors are now made after the quads, in `AddFloorCeilingMirrors`: one per tilt, through the plane of the first
   sector with that tilt over the rectangle of all sectors with that tilt. That is exactly what the compiler made
   before the fix (checked: the test level below gives the same two mirror planes at the move commit and after this
   commit, `<-64, -1, 0, -1024>` and `<0, -1, 0, -256>`; at the fix commit it gave six). The quad corners and normal
   moved into `GetFloorCeilingPortalQuad`, shared by the quads and the mirrors (the dead `Vector3 n` and its "TEST"
   comment went with the move); `PortalPlane.HasSameTilt` compares the slopes.

## Tests

`FloorCeilingPortalPlaneTests` builds a room over another joined by a floor portal of 3 by 2 sectors: one row rising
toward positive X by one click per sector from 1, 0 and 4 clicks (same tilt, three heights), one row flat at 1, 0 and
2 clicks; the room below has a matching ceiling. It compiles the level and checks:

- TR4 and TR2: every sector of the opening lies, at all four corners, on a portal quad of the room above (floor) and
  of the room below (ceiling, one unit above the surface). Before the fix: 2 quads, sector 2,1 on none.
- TombEngine: the joined floor portal is at the lowest point of the floor (0), the ceiling portal one unit above the
  highest point (5 clicks). Before the fix: at 1 click and 4 clicks.

All three failed before the fix and pass after it.

- TombEngine mirror: with the floor portal a classic mirror, the room above gets two mirror planes (one per tilt, not
  six), the flat one in the floor of the first flat sector. It fails at the fix commit (six planes) and passes at the
  move commit and now.

Run on Linux at the final commit:

- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests`: 856 passed, 99 failed, none outside
  `linux-test-baseline.txt`. Every compile golden (`TheCompiledSectionsOfEveryClassicVersionAreWhatTheGoldenSays`,
  `TheCompiledSectionsAreWhatTheGoldenSays`), room vertex golden, TombEngine collision golden and pathfinding golden
  passed unchanged. At the move commit the same run had only the two new test methods as new failures.
- `TombEditor.Core.Tests` and `TombEditor.Tests` through the run script: no failure outside the baseline.
- `dotnet test Tests/TombLib.Data.Tests -c Debug -p:Platform=x64`: 78 passed.
- Full solution build: 0 errors, no warnings in the touched files.

## What changes in existing levels

Only floor and ceiling portals whose sectors have the same tilt at more than one height (typically a flat opening
with a step in it). Classic: one quad per height instead of one shared quad, so such a room has more portals. TombEngine:
the joined quad sits at the true lowest or highest point. TombEngine classic mirrors compile as before.
No level of the golden corpus has such a portal, so no golden was regenerated.

## Check on Windows

- Run the `WindowsGolden` category of `TombLib.Tests`
  (`TheCompiledFilesOfEveryClassicVersionAreWhatTheWindowsGoldenSays`,
  `TheCompiledFileIsWhatTheWindowsGoldenSays`, `TheFileWithTexturesCompressedByDirectXTexIsWhatTheWindowsGoldenSays`):
  they must be unchanged, since no corpus level has a portal the fix changes. Do not regenerate them.
- Run `FloorCeilingPortalPlaneTests` (it also runs on Linux; all four pass there).
- By hand: make a floor portal whose upper floor has a step of two clicks inside the opening (and the matching ceiling
  below), compile it for TR4 and for TombEngine, and in the game look through the opening from above and from below,
  with the camera between the two heights: the room beyond is drawn whole and does not flicker or get cut off.
- By hand, TombEngine: make that floor portal a classic mirror and stand Lara on it: she is reflected once, not once
  per height.

## Not verified

- No engine was run. The engine behaviour above is read from how the engines use portals (facing test, clip
  rectangle), not observed.

## Left out

- `AddPortalPlane` is still a private method in each compiler (identical copies). It was kept in place, with only its
  comparison changed, so the parallel work that adds portal planes of detached step halves to the same methods merges
  easily; sharing it belongs with the hygiene of the room compilers.
- Nothing else in `Rooms.cs` was touched (the unused `Vector3 n` and the "TEST" comment in `ConvertFloorCeilingPortal`
  stay).

## Found in passing (not fixed)

- The normal of a sloped floor or ceiling portal looks wrong in both compilers since sector heights became world
  units. It is built as `(-SlopeX, 4, -SlopeZ)` (floor `-4`), which was right while the slopes were in clicks per
  sector (four clicks per sector). The slopes are now in world units per sector, so the Y part should be one sector
  (1024), not 4: a floor rising one click per sector gets the normal `(-64, -1, 0)` instead of a vector along
  `(-1, -4, 0)`, nearly level instead of nearly vertical. The engines test whether a portal faces the camera with this
  normal, so sloped floor and ceiling portals may be culled wrongly; flat portals are not affected. It changes the
  compiled bytes of every level with a sloped floor or ceiling portal and needs an in-engine check against TRX and the
  original engines, so it is outside this item.

## Library candidates (IDEKit)

None.
