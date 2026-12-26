# What to take for which wish

Read this before you build something yourself. **An object or a feature of the engine comes before a script**, and a
command that does the whole job before many small steps. Each entry starts with a wish.

- Names such as `build.door` are commands. "(guide: water)" is that section of `rules.guide`, "(engine: objects)"
  that section of `rules.engine-guide`: pass it as `section` when you need the rest.
- "Rule:" marks how the program or the engine works. Everything else is a habit that often works. The wish of the
  user and the notes of the builder, which come with this answer, stand above it.
- **What an object brings along and still needs:** `placeables.describe`, by the wish (`wish` "fire") or by its slot.
  Read it before you add a sound, a light or a script to an object.
- Not here, and not in the guides? Look at `placeables.list` and `triggers.options`, then ask the user.

## Making something happen

- **Find the ready-made way in this order:** an object that does it by itself, a trigger that switches an object, a
  flip map, then the means of the engine below, and a script of your own last.
  (guide: scripts-and-what-the-engine-already-does)
- **A door, a switch, a key, a trap, an enemy, a pickup:** a trigger on the sector (`triggers.add`), a door with its
  opener in one step (`build.door`). Rule: the first target of a `switch`, `key` or `pickup` trigger is the switch,
  the hole or the item itself; what it acts on follows. **All types, sets and recipes:** `rules.trigger-guide`.
- **Only when Lara stands on the floor:** the type `pad`. Rule: `trigger` also goes off while she jumps over.
- **Set off by something else than Lara,** such as a pushed block or a rolling ball: the type `heavy`.
- **Only once:** `oneShot`. **Several conditions for one door:** `codeBits`, some of the five in each trigger.
- [TombEngine] **Anything that calls a script function, or is not a whole sector from floor to ceiling:** a volume
  with an event set (`eventSets.add`, then `volumes.add`). It knows enter, inside and leave, and who sets it off. Do
  not ask for Lara's position or room in `OnLoop`. Triggers stay right for the list above and for a classic level.
  (engine: ways-to-make-something-happen)
- [TombEngine] **Something without a place** (the start of the level, an item used): a global event set,
  `eventSets.add` with `kind` `global`, or a callback of the level script. (engine: the-lua-script-of-a-level)
- [TombEngine] **The user wants no Lua:** nodes in the event set. Only the user can build them, in the event set
  window. Offer it, and do not replace nodes that are there.
- [TombEngine] **A sign for a script:** an event set or a variable. Never an `EARTHQUAKE` or another object that does
  something by itself. (engine: objects)
- [TRNG] **Always the same effect where Lara walks:** one trigger with a flip effect or an action. **Only if
  something is so:** a `conditionNg` trigger. **Several things, or a choice:** a TriggerGroup. **One after another:**
  an Organizer. **Without a place:** a GlobalTrigger. Rule: no volumes, no Lua. (engine: the-four-building-blocks)
- [TRX] **An area with a shape of its own, or enter and leave:** a zone in the level script (`trx.zones.box`). Rule:
  `volumes.add` and `eventSets.add` are not for this engine. **From a trigger into the script:** a free flip effect
  number and `on_flip_effect`, which is called in every frame. (engine: scripts-lua)
- [TR1, TR2, TR3, TR4, TR5] **More than a trigger can do:** this engine runs no script of yours during play. Use
  objects, triggers and flip maps, or tell the user which wish needs another engine.

## Things that move, burn, hurt or break

- **Any thing with a behavior:** look for its slot first (`placeables.describe` with the wish). The slot makes an object what it
  is. A model in the slot of a pickup, a hole, a switch or a door needs no script.
  (guide: scripts-and-what-the-engine-already-does)
- **A block to push, a ball that rolls, spikes, darts, blades:** their slots. Put a ball on a slope: it does not
  start on a level floor.
- [TombEngine] **Fire, a torch, a jet of flame:** `FLAME_EMITTER`, switched on by a trigger. Rule: it brings its own
  sound and a flickering light, it burns Lara, and its tint (`objects.edit` `color`) colors flame and light. Add no
  sound source, no light and no script to it. Keep about half a sector free around it, and put none where a jump ends
  or where she climbs up. **A smaller fire, or one that must not hurt:** `FLAME_EMITTER2`, OCB 0, 1, 3, 4 from large
  to small. Rule: it burns nobody, and of these only OCB 0 has a light. (engine: objects)
- [TombEngine] **Smoke, steam, bubbles, waterfall mist, shaking ground, a rope, a laser:** `SMOKE_EMITTER`,
  `WATERFALLMIST`, `EARTHQUAKE`, `ROPE` and the laser slots. Read the OCB first. (engine: objects)
- [TombEngine] **Spikes, a rope or a fire that "is not there":** Rule: they sleep until a trigger switches them on.
  Give them a trigger that Lara meets before, or all `codeBits` in `objects.edit`, which switches them on from the
  start. Spikes with OCB 1 do not hurt her while she walks, only when she runs or falls.
- [TombEngine] **Free movement of a model:** an `ANIMATING` slot with an animation. A script that sets a position in
  each frame is for what no animation can do.
- [TombEngine] **A lever for a door on a timer:** a `SWITCH_TYPE` slot. Rule: a `LEVER_SWITCH` or a switch on the
  ceiling stays pulled when the time is up, and Lara may be locked out for good.
- [TRX] **Fire:** `flame_emitter`, switched on by a trigger. Rule: it brings its own sound, and a light while the
  player has fire lighting on. Behavior is set with properties (`objects.set-lua-properties`), not with an OCB.
  Spikes need no trigger. (engine: objects)
- [TRNG] **Fire:** the flame emitter, OCB 0 for a fire, negative for a jet. **Something that glides or turns without
  an animation:** the move actions on an `ANIMATING` slot. (engine: objects)
- [TR4, TR5] **Fire:** the flame emitter with a trigger. **Free movement:** an `ANIMATING` slot with an animation.
- **An enemy:** place it, then wake it with a trigger that Lara meets a moment before. Check with `pathfinding.reach`
  that it can get to her.
- **Other enemies or models in place of those that are there:** `objects.replace`. Rule: place, name and triggers stay;
  health and damage are those of the new slot.

## Something to stand on

Rule: **a model is not a floor.** A static mesh or an ordinary moveable is solid and pushes Lara away, but she cannot
stand on it. Decide first what carries her.

- **A block, a ledge, a pillar top, a mound of rubble she climbs:** the floor of the room itself (`build.ledge`,
  `geometry.raise`). It is solid down to the ground. (guide: steps-ledges-and-drops)
- **A gallery, a balcony, a floor with a way under it:** the floor of a second room on top, joined by a floor portal
  (`rooms.create-adjoining`). (guide: platforms-with-space-below-them)
- **A thin floor in mid-air that stays:** a bridge slot, flat or tilted.
- [TombEngine, TRX, TR1, TR2, TR3] **A floor that opens:** a trapdoor slot. Rule: it is a floor while it is closed.
- [TR4, TR5, TRNG] **A floor that opens:** a trapdoor slot at an opening between two rooms. Rule: it only closes that
  opening, and a trigger must name it. In mid-air it is no floor.
- **A floor that breaks, rises, slides out or is pushed:** the slots for falling blocks, raising blocks, platforms
  and pushable blocks. Not a model moved by a script: Lara would fall through it.
- **A model to stand on** (a table, a car, a heap of rubble): the floor of the room carries her. Raise or slope the
  sectors to the height of the top, and put the model on them as decoration, without a collision box. A model that no
  sector fits stays something she walks around. (guide: steps-ledges-and-drops; guide: slopes)
- **Glass or a grate to stand on:** a floor portal with `opacity` `solidFaces`, textured.
  (guide: floors-that-open-and-items-on-furniture)
- **Rubble, bones, small stones on the floor:** they look as if she could walk over them, so they must not stop her.
  Take a mesh with an empty collision box (WadTool sets it). Statues, columns and crates stay solid. Rubble that she
  should walk ON is room geometry, with the mesh on it as decoration.
- [TombEngine] Rule: bridges, closed trapdoors, falling and raising blocks and platforms are floors by themselves,
  also in mid-air. They need no trigger on the sector and no portal below. A `pad` trigger does not feel her on them:
  use `trigger` or a volume. (engine: objects)
- [TombEngine] **A pushable block she climbs:** `PUSHABLE_OBJECT_CLIMBABLE1` to `10`. Rule: `PUSHABLE_OBJECT1` to
  `10` are no floor.
- [TRX] Rule: bridges, closed trapdoors, falling blocks, pushable blocks, raised blocks and lifts are floors by
  themselves, also in mid-air, without a trigger on the sector. A drawbridge is one only while it is down. For a
  trapdoor over an opening read `blocks_portal`. (engine: objects)
- [TR3, TR4, TR5, TRNG] Rule: a bridge, a falling block or a platform holds Lara only where a trigger on the sector names
  it. Put a trigger with the object as its target on each sector it covers, on the solid floor below, in the lowest room
  when rooms lie above each other: a `dummy` where nothing should be set off. Without it she falls through.
  (guide: floors-that-open-and-items-on-furniture)
- [TRNG] **A pushable she stands on:** OCB 64 plus its height in clicks. Rule: no trigger needed. (engine: objects)
- [TR1, TR2] Take it that such an object needs a trigger with it as the target on each sector it covers, of a type
  that does not set it off too early. This is not proven here, so try it in the game.

## Cameras

- **Show for a moment what a switch or a trigger did:** a camera (`objects.add`, kind `camera`), a trigger target
  `camera` with a `timer` of 2 to 4 seconds on the same sectors, and a target `target` for the object it looks at. A
  camera without such a target follows Lara. Leave it out when the thing happens in front of her.
- **Show a large place or a long change:** a flyby (`flybys.add`, `flybys.edit`), where `triggers.options` has
  `flyByCamera`. Few cameras, slow, and never while she can be hurt.
- [TombEngine] **A camera that a script moves:** set its move timer to 1 (`cameras.edit`). Rule: with 0 the engine
  smooths nothing and the picture stutters. Try a flyby first. (engine: the-level-around-her)
- [TombEngine] **The right moment for a camera** (Lara looks into a room): a volume with an event set.
- [TRX] **A flyby that the script starts:** `trx.camera.play_flyby`. Rule: its fades do nothing.
  (engine: cameras-and-flybys)
- [TRNG] **A flyby that must be seen to its end:** flag 9 on its first camera; use `oneShot`.
  (engine: rooms-camera-look-and-sound)

## Sound

- **The sound of a thing** (door, fire, trap, switch, enemy): the object brings it. Check before you add one.
- **A place that sounds** (wind, water, machines): a sound source (`objects.add`, kind `soundSource`, then
  `objects.edit` with `soundName`). Read chance, volume and range in `sounds.list` first: a sound with a small chance
  plays now and then. In a room that flips, set `playMode`.
- **Music or one long track at a moment:** a trigger with the target `playAudio`.
- [TR3, TR4, TR5, TRNG, TR3X, TombEngine] **Steps on snow, wood, metal:** `textures.set-footstep` for each texture of
  the ground. (guide: sounds-of-the-ground)
- [TombEngine, TRX] **Echo of a cave or a hall:** `reverberation` in `rooms.edit`.
- **A sound that stays silent:** `level.check` with `sounds` tells whether its sample is missing or not selected.
- [TombEngine] **The background of the level:** the ambient track in `Gameflow.lua`. **A sound at an exact moment of
  a scene:** the level script, called by an event set. (engine: the-lua-script-of-a-level)
- [TombEngine] **Another background in one part of the level:** a volume on each side of its doorways whose event calls
  `SetAmbientTrack`. (engine: ways-to-make-something-happen)
- [TRX] **The background of the level:** `music_track` in the game flow. (engine: sound-and-music)
- [TRNG] **The background of the level:** the track in its `Level=` line. (engine: rooms-camera-look-and-sound)

## Rooms that change

- **A room that is suddenly different** (flooded, collapsed, burnt, open): a flip map (`flipMaps.add-room`), set off
  by a trigger with `flipMap`. Finish the room first; later changes go into one version only. No script needed.
  (guide: rooms-that-change-flip-maps)
- **Water that rises or drains:** Rule: flip the room above the water too, in the same group.
- **A change that should be seen as movement:** an object (door, raising block, trapdoor, `ANIMATING` slot), not a
  flip. Often both: the object moves, the flip follows out of sight or under a camera.
- **Two states of the decoration:** Rule: static meshes, lights and triggers belong to one version, moveables to the
  base room and are there in both. A trigger that must work in both states stands in both rooms.
- **Walls and floors that move smoothly:** Rule: room geometry never moves in the game. Take an object.

## Shape

- **A new room:** `rooms.build` from a text drawing, or `rooms.add`, then edit. **From a drawing of a room that is
  there:** read `rooms.map`, change it, give it back. Ask first when the user may have worked on that room.
- **Join rooms:** `build.connect-rooms` when they touch, `build.corridor` across a gap, `rooms.create-adjoining` for
  a new one beside, above or below. (guide: corridors-doorways-and-crawlspaces)
- **Stairs, an even slope, a pit, a ledge:** `build.stairs`, `build.slope`, `build.pit`, `build.ledge`. They check
  Lara's limits. (guide: steps-ledges-and-drops; guide: slopes)
- **Uneven ground, a slanted corner, one edge:** `geometry.raise` with `arrow`, and `cells` for a shape that is no
  rectangle. `rooms.build` cannot write uneven sectors.
- **A cave or a landscape:** set the large heights by hand, then `geometry.randomize` with small steps and
  `geometry.smooth`. Flat where Lara jumps, lands or climbs.
- **A slope that runs on past a diagonal wall:** `build.slope` leaves such sectors out. Raise the corners of the open
  half with `geometry.raise`, `halves` and one `arrow` for each corner.
- **A pillar:** a wall sector (`sectors.set-kind`) or a floor raised to the ceiling. **A round or slanted one, a
  corner cut off:** `sectors.set-diagonal`. **An arch:** lower the ceiling at its ends, slanted (`part` `ws`) or with
  a diagonal ceiling step.
- **A niche, a broken wall:** a sector dug into the wall with its own floor and ceiling, uneven at the edge.
- **A window:** a wall portal whose opening is made small by a raised floor and a lowered ceiling. See Water, sky and
  openings for the glass.
- **Geometry, static mesh or imported geometry?** Geometry for what Lara walks on, climbs or is stopped by. A static
  mesh for furniture, columns, beams, plants and rubble; it can be placed often. Imported geometry
  (`importedGeometry.load`, `importedGeometry.add`) for one large detailed shape. Rule: imported geometry has no
  collision: build the floor and the walls of the room under it, or ghost blocks (`objects.add-ghost-blocks`).
  (guide: sizes-of-objects)
- **Clean walls:** choose the heights of a room first and keep ledges and splits on them. Close a crack at once, by
  moving a height onto an edge that is there; a new split comes last. Rule: the wall above an opening takes its
  divisions from the room behind the portal, so divide it there. (guide: clean-walls)

## Textures

- **Walls that run on without a seam:** look at the sheet (`textures.sheet`), then `textures.tiles` tells which tiles
  join. One tile for all walls with `textures.apply`, then bands and corners. (guide: textures-that-run-on)
- **Tiles that belong together** (whole wall, broken wall and the mixes between): decide for each corner of the wall
  whether it is whole or broken, then take the tile with those four corners. Never choose by chance.
- **A picture across several sectors:** `alignment` `stretch`. **Rooms that look alike:** finish one, then
  `textures.copy-room`. **One tile for another, everywhere:** `textures.replace`.
- **Water, lava, screens, falling water:** `animatedSets.add` with frames, or a scrolling tile (`uvRotate`) where the
  engine has it. Rule: the faces must show the first frame.
- **Webs, plants, bars, broken glass:** a picture with holes on a static mesh or on the faces of a portal. **Light
  beams, glass, glow:** `blendMode` `additive` where the engine has it. **Seen from both sides:** `doubleSided`.
- **A sheet that changed on disk** is read again by itself; `resources.reload` does it at once. Rule: faces point at
  places in the picture, so keep the places and add new tiles where it is empty. The sounds of
  steps belong to places too: set them again for tiles that moved.
- **After each change of shape:** read `newTriangles` and `untexturedFaces` in the answer, then run `level.check`
  with `untextured`. Rule: a face without a texture is a hole in the game. `textures.check` does not look for it.

## Light

- **The mood of a room:** ambient light (`lights.set-room-ambient`), then one soft sun for depth
  (`lights.set-room-sun`), then lamps. Point lights alone look flat. (guide: lighting)
- **A lamp, a torch, a window:** `point`. **A shaft of light or a spotlight:** `spot`. **A dark corner:** `shadow`.
  **A small glow that is only painted onto the walls:** `effect`. **Mist that shines:** `fogBulb`, from TR4 on.
- **A hard edge of light between two rooms:** Rule: a light lights only the faces of its own room. Put the same one
  into both rooms.
- **A light through a wall:** `obstructedByGeometry` in `lights.edit`.
- [TombEngine] **Moving shadows:** `castsDynamicShadows` on a point or spot light. **A light that flickers or
  changes:** a fire object, or the level script. Fires light by themselves.
- [TRX] **Colored light:** Rule: TR1X and TR2X know only brightness, TR3X has colors.
  (engine: water-weather-sky-light)

## Water, sky and openings

- **A pool, a flooded room:** `rooms.create-adjoining` with `side` `down`, then `rooms.edit` with `type` `water`.
  Rule: water is a room of its own, and its surface is the portal. (guide: water)
- **The surface of the water cannot be seen:** Rule: a new portal draws no faces. Give the floor portal of the room
  above `opacity` `traversableFaces` (`objects.edit`), then texture it (`textures.apply` with `opening` `portal`). Do
  the same with the ceiling portal of the pool for the view from below.
- **A window, a grate, bars, a fence:** a portal with faces. Rule: `solidFaces` is drawn and stops Lara,
  `traversableFaces` is drawn and lets her through, `none` is open. It counts for one side: set both. In a wall the
  face is `wall_<Side>_Middle` (`textures.apply-faces`): texture it even when no check names it, since it can still have
  an old tile.
- **A current:** a sink with a trigger, see `rules.trigger-guide`. **Deadly ground:** `sectors.set-flag` `death`.
- **Open sky:** ceiling and far walls with the invisible texture in a room with the flag `skybox` (`rooms.set-flag`),
  and a horizon in a wad. **Wind:** the flag `outside`.
- **A ladder or a wall to climb:** `sectors.set-flag` on the sector in front of the wall, no object. A ladder model
  is only the look. (guide: ladders-climbable-walls)
- **A ceiling to swing along:** `sectors.set-flag` `monkeyswing`, and a texture that shows it. (guide: monkey-swings)
- [TombEngine] **Rain, snow, storm, fog, stars:** fields of the level in `Gameflow.lua`, or in the level script at
  any time. Rule: weather falls only in rooms with the flag `outside`. **A mirror:** `mirror` of a portal in
  `objects.edit`. (engine: the-level-around-her)
- [TRX] **Rain, snow, fog, water color:** the game flow or the level script, not the room.
  (engine: water-weather-sky-light)
- [TRNG] **Rain and snow:** the type of the room (`rooms.edit`) and also a line in the script. Rule: without the line
  the room stays dry. (engine: rooms-camera-look-and-sound)

## Showing the way

- **Where to go:** let the shape lead first: a broken edge, a doorway, a different floor. Then light, a pickup or a
  camera. Show the closed goal early. (guide: platforming-and-the-style-of-the-level)
- **A lock and its key:** the key or puzzle slot and the hole of the same number; no script. Show the lock before the
  key. (guide: doors-and-their-triggers)
- **An item on a table or an altar:** place it at that height. (guide: floors-that-open-and-items-on-furniture)
- [TombEngine] Rule: with OCB 0 the item drops to the floor when the level starts. 3 is a high pedestal, 4 a low one,
  11 keeps any height. Add 64 when a `pickup` trigger must see that she took it.
- [TR4, TRNG] Rule: add 64 to the OCB of an item when a `pickup` trigger must see that she took it.
- **An item she cannot reach although it is in sight:** the collision box of the decoration around it stops her. Take
  a mesh without one, or give more room.
- **A secret:** off the main way, with a small sign (some light, bones, a crack), and a trigger with the target
  `secret`.
- **A place to rest and to save:** flat ground without danger before and after each hard part. Let a miss cost a
  short way back, and never leave Lara stuck alive.
- **A hard way that must be taken:** try to get around it (`space.jump` from each ledge). An easy way past it makes
  it worth nothing.

## Checking and trying

| After | Look with |
|---|---|
| a new shape | `seams.list`, `level.check` with `untextured`, `rooms.section`, `view.look` |
| a jump, a climb, a way | `space.jump`, `space.route`, `space.sector` |
| doors, keys, flip maps | `level.playability`, with `flipMaps`, `openDoors` or `links` for what it cannot follow |
| textures | `textures.check`, and `view.look` with `shading` `textured` |
| light | `lights.check`, and `view.look` with `shading` `lit` (static meshes can look darker there than in the game) |
| enemies | `pathfinding.map`, `pathfinding.reach` |
| objects and triggers | `level.check` with `sleeping` (nothing sets it off), `triggers`, `placement`, `statics`, `sounds` |
| all of it | `level.check`, `level.compile`, then play it on the side (`rules.play-guide`) |

- Rule: `level.playability` proves that a way is open, not that it is the only one.
- **Try many edits first:** `run_batch` with `preview`. It answers what each would do and changes nothing.
- **Play the level** for what only the game shows: traps, timing, cameras, scripts. Do it on the side, muted, without
  disturbing the user. (guide: playing-the-level)
- **Before you say that it is finished:** the review list.
  (guide: before-you-say-that-a-level-is-finished)
- **A changed wad:** save it in WadTool first, then `resources.reload`.

## Working with the user

- **"This room", "here", "this texture":** `view.current` and `view.selection` before you guess, and before you make a
  picture. In fly mode and after it (`aiming`) the middle of the view counts, then what is selected, if it is in the
  view, then where the mouse rested.
  `view.focus` shows them where you work.
- **Small groups of rooms:** build one or two, show a picture (`view.look`), wait for the answer, then go on.
- **What the user changed by hand stays.** Read before you write, and ask before you rebuild.
  (guide: changing-a-level-that-is-there)
- **Going back:** `edit.undo-own` takes back only your steps. Several edits that belong together go into one
  `run_batch`.
- **A note in the level** for the user or for the next agent: a memo (`objects.add`, kind `memo`, `text` in
  `objects.edit`).
