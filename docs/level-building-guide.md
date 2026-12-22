# Level-building guide

How to build spaces that Lara can use, and light them, with the agent commands of Tomb Editor. Tomb Editor serves
this text to every agent through `rules.guide`, with the names in double braces filled from the movement limits of
the open level: the engine defaults unless the builder changed them (`rules.get`,
`rules.set-movement`). Engine facts that no setting changes are given with the engine source they were read from:
TRX (the LostArtefacts project, TR1 to TR3 and parts of TR4) for the classic engines, TombEngine for TEN. The
movement rules are the same in every engine Tomb Editor builds for; the engines differ in the moves they have and in
their limits.

Units: a sector is 1024 world units (about 2 meters), a click is 256 units, Y points up, angles are in degrees.
Heights in the classic engines are whole clicks (the compiler rounds floor data to clicks); TombEngine keeps finer
heights.

## How to work

1. Orient: `level.summary`, then `rules.get` for the movement limits, the moves of the engine (crawl, climbable
   walls, monkey swing) and the engine limits (room size, rooms, moveables, lights per room). Build within them.
2. Shape rooms: `rooms.build` from a text blueprint (the grids of `rooms.map`), or `rooms.add`,
   `rooms.create-adjoining`, `sectors.set-kind` and `geometry.raise`. A classic room stays below 32 sectors on a
   side, border walls included (`rules.get` `roomSize`; TombEngine has no limit).
3. Join rooms: `build.connect-rooms` where they touch, `build.corridor` across a gap, `geometry.add-portal` by hand.
4. Shape the way: `build.stairs`, `build.slope`, `build.ledge`, `build.pit`, `sectors.set-flag` for climbable walls
   and monkey swings. Each building block checks its numbers against the movement limits before it changes anything
   and refuses with the reason.
5. Check as Lara: `space.sector` (what she meets at a sector), `space.route` (a way between two sectors),
   `space.jump` (a running jump), `rooms.map` and `rooms.section` (the shape as text), `view.look` (a picture).
6. Place: `placeables.list` for what the wads offer, `objects.add`, `build.door` for a door with its opener,
   `triggers.add` for other triggers (`triggers.options` lists the types of the engine). For enemies,
   `pathfinding.summary`, `pathfinding.map` and `pathfinding.reach` show where each kind can walk and whether it
   reaches Lara, without a compile.
7. Light: see Lighting. Then `level.check`, whose playability check plays the level from Lara's start through its
   doors, keys and puzzles (`level.playability` lists what she reaches and at which step), and `level.compile`. Its
   untextured check finds the faces without a texture, which are holes in the game: run it again after every change of
   the shape, because raised or split sectors get new faces. If the compile warns that sounds were left out, their samples
   are missing: ask the user for a sample folder and add it with `levelSettings.edit`.
8. Play test through TombIDE: save with `level.save` first, because `levels.build` builds the saved file and leaves
   unsaved changes out.

Every edit is one undo step, and a `run_batch` is one step for all its edits; `edit.undo-own` takes back your own
steps, and `edit.session-summary` lists the steps you made in this session.

## Movement limits of this level

| Limit | This level | Engine value and source |
| --- | --- | --- |
| Step: walked up or down | {{stepHeight}} | 384, `STEPUP_HEIGHT` (TRX `game/lara/const.h`; TombEngine `Game/Lara/lara.h`) |
| Climb: highest ledge from the floor | {{climbHeight}} | 7 clicks, `M_MAX_HIGH_CLICKS` in `M_IsHighVault` (TRX `game/lara/col/vault.c`); TombEngine `TestLaraLedgeAutoJump` (`Game/Lara/lara_tests.cpp`) takes up to 7.5 |
| Headroom: room to stand and walk | {{headroom}} | 762, `LARA_HEIGHT` (TRX `game/lara/const.h`; TombEngine `CLICK(3) - 1`) |
| Crawl: room to crawl (TR3 and later) | {{crawlHeight}} | 400, `LARA_HEIGHT_CROUCH` (TRX); TombEngine `LARA_HEIGHT_CRAWL` 350 |
| Swim: room in water | {{swimHeight}} | 400, `LARA_HEIGHT_UW` (TRX `game/lara/const.h`) |
| Safe drop: longest fall without harm | {{safeDropHeight}} | 10 clicks: falls speed up by `GRAVITY` 6 a frame (`Lara_Animate`, TRX `game/lara/common.c`) and a landing hurts above `DAMAGE_START` 140 (`game/lara/col/jump.c`) |
| Water exit: floor above the surface she climbs onto | {{waterExitHeight}} | just under 2 clicks, `M_TestWaterClimbOut` (TRX `game/lara/col/swim.c`) |
| Running jump that lands | {{landingGap}} | builders' rule of thumb, 2 empty sectors |
| Running jump that grabs | {{grabGap}} | builders' rule of thumb, 3 empty sectors |
| Rise a landing jump reaches | {{jumpLandingRise}} | rule of thumb, 1 click |
| Rise a grabbing jump reaches | {{jumpGrabRise}} | rule of thumb, 2 clicks |

## Corridors, doorways and crawlspaces

- **Standing room.** Floor to ceiling at least {{headroom}}: {{headroom:clicksUp}} of room. Give walkways
  4 clicks (`build.corridor` makes 1024 by default) and give jumps more (see Jumps).
- **Width.** One sector is enough for Lara (her radius is 100 units, `LARA_RADIUS`); two sectors read as a corridor
  rather than a slot.
- **Crawlspace** (TR3 and later; `rules.get` `moves.crawl`): room at least the crawl height, {{crawlHeight}}, and
  below the headroom: {{crawlHeight:clicksUp}} of room makes one. Keep its floor level: in a crawl Lara takes no
  step of a click or more (`M_CRAWL_BAD_POS` 255 in TRX `game/lara/col/crouch.c`, `CRAWL_STEPUP_HEIGHT` in
  TombEngine `Game/Lara/lara.h`). She enters one by crouching on a floor at the same height and can lower herself
  from its open end to hang; TombEngine also climbs into one from 1 click below (2 and 3 clicks with its
  `CrawlExtended` setting, `TestLaraVault1StepToCrouch` and the next tests in `Game/Lara/lara_tests.cpp`).
  `build.corridor` with a height below the headroom makes a crawlspace; `build.ledge` reports whether Lara crawls
  on top.
- **Doorway.** An opening between rooms is a wall portal: `build.connect-rooms` for rooms whose border walls overlap,
  `build.corridor` for rooms apart. Its height is the smaller room of the two sides at the portal; the answers say
  whether Lara gets through. A door needs an open sector just inside the doorway (see Doors).

## Steps, ledges and drops

- **Step**: up to {{stepHeight}}, she walks; in whole clicks, as the classic engines build, {{stepHeight:clicksDown}}
  per step. `build.stairs` makes even steps and refuses steps above the step height.
- **Low ledge**: 2 and 3 clicks, she pulls up at once (`M_IsLowVault`, TRX `game/lara/col/vault.c`).
- **High ledge**: 4 clicks up to the climb height, {{climbHeight}}, she jumps up and grabs the edge
  (`M_IsHighVault`). Higher needs a climbable wall, a block to stand on or another way.
- **Room on top**: she pulls up to stand only with standing room above the ledge, 730 units in TRX
  (`M_MIN_CLEARANCE`, `LARA_HEIGHT` less 32): 3 clicks. With less, she cannot stand up there; TombEngine climbs into
  a crawlspace from just below it (see Crawlspace).
- **Edges**: keep a ledge, pit or water edge level across: a floor that differs by 60 units or more across her width
  counts as a slope, and she neither vaults onto it nor climbs out of water there (`SLOPE_DIF`, TRX
  `game/lara/const.h`).
- **Drops**: a fall of up to {{safeDropHeight}} does not hurt; longer ones hurt and kill. A drop into water deep
  enough to swim does not hurt.
- **Commands**: `build.ledge` (with `reachable` it refuses a ledge above her climb), `build.pit` (with `escapable` it
  refuses a pit she cannot climb out of, with `deadly` the bottom kills), `geometry.raise` for anything else, then
  `space.sector` to read each side as Lara meets it.

## Jumps

Gaps are counted as empty sectors between the edge Lara runs off and the edge she reaches.

- A gap of 1 sector is an easy jump.
- A running jump lands on her feet across up to {{landingGap}}, on a floor up to {{jumpLandingRise}} higher than
  the take-off.
- A running jump grabs the far edge across up to {{grabGap}}, an edge up to {{jumpGrabRise}} higher: she takes off
  at the edge of her sector, passes over the empty sectors and grabs the edge of the next one. She grabs only an
  edge with a wall below it to hang on (`M_TestHangJump`, TRX `game/lara/col/jump.c`), and pulls up only with
  standing room above it.
- These are the builders' rules of thumb, which the movement setting of the level holds. The exact reach comes from
  the jump animations of Lara in the wad and is slightly longer than 3 sectors with a grab; nothing in the editor
  measures it. Build to the setting, and say when a jump relies on more.
- A jump needs open sectors in between at the height of the take-off and room above the arc: a low ceiling stops
  it. A lower target is easier.
- `space.jump` judges a jump (lands, grab, out of reach, and the margins); `space.route` takes straight running
  jumps into account. Change the setting only when the builder asks (`rules.set-movement`, for example
  `grabGap` 3.2 for the measured reach).

## Slopes

- **Walkable**: at most 2 clicks of rise across a sector along X and along Z (26.6 degrees on one axis); a floor
  that rises 2 clicks along X and 2 along Z is walkable.
- **Slide**: more than 2 clicks across a sector along X or along Z; she cannot stand on it and slides to its low
  side. The classic engines slide on a tilt above `MAX_SLOPE` 2 on either axis (TRX `game/rooms/const.h`,
  `Lara_Col_TestSlide` in `game/lara/col/land.c`); TombEngine above 36 degrees
  (`DEFAULT_STEEP_FLOOR_SLOPE_ANGLE`, `Game/collision/collide_room.h`), and 3 clicks across a sector is 36.9
  degrees while 2 along X and 2 along Z is 35.3. Quicksand and swamp rooms (TR3) do not slide.
- Use slides for one-way paths and traps: she cannot walk up one. End a slide on a flat floor, at a jump or over
  water, and check what she lands on.
- `build.slope` with `slide` false refuses a slope steeper than walkable; with `slide` true it refuses one that is
  not steep enough.

## Ladders: climbable walls

- TR2 and later (`rules.get` `moves.climbableWalls`).
- Set `sectors.set-flag` `climbNorth`, `climbEast`, `climbSouth` or `climbWest` on the sectors in front of the wall,
  the side toward the wall: the engine reads the flag of the sector Lara is in for the way she faces
  (`M_TestSectorTrigger`, TRX `game/rooms/floor_data.c`). A tall wall spans rooms: flag the sectors in front of it
  in every room the climb passes.
- `sectors.set-flag` toggles: read `sectors.get` first. With the editor option to probe attributes through portals
  on, the flag goes to the lowest sector the portals lead to.
- The wall must be solid, flat and upright, with no gaps. Lara steps onto it from the floor when it rises 8 clicks
  or more in front of her, higher than a ledge she climbs (`M_IsLadderVault`, TRX `game/lara/col/vault.c`);
  otherwise she reaches it with a jump.
  At the top, give her a floor with standing room ({{headroom}}).
- `space.route` follows climbable walls (legs of kind `ladder`).

## Monkey swings

- TR3 and later (`rules.get` `moves.monkeySwing`).
- Set `sectors.set-flag` `monkeyswing` on the sectors under the ceiling she hangs from.
- Keep the ceiling level: she does not swing to a ceiling that differs by more than 50 units
  (`M_MONKEY_CEILING_SHIFT`, TRX `game/lara/col/monkey.c`).
- Leave room to hang: more than 850 units from floor to ceiling (`LARA_HEIGHT_MONKEY` in `CanGrabMonkeySwing`,
  TombEngine `Game/Lara/PlayerContext.cpp`; TRX hangs in 600, `M_MONKEY_HEIGHT`): 4 clicks are enough.
- She grabs the ceiling when her head meets it in a jump (`M_TryMonkeyGrab`, TRX `game/lara/col/jump.c`), so it
  must be within the reach of a jump up; that reach comes from the animations, so check a new height in the game.
- `space.route` does not follow monkey swings.

## Water

- A water room is a room of the type water: set it with `rooms.edit` (`type` `water`); `rooms.get` reads it as
  `water`. The surface is the ceiling portal between the water room and the room above it: `rooms.create-adjoining`
  with side `down` makes the pool under an area of the floor, joined by that portal; `build.connect-rooms` joins a
  room that already sits under another.
- **Swimming**: Lara swims where the water is deeper than 730 units (`LARA_SWIM_DEPTH`, TRX `game/lara/const.h`;
  TombEngine `SWIM_WATER_DEPTH` 704): make pools 3 clicks deep or more. Under water she needs {{swimHeight}}
  of room.
- **Wading**: shallower water she wades, from 1 click deep (TR3 and later, `M_WADE_DEPTH` in TRX
  `game/lara/control.c`; 1.5 clicks in TR2 and TombEngine, `WADE_WATER_DEPTH`). TR1 has no wading.
- **Climbing out**: the floor at the edge at most {{waterExitHeight}} above the surface, level across, with room
  above it (`M_TestWaterClimbOut`). A higher edge needs steps or a ledge out of the water.
- **Air**: 1800 frames at 30 a second, one minute under water (`LARA_MAX_AIR`, the countdown in TRX
  `game/lara/control.c`). Keep a tunnel well within it, or give air pockets.
- `space.sector` and `space.route` know water (`swims`, legs `enterWater`, `swim` and `leaveWater`).

## Doors and their triggers

- `build.door` places a door with what opens it, as one step: `opener` `trigger` (sectors that Lara walks onto),
  `switch` (a switch on a wall) or `key` (a key hole or puzzle hole). `placeables.list` with `category` `door`,
  `switch`, `keyHole` or `puzzleHole` gives the ids.
- A door stands on an open sector just inside the doorway and closes the neighbor sector on the side given in
  `blocks`; when that sector is a wall portal, the matching sector of the room beyond closes too. The engines read
  the side from the rotation of the door (`Door_Initialise`, TRX `game/objects/general/door.c`; `InitializeDoor`,
  TombEngine `Objects/Generic/Doors/generic_doors.cpp`); `build.door` turns it for you.
- A switch or a key hole hangs on a wall; Lara uses it standing in the sector in front, facing the wall, and the
  trigger of the opener sits on that sector, followed by a trigger for the door. Do not put the opener on the
  sector the door closes.
- Other triggers: `triggers.add` (`trigger` when Lara enters, `pad` when she stands, `switch`, `key`, `pickup`,
  `heavy` and more; `triggers.options` lists what the engine has), `triggers.edit` to change one. A trigger with
  `oneShot` works once; `codeBits` let several triggers open one object together.
- `space.route` ignores doors and objects: make sure the opener is reachable before the door it opens.
  `level.playability` follows the doors and keys and says which door or hole stays shut and why.

## Lighting

- **Ambient** (`lights.set-room-ambient`): the light every face gets; the editor's default of 0.25 is a dim room.
  TR1 and TR2 keep it as a gray.
- **A subtle sun for depth.** Point, shadow and effect lights light faces by distance alone, so a room lit only by
  them looks flat; a sun light lights every face turned toward its direction, which gives the shapes depth like
  light bouncing off the walls. Give most rooms one subtle sun (`lights.set-room-sun`), colored for the space:
  daylight outdoors (warm white), moonlight (a dim cool blue), or the warm tone of a nearby lamp or torch. Point it
  down and off the axes so each wall gets a different share (`lights.check` suggests a tilt of -50 and a heading
  of 30 degrees and the intensity that gives a room depth without washing it out).
- **Rooms meant to be dark** (a crypt, a cave lit by a flare) get no sun: pass them as `darkRooms` to
  `lights.check`, or `meantToBeDark` to `lights.levels`, and they are not reported as too dark or flat.
- **Other lights**: a point light for a lamp or torch, a spot light for a shaft of light, a shadow light to darken a
  corner, an effect light for a small baked glow (`lights.add`, `lights.edit`, `lights.move`); fog bulbs from TR4 on.
- **Engines.** In TR1 and TR2 a sun light is baked into the rooms but lights no moveable: the compiler drops it
  from the lights it writes for them (`ConvertLights` in `TombLib/TombLib.Compilers/LevelData/Compilers/Rooms.cs`), and those games
  light rooms in gray. No engine limits sun lights per room, but use one: TR3 lights a moveable with only one sun of
  its room, the last in the room's list (`M_CalculateLightSmoothed`, TRX `game/output/lights/tr3.c`); TR4 takes the
  first 21 lights of the room for a moveable, suns included (`M_CreateLightList`, `M_MAX_ITEM_LIGHTS` in TRX
  `game/output/lights/tr4.c`); TombEngine lights a moveable with its 8 brightest lights, counting a sun of its own
  room at full strength wherever it is (`CollectLights` in `Renderer/RendererFrame.cpp`, `MAX_LIGHTS_PER_ITEM` in
  `Renderer/RendererEnums.h`). `lights.set-room-sun` refuses a room with more than one sun. TR5 is not in the
  sources read for this guide.
- **Light count**: the classic engines take at most `roomLightCount` (20) dynamic lights in a room (`rules.get`).
- **Check**: `lights.relight` bakes the rooms, `lights.levels` and `lights.check` estimate the light and report rooms
  that are too dark or flat, and `view.look` with lit shading shows the result.
