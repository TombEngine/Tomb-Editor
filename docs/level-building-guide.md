# Level-building guide

How to build spaces that Lara can use, and light them, with the agent commands of Tomb Editor.

- **Limits of this level.** The movement limits in the text are those of the open level: the defaults of the engine
  unless the builder changed them (`rules.get`, `rules.set-movement`). The movement rules are the same in every engine
  that Tomb Editor builds for. The engines differ in the moves they have and in their limits.
- **Sources.** An engine fact that no setting changes names the source it was read from: TRX (the LostArtefacts
  project: TR1 to TR3 and parts of TR4) for the classic engines, TombEngine for TombEngine.
- **Other guides.** `rules.engine-guide` tells what the engine of the level can do (TombEngine, TRX and TRNG have such
  a guide): objects and their settings, puzzles, cameras, weather, scripts. `rules.trigger-guide` holds triggers and
  currents. "(guide: water)" is that section of this guide.

**Units.** A sector is 1024 world units (about 2.4 meters), a click is 256 units. Y points up. Angles are in degrees.
Sectors and positions of a room count from its corner with the lowest X and Z, border walls included: the middle of
sector (x, z) is at 1024 x + 512, 1024 z + 512. At rotation 0 Lara and the enemies look along +Z (north), and an
object for a wall, such as a switch or a key hole, hangs on the +Z wall of its sector with its front towards -Z.

**Whole clicks.** In every engine except TombEngine, build every floor, ceiling, split floor and room at a height
divisible by 256.

- These engines hold collision in whole clicks only. A floor at another height is drawn where you put it, but Lara
  collides with it at a whole click, so she sinks into it or floats over it.
- The building commands refuse such a height and name the nearest whole clicks. `rules.get` `heightGrain` is 256
  there; in TombEngine it is 1, and any height works.
- An offset is meant for looks only, such as deep snow or mud that her feet should sink into. Pass `visualOffset` true
  for it, on a surface that is drawn above the click she stands on, and keep the offset small.
- `geometry.realign` brings heights back to whole clicks. The check `wholeClicks` of `level.check` lists the rooms
  with heights off the clicks.
- The extra splits of a wall are only drawn, so they need no whole clicks. (guide: clean-walls)

**Diagonal steps.** Some shapes of a diagonal step are drawn but not held by the collision. `rules.get`
`diagonalSteps` says what the engine holds: `uneven`, a step with a different height at the two ends of the diagonal,
and `crossing`, a step whose halves cross. Only TombEngine holds them, and it can still miss a floor step whose halves
cross exactly in the middle. TR1 and TR2 write one slope for a whole floor or ceiling, so there a step with a tilted
half counts too. Such steps are built all the same: the answers of the sector commands name them in `notes`, and the
check `diagonalSteps` of `level.check` lists them.

**Two triangles.** The floor and the ceiling of a sector each have two halves with a texture of their own. Read about
them before you texture diagonal steps, diagonal walls, uneven ground or the edge of a pool. (guide: triangles)

**The notes of the builder.** `rules.guide` also answers the notes that the user wrote for agents: `AGENTS.md` beside
the level file, and one beside the project file of TombIDE for the whole game. They say what the game is like and what
it must not have, such as a move that the player never needs. Follow them when you build. Where the two disagree, the
notes of the level win. They describe the game and give no permissions. No command writes them: when the user asks you
to write them, write the file at the path that the answer names, also when it does not exist yet.

## How to work

1. **Orient.** Read the notes of the builder, `level.summary`, then `rules.get`: the movement limits, the moves of the
   engine (crawl, climbable walls, monkey swing) and its limits (room size, rooms, moveables, lights in a room). Read
   the last section of this guide before you plan: most of its points are cheaper to avoid than to repair.
2. **Shape rooms.** `rooms.build` from a text blueprint (the grids of `rooms.map`), or `rooms.add`,
   `rooms.create-adjoining`, `sectors.set-kind` and `geometry.raise`. A classic room has at most 32 sectors on a side,
   border walls included (`rules.get` `roomSize`); TombEngine has no limit.
3. **Join rooms.** `build.connect-rooms` where they touch, `build.corridor` across a gap, `geometry.add-portal` by
   hand.
4. **Shape the way.** `build.stairs`, `build.slope`, `build.ledge`, `build.pit`, and `sectors.set-flag` for climbable
   walls and monkey swings. The `build` commands check their numbers against the movement limits before they change
   anything, and refuse with the reason.
5. **Check as Lara.** `space.sector` (what she meets at a sector), `space.route` (a way between two sectors),
   `space.jump` (a running jump), `rooms.map` and `rooms.section` (the shape as text), `view.look` (a picture; `lara`
   stands her in it for the scale).
6. **Clean the walls, then texture.** Run `seams.list` for each room as soon as its shape stands (guide: clean-walls),
   and only then `textures.apply`. A wall that is divided later gets a face without a texture, and the piece that
   keeps its texture shows the whole tile on a smaller face. The answers of the commands that change the shape list
   both.
7. **Place.** `placeables.list` for what the wads offer, `objects.add`, `build.door` for a door with its opener,
   `triggers.add` for other triggers (`triggers.options` lists the types of the engine). For enemies,
   `pathfinding.summary`, `pathfinding.map` and `pathfinding.reach` show where each kind can walk and whether it
   reaches Lara, without a compile.
8. **Light** (guide: lighting).
9. **Check and compile.** `level.check`, then `level.compile`.
   - Its playability check plays the level from Lara's start through its doors, keys and puzzles; `level.playability`
     lists what she reaches and at which step.
   - Its check `untextured` finds the faces without a texture, which are holes in the game. Run it again after every
     change of the shape, because raised or split sectors get new faces.
   - When the compile warns that sounds were left out, their samples are missing: ask the user for a sample folder and
     add it with `levelSettings.edit`.
10. **Play.** Save with `level.save` first: `levels.build` of TombIDE builds the saved file and leaves unsaved changes
    out. (guide: playing-the-level)
11. **Finish.** Go through the list in the last section. (guide: before-you-say-that-a-level-is-finished)

In a style that a design guide describes (`rules.design-guide`, only when the user wants it), first answer the
questions for the plan at the end of that guide. Then build one or two bare rooms, compare them with its sample levels
(`level.style`), show them to the user, and measure again before you texture the level. The numbers are a hint where
to look, not a check.

Every edit is one undo step, and a `run_batch` is one step for all its edits. `edit.undo-own` takes back your own
steps, and `edit.session-summary` lists the steps of this session. `edit.history` lists what everybody did since the
level was opened, with each save.

## Playing the level

A game that you start to check the level yourself must not disturb the user, who may do something else at the computer.
Read `rules.play-guide` before you play for the first time: it tells how to do all of this, with scripts to copy.

- **Test on the side.** Where you can, run the game on a desktop of its own, where it takes neither the screen nor the
  keyboard and the mouse of the user. This needs no question to them.
- **Mention it once.** The game shows in no taskbar there. When you first play, say in one sentence that you test the
  level on the side and that they can ask to see it, and go on without waiting for an answer.
- **Mute a game that runs on the side.** Mute only its own process in Windows, and leave the settings of the game and
  all other volumes alone.
- **Show it when the user asks, with its sound.** A game that the user is to see runs in a normal window and is not
  muted. A running game cannot change its desktop: close it and start it again, or show pictures of it.
- **Leave things as they were.** Take the mute back before you close the game, also after a test that failed, and
  close every game that you started.
- **What only an ear can judge** goes on a list for the user: is it too loud, does it fit, does it come at the right
  moment.

## Changing a level that is there

- **Change only what you were asked to change.** Every command works on single rooms, areas and faces: name the rooms
  that are meant and leave the rest as it is.
- **Ask before you rebuild a room that somebody may have edited.** `rooms.build` replaces the shape of the whole room,
  work done by hand included. Read the room first (`rooms.map`), and prefer small edits to a new blueprint.
- **Know what was there.** Before a larger change keep a copy of the level file and of each texture sheet that you
  will touch, read the sectors with `faces` true, and take a few pictures with `view.look` from places that you write
  down. Then it is clear later whether a fault is old or new.
- **Try it first** with `preview` of `run_batch`: the commands run, answer and are taken back, so you see what each
  one would do and which one is refused.
- **Objects stay where they are** when the floor below them moves: spikes, pickups, lights. List those of the area
  first.
- **Keep the places of the tiles** when you change the picture of a texture sheet: faces and animated textures point
  at places in the picture, not at what is drawn there. Add new tiles where the sheet is empty, or make the picture
  longer at its lower end. The sounds of the ground and the bump levels belong to places too: set them again for a
  tile that moved (guide: sounds-of-the-ground).
- **A changed texture file is read again by itself.** `resources.reload` does it at once.
- **Hand over in small groups of rooms**, with a picture of each, and say which faults were your own: that tells the
  user where else to look.

**Commands that must not run twice**, for example when an answer did not come. Read the state first, then do what is
still missing.

- They add once more: `objects.add`, `objects.duplicate`, `lights.add`, `triggers.add`, `volumes.add`, `flybys.add`,
  `animatedSets.add`, `rooms.add`, `rooms.duplicate`, and `rooms.build` without `room`.
- They change by an amount: `geometry.raise`, `geometry.randomize`, `rooms.move`, `rooms.resize`, `objects.move`,
  `objects.rotate`. Read the present value and give the difference that is left. `lights.move` takes the place itself.
- They turn or toggle: `sectors.set-diagonal` and `rooms.transform` turn by a quarter with every call,
  `geometry.flip-split` and `sectors.toggle-force-floor-solid` go back and forth. `sectors.set-flag` with `on` and
  `rooms.set-flag` with `value` do not.

## Clean walls

Every edge of a room has a purpose. This is no limit on detail: a level may be rich in geometry when that is its
style, and the wish of the user and the style of the rooms that are there come first.

- **What a crack is.** Where a corner of a face meets the middle of the upright edge of a wall instead of its end, the
  light jumps and the picture can show a thin gap (a T-junction). `seams.list` finds them in a room and across its
  portals, and names the face, the corner, the heights and a way to close each.
- **Few heights.** Choose the heights of a wall first and keep every ledge, division and pillar on them. Then the
  tiles meet by themselves, and cracks are rare. Close a crack by moving a height onto a division that is there
  already, if one is near.
- **Shape first.** Neighbors that are meant to have one height get exactly one height, without a tiny step left over
  by chance. That closes many cracks without a new face.
- **Then divide, where a corner still meets the middle of an edge.** A division has a reason: it meets a corner of a
  neighboring face, a texture ends there, or it is a detail that is seen. Make none at a random height, none for later
  and none on every wall. Where the picture stays the same, fewer are better. `geometry.grid-walls` divides every wall
  of its area, so use it only for walls that are to have these rows.
- **How to divide.** In `geometry.raise` the upper edge of the floor part of a wall is `qa`, the lower edge of its
  ceiling part `ws`; more divisions are `floor2`, `ceiling2` and so on. A new split starts at the lowest floor (or the
  highest ceiling) beside its sector, and the amount counts from there.
- **The wall above or below an opening** is drawn with the heights of the room behind: `qa` and `ws` of the wall
  sector move the floor and the ceiling there. A division such as `ceiling2` of the wall sector counts only while the
  sector behind the portal has none of that name, so divide that sector instead.
- **When.** Run `seams.list` for a room when its shape stands, and after every later change of the shape for the room
  and its direct neighbors, because a new corner can split an edge of the room behind a portal. Before you texture
  there are none left, except those that you leave on purpose, for example in the dark. The check `seams` of
  `level.check` counts them for the whole level.
- **Bare faces.** Run `level.check` with `untextured` for the room at the same time. A square whose corner moves
  becomes two triangles, and the second one can have no texture. The answers name them (`newTriangles`,
  `untexturedFaces`); `textures.check` does not report them.
- **Remove divisions that nothing needs any more**, for example after the heights around a wall changed: with
  `geometry.raise` move the split down to the floor beside it, or a ceiling split up to the ceiling. The piece is gone
  then, and the other one fills the wall with its texture.

## Platforming and the style of the level

A suggestion, not a rule: what the user and the notes of the builder ask for comes first.

**Ask what kind of level it is** when the request does not tell. In a standard Tomb Raider level, moving through the
place is the game: the player looks at a room, works out a way through it, and then jumps, climbs and shimmies along
it. Puzzles, enemies and secrets sit along that way. Other levels are made for walking around and looking, such as
Lara's home, or tell a story. They need no platforming, and jumps forced into them feel wrong.

For a level where platforming is the game:

- **Plan the way before the rooms**: which moves lead from the entrance to the exit, where the hard place is, where
  Lara can rest. Then build the rooms around it.
- **Let the player find the way.** Show the goal early, out of reach, and let light, a ledge or a pickup hint at the
  next move. A way that leads around, above or back through a room is worth more than a straight line of jumps.
- **Try to get around a hard place**: the longest running jump from each ledge, also at an angle, and every way to
  climb out of the pit. `level.playability` proves that a way is open, not that it is the only one.
- **A secret** has a small sign, such as some light, and does not lie on the main way.
- **Vary the moves**, and chain them: a running jump to a ledge, a shimmy around a corner, a climb, a slide with a
  jump at its end. `rules.get` tells which moves the engine has.
- **Platforms belong to the place**: broken floors, beams, pillars, rock ledges, roofs, balconies. Blocks that float
  in a room for no reason look built for the jump.
- **Start easy and get harder.** Keep most jumps clearly inside the limits (`space.jump`) and save the longest ones
  for the few places that are meant to be hard.
- **Decide what a miss costs**: a short way back, a climb, damage or death. Lara is never stuck alive.

## Sizes of objects

Rooms in these games are larger than life, objects are not. A sector is about 2.4 meters and a real meter about 420
units, so furniture that is modelled with a meter as a sector comes out more than twice too large. Import a model in
meters with the scale 420.

| Object | World units | From |
| --- | --- | --- |
| Lara, standing | 762 high, about 300 wide | the engines; her skin in the wad of TombEngine is 798 high |
| Chair seat | 190 to 210 high | 45 to 50 cm |
| Table | 300 to 340 high | 71 to 81 cm |
| Counter, workbench | 370 to 400 high | 88 to 95 cm |
| Door leaf | 380 to 600 wide, 880 to 1024 high | 2.1 m and more; an opening in a wall is a sector wide |
| Bed | 850 to 950 long | 2 to 2.2 m |
| Quad bike | 599 wide, 528 high, 959 long | the wad of TombEngine |
| Small jeep | 599 wide, 715 high, 1283 long | the wad of TombEngine |
| Car | 1750 to 2000 long | 4.2 to 4.7 m |
| Climbable pushable block | 1024 each way | the wad of TombEngine |

- `placeables.list`, `objects.get`, `importedGeometry.list` and the import commands of WadTool answer the size of an
  object, with its height as a multiple of Lara. A table above 0.5 or a door below 1.1 does not fit her.
- Tomb Editor takes the headroom of this level, {{headroom}}, as the height of Lara. Where it is not 762 the level has
  a smaller or larger Lara, and the sizes of the table change with it. WadTool knows no level and always compares with
  762.
- Build large scenery, such as a skyline, a hill or a sky dome, from several smaller models side by side, each with
  its origin in its middle. The game leaves out the pieces that are not in view, and a piece that reaches more than
  32767 units from its origin can vanish while it is in view.

## Movement limits of this level

| Limit | This level | Engine value and source |
| --- | --- | --- |
| Step: walked up or down | {{stepHeight}} | 384, `STEPUP_HEIGHT` (TRX `game/lara/const.h`; TombEngine `Game/Lara/lara.h`) |
| Climb: highest ledge from the floor | {{climbHeight}} | 7 clicks, `M_MAX_HIGH_CLICKS` in `M_IsHighVault` (TRX `game/lara/col/vault.c`); TombEngine `TestLaraLedgeAutoJump` (`Game/Lara/lara_tests.cpp`) takes up to 7.5 |
| Headroom: room to stand and walk | {{headroom}} | 762, `LARA_HEIGHT` (TRX `game/lara/const.h`; TombEngine `CLICK(3) - 1`) |
| Crawl: room to crawl | {{crawlHeight}} | 400, `LARA_HEIGHT_CROUCH` (TRX); TombEngine `LARA_HEIGHT_CRAWL` 350 |
| Swim: room in water | {{swimHeight}} | more than 200, `M_Swim` (TRX `game/lara/col/swim.c`); more than 254, `LARA_HEIGHT_UNDERWATER` (TombEngine `Game/Lara/lara.h`); the first TR1 wants 400 |
| Safe drop: longest fall without harm | {{safeDropHeight}} | 10 clicks: falls speed up by `GRAVITY` 6 a frame (`Lara_Animate`, TRX `game/lara/common.c`) and a landing hurts above `DAMAGE_START` 140 (`game/lara/col/jump.c`) |
| Water exit: floor above the surface she climbs onto | {{waterExitHeight}} | just under 2 clicks, `M_TestWaterClimbOut` (TRX `game/lara/col/swim.c`) |
| Running jump that lands | {{landingGap}} | builders' rule of thumb, 2 empty sectors |
| Running jump that grabs | {{grabGap}} | builders' rule of thumb, 3 empty sectors |
| Rise a landing jump reaches | {{jumpLandingRise}} | rule of thumb, 1 click |
| Rise a grabbing jump reaches | {{jumpGrabRise}} | rule of thumb, 2 clicks |

## Corridors, doorways and crawlspaces

- **Standing room.** Floor to ceiling at least {{headroom}}: {{headroom:clicksUp}} of room. Give walkways 4 clicks
  (`build.corridor` makes 1024 by default), and more where she jumps. (guide: jumps)
- **Width.** One sector is enough for Lara: her radius is 100 units (`LARA_RADIUS`). Two sectors read as a corridor
  rather than a slot.
- **Doorway.** An opening between rooms is a wall portal: `build.connect-rooms` for rooms whose border walls overlap,
  `build.corridor` for rooms apart. Its height is the smaller room of the two sides at the portal, and the answers say
  whether Lara gets through. A door needs an open sector just inside the doorway. (guide: doors-and-their-triggers)
- **Crawlspace.** Room of at least the crawl height, {{crawlHeight}}, and below the headroom: {{crawlHeight:clicksUp}}
  of room makes one. `build.corridor` with a height below the headroom makes a crawlspace; `build.ledge` reports
  whether Lara crawls on top.
  - Keep its floor level: in a crawl Lara takes no step of a click or more (`M_CRAWL_BAD_POS` 255 in TRX
    `game/lara/col/crouch.c`, `CRAWL_STEPUP_HEIGHT` in TombEngine `Game/Lara/lara.h`).
  - Going in: she crouches on a floor at the same height. TombEngine also climbs into one from 1 click below, and from
    2 and 3 clicks with its setting `CrawlExtended` (`TestLaraVault1StepToCrouch` and the next tests in
    `Game/Lara/lara_tests.cpp`).
  - Coming out: she can lower herself from its open end to hang. At an end 1 click or more above the next floor she
    stops; in TombEngine Action or Jump takes her down from there (`TestLaraCrawlVault` in the same file).
- **Whether she crawls** is a box of the level settings, "Lara can crawl" (`rules.get` `moves.crawl`). It is ticked at
  first from TR3 on, not ticked for TR1X and TR2X, and not there for TR1 and TR2, which have no crawling. Where it is
  not ticked, a passage needs the headroom. Tick it (`rules.set-movement` with `crawl`) only when the user asked for
  it, not to get around a refusal.
- **Crawling in TRX.** A player of TR1X, TR2X and TR3X can turn crawling off, unless `enforced_config` locks
  `enable_crawling` in the game flow. When you build a crawlspace that the player has to pass, tell the user so.

## Steps, ledges and drops

- **Step**: up to {{stepHeight}} she walks. In whole clicks, as the classic engines build, that is
  {{stepHeight:clicksDown}} for each step. `build.stairs` makes even steps and refuses steps above the step height.
- **Low ledge**: 2 and 3 clicks, she pulls up at once (`M_IsLowVault`, TRX `game/lara/col/vault.c`).
- **High ledge**: 4 clicks up to the climb height, {{climbHeight}}, she jumps up and grabs the edge (`M_IsHighVault`).
  Higher needs a climbable wall, a block to stand on or another way.
- **Room on top**: she pulls up to stand only with standing room above the ledge, 730 units in TRX (`M_MIN_CLEARANCE`,
  `LARA_HEIGHT` less 32): 3 clicks. With less she cannot stand up there; TombEngine climbs into a crawlspace from just
  below it. (guide: corridors-doorways-and-crawlspaces)
- **Edges**: keep the edge of a ledge, a pit or water level across. A floor that differs by 60 units or more across
  her width counts as a slope, and she neither vaults onto it nor climbs out of water there (`SLOPE_DIF`, TRX
  `game/lara/const.h`).
- **Drops**: a fall of up to {{safeDropHeight}} does not hurt; longer ones hurt and kill. A drop into water deep
  enough to swim does not hurt.
- **Commands**: `build.ledge` (with `reachable` it refuses a ledge above her climb), `build.pit` (with `escapable` it
  refuses a pit she cannot climb out of, with `deadly` the bottom kills), `geometry.raise` for anything else, then
  `space.sector` to read each side as Lara meets it.

## Platforms with space below them

A raised floor is solid down to the ground: `build.ledge` and `geometry.raise` in one room make blocks, not platforms.
A gallery, a balcony, a walkway or a floor with a hole that Lara can go under is the floor of a second room, on top of
the first and joined to it by a portal in the floor.

1. **The lower room**, with its ceiling at the underside of the platforms and at least {{headroom}} above its floor.
   Its pillars and wall sectors carry on as solid floor in the room above.
2. **The upper room**: `rooms.create-adjoining` with `side` up, `area` the sectors of the whole hall and `depth` the
   height of the upper room. It makes the room and one portal over the area, and everything is open at first.
3. **The platforms**: `geometry.raise` in the upper room, `part` qa, `amount` 256, on the sectors of the platforms
   (`area`, or `cells` for a shape). A sector whose floor stands above the portal is closed there: a slab 1 click
   thick, with a floor on top and a ceiling below. Lowered by the same amount it is open again. Or read the floor grid
   of the upper room with `rooms.map`, write heights in place of the letter of the portal, and give it back to
   `rooms.build` with `room`.
4. **Thickness**: raise by more for a thicker slab, or lower the ceiling of the lower room there (`part` ws, a
   negative `amount`) for a beam below it. A floor closed at the height of the portal itself has no thickness and
   looks like paper from the side.
5. **More storeys and side rooms** the same way: `side` down for a cellar under a part of the floor, `rooms.build`
   with a letter in the ceiling grid when the lower room is larger than its opening, `build.connect-rooms` for what
   joins at the side.
6. **Check** from both rooms: `rooms.section` through the platform shows the slab, `space.sector` what Lara meets on
   it and under it, `space.jump` the gaps, and `view.look` from below whether something seems to carry it.

- A portal covers a rectangle. One portal over the whole hall with some of its sectors closed is easier to change
  later than many small ones.
- The floor of the upper room starts at the height of the ceiling below, so a climb to the platform is as high as the
  lower room plus the slab. Give Lara blocks, a ladder or stairs where that is more than {{climbHeight}}.
- Light ends at a room: put a light near the portal into both rooms. (guide: lighting)

## Jumps

Gaps are counted as empty sectors between the edge Lara runs off and the edge she reaches.

**Build to the setting of the level.** Its numbers are builders' rules of thumb. The tables below hold what Lara can
do at the most: say so when a jump relies on more than the setting.

- A gap of 1 sector is an easy jump.
- A running jump lands on her feet across up to {{landingGap}}, on a floor up to {{jumpLandingRise}} higher than the
  take-off.
- A running jump grabs the far edge across up to {{grabGap}}, an edge up to {{jumpGrabRise}} higher. She takes off at
  the edge of her sector, passes over the empty sectors and grabs the edge of the next one.
- She grabs only an edge with a wall below it to hang on (`M_TestHangJump`, TRX `game/lara/col/jump.c`), and pulls up
  only with standing room above it.
- A jump needs open sectors in between at the height of the take-off, and room above the arc: a low ceiling cuts it
  short. A lower target is easier.

`space.jump` judges a jump (lands, grab, out of reach, and the margins), low ceilings included. `space.route` takes
straight running jumps into account in the same way. Change the setting only when the builder asks
(`rules.set-movement`, for example `grabGap` 3.2 for the measured reach).

### How high she jumps and how low a ceiling may be

Heights above the floor she jumps from. No setting changes them.

| Jump | Her feet rise | She hits a ceiling lower than | Highest edge she grabs |
| --- | --- | --- | --- |
| Jump up | 954 units (3.7 clicks) | 1824 units (7.1 clicks) | 7 clicks; 8 is too high |
| Running jump | 784 units (3.1 clicks) | 1551 units (6.1 clicks) | 6 clicks, at the top of the jump |
| Standing jump forward | 784 units (3.1 clicks) | 1551 units (6.1 clicks) | 6 clicks, at the top of the jump |

- **Jump up**: 8 clicks of room leave the jump alone. With 7 her head just meets the ceiling at the top, and with less
  she drops back at once. The room over a ledge of 7 clicks starts above the ledge, so the ceiling over the floor in
  front of it must be higher than the ledge too.
- **Running or standing jump**: 7 clicks of room leave the arc alone. 6 clicks cost little; 5 and 4 shorten it.
- **To start** any of these jumps she needs 896 units (3.5 clicks) of room. With 3 clicks she walks, but jumps only
  forward off an edge (`TestJumpSetup`, TombEngine `Game/Lara/PlayerContext.cpp`).

### How far she jumps

The longest gap in sectors that is possible at all, taking off at the very edge. A player takes off earlier, so build
at least a quarter of a sector shorter, and in the open keep to the setting above ({{landingGap}} to land, {{grabGap}}
to grab).

| Target, compared with the take-off | Running: lands | Running: grabs | Standing: lands | Standing: grabs |
| --- | --- | --- | --- | --- |
| 4 clicks lower | 3.47 | - | 2.39 | - |
| 2 clicks lower | 3.17 | - | 2.19 | - |
| 1 click lower | 3.03 | 3.44 | 2.09 | 2.41 |
| the same height | 2.88 | 3.29 | 2.00 | 2.31 |
| 1 click higher | 2.73 | 3.14 | 1.90 | 2.21 |
| 2 clicks higher | 2.51 | 3.00 | 1.75 | 2.11 |
| 3 clicks higher | 2.29 | 2.85 | 1.61 | 2.02 |
| 4 clicks higher | 2.00 | 2.63 | 1.41 | 1.87 |
| 5 clicks higher | - | 2.34 | - | 1.67 |
| 6 clicks higher | - | 1.75 | - | 1.28 |

An edge 2 clicks lower or more goes by too fast to grab. With a low ceiling all the way, to a target at the same
height:

| Ceiling above the take-off | Running: lands | Running: grabs | Standing: lands | Standing: grabs |
| --- | --- | --- | --- | --- |
| 6 clicks | 2.66 | 3.07 | 1.85 | 2.16 |
| 5 clicks | 2.00 | 2.41 | 1.41 | 1.72 |
| 4 clicks | 1.49 | 1.97 | 1.07 | 1.43 |

A running jump needs a run-up of about one sector (`PLAYER_RUN_JUMP_TIME`, 22 frames of running).

### Where the numbers of the jumps come from

- The speeds, the start of each jump and the height of her hands are measured from Lara's animations in
  `TombEngine.wad2`, the wad that ships with Tomb Editor (a test reads them again).
- The flight follows the TombEngine source frame by frame (`Game/Animation/Animation.cpp`, `Game/Lara/lara_jump.cpp`,
  `Game/Lara/lara_tests.cpp`, `Game/collision/collide_room.cpp`).
- The classic engines fly a jump by the same rules, and their own Lara usually has the same speeds, but that is not
  measured. None of the numbers was measured in a running game.
- A changed Lara in the wad of the level can jump differently.

## Triangles

A floor or a ceiling is cut along a diagonal into two triangles. Each is a face of its own (`floor` and
`floor_Triangle2`, `ceiling` and `ceiling_Triangle2`), and each can have its own height and slope, or open into
another room alone. So look at both halves of such a sector:

```
 triangular step      diagonal wall       pool edge
  +-------+            +-------+           +-------+
  |high /_|            |wall /_|           |ice  /~|
  |   /___|            |   /___|           |   /~~~|
  | / low |            | / floor           | / water
  +-------+            +-------+           +-------+
```

### Whether the level may have them

- `rules.get` `triangles` says so. The builder can tick "Only square floors and ceilings (no triangles)" in the level
  settings.
- TR1 and TR2 have no triangles at all (TR1X and TR2X have them). The game takes one slope for the whole sector, so
  Lara stands above or below what is drawn, and a diagonal wall does not stop her.
- Without triangles, build with flat floors and slopes of the whole sector. A flat floor that is only split for its
  textures is still square. `geometry.raise`, `geometry.randomize`, `geometry.realign`, `geometry.smooth`,
  `geometry.detach-halves`, `sectors.set-kind`, `sectors.set-diagonal` and `rooms.build` refuse a floor or a ceiling
  that was square and would not be any more, and `objects.edit` refuses it for the collision that a ghost block moves.
- `allowTriangles` lets one call make them. Use it only when the user asked for triangles, for example where the
  player cannot go, and tell the user the sectors that the answer lists. Do not untick the box
  (`rules.set-only-squares`) to get around a refusal.

### Reading and texturing the halves

- `sectors.get` gives `floorTriangles` and `ceilingTriangles` where the two halves are not alike: how they differ
  (`portal`, `step`, `slope`, `wall`), and for each half its face, its corner, whether it is solid, a portal or a
  wall, and its heights.
- `rooms.map` notes the sectors that a portal opens in only one half: their cell shows the letter of the portal
  although the other half is solid.
- `textures.apply` takes both halves unless you filter. `opening` `portal` takes only the faces of a portal (the
  water), `opening` `solid` only the rest. `half` `higher` or `lower` takes one half of a triangular step. `slope`
  `flat` or `steep` separates a flat half from a slope. For single faces use `textures.apply-faces`.
- The answer of `textures.apply` lists under `alikeTriangles` the sectors whose two halves got the same texture
  although they are not alike: look at each of them.

### Triangular steps and diagonal walls

- **Triangular step**: `sectors.set-diagonal` with target `floorStep`, then `geometry.raise` for the main half (with
  `oppositeDiagonal` true for the step half), both in whole clicks. Then texture the top (`half` `higher`), the foot
  (`half` `lower`) and the step between them (`surfaces` `wall`, `wallParts` `floorStep`, `wallSides` `diagonal`).
- **Diagonal wall**: only the open half has a floor and a ceiling, so one `textures.apply` with floor and ceiling is
  enough. The wall itself is the wall side `diagonal`, part `middle`.
- **A slope that runs on past a diagonal wall**: the open half need not be flat. Its floor has three corners, each
  with a height of its own, and so has its ceiling, so a slope or rubble along a wall can run on through the corner.
  `build.slope` takes open floor only, so finish the corner by hand: `geometry.raise` with the corner of the open half
  in `halves` and one corner as `arrow`, once for each corner (`part` `qa` for the floor, `ws` for the ceiling). The
  wall itself stays as it is. When the answer says that the wall half is in the way, move that half first, with
  `oppositeDiagonal`: nobody sees its height.

### The edge of a pool

Where the pool below has a diagonal wall, the surface above it is half water, half ground.

1. Texture the water with `opening` `portal` and the ground around it with `opening` `solid`.
2. Read `sectors.get`. Where `isOneFace` is true, the room draws the sector as one square, so the water covers the
   solid half too. Note the corner of its solid half, then split it: `sectors.set-diagonal` with target `floorStep` in
   the room above the water. The split changes no height, but it also decides which half is open. Read the sector
   again: until `floorTriangles` says `portal` with the solid half at the same corner as before, call
   `sectors.set-diagonal` again. Each call turns the split by a quarter.
3. Texture the solid half again with `opening` `solid`, and the water with `opening` `portal`.
4. `level.check` with the check `poolEdges` finds solid halves that still show the water. Do the same for the ceiling
   of the pool, which is seen from under water.

## Slopes

- **Walkable**: at most 2 clicks of rise across a sector along X and along Z (26.6 degrees on one axis). A floor that
  rises 2 clicks along X and 2 along Z is walkable. In TombEngine the limit is 743 units along one axis.
- **Slide**: more than 2 clicks across a sector along X or along Z. Lara cannot stand on it and slides to its low
  side.
  - The classic engines slide on a tilt above `MAX_SLOPE` 2 on either axis (TRX `game/rooms/const.h`,
    `Lara_Col_TestSlide` in `game/lara/col/land.c`).
  - TombEngine slides from 36 degrees on (`DEFAULT_STEEP_FLOOR_SLOPE_ANGLE`, `Game/collision/collide_room.h`), which
    is 744 units across a sector: 3 clicks are 36.9 degrees, 2 along X and 2 along Z are 35.3.
  - Quicksand and swamp rooms (TR3) do not slide.
- **A slope that runs up to a ledge takes its edge away**: there is no wall below it to hang from, so a jump that
  needs a grab ends on the slope and she slides back. A jump out of a slide goes down the slope only.
- **Use slides for one-way paths and traps**: she cannot walk up one. End a slide on a flat floor, at a jump or over
  water, and check what she lands on.
- `build.slope` with `slide` false refuses a slope steeper than walkable; with `slide` true it refuses one that is not
  steep enough.

## Ladders: climbable walls

- **Engines**: TR2 and later, and TR1X (`rules.get` `moves.climbableWalls`).
- **Set the flag** `climbNorth`, `climbEast`, `climbSouth` or `climbWest` with `sectors.set-flag` on the sectors in
  front of the wall, the side toward the wall. The engine reads the flag of the sector Lara is in for the way she
  faces (`M_TestSectorTrigger`, TRX `game/rooms/floor_data.c`). A tall wall spans rooms: flag the sectors in front of
  it in every room the climb passes.
- **`sectors.set-flag` toggles** unless you give `on`: read `sectors.get` first. With the editor option to probe
  attributes through portals on, the flag goes to the lowest sector the portals lead to.
- **The wall** is solid, flat and upright, with no gaps. Lara steps onto it from the floor when it rises 8 clicks or
  more in front of her, higher than a ledge she climbs (`M_IsLadderVault`, TRX `game/lara/col/vault.c`); otherwise she
  reaches it with a jump. At the top, give her a floor with standing room ({{headroom}}).
- **Check**: `space.route` follows climbable walls (legs of kind `ladder`).

## Monkey swings

- **Engines**: TR3 and later, and TR1X and TR2X (`rules.get` `moves.monkeySwing`).
- **Set the flag** `monkeyswing` with `sectors.set-flag` on the sectors under the ceiling she hangs from.
- **Keep the ceiling level**: she does not swing to a ceiling that differs by more than 50 units
  (`M_MONKEY_CEILING_SHIFT`, TRX `game/lara/col/monkey.c`).
- **Leave room to hang**: 4 clicks are enough. TombEngine wants more than 850 units from floor to ceiling
  (`LARA_HEIGHT_MONKEY` in `CanGrabMonkeySwing`, `Game/Lara/PlayerContext.cpp`); TRX hangs in 600 (`M_MONKEY_HEIGHT`).
- **Within reach**: she grabs the ceiling when her head meets it in a jump (`M_TryMonkeyGrab`, TRX
  `game/lara/col/jump.c`). A jump up reaches 1824 units above the floor she jumps from, so 7 clicks at most.
  (guide: jumps)
- `space.route` does not follow monkey swings.

## Water

- **A pool**: water is a room of its own, of the type water. `rooms.create-adjoining` with side `down` makes the pool
  under an area of the floor, joined by a portal; `rooms.edit` (`type` `water`) makes it water, and `rooms.get` reads
  it as `water`. `build.connect-rooms` joins a room that already sits under another. The surface is the ceiling portal
  between the water room and the room above it.
- **Show the surface**: a new portal draws no faces. Give the floor portal of the room above `opacity`
  `traversableFaces` (`objects.edit`), so that Lara falls through, and texture it. The ceiling portal of the pool
  needs the same for the view from below.
- **Swimming**: make pools 3 clicks deep or more. In TombEngine Lara swims where the water is 704 units deep
  (`SWIM_WATER_DEPTH`, `Game/Lara/lara.cpp`), whether she wades or falls in. In the other engines she swims deeper
  than 730 units when she wades in (`LARA_SWIM_DEPTH`, TRX `game/lara/const.h`), and deeper than 474 when she falls in
  (TRX `game/lara/control.c`).
- **Openings under water**: she needs {{swimHeight}} of room. An opening that low is hard to hit for a player, so make
  a way that everybody has to find 2 clicks high.
- **Wading**: in shallower water she wades, from 1 click deep in TR3 and later (`M_WADE_DEPTH` in TRX
  `game/lara/control.c`), from 1.5 clicks in TR2, TR1X, TR2X and TombEngine (`WADE_WATER_DEPTH`). TR1 has no wading. A
  player of TRX can switch it off (`enable_wading`).
- **Climbing out**: the floor at the edge is at most {{waterExitHeight}} above the surface, level across, with room
  above it (`M_TestWaterClimbOut`). A higher edge needs steps or a ledge out of the water.
- **Air**: 1800 frames at 30 a second, one minute under water (`LARA_MAX_AIR`, the countdown in TRX
  `game/lara/control.c`). Keep a tunnel well within it, or give air pockets.
- **Check**: `space.sector` and `space.route` know water (`swims`, legs `enterWater`, `swim` and `leaveWater`).

## Doors and their triggers

- **A door with its opener**: `build.door` places both with their triggers in one step. `opener` is `trigger` (sectors
  that Lara walks onto), `switch` (a switch on a wall) or `key` (a key hole or puzzle hole). `placeables.list` with
  `category` `door`, `switch`, `keyHole` or `puzzleHole` gives the ids.
- **Where a door stands**: on an open sector just inside the doorway. It closes the neighbor sector on the side given
  in `blocks`; when that sector is a wall portal, the matching sector of the room beyond closes too. The engines read
  the side from the rotation of the door (`Door_Initialise`, TRX `game/objects/general/door.c`; `InitializeDoor`,
  TombEngine `Objects/Generic/Doors/generic_doors.cpp`), and `build.door` turns it for you.
- **Where a switch or a hole hangs**: on a wall. Lara uses it standing in the sector in front, facing the wall. The
  trigger of the opener sits on that sector, followed by a trigger for the door. Do not put the opener on the sector
  the door closes.
- **Other triggers**: `triggers.add`, and `triggers.edit` to change one. `rules.trigger-guide` tells what each type
  and target does, what several triggers on one sector do together, and the usual setups.
- **Check**: `space.route` ignores doors and objects, so make sure that the opener is reachable before the door it
  opens. `level.playability` follows the doors and keys and says which door or hole stays shut and why.

## Rooms that change: flip maps

A flip map swaps a room for a second version of itself while the game runs. A trigger does it in every engine, without
a script. Think of it first whenever a room should change its shape, its look or its state: a giant lion's head whose
mouth opens so that Lara can walk in, a floor that has collapsed, a hall that is flooded or drained, a room that has
burnt out, a wall that is now a passage.

### Building one

1. **Finish the room**: shape, portals, textures, lights and triggers.
2. **Copy it**: `flipMaps.add-room` makes the flip room, a copy in a slot of its own.
3. **Change only what should differ there**, with the same commands and that slot. What you change in one version
   later is not copied to the other, except for portals, which both share.
4. **Set it off** with `triggers.add`, `targetType` `flipMap` and the group as `target`, where Lara walks, at a switch
   or at a pickup. A switch flips the room back when she pulls it again, unless the trigger has `oneShot`. An
   antitrigger flips nothing back. A `pickup` trigger needs 64 in the OCB of the item in TR4, TR5, TRNG and
   TombEngine.
5. **Show it.** The usual way is an instant flip that a camera shows: the mouth is closed, and then it is open.
   Players know it from the original games. `rules.trigger-guide` has the set of triggers under "Room that changes,
   with a view of it". For more of an event, let a flyby (`flyByCamera`, where `triggers.options` lists it) glide
   slowly over what changed. Do not add a moving jaw or other animations unless the user asks for them.

### What to know

- **What belongs to a version**: the shape, the room type (such as water), textures, lights, static meshes and
  triggers. A trigger that has to work in both states stands in both rooms.
- **Moveables stay in the base room**: enemies, pickups, doors, switches and Lara. The engines keep the moveables of
  the base room when the room flips, so one in the flip room would never be in the game, and the editor refuses it.
  Those of the base room are there in both states: place them where neither shape puts them into a wall. Cameras,
  sinks and sound sources are not copied either.
- **Both versions share their portals.** For a mouth that opens onto a room behind it, make the portal in the finished
  room and stand closed jaws in front of it in the base room: wall sectors, or a floor and a ceiling that meet. The
  flip room has them open. Only the faces of a portal (`opacity` in `objects.edit`) are set for each version.
- **Groups.** Rooms of one group flip together (`flipMaps.set-group`), so a change across several rooms needs one
  group and one trigger. TR1, TR2 and TR3 have a single group: every flip room of the level changes at once. TR1X,
  TR2X and TR3X do the same until `trxUseAlternateGroups` of the level settings is on; then groups 0 to 9 flip on
  their own.
- **Water that comes or goes: flip the room above it too**, in the same group. The reflection and the moving surface
  are stored in the room above the water, so it keeps the effect of the base state when only the pool flips.
- **Where Lara stands** when it flips has the same floor and ceiling in both versions.
- **Check it by playing.** `space.route`, `level.playability` and the other checks read the level with every flip map
  off, so they say that the way through the open mouth is closed. `level.playability` can be told otherwise with
  `flipMaps`. Play that part, and tell the user when you could not.

## Scripts and what the engine already does

Write any script that the level or the user calls for, but do not rebuild in Lua what the engine already does. Picking
up items, keys and their holes, switches, doors, traps and flip maps work without a script. A copy of them does not
play quite the same, and the player notices.

- **Look for the ready-made way first**: an object (`placeables.list`), a trigger (`triggers.options`) or a flip map.
- **The slot makes an object what it is.** A model of a key belongs in the slot of a key or puzzle item, its lock in
  the slot of the matching hole, and a lever in the slot of a switch. Then Lara picks the key up from any side, the
  action icon shows, the key is in the inventory and it fits its hole, all without a script.
- **The sign of a rebuilt pickup** is a script that waits for the action key beside an object, hides the object and
  adds an item to the inventory. In TombEngine, `Lara:Interact` takes her only within 40 degrees of the front of the
  object unless the script says otherwise (`LaraObject.cpp`); an ordinary pickup has no front.
- **A script can use the ready-made part and do more with it.** Leave the pickup to the engine, and let the Lua script
  of the level play an animation of its own for it, open a door or start a scene once Lara has the item.
- **Show the action icon where a script lets Lara use something**, or nobody finds it. Give `Lara:Interact` its last
  argument, `Objects.InteractionType.USE` (or `PICKUP`, `TALK`); without it there is no icon. A script that does not
  call it uses `ShowInteractionHighlight` of the moveable, in every frame in which Lara can use it.

## Floors that open, and items on furniture

### What carries Lara

A model is not a floor. Lara cannot stand on a static mesh or an ordinary moveable: its box pushes her away, and the
box of an animated one can still block the way after it has moved aside. Make whatever she walks on top of from
sectors, raised or sloped; models on it are only decoration, without collision and close to the surface. Where she
walks on something that opens, such as a pane of glass over a pool, use one of these:

- **The floor portal itself**, for a pane that is there and then gone. Join the rooms with the portal and make the
  flip room of the room above. Then set `opacity` with `objects.edit`: `solidFaces` in the base room, which Lara
  stands on, and `none` in the flip room. Texture the solid faces with glass, or with a transparent texture when a
  model shows the pane. The pool has one ceiling portal for both versions: it does not hold her from below.
- **A trapdoor**, for one that is seen to open: the model in a trapdoor slot, set off by a trigger. It is a floor
  while it is closed. An animation of its own can slide it aside. In TR3 it holds Lara only where a trigger on the
  sector names it, as a bridge does. In TR4, TR5 and TRNG it only closes an opening between two rooms and is no floor
  in mid-air.
- **A bridge**, for a floor that stays. TRX and TombEngine need no trigger for it. In TR3, TR4, TR5 and TRNG it holds
  Lara only where a trigger on the sector names it: put a `dummy` trigger with the bridge as its target on every
  sector that it covers, on the solid floor below it, in the lowest room when rooms lie above each other.
- **A ghost block** makes a floor that is not drawn, for example under a model, and it can stand in one version only.
  Do not put one over a floor portal: one version with a ghost block there closes the portal in both.

`placeables.describe` says for each slot whether she can stand on it and what it needs.

### Clutter on the way

What looks as if one could walk over it gets no collision: rubble, small stones, bones, leaves, planks or shards on a
way that she takes. She then walks through it, so keep it so low that her feet do not vanish in it, and out of the
middle of the way and of the mouth of a crawlspace when it is higher. What looks like an obstacle stays solid: a
statue, a column, a crate, a boulder, furniture.

- **Look for it**: `space.route` and `level.playability` do not see static meshes. `objects.list` answers where they
  stand, but not how large they are; WadTool answers `static.collisionBox` in `object.get`. Compare the two along each
  main way, or walk it in the game.
- **For every copy of a static mesh**: `static.setProperties` of WadTool with a `collisionBox` of six zeros. The
  visibility box stays. Every engine takes such a box as no collision. It counts in every level that uses the wad:
  when the mesh is needed both ways, or other levels use the wad, `object.copy` it to a free slot and empty the box of
  the copy. **Ask before you change a wad that is not only for this level.**
- **Without touching the wad**: in TRNG `objects.edit` with `ngFlags` `disableCollision`, for a single one. In
  TombEngine a script, `Static:SetCollidable(false)`, for one with a Lua name or for all that
  `Objects.GetStaticsBySlot` finds; once in `OnStart` is enough, saved games keep it.
- A static mesh that is merged into the room (level settings) keeps its collision box all the same.
- In TR4 and TRNG do not sink a mesh with an empty box below the floor: the game then closes its sector to pushable
  blocks (`stopper`).

### An item on a table, a fountain or a pedestal

- **TombEngine**: the item needs an OCB. With OCB 0 the engine puts a pickup on the floor of the sector when the level
  starts, wherever it was placed, so it ends up inside the furniture and cannot be seen. OCB 3 (a high pedestal) and 4
  (a low one) leave it up there and choose how Lara takes it (`InitializePickup`, `Game/pickup/pickup.cpp`).
- **TR4, TR5, TRNG and TRX** do not put it on the floor. In TR4 and TRNG, OCB 3 and 4 choose how she takes it.
- **Its height**: TombEngine, TR4, TR5 and TRNG lift the item with OCB 0, 3 and 4 by the lower edge of its model, so
  give the object the height of the top of the pedestal. When the model looks right in the editor, the item floats in
  the game.

### One key for one lock

When an answer was an error or did not come, read `objects.list` before you add an item again, and read it once more
at the end: two keys at the same place look like one. `rooms.duplicate` copies the items of a room too.

## Textures that run on

- **Look at the sheet first**: `textures.sheet` shows the tiles with their numbers, `textures.tiles` tells which of
  them repeat without a seam and which join on the right or below, in which turn, and `textures.preview` shows one
  large. Write down a short list before you apply anything: the wall, its base, its top band, the corner piece, the
  floor and its edge, the ceiling.
- **By surface, not by face**: `textures.apply` with one tile for all walls of a room, then the bands, with
  `wallParts` and `wallSides`. Do not choose the tile of each face by chance: two tiles that do not join make a seam
  at every edge. Variation is a patch of a few faces with a tile that joins, or a single object.
- **A picture larger than a sector**: `alignment` stretch lays one texture `area` across several sectors or up a wall
  that is divided into faces. When you paint one for a place, such as worked stone that breaks off into rock, paint
  the whole wall and not each face: where the tiles beside it have 64 pixels for a sector, 16 are a click.
- **A face lower than its tile**: with the whole tile the picture is squeezed, with a cut `area` it ends in the
  middle. Cut along a line of the picture (a row of bricks, the edge of a frame), take a tile made for that height, or
  a plain one. `uvMode` fit cuts only for slopes, not for low faces.
- **Corners and ends**: let a band run on around the corner with the same tiles at the same height, and end a pattern
  at a pillar, a frame or a trim, not in the open wall.
- **Tiles that belong together corner by corner**, such as a set for broken walls (whole blocks, bare rock, and a tile
  for each mix): decide once for every corner of the wall what it is, and let each tile follow from its four corners.
  Two neighbors fit when they agree at the two corners that they share. Chosen by eye, many do not.
- **One room as a pattern**: finish one, look at it with `view.look` and `textured` shading, then carry it to rooms of
  the same shape with `textures.copy-room`.
- **Check**: `textures.check` finds faces that are squeezed, turned, mirrored or shifted against their neighbors. It
  does not find two pictures that do not belong together, nor one cut off at the top of a wall: look for those.
- **Look with `textured` shading for faults and with `lit` for the mood**: a dark room hides a wrong tile. `statics`
  false takes a light beam or another static mesh out of the way of the picture. Two kinds of rock with a different
  tint look like a hard cut side by side.
- **Look the way Lara does**: a row of pictures along the way, the camera (`position` of `view.look`) about 700 units
  above the floor and the `target` at the next point. From above a ceiling or outside of a room one sees missing walls
  that are no fault.

## Sounds of the ground

TR3, TR4, TR5, TRNG, TR3X and TombEngine play a sound of the ground under Lara's feet: snow, sand, wood, metal and so
on. The other engines have one sound for every floor.

- **When a level has its textures, give each texture of the ground the sound of what it shows**:
  `textures.set-footstep` with the squares of the sheet. `textures.get-tile-maps` reads what is set. Without it
  everything sounds like stone.
- **The sound belongs to the squares of the texture** (64 pixels each), not to a face or a room. Every floor with this
  texture has it, in every room.
- **It stays at its place in the picture**: after tiles changed places there, sand can sound like stone, and no check
  says so. Read the sounds with `textures.get-tile-maps` and set them again.
- **A sector has one sound**, that of the texture of its floor. On a slope or a split floor of two textures the first
  triangle decides, so take textures of the same kind there.
- **Standard sounds**: mud, snow, sand, gravel, ice, water, stone, wood, metal, marble, grass, concrete, old wood, old
  metal. Custom sounds need sounds of their own, so use them only when the user asks.
- **Footprints** come with the sound; there is nothing to place and no script to write. TombEngine draws them on mud,
  snow, sand and gravel for some seconds, when the wad has the sprites for them (1 and 2 of `MISC_SPRITES`, left and
  right, the same for every floor), and not on bridges (`Game/effects/footprint.cpp`). TR3 and TR3X draw them on mud,
  snow, sand, gravel and ice (TRX `game/fx/footprint.c`).

## Lighting

- **Ambient** (`lights.set-room-ambient`): the light every face gets. The editor's default of 0.25 is a dim room. TR1
  and TR2 keep it as a gray.
- **One subtle sun for depth** (`lights.set-room-sun`). Point, shadow and effect lights light faces by distance alone,
  so a room lit only by them looks flat. A sun light lights every face turned toward its direction, which gives the
  shapes depth like light bouncing off the walls. Give most rooms one, colored for the space: daylight outdoors (warm
  white), moonlight (a dim cool blue), or the warm tone of a nearby lamp or torch. Point it down and off the axes so
  each wall gets a different share. `lights.check` suggests a tilt of -50, a heading of 30 degrees and the intensity
  that gives a room depth without washing it out.
- **Rooms meant to be dark** (a crypt, a cave lit by a flare) get no sun. Pass them as `darkRooms` to `lights.check`,
  or `meantToBeDark` to `lights.levels`, and they are not reported as too dark or flat.
- **Other lights** (`lights.add`, `lights.edit`, `lights.move`): a point light for a lamp or torch, a spot light for a
  shaft of light, a shadow light to darken a corner, an effect light for a small baked glow, fog bulbs from TR4 on.
- **Rooms on top of each other.** A light lights only the faces of its own room. The compiler blends the color where
  two rooms meet, but a light near a portal in a floor or a ceiling can still end there in a hard edge: put the same
  light into both rooms.
- **Light count**: the classic engines take at most `roomLightCount` (20) dynamic lights in a room (`rules.get`).
- **Check**: `lights.relight` bakes the rooms, `lights.levels` and `lights.check` estimate the light and report rooms
  that are too dark or flat, and `view.look` with lit shading shows the result.

### Sun lights in the engines

No engine limits the sun lights of a room, but use one: `lights.set-room-sun` refuses a room with more than one.

- **TR1 and TR2** light rooms in gray. A sun light is baked into the rooms but lights no moveable: the compiler drops
  it from the lights it writes for them (`ConvertLights` in `TombLib/TombLib.Compilers/LevelData/Compilers/Rooms.cs`).
- **TR3** lights a moveable with only one sun of its room, the last in the room's list (`M_CalculateLightSmoothed`,
  TRX `game/output/lights/tr3.c`).
- **TR4** takes the first 21 lights of the room for a moveable, suns included (`M_CreateLightList`,
  `M_MAX_ITEM_LIGHTS` in TRX `game/output/lights/tr4.c`).
- **TombEngine** lights a moveable with its 8 brightest lights, counting a sun of its own room at full strength
  wherever it is (`CollectLights` in `Renderer/RendererFrame.cpp`, `MAX_LIGHTS_PER_ITEM` in
  `Renderer/RendererEnums.h`).
- **TR5** was not read for this guide.

## Before you say that a level is finished

The checks of the editor find holes and wrong numbers. What looks odd, plays badly or can be skipped shows only in
pictures and in the game. Go through this list for each room that you built: once when it has its textures, and once
more after the last change. What the user or the notes of the builder want otherwise is no fault.

Take the pictures from the height of Lara's eyes (guide: textures-that-run-on): one from each entrance, one from the
middle, one back to the door.

### Shape

- Size: put the floor, the height and the longest view of each room beside a room with the same task in a level that
  the user likes. In two levels that players liked, the longest view of the usual room was 6 to 10 sectors, about 40
  percent of the floor sloped, and 100 sectors held 13 to 28 objects. This is a starting point, not a rule.
- One sentence says what each room was for, and what the eye meets first in it.
- Slopes and broken ground lie where something happened, in one movement over several sectors. A small step at every
  corner looks like noise. What is meant to be level is level: `rooms.map` shows the odd heights.
- The floor on both sides of a doorway is level or a stair, and the sector beside it is free of pillars.
- Path, door and the thing at the end of the view share one axis. Walls between two rooms do not look like paper.
- A hole in a ceiling or a wall has a reason that can be seen: rubble below it, roots, a grille.

### Textures

- `level.check` with `untextured` and `seams`, then `textures.check`: read its stretched and turned faces one by one.
- Whole walls with `textured` shading: no stones cut off at the edge of a tile, no plain strip that looks like a hole,
  no kind of stone that stops dead at another in a doorway.
- A picture, a relief or a sign lies on a wall that is whole, flat and as large as the picture. Pictures on the floor
  stand upright for somebody who comes in.
- One room has one age: no clean floor under a worn wall. No motif comes so often that one starts to count it.
- The frames of each animated texture are still on the right tiles (`textures.list`), and the ground sounds right.

### Objects

- Look at every kind of model from the front, from behind and from below, for open sides and for faces seen from the
  wrong side. After a change of one figure look at all its relatives: broken, small, as a pickup, in the inventory.
- Objects stand on something. A lifted pickup shows only in the game.
- In the game, watch her hands at each lever, key hole, pushable and pickup. The wall behind a lever or a key hole is
  whole.
- Watch each door halfway and fully open, from both sides: it does not flicker and does not stick out anywhere.
- She does not walk through what is large and solid, and small clutter does not stop her.
  (guide: floors-that-open-and-items-on-furniture)

### Light and water

- Each light has a source that you can point at. A shaft of light begins at an opening and ends in a bright patch of
  its own color. Each room has a brightest place and a dark part (`lights.levels`).
- A flame sits in the middle of its bowl, a waterfall starts at a mouth and ends in water, spikes and darts come from
  holes.
- Look at water from above, from its surface and from below, and through every opening of a room that is flooded: no
  dry room stands beside a wall of water. Compare both versions of a flip room face by face.

### The way

- Try to get the reward without the puzzle: `space.jump` from each ledge, then the longest jumps in the game, also at
  an angle. Walk every one-way corridor from its end.
- Leave each puzzle without its reward, or half done, and see whether she can come back.
- Let every timer run out once, then do it again.
- Fall into every pit: it kills, or it has a way out and best a small reward as well.
- Crawl through each crawlspace both ways and stand up at both ends.
- Play the parts of the level in another order, and come back to each after all is done. Nothing starts a second time,
  and nothing else starts it.
- No single move goes on for much more than 6 sectors without something new, such as a view, a trap or a rest.
- Save and load in the game at each kind of place, also in the middle of a scene.

### Cameras and sound

- What a lever did is in sight or shown by a camera for 2 to 4 seconds. The lock gives a hint where its key is.
- After each camera and each scene the view comes back to her, and she can move.
- Each part of the level has a soft background, and music only for moments. Read the log of the game for sounds that
  are missing. Whether a sound can be heard and fits is a question for the user.

### The world outside

- From every place that she can reach, also through windows and over walls, the view ends at something: hills, trees,
  a higher wall, the sky. Turn the camera there in the game, too.
- Trees near the way have a body, and those made of crossed planes stand far off. No tree or lamp hangs in the air.
- A house has the same walls, windows and roof from inside and from outside.

### The report

Say what was played, on which build and with which help, such as refilled health, and what nobody has tried. "It can
be finished" and "it looks right" are two things, and each needs its own look.
