# Enemy pathfinding data: the generator against the engines

Tomb Editor builds the enemy pathfinding data of a level (boxes, overlaps and zones) with one generator for every
engine: `TombLib/TombLib/LevelData/Compilers/Pathfinding/PathfindingGenerator.cs`. What the engines do differently is
in `ClassicPathfindingRules.cs` (TR1 to TR5, TRNG and TRX) and `TombEnginePathfindingRules.cs` next to it. The
compilers turn the result into the level format in `Compilers/Pathfinding.cs` and `Compilers/TombEngine/Pathfinding.cs`.

This page lists where the generator and the engines disagree, read from the engine sources: TRX (LostArtefacts) for the
classic engines and TombEngine for TEN. None of it is fixed in the generator: each fix changes where enemies go in
existing levels, so it is a deliberate change of its own. The golden tests in
`Tests/TombLib.Tests/LevelData/Compilers/Pathfinding/` hold the current output; a fix updates them on purpose.

Paths: Tomb Editor paths are relative to `TombLib/TombLib/LevelData/Compilers/`. TRX paths are relative to
`src/trx/game/` of the TRX repository, TombEngine paths to `TombEngine/` of the TombEngine repository. Line numbers refer
to TRX commit 674c77e and TombEngine commit ca19e7d; the function names are stable.

## How the engines use the data

- **Boxes** are rectangles of sectors with one floor height. A sector points to its box. Boxes with the box flag of a
  sector (pushable blocks) are one sector each and blockable.
- **Overlaps** list, for each box, the boxes an enemy can step to. TR4 and later mark an overlap that takes a jump or
  a monkey swing (TRX `pathing/box.c:13-20`, `M_GetOverlapFlags` at `pathing/box.c:43-47`; TombEngine
  `Game/control/box.h:90-93`); TombEngine also marks the overlaps an amphibious enemy may take.
- **Zones** number the boxes so that boxes with the same number are connected for one kind of enemy. An enemy only
  searches the boxes of its own zone (TRX `LOT_CreateZone` in `pathing/lot.c:203-228` and `Box_SearchLOT` at
  `pathing/box.c:228`; TombEngine `CreateZone` in `Game/control/lot.cpp:497` and `CanExpandToBox` at
  `Game/control/box.cpp:1796`). The search then checks each step against the enemy's own step and drop (TRX
  `pathing/box.c:232-243`; TombEngine `Game/control/box.cpp:1803-1810`). So a zone that is too narrow keeps an enemy
  from a place it could walk to, and a zone that is too wide costs nothing but search time.

## Disagreements with the classic engines (TRX)

1. **TR1 to TR3 pick the zone by step height, not by kind of enemy.** TRX `Box_GetSetupZone`
   (`pathing/box.c:174-184`) takes ground zone `step / 256 - 1` (`BOX_ZONE`, `pathing/const.h:7`) before TR4, and the
   zone named in the enemy's setup from TR4 on (comment at `pathing/types.h:44-46`). The generator builds the four
   ground zones for the TR4 kinds (skeleton, basic, crocodile, human; `Pathfinding/ClassicPathfindingRules.cs:91-97`)
   for every version. In TR1 to TR3 the second ground zone serves enemies with a step of two clicks (`LOT_SETUP_JUMPER`,
   `pathing/lot.c:44-51`: apes, spiders, the armed snowmobile), but the generator builds it with a one-click step
   (`Pathfinding/ClassicPathfindingRules.cs:93`), so those enemies cannot path up or down a two-click step. The third
   ground zone would serve a step of three clicks, which no enemy has; the generator fills it with the crocodile rule.
2. **TR1 has two ground zones.** TRX reads two in TR1 and four from TR2 on (`Box_GetZoneCount`,
   `pathing/box.c:641-644`); `Tr1.cs:186-198` writes the first two, which matches. TRX copies the second into the fourth
   so that climbers work in TR1 (`level/sections/pathing.c:66-73`, with a TODO naming Tomb Editor), which gives
   climbers (step one sector) a zone built for a one-click step.
3. **Drops are deeper than steps; zones are symmetric.** The generator compares the absolute height difference with
   one limit (`Pathfinding/ClassicPathfindingRules.cs:89` and `:93-95`). The engines allow a drop larger than the step:
   the default and beast setups step one click and drop two from TR2 on, the quadruped steps one click and drops a
   sector (`pathing/lot.c:17-42`). A box reached only by a two-click drop is in another zone, so those enemies never
   take the drop.
4. **The fly zone is not used from TR3 on.** TRX ignores the fly zone of flyers from TR3 on
   (`use_fixed_fly_zone` in `pathing/lot.c:216-217` and `pathing/box.c:194-196`). The generator builds it anyway
   (`Pathfinding/ClassicPathfindingRules.cs:82-83`). In TR1 and TR2 it is used; the generator lets flyers cross every
   overlap, water rooms included.
5. **Monkey swings in the human zone.** The engine lets an enemy that can swing cross any height on an overlap with the
   monkey bit (`pathing/box.c:232-238`). The generator's human zone crosses any height into a box that has a monkey
   swing (`Pathfinding/ClassicPathfindingRules.cs:95`), whatever the overlap bit says and whether the box it leaves has
   one. The zone can be wider than the search; it is not narrower where the bit is set, because the bit needs both boxes
   to have a swing (`Pathfinding/PathfindingGenerator.cs:692-693`).
6. **The jump bit plays no part in the classic zones.** Jumps join boxes of the same height, so every ground zone takes
   them in (`Pathfinding/ClassicPathfindingRules.cs:93-95`, step 0); the engine refuses them later to enemies that
   cannot jump (`pathing/box.c:240-243`). Harmless, listed for completeness.
7. **The last box number of TR3 to TR5 is lost.** The box limit is 2048 (`Catalogs/Engines/TR3/Limits.xml:12`, same
   for TR4 and TR5; checked in `Pathfinding/PathfindingGenerator.cs:134`), so a level can get box 2047. From TR3 on a
   sector stores its box in eleven bits and 0x7FF means no box (TRX `level/sections/rooms.c:19` and `:356-362`), so the
   sectors of box 2047 have no box in the game. The limit would have to be 2047.
8. **Box flags.** TRX blocks every blockable box from TR3 on (`level/sections/pathing.c:45-50`), and in TR1 and TR2
   only the beast setup heeds blockable boxes (`pathing/lot.c:26-33`). The generator marks a box blockable when its
   sector has the box flag (`Pathfinding/PathfindingGenerator.cs:198-205`, written by `Pathfinding.cs:50-59`). This
   agrees; listed because the meaning differs by version.
9. **Steep floors.** Lara slides on a sector whose tilt is more than two clicks (`MAX_SLOPE`, `rooms/const.h:9`, used in
   `rooms/geometry.c:65` and `collision/common.c:902-992`). The generator calls a floor steep when edges of the sector
   rise by three clicks or more in one of several patterns (`IsSteep`, `Pathfinding/PathfindingGenerator.cs:532-556`).
   Before TR3 a steep floor makes a slope box that no ground zone enters; from TR3 on a dry steep floor gets no box at
   all (`Pathfinding/ClassicPathfindingRules.cs:49-55`). The engines have no slope flag on boxes, so the difference is
   only where the edge test and the tilt test disagree (a sector with one corner raised, for example); not measured.

## Disagreements with TombEngine

1. **Drops in the skeleton and basic zones.** TombEngine's basic, skeleton and blockable enemies step one click and drop
   two (`InitializeSlot`, `Game/control/lot.cpp:214-229` and `:313-320`). The generator's skeleton and basic zones take
   a height difference of one click either way (`Pathfinding/TombEnginePathfindingRules.cs:84-85`), so these enemies
   never take a two-click drop between zones.
2. **The skeleton zone in TombEngine's own comment.** `ZoneType` says the skeleton zone "enables jump, also 1 block
   vault and fall" (`Game/itemdata/creature_info.h:12`), but skeletons step one click and drop two
   (`Game/control/lot.cpp:222-229`) and the generator's skeleton zone takes one click or a jump
   (`Pathfinding/TombEnginePathfindingRules.cs:84`). The engine comment disagrees with the engine code; the generator
   agrees with the code except for the drop (item 1).
3. **Flyers ignore their zone.** TombEngine gives a flyer every box of the level (`CreateZone`,
   `Game/control/lot.cpp:507-520`) and skips the zone test for flyers (`Game/control/box.cpp:1796`); flyers keep out of
   water by a height clamp at the water surface (`Game/control/box.cpp:1047-1060`). The generator builds a flyer zone
   that does not cross between water and dry boxes (`Pathfinding/TombEnginePathfindingRules.cs:70` and `:76-80`); it is
   written to the level and not read.
4. **Box water and shallow flags are not read.** The generator sets `BOX_WATER` and `BOX_SHALLOW`
   (`TombEngine/Pathfinding.cs:80`); TombEngine defines them (`Game/control/box.h:87-88`) and does not use them. They
   only shape the zones.
5. **Amphibious overlaps.** The engine lets an amphibious enemy take only overlaps with the amphibious flag
   (`Game/control/box.cpp:1800`). The flag (`IsAmphibiousTraversable`,
   `Pathfinding/TombEnginePathfindingRules.cs:99-100`) and the amphibious zone
   (`Pathfinding/TombEnginePathfindingRules.cs:87`) use different tests: the zone also takes any water box from a start
   box in water, and refuses a dry slope the flag allows. The zone can be wider than the search, and narrower on dry
   slopes.
6. **Water creatures in shallow water.** The water zone takes only boxes whose water flag matches the start box
   (`Pathfinding/TombEnginePathfindingRules.cs:79-80`); a box under water no deeper than one click has no water flag
   (`Pathfinding/TombEnginePathfindingRules.cs:39-47`). The engine keeps water creatures below the surface by height
   (`Game/control/box.cpp:1035-1046`), not by the flag; the two may disagree near the surface. Not measured.
7. **Steep floors.** TombEngine calls a floor steep by the angle of each triangle, 36 degrees by default
   (`DEFAULT_STEEP_FLOOR_SLOPE_ANGLE`, `Game/collision/collide_room.h:19`, set per triangle in
   `Specific/level.cpp:1121-1122`, tested in `Game/collision/Point.cpp:408-416`). The generator tests the edges of the
   whole sector for three clicks (`Pathfinding/PathfindingGenerator.cs:532-556`), which is 36.9 degrees along one axis;
   a sector with one steep triangle and one flat one can fall either way. Walking enemies do not enter a slope box
   (`Pathfinding/TombEnginePathfindingRules.cs:72-73`). Not measured.
8. **Blockable boxes** agree: the generator writes the flag TombEngine calls `BLOCKABLE` (`TombEngine/Pathfinding.cs:80`,
   named `Splitter` there) and the engine blocks all of them on load (`LoadBoxes`, `Specific/level.cpp:1781-1785`).

## Quirks the generator keeps from the original tools

Not engine disagreements, but places where the generator does not do what the level says. They are kept because the
goldens pin the output; each is a candidate fix.

1. **Ghost blocks are read as heights, not offsets.** The floor data adds a ghost block's corners to the sector's floor
   and only for a valid ghost block (`FloorData.cs:845-851`, `TombEngine/FloorData.cs:413-419`). The generator takes the
   ghost block's corners as the floor and its ceiling as the ceiling, valid or not
   (`Pathfinding/PathfindingGenerator.cs:413` and `:421`). The goldens do not show it because their ghost blocks stand
   on a floor at height 0.
2. **Classic water depth mixes frames.** The classic test of a water surface takes the ceiling with the room's height
   but the floor without it (`Pathfinding/ClassicPathfindingRules.cs:57-59`), so it is right only for rooms at height 0.
   TombEngine measures both with the room's height (`Pathfinding/TombEnginePathfindingRules.cs:39-47`).
3. **The monkey bit of an overlap can come from the last sector probed.** The overlap test clears the monkey state, then
   probes sectors, each of which sets it (`Pathfinding/PathfindingGenerator.cs:461` and `:631`); an overlap found by a
   jump or an edge test keeps the monkey state of the last sector probed (`:622`), not of the two boxes.
4. **Room bounds tested in world coordinates.** `NeedsClamping` compares world sector coordinates with the size of the
   room (`Pathfinding/PathfindingGenerator.cs:396-397`), so the probe only looks for a neighbouring room through
   portals when the coordinates fall outside the room's size from the origin of the map.
5. **TombEngine has no portal loop guard.** The classic walk through wall portals stops with a warning when it comes
   back to the room it came from (`Pathfinding/PathfindingGenerator.cs:351-360`); TombEngine's does not
   (`Pathfinding/TombEnginePathfindingRules.cs:49`), so a portal loop could hang the TombEngine compile. TombEngine also
   follows floor portals for a sector that needed no clamping (`ResolvesSectorOnlyAfterClamping`,
   `Pathfinding/PathfindingGenerator.cs:325-328`).
6. **The TombEngine jump test starts the second side in the other box's room** (`JumpProbeStartsBeforeGap`,
   `Pathfinding/PathfindingGenerator.cs:744`); the classic one starts in the first box's room.
7. **TombEngine stops filling a zone at a box without overlaps** (`ZoneEndsAtBoxWithoutOverlaps`,
   `Pathfinding/PathfindingGenerator.cs:822-828`): boxes still waiting on the stack get zones of their own, so connected
   boxes can end up in different zones. The classic fill skips such a box and goes on.
8. **Classic zone number 2047 is the "no zone yet" marker** (`Pathfinding/ClassicPathfindingRules.cs:71`): in a level
   with more than 2046 zones of one kind, the box that gets zone 2047 is numbered again by the next box. Only TR1 and TR2
   allow that many boxes.
9. **Duplicate boxes.** The classic generator keeps two boxes with the same rectangle and height apart when one is in
   water; TombEngine merges them and takes over the room and the water flags (`DuplicateBoxesMatchWater`,
   `Pathfinding/PathfindingGenerator.cs:132-156`). The classic box takes its water flag from the room the probe started
   in, TombEngine's from the room it ended in (`BoxWaterFromStartRoom`, `:187`).
10. **The monkey swing fix does not reach the generator.** Both compilers copy the monkey swing of the sector below a
    floor portal into their own sector copies before the generator runs (`Pathfinding.cs:22-34`,
    `TombEngine/Pathfinding.cs:35-48`), but the generator reads the level's sectors
    (`Pathfinding/PathfindingGenerator.cs:461`), going down the floor portals itself. The fix only feeds the floor data.

## Copied code in the compilers (follow-ups)

The classic and TombEngine compilers hold more copies of the same code. Each could move to one shared place the way the
generator did, with golden tests first.

| Code | Classic | TombEngine | Difference |
| --- | --- | --- | --- |
| Rooms reachable through portals (`GetAllReachableRooms`, `...Up`, `...Down`) | `LevelCompilerClassicTR.cs:375-440` | `TombEngine/LevelCompilerTombEngine.cs:357-422` | room list and portal list used |
| `FindBottomFloor`, `FindMonkeyFloor` | `LevelCompilerClassicTR.cs:442-457` | `TombEngine/LevelCompilerTombEngine.cs:424-439` | none |
| Monkey swing fix before pathfinding | `Pathfinding.cs:22-34` | `TombEngine/Pathfinding.cs:35-48` | none |
| Sound sources, cameras and sinks (`PrepareSoundSources`, `BuildCamerasAndSinks`) | `LevelCompilerClassicTR.cs:187-373` | `TombEngine/LevelCompilerTombEngine.cs:168-355` | output structures |
| Footstep sounds (`GetTextureSound`) | `Textures.cs:56-80` | `TombEngine/Textures.cs:20-44` | small |
| Floor data and collision (`BuildFloorData`, `BuildFloorDataCollision`) | `FloorData.cs` (most of the file) | `TombEngine/FloorData.cs` (most of the file) | large: units, triangles, materials |
