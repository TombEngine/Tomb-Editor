# PORT: floor, ceiling and wall portals checked against the engines

Item: `docs/compiler-fixes.md`, PORT. The room portals of the classic and the TombEngine compiler, checked against what
TRX, the original TR3 and TR4 engines (tomb3-legacy, tomb4-legacy) and TombEngine expect of them.

No agent commands: the item is compiler code, tests and documentation only.

Engine sources read (file and line in `docs/portals.md`): TRX 674c77e, TombEngine ca19e7d, tomb3-legacy 837015a,
tomb4-legacy a0620f4. TRX is taken as the source of truth for the classic engines; the legacy code is background.

## What was built

1. **Lock the compiled portals with a golden level and an engine oracle.** A new `Portals` compile level
   (`Tests/Shared/Characterization/CompileLevels.cs`): a hall over a pit joined by a floor portal of twelve sector
   shapes (flat, sloped along X, along Z, both, triangles of both splits, a twisted sector), two ramps whose ceiling
   and floor portals are classic mirrors, and a hub with four wall portals (one a mirror, one to a room 512 units
   lower, one to a room with a sloped floor). New goldens `Portals.classic.txt`, `Portals.vertices.txt`,
   `TombEngine/Goldens/Portals.tombengine.txt`, `Portals.collision.txt`; the TombEngine description now writes each
   mirror in full. New `PortalOracleTests`: the facing test of each engine (classic: normal dot (v0 - camera) < 0;
   TombEngine: normal dot (camera - v0) >= 0) against the plane of the corners, for cameras all around each portal;
   that every open part of a floor or ceiling opening lies on a portal; the one-unit boundary between the rooms.
   The rows the compilers got wrong at that commit were left out of the oracle and came in with their fixes.
2. **Share one portal builder between the room compilers** (byte-identical; every golden unchanged).
   `Compilers/Geometry/PortalBuilder.cs` builds the wall quads and the floor and ceiling quads of both compilers;
   `PortalRules` (abstract), `ClassicPortalRules` and `TombEnginePortalRules` say the length of a sector in the units of
   the plane heights (4 clicks, 1024 world units), how a sector height becomes a plane height and how a plane height
   becomes a world height. `PortalQuad` and `PortalPlaneArea` are the results. The classic `Rooms.cs` keeps the
   conversion to the room's vertex frame and the portal list; the TombEngine `Rooms.cs` keeps its portal records,
   mirrors and `MergePortals`.
3. **Stand the normal of a sloped TombEngine portal on the portal** (fix). The TombEngine compiler built the normal of a
   sloped floor or ceiling portal from slopes in world units with a rise of 4 (the classic click count), so the normal
   lay almost flat. TombEngine culls with the stored normal (`RendererFrame.cpp:357-393`) and builds mirrors from it.
   The rise is now one sector in world units; the mirror distance is computed in integers from the plane.
4. **Lean the normal of a sloped ceiling portal with the ceiling** (fix, all engines). A ceiling portal's normal had
   the X and Z parts of the floor's normal; TRX recomputes it from the corners and logs "Fixed room %d, portal normal
   %d" for exactly this (`level/sections/rooms.c:224-283`); tomb3 and tomb4 culled such a portal from the wrong side.
5. **Face a joined TombEngine floor or ceiling portal straight up or down** (fix). `MergePortals` joins every quad of
   one adjoining room and direction into one level box but kept the normal of the first quad; a sloped first quad
   left a tilted normal on a level box. The joined normal is now (0, -1, 0) for a floor and (0, 1, 0) for a ceiling,
   and the portal remapping follows the new normal.
6. **Give both triangles of a twisted portal sector a portal plane** (fix). The open planes of a floor or ceiling
   portal asked `SectorSurface.IsQuad2` with its corners in the wrong order, so a twisted sector (two triangles,
   corner heights such as 2, 0, 2, 0) counted as one quad and one triangle got no portal. Found by the coverage
   oracle.
7. **Describe what each engine expects of a compiled portal.** `docs/portals.md` (engine expectations with file and
   line, what the builder writes, where TRX and the legacy engines differ, what was fixed and what was kept);
   `docs/tomblib.md` links it.

Every fix has its own commit, its failing oracle rows first, its golden change through `TE_UPDATE_GOLDENS=1` and an
entry in `docs/compiler-fixes.md` (with what changes in existing levels). No fix changes an ordinary flat portal: a
flat portal's normal is the same before and after each fix (the scale fix only shortens to the same unit normal, the
ceiling sign fix has no X or Z part to turn, the joined normal was already straight for a flat first quad), so all
fixes stay on the branch.

## TRX and the legacy engines

They agree on what a portal is and how it is culled (same facing test, same room membership: a point at or below the
floor is in the room below, above the ceiling in the room above). They differ in three places, all in
`docs/portals.md`:

- TRX recomputes a floor or ceiling portal's normal from its corners; tomb3 and tomb4 use the stored one. With fix 4
  the stored normal is the one TRX computes (checked for every classic portal of the Portals level, all classic
  versions), so the engines now agree on levels compiled from here on. Levels compiled before differ: TRX fixed their
  sloped ceiling portals at load, the original engines culled them from the wrong side.
- tomb3 and tomb4 skip a portal beyond the far plane; TRX does not. Not a compiler matter.
- TRX reads the Y part of the normal to tell wall portals from floor and ceiling portals. The compilers write Y = 0
  for every wall portal and never for a floor or ceiling portal.

TombEngine works in world units (room position Y = 0, portals in world coordinates) and joins floor and ceiling quads
into one box; it was checked against its own rules.

## Tests run on Linux

At the final code commit (the commits after it are documentation only):

- `PortalOracleTests`: 68 passed. Each fix's rows failed before the fix and pass after it.
- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests`: 947 passed, 99 failed, no failure outside the baseline
  (every compile golden, room vertex golden, collision golden, pathfinding golden and `RepositoryHygieneTests` pass).
- `TombEditor.Core.Tests` and `TombEditor.Tests` through the run script: no failure outside the baseline.
- `dotnet test Tests/TombLib.Data.Tests -c Debug -p:Platform=x64`: 85 passed.
- Full solution build: 0 errors, no warnings in the touched files.
- After the refactor commit the `Compilers` tests (205) passed with every golden byte-identical.
- After the review fix that turned on `#nullable enable` in the TombEngine `Rooms.cs`: the `Compilers` tests of
  `TombLib.Tests` 232 passed, 0 failed, 33 skipped (WindowsGolden); the full solution build has 0 errors and no
  warnings in that file.

## Review fixes

- The TombEngine `Rooms.cs` now has `#nullable enable`. Its five warnings are fixed: `SetNormal` re-adds the remapping
  key only when the editor portal is found; the light loop uses a type pattern; and imported geometry takes its
  material's texture once, throwing an `InvalidOperationException` that names the geometry when the material has no
  texture. Such a material (an untextured mesh imported with "process untextured geometry") already failed the
  compile with a `NullReferenceException` on the same lookups, so only the message changes.
- `docs/compiler-fixes.md`, twisted sector entry: says that a one-triangle connection moves the portal to the open
  triangle's plane instead of adding one, and which plane the old code wrote for each split direction.

## Not verified

- Nothing was run in an engine: the culling, the mirrors and the TRX load warning are checked only against the engine
  sources through the oracle.
- The `WindowsGolden` compile goldens (whole level files) cannot be written or compared on Linux.

## Check on Windows

- Run the `WindowsGolden` category of `TombLib.Tests`. The `Portals` level is new: write its goldens
  (`Portals.classic.windows.txt`, `Portals.tombengine.windows.txt`) with `TE_UPDATE_GOLDENS=1`, review and commit
  them. If Windows goldens of `DetachedHalves` were written before this branch, they change (sloped ceiling portal
  normals, classic and TombEngine; TombEngine portal normals and mirror): regenerate and review them. No other level's
  Windows golden may change.
- In game, compile a level with a floor portal and a ceiling portal over sloped sectors (one slope along X, one along
  both axes, a triangle and a twisted sector), and look through each opening from above, from below and from the side
  at a shallow angle:
  - in TRX: the room beyond is drawn whole, no flicker or cut-off, and the TRX log has no "Fixed room ..., portal
    normal ..." warning for the level;
  - in the original TR4 (and TR3) engine: the same, in particular for the sloped ceiling portal seen from below;
  - in TombEngine: the same for the sloped openings and for an opening that mixes flat and sloped sectors (one joined
    portal).
- In TombEngine, make a sloped floor portal and a sloped ceiling portal classic mirrors and stand Lara on and under
  them: the reflection is in the plane of the slope (not in a near-vertical plane), drawn once.

## Left out

- The TombEngine joined portal stays one level box per adjoining room and direction. A camera of the owning room lower
  than a sloped opening on a raised part of the floor is behind the box while it can see the upper side of the slope.
  Changing it is a design decision for TombEngine, not something its code proves wrong (`docs/portals.md`, "Fixed,
  and kept as it is").
- The quad of a triangle sector covers the whole sector (its plane extended); larger than the opening, it only draws
  more. Kept.
- `MergePortals` stays in the TombEngine `Rooms.cs`: it is TombEngine's rule, not shared geometry.
- Diagonal steps are left to `DiagonalStepCollisionTests` and the `DetachedHalves` goldens; the oracle does not cover
  them.

## Found in passing

- A classic portal vertex outside the range of a `short` saturated through the old float path and now wraps through
  `int`. The two differ only for a vertex more than 32767 units from its room's origin, which the goldens never reach;
  such a vertex is wrong either way.
