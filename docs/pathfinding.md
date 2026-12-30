# Enemy pathfinding data: the generator against the engines

Tomb Editor builds the enemy pathfinding data of a level (boxes, overlaps and zones) with one generator for every
engine: `TombLib/TombLib.Compilers/LevelData/Compilers/Pathfinding/PathfindingGenerator.cs`. What the engines do differently is
in `ClassicPathfindingRules.cs` (TR1 to TR5, TRNG and TRX) and `TombEnginePathfindingRules.cs` next to it. The
compilers turn the result into the level format in `Compilers/Pathfinding.cs` and `Compilers/TombEngine/Pathfinding.cs`.

The same generator runs without a compile (`Pathfinding/Preview/`): `PathfindingPreview.Build` takes the rooms in the
order the compiler of the engine numbers them, so its boxes, overlaps and zones are the ones the level file gets (a test
holds it to the output of the compiler for every golden level and game version). It never reads the level during the
build: `PathfindingSnapshot.Take` copies what the generator reads, and the build works on the copy, so it can run on
another thread and be ended early. The copy takes 2 ms for a level of 35 rooms and 14 ms for one of 250 rooms of 20x20
sectors, the build of the same levels 0.2 s and 1.5 s to 7 s (a test level with many small steps). A build gives the last
preview back when nothing changed that the generator reads (`PathfindingInputStamp`): an input that is added to the
generator belongs in the copy and in the stamp too.

`EnemyReach` tells where one enemy gets to: the way between two sectors (`Find`), or every box it gets to from its place
(`FindAll`). It takes the limits of the enemy from `EnemyRules.Movements` and tests each overlap as the engines do; a test
compares it with a plain copy of the engine search on every golden level, for every kind of limits in the tables. A way that only leads through a sector with the box flag is an answer of its own, because the
engines block such sectors (item 8 of the classic engines, item 8 of TombEngine).

"Draw enemy reach" in Tomb Editor shows the answer of `FindAll` in the 3D view. `EnemyReachService`
(`TombEditor.Core/Pathfinding/`, one for each open level) remembers the last selected enemy and makes an
`EnemyReachPicture`: after a change of the level it waits until nothing is dragged and nothing has changed for 0.3 s, takes
the snapshot and builds in the background; another change ends that build. The floor turns gray at once when the
geometry, the enemy or a bridge changes. After a change of a property, which is mostly a trigger or the name of a room,
it only does when the stamp differs. The search and the shapes are made on the UI thread, in 20 to 35 ms for the 35
rooms and 0.1 to 0.2 s for the 250 when the enemy gets to nearly every sector. `EnemyReachFloorBuilder` turns the boxes
into triangles sector by sector, on the floor as it is drawn, because a box can cover sectors of several rooms and boxes
can overlap. `EnemyReachRenderer` draws them, and `EnemyReachText` says in words what is shown, in the label of the enemy while it is selected. The view never guesses:
an enemy that is not in `EnemyRules.Movements`, that has no limits there, that stands in no box, or a level that reaches
the box limit shows a text and no floor. The text also names what the view cannot know: movement that varies, links that
are missing because of the overlap limit, and ways of flying enemies through flooded rooms.

The steps that the text names (`EnemySteps`) are those that decide where the enemy gets to on dry land: the smaller one of
its own limit and the step that joins its zone (both in the tables below). Most enemies from TR2 on drop two clicks in the
game, yet the text says one: their zone joins floors by steps of one click, so a larger drop is only taken where a way with
smaller steps leads down there too. It shortens the way, or saves one over a sector with the Box flag. The text says that an
enemy goes on land and in water when the marked floor has both. The zones do not settle it alone: the crocodile zone of the
classic engines leads into water but not out of it, so it only joins a pool to its bank when the bank has a box with a lower
number, which comes from the order of the rooms. The crocodile and the rat of TR1 change their shape at the shore, but their
zone on land ends there, and the zone of the rat in water too.

The answer for a selected sector and the line round the floor take the floor that is seen at a sector (`SectorPlace`):
behind a doorway, and down through every opening, also one in half of a sector. The box of the upper sector itself can be
another one. Over a pool the classic engines have a box for the dry room and one for the water, and over a flip room the
upper room only has the box of the level without flips.

The enemy starts where the game looks for its box (`EnemyStart`): at the sector in the room of the enemy (tomb4
`CreatureAIInfo`, `game/box.cpp:139-142`). The game puts it in the room behind a doorway. Over an opening it falls or
swims down, and its room becomes the one below, but only through the half that it is over (tomb4 `GetFloor` and
`CheckNoColFloorTriangle`, TRX `M_IsPortalSolid` in `rooms/geometry.c`, TombEngine `FloorInfo::GetNextRoomNumber`). On
the solid half it stays in the room above, whose box there is still as low as the floor below: at a pool of the classic
engines, unless it is one click deep, an enemy that takes steps of one click gets nowhere from there, and the text says
so. TR1 and TR2 have no halves, so there the whole sector is open. An enemy in the middle of a sector is on the
diagonal: the half at the lower X has it, but in TombEngine the one at the higher X when the diagonal is X = Z
(`SectorRules.HasDiagonalXEqualsZAtHighX`). The game does not look for the room at the feet but above them
(`EnemyRules.RoomLookupHeight`): TR1 to TR3 two clicks, TR4 and TR5 32 units (tomb4 and tomb5 `CreatureAnimation`). So
in a pool of one click an enemy of TR1 to TR3 starts in the dry room above and goes on land, but one that swims is
looked up at its position itself and starts in the water. The source for TR1 to TR3 is TRX (`Creature_Animate`,
`creature/common.c`), not the original games. TombEngine looks at the middle of the body, which the view does not know;
it takes the room at the feet. That makes no difference where both rooms share a box: when the opening is as large as
the floor below and neither room has a flip room. A flat or tilted bridge that carries the enemy, with its surface at
the height of the enemy or under it, counts as the floor for this, so it keeps the enemy in the room above when the
surface there reaches up to the opening or nearly so. In TombEngine the high edge of a tilted bridge counts, because the
middle of the body is over it unless the bridge is steep or the enemy is low. For an enemy that swims it is the surface,
because it does not stand on the bridge. The engines compute the surface of a tilted bridge in their own ways
(`Bridges.DropAt`, `ObjectRules.HasBridgesOfAnyAngle` and `BridgeEdge`): the classic ones only know four directions, and
TombEngine slopes it to any angle. A custom bridge counts as flat, and the bridges of TRNG as those of TR4, because the
source for its own ones is not public. The view does not know other objects that carry an enemy, such as a closed
trapdoor or a raised block: it starts such an enemy on the floor below.

This page lists where the generator and the engines disagree, read from the engine sources: TRX (LostArtefacts) for the
classic engines and TombEngine for TEN. None of it is fixed in the generator: each fix changes where enemies go in
existing levels, so it is a deliberate change of its own. The golden tests in
`Tests/TombLib.Tests/LevelData/Compilers/Pathfinding/` hold the current output; a fix updates them on purpose.

Paths: Tomb Editor paths are relative to `TombLib/TombLib.Compilers/LevelData/Compilers/`. TRX paths are relative to
`src/trx/game/` of the TRX repository, TombEngine paths to `TombEngine/` of the TombEngine repository. The decompiled
sources of TR4 and TR5 are TOMB4 and TOMB5, with paths relative to `TOMB4/` and `TOMB5/`. Line numbers refer to TRX commit
674c77e, TombEngine commit ca19e7d, TOMB4 commit 4559318 and TOMB5 commit 0aeec3e; the function names are stable.

## How the engines use the data

- **Boxes** are rectangles of sectors with one floor height. A sector points to its box. Boxes with the box flag of a
  sector (pushable blocks) are one sector each and blockable. The floor is the one of the collision: the drawn
  floor with the offsets of a ghost block added (`Sector.GetCollisionSurface`), so enemies and Lara stand on the same floor.
  The floor portals are those of the collision too: a ghost block that closes one, from above or by the ceiling of the
  room below, is a floor with a box of its own. The engines know no ghost blocks: the sector is written without a room
  below, as over any solid floor, so an enemy stands there like Lara (tomb4 `GetFloor` and TRX `Room_GetSector` go down
  only through a pit room; TombEngine `FloorInfo::GetNextRoomNumber` only through the portal of the triangle).
- **Overlaps** list, for each box, the boxes an enemy can step into it *from*. The engines search from the target back to the
  enemy: the search starts with the target box, goes over the overlaps of each box it takes out, and tells every box it
  finds to go on to that box (TRX `M_UpdateLOT` and `Box_SearchLOT`, `pathing/box.c:84-123` and `:200-292`; TOMB4
  `UpdateLOT` and `SearchLOT`, `game/box.cpp:292-318` and `:204-290`; TombEngine `SearchLOT_BFS` in
  `Game/control/box.cpp:1840`). So an overlap of box A that names box B lets an enemy step from B to A. Nearly all overlaps
  come in pairs; a portal that is solid from one side only gives a single one. TR4 and later mark an overlap that takes a jump or
  a monkey swing (TRX `pathing/box.c:13-20`, `M_GetOverlapFlags` at `pathing/box.c:43-47`; TombEngine
  `Game/control/box.h:90-93`); TombEngine also marks the overlaps an amphibious enemy may take.
- **Zones** number the boxes so that boxes with the same number are connected for one kind of enemy. An enemy only
  searches the boxes of its own zone (TRX `LOT_CreateZone` in `pathing/lot.c:203-228` and `Box_SearchLOT` at
  `pathing/box.c:228`; TombEngine `CreateZone` in `Game/control/lot.cpp:497` and `CanExpandToBox` at
  `Game/control/box.cpp:1796`). The search then checks each step against the enemy's own step and drop (TRX
  `pathing/box.c:232-243`; TombEngine `Game/control/box.cpp:1803-1810`). So a zone that is too narrow keeps an enemy
  from a place it could walk to, and a zone that is too wide costs nothing but search time.

## Slopes and steps for each kind of enemy

The zones decide where an enemy can go; the engine search then checks each step of a path against the enemy's own step
up and drop. Neither engine has a slope test of its own: the classic boxes carry no slope flag, and TombEngine's box
flags are water, shallow, blocked and blockable only (the `BOX_*` flags in `Game/control/box.h`). So whether an enemy
crosses a slope is decided by the generator alone: by the box a steep floor gets, and by the steps between the boxes of
a gentle one.

**Steep floors.** The generator calls a floor steep when its edges rise by three clicks or more in one of the patterns
of `IsSteep` (`Pathfinding/PathfindingGenerator.cs:572-596`): a ramp of three clicks or more per sector, or two or three
corners raised that far.

| Engine | A dry steep floor | A steep floor in a water room |
| --- | --- | --- |
| TR1, TR2 | a slope box; no ground zone enters it, so each is a zone of its own for the walkers; flyers cross it | a slope box too |
| TR3 to TR5 | no box at all: no enemy stands on it, flyers included | read as flat |
| TombEngine | a slope box; the skeleton, basic and human zones do not enter it; flyers and swimmers cross it; amphibious enemies only where the floors are at most a click apart | read as flat |

(`Pathfinding/ClassicPathfindingRules.cs:51-57` and `:87-88`, `Pathfinding/TombEnginePathfindingRules.cs:35-36` and
`:68-72`.)

**Gentle slopes and steps.** A sector that is not steep is read at the average of its corners, and a box grows only over
sectors of the same height, so a ramp that rises k clicks per sector is a staircase of k-click steps between boxes. The
zone rules then decide (heights as the level stores them, the same up and down):

| Kind | Classic generator (TR1 to TR5) | TombEngine generator |
| --- | --- | --- |
| skeleton | one click; never between water and dry rooms | one click, or a jump; not between water and dry boxes except to wade in shallow water |
| basic | one click; never between water and dry rooms | one click (a jump joins too: its boxes have one floor); as skeleton for water |
| crocodile | one click, and any box in a water room | - |
| water | - | any height, slopes included, only in water (or only dry) as the box the zone starts in |
| amphibious | - | any height in water, one click on dry floors and onto dry slopes, between water and dry freely |
| human | one sector, or into a box with a monkey swing; never between water and dry rooms | one sector, a jump or a monkey swing; between water and dry only on a monkey swing or to wade |
| flyer | anything, slopes included | anything but between water and dry boxes |

So skeleton, basic, crocodile and amphibious enemies walk ramps of one click per sector and stop at ramps of two clicks;
humans walk ramps of one and two clicks and stop at steep ones; flyers cross every slope that has a box. The step and
slope lanes of the golden levels pin the zones.

**What the engines check on top.** The zone is only the first test. The engines' own limits per enemy, from TRX
`LOT_Setup` (`pathing/lot.c:14-85`), TOMB4 and TOMB5 `InitialiseSlot` (`game/lot.cpp:146-214` and
`game/lot.cpp:145-181`) and TombEngine `InitializeSlot` (`Game/control/lot.cpp:211-327`), with the search tests in TRX
`Box_SearchLOT` (`pathing/box.c:228-243`), TOMB4 and TOMB5 `SearchLOT` (`game/box.cpp:204-290` and `:138-224`, the same
code) and TombEngine `CanExpandToBox` (`Game/control/box.cpp:1783-1813`):

| Engine | Enemies | Zone searched | Step up | Drop |
| --- | --- | --- | --- | --- |
| TR1 to TR3 | most enemies (default, beast, quadruped setups) | skeleton (by step, `Box_GetSetupZone`, `pathing/box.c:174-184`) | 1 click | 1 click in TR1, 2 clicks from TR2; a quadruped 1 sector |
| TR1 to TR3 | apes, spiders, the armed snowmobile (jumper setup) | basic | 2 clicks | 1 sector |
| TR2, TR3 | climbers and acrobats | human (TR1: the basic zone, copied in by TRX) | 1 sector | 1 sector |
| TR1 to TR3 | flyers, sharks and barracudas (`objects/creatures/shark.c:164`, `barracuda.c:143`) | flyer (TR1, TR2); every box from TR3 on | any | any |
| TR4 | the skeleton and Seth (`game/lot.cpp:184-190`) | skeleton | 1 click | 2 clicks, and jumps |
| TR4 | Von Croy, the two baddies (`game/lot.cpp:155-164`) | human | 1 sector | 1 sector, jumps and swings |
| TR4 | the crocodile (`game/lot.cpp:192-197`, `game/croc.cpp:185-186`, `:219-220`, `:296-308`) | crocodile | any; 1 click on land once it walked up to its target or left the water | the same |
| TR4 | the bat, the harpy, the big beetle, the hammerhead (`game/lot.cpp:199-213`) | every box | any | any |
| TR4 | all others (`game/lot.cpp:146-151`) | basic | 1 click | 2 clicks |
| TRNG | as TR4: the source of TRNG-CE (commit 03bd620) changes none of these limits | - | - | - |
| TR5 | guards 1, 4 and 5, armed baddy 2, the cyborg (`game/lot.cpp:153-161`, `:174-180`) | human | 1 sector | 1 sector, and jumps; the cyborg also swings |
| TR5 | the crow, the lighting guide, the reaper, the lagoon witch, the submarine (`game/lot.cpp:163-172`) | every box | any | any |
| TR5 | all others (`game/lot.cpp:145-149`) | basic | 1 click | 2 clicks |
| TombEngine | skeletons | skeleton | 1 click | 2 clicks, and jumps |
| TombEngine | basic and blockable enemies | basic | 1 click | 2 clicks |
| TombEngine | humans (some jump, some swing) | human | 1 sector | 1 sector |
| TombEngine | spiders and apes; the armed snowmobile | human | 2 clicks; 1 click | 1 sector |
| TombEngine | swimmers; amphibious enemies in water (amphibious overlaps only) | water; amphibious | any | any |
| TombEngine | amphibious enemies on land: the crocodile (`Objects/TR4/Entity/tr4_crocodile.cpp:104-120`); the big rat (`Objects/TR1/Entity/tr1_big_rat.cpp:90-103`) | amphibious | 1 click | 2 clicks; 1.5 clicks |
| TombEngine | flyers | every box (`CreateZone`, `Game/control/lot.cpp:507-520`) | any | any |

`EnemyRules.Movements` holds these limits for each enemy by its slot (`Engines/Specs/EnemyMovementTables.*.cs` in
`TombLib/TombLib.Data/LevelData/`), with what the control routines change: an enemy that flies and walks in turns has the
limits of its flight and is marked as one that varies, and an enemy that stands still, follows AI objects or goes straight
at Lara does not use the boxes at all. An enemy that no source settles is left out: the ones that only TRNG has, whose
routines the source of TRNG-CE lacks. The table does not mix in the zones: an enemy has to pass both.

The crocodile of TR4 keeps to its zone in water too. `SearchLOT` skips the zone while it swims (`game/box.cpp:240`), but
`CreatureAnimation` stops every enemy at the border of its zone unless it jumps (`game/box.cpp:947-948`). So it goes in and
out of a pool of any depth in its zone, and not onto a bank with another crocodile zone. Whether it gets up a high bank
depends on its animation: near the shore its step falls to one click. The flyer zone joins all that overlaps, so the same
test does not stop flyers.

The search of the classic engines also leads enemies that swim over dry land, but the engines hold them under the surface
(TOMB4 `CreatureUnderwater`, `game/box.cpp:1351`). `EnemyReach` therefore lets an enemy that lives in water step only into
boxes in water. Flyers are kept above the surface in the same way, but they pass over an open pool, so `EnemyReach` does
not keep them from boxes in water.

Some enemies have limits for land and for water (the crocodiles of TR1 and TombEngine, the big rat). `EnemyReach` gives
them those of the box they step out of. So it tells where such an enemy can be at some time, in stages; one search of the
engine takes the limits of the moment for the whole way and can find none.

Where the two disagree is listed below: an enemy that drops two clicks is held to one by the zones (classic item 3,
TombEngine item 1), the TR1 to TR3 enemies that step two clicks get a zone built for one (classic item 1), and the flyer
zones are not read where the engine gives flyers every box.

## Disagreements with the classic engines (TRX)

1. **TR1 to TR3 pick the zone by step height, not by kind of enemy.** TRX `Box_GetSetupZone`
   (`pathing/box.c:174-184`) takes ground zone `step / 256 - 1` (`BOX_ZONE`, `pathing/const.h:7`) before TR4, and the
   zone named in the enemy's setup from TR4 on (comment at `pathing/types.h:44-46`). The generator builds the four
   ground zones for the TR4 kinds (skeleton, basic, crocodile, human; `Pathfinding/ClassicPathfindingRules.cs:93-99`)
   for every version. In TR1 to TR3 the second ground zone serves enemies with a step of two clicks (`LOT_SETUP_JUMPER`,
   `pathing/lot.c:44-51`: apes, spiders, the armed snowmobile), but the generator builds it with a one-click step
   (`Pathfinding/ClassicPathfindingRules.cs:95`), so those enemies cannot path up or down a two-click step. The third
   ground zone would serve a step of three clicks, which no enemy has; the generator fills it with the crocodile rule.
2. **TR1 has two ground zones.** TRX reads two in TR1 and four from TR2 on (`Box_GetZoneCount`,
   `pathing/box.c:641-644`); `Tr1.cs:186-198` writes the first two, which matches. TRX copies the second into the fourth
   so that climbers work in TR1 (`level/sections/pathing.c:66-73`, with a TODO naming Tomb Editor), which gives
   climbers (step one sector) a zone built for a one-click step.
3. **Drops are deeper than steps; zones are symmetric.** The generator compares the absolute height difference with
   one limit (`Pathfinding/ClassicPathfindingRules.cs:91` and `:95-97`). The engines allow a drop larger than the step:
   the default and beast setups step one click and drop two from TR2 on, the quadruped steps one click and drops a
   sector (`pathing/lot.c:17-42`). A box reached only by a two-click drop is in another zone, so those enemies never
   take the drop.
4. **The fly zone is not used from TR3 on.** TRX ignores the fly zone of flyers from TR3 on
   (`use_fixed_fly_zone` in `pathing/lot.c:216-217` and `pathing/box.c:194-196`). The generator builds it anyway
   (`Pathfinding/ClassicPathfindingRules.cs:84-85`). In TR1 and TR2 it is used; the generator lets flyers cross every
   overlap, water rooms included.
5. **Monkey swings in the human zone.** The engine lets an enemy that can swing cross any height on an overlap with the
   monkey bit (`pathing/box.c:232-238`). The generator's human zone crosses any height into a box that has a monkey
   swing (`Pathfinding/ClassicPathfindingRules.cs:97`), whatever the overlap bit says and whether the box it leaves has
   one. The zone can be wider than the search; it is not narrower where the bit is set, because the bit needs both boxes
   to have a swing (`Pathfinding/PathfindingGenerator.cs:733-734`).
6. **The jump bit plays no part in the classic zones.** Jumps join boxes of the same height, so every ground zone takes
   them in (`Pathfinding/ClassicPathfindingRules.cs:95-97`, step 0); the engine refuses them later to enemies that
   cannot jump (`pathing/box.c:240-243`). Harmless, listed for completeness.
7. **The last box number of TR3 to TR5 is lost.** The box limit is 2048 (`Catalogs/Engines/TR3/Limits.xml:12`, same
   for TR4 and TR5; checked in `Pathfinding/PathfindingGenerator.cs:147`), so a level can get box 2047. From TR3 on a
   sector stores its box in eleven bits and 0x7FF means no box (TRX `level/sections/rooms.c:19` and `:356-362`), so the
   sectors of box 2047 have no box in the game. The limit would have to be 2047.
8. **Box flags.** TRX blocks every blockable box from TR3 on (`level/sections/pathing.c:45-50`), and in TR1 and TR2
   only the beast setup heeds blockable boxes (`pathing/lot.c:26-33`). The generator marks a box blockable when its
   sector has the box flag (`Pathfinding/PathfindingGenerator.cs:211-218`, written by `Pathfinding.cs:50-59`). This
   agrees; listed because the meaning differs by version.
9. **Steep floors.** Lara slides on a sector whose tilt is more than two clicks (`MAX_SLOPE`, `rooms/const.h:9`, used in
   `rooms/geometry.c:65` and `collision/common.c:902-992`). The generator calls a floor steep when edges of the sector
   rise by three clicks or more in one of several patterns (`IsSteep`, `Pathfinding/PathfindingGenerator.cs:572-596`).
   Before TR3 a steep floor makes a slope box that no ground zone enters; from TR3 on a dry steep floor gets no box at
   all (`Pathfinding/ClassicPathfindingRules.cs:51-57`). The engines have no slope flag on boxes, so the difference is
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
   whole sector for three clicks (`Pathfinding/PathfindingGenerator.cs:572-596`), which is 36.9 degrees along one axis;
   a sector with one steep triangle and one flat one can fall either way. Walking enemies do not enter a slope box
   (`Pathfinding/TombEnginePathfindingRules.cs:72-73`). Not measured.
8. **Blockable boxes** agree: the generator writes the flag TombEngine calls `BLOCKABLE` (`TombEngine/Pathfinding.cs:80`,
   named `Splitter` there) and the engine blocks all of them on load (`LoadBoxes`, `Specific/level.cpp:1781-1785`).

## Quirks the generator keeps from the original tools

Not engine disagreements, but places where the generator does not do what the level says. They are kept because the
goldens pin the output; each is a candidate fix.

1. **Classic water depth mixes frames.** The classic test of a water surface takes the ceiling with the room's height
   but the floor without it (`Pathfinding/ClassicPathfindingRules.cs:59-61`), so it is right only for rooms at height 0.
   TombEngine measures both with the room's height (`Pathfinding/TombEnginePathfindingRules.cs:39-47`).
2. **The monkey bit of an overlap can come from the last sector probed.** The overlap test clears the monkey state, then
   probes sectors, each of which sets it (`Pathfinding/PathfindingGenerator.cs:496` and `:684`); an overlap found by a
   jump or an edge test keeps the monkey state of the last sector probed (`:675`), not of the two boxes.
3. **Room bounds tested in world coordinates.** `NeedsClamping` compares world sector coordinates with the size of the
   room (`Pathfinding/PathfindingGenerator.cs:417-418`), so the probe only looks for a neighbouring room through
   portals when the coordinates fall outside the room's size from the origin of the map.
4. **Wall portals that lead back.** The classic walk through wall portals stops with a warning when it comes back to the
   room it came from (`Pathfinding/PathfindingGenerator.cs:370-379`); TombEngine's does not
   (`Pathfinding/TombEnginePathfindingRules.cs:49`). For a circle of portals, wall or floor, that only a damaged level has,
   both end after as many portals as the level has rooms, with one warning; the sector then counts as out of reach. TombEngine
   also follows floor portals for a sector that needed no clamping (`ResolvesSectorOnlyAfterClamping`,
   `Pathfinding/PathfindingGenerator.cs:348-349`).
5. **The TombEngine jump test starts the second side in the other box's room** (`JumpProbeStartsBeforeGap`,
   `Pathfinding/PathfindingGenerator.cs:785`); the classic one starts in the first box's room.
6. **TombEngine stops filling a zone at a box without overlaps** (`ZoneEndsAtBoxWithoutOverlaps`,
   `Pathfinding/PathfindingGenerator.cs:864-870`): boxes still waiting on the stack get zones of their own, so connected
   boxes can end up in different zones. The classic fill skips such a box and goes on.
7. **Classic zone number 2047 is the "no zone yet" marker** (`Pathfinding/ClassicPathfindingRules.cs:73`): in a level
   with more than 2046 zones of one kind, the box that gets zone 2047 is numbered again by the next box. Only TR1 and TR2
   allow that many boxes.
8. **Duplicate boxes.** The classic generator keeps two boxes with the same rectangle and height apart when one is in
   water; TombEngine merges them and takes over the room and the water flags (`DuplicateBoxesMatchWater`,
   `Pathfinding/PathfindingGenerator.cs:145-169`). The classic box takes its water flag from the room the probe started
   in, TombEngine's from the room it ended in (`BoxWaterFromStartRoom`, `:203`).
9. **Diagonal floor steps are read by their four stored corners.** The generator takes the average of the four stored
   corners of a floor and tests its edges (`Pathfinding/PathfindingGenerator.cs:436-471`), whatever its diagonal split.
   The step half of a diagonal floor step counts only through its apex, and a detached step half's own heights at the
   two diagonal corners are not read, so enemies see a detached floor step half as the flat step at the height of its
   apex. The collision of both compilers follows the true halves (`SectorCollision/RoomSectorShape.cs`). A box has one height
   per sector, so reading the halves means choosing one height for two triangles, and it would change the boxes of every
   existing diagonal step as well; it is left as it is. The ceiling is read differently: its height is
   `SectorSurface.Max` (`:500`), the highest corner, which includes a detached step half's own diagonal heights. It
   decides only where a water surface lies under a ceiling portal.

## Copied code in the compilers (follow-ups)

The classic and TombEngine compilers hold more copies of the same code. Each could move to one shared place the way the
generator did, with golden tests first.

| Code | Classic | TombEngine | Difference |
| --- | --- | --- | --- |
| Rooms reachable through portals (`GetAllReachableRooms`, `...Up`, `...Down`) | deleted | deleted | nothing read the lists they filled |
| Sound sources, cameras and sinks (`PrepareSoundSources`, `BuildCamerasAndSinks`) | `LevelCompilerClassicTR.cs:169-288` | `TombEngine/LevelCompilerTombEngine.cs:164-282` | numbered and read once (`Objects/CameraTables.cs` with `ObjectTableRules`, `Objects/SoundSources.cs`, `Objects/FlybyCameraEntry.cs`); the structures, flags and sink boxes stay per engine |
| Trigger parameters (`GetTriggerParameter`, now `TriggerParameterEncoder.Encode`) | `FloorData.cs:761-773` | `TombEngine/FloorData.cs:322-334` | shared (`Objects/TriggerParameterEncoder.cs`) over each compiler's tables; the trigger words stay per engine |
| Footstep sounds (`GetTextureSound`) | deleted | deleted | read once (`Collision/SectorFootstep.cs`) |
| Floor data and collision (`BuildFloorData`, `BuildFloorDataCollision`) | `FloorData.cs` (most of the file) | `TombEngine/FloorData.cs` (most of the file) | the sector reading is shared (`SectorCollision/RoomSectorShape.cs`); the encoders stay per engine: units, triangles, materials |
