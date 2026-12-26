# TRX: what the engine can do and how it works

TRX is one engine that plays levels of the first Tomb Raider games. Tomb Editor offers it as three game versions:
TR1X, TR2X and TR3X. They share almost everything below; "TR1X only", "TR2X only" or "TR3X only" marks the rest. A
level creator changes four things: the level (Tomb Editor), the wads (WadTool), the text files of the game folder
(`games/<id>/`, first of all `gameflow.json5`), and Lua scripts. The source code of the engine is not part of making
a level: everything here is reached with those four. Names such as `triggers.add` are commands of Tomb Editor, and the
level-building guide is `rules.guide`.

## Where a thing is switched on

TRX mixes the first games, and many features are a switch. Find the right place first:

| Place | What it decides |
| --- | --- |
| Level settings (`levelSettings.edit`) | Flip groups, flybys or cinematic frames, texture colour depth |
| Rooms and sectors in Tomb Editor | Water, quicksand, cold, damage, wind, sky, climbing, monkey swing, triangles |
| Object properties (`objects.set-lua-properties`) | How one object behaves (they replace OCB, see Objects) |
| `gameflow.json5` | Order of levels, weather, fog, music, what Lara carries, fixed player options |
| `scripts/<level file name>.lua` in the game folder | Everything that needs logic |
| Player options | Many moves and effects; the player can turn them off unless the game flow fixes them |

- **Fix a player option** with `"enforced_config": { "enable_crawling": true }` at the top level of `gameflow.json5`.
  The player then cannot change it. `hidden_config` is a list of options that the settings menu does not show.
- **Order of force** for fog, water colour and death sectors: the level's entry in the game flow, its global part,
  then the player's own setting. A script stands above these only for the fog colour (`trx.fx.fog_color`). Weather
  comes from the level's entry or a script; the player can only switch it off.
- Options that are on by default (the player may still turn them off): `enable_crawling`, `enable_crawl_jump`,
  `enable_crouch_roll`, `enable_sprint`, `enable_wading`, `enable_uw_roll`, `enable_ledge_jumps`,
  `enable_jump_twists`, `enable_controlled_drops`, `enable_tr2_jumping`, `enable_tr2_swimming`,
  `enable_killer_pushblocks`, `enable_glide_cameras`, `enable_skybox`, `enable_weather`, `enable_cinematic_skips`.
- Options that are off by default: `enable_corner_shimmying`, `enable_binoculars`, `enable_continuous_pushblocks`,
  `fog_transparency`, `disable_medpacks`, `save_crystal_mode` (TR3X: crystals heal).

## Moves of Lara

`rules.get` answers which moves the level has and their numbers (`moves.*`, `movement.*`); the level-building guide
says how to build for them. What is special here:

- **All three versions know the moves of the later games**: wading, sprint, crouch and crawl, crouch roll, crawl
  jump, ledge jumps, jump twists, climbable walls, monkey swing, underwater roll. They work in TR1X too.
- **The animations come from the injection files** listed under `injections` in the game flow (`lara_animations` and
  others, already in the game folders made for Tomb Editor). Without them, the documentation says, extra moves need
  their animations in the Lara of the wad; else fix the matching options to off.
- **A level that needs a move needs the option**: keep it on with `enforced_config`. `rules.set-movement` tells the
  checks of Tomb Editor whether Lara can crawl.
- **Corner shimmy** works only with `enable_corner_shimmying`. **Sprint** lasts about four seconds, then recharges.
- **Water**: below a depth of one and a half clicks (TR3X: one click) she runs, from there on she wades, and from 730
  units (about three clicks) she swims. Without `enable_wading` there is no wading. Air comes back bit by bit while
  she floats; out of the water it is full at once (TR3X: also bit by bit).
- **How she looks** comes from the outfit, not from the Lara slot of the wad: `lara_outfit` in the game flow names an
  entry of `outfits.json5`, and that file names the skin objects. The player may choose another outfit.

## Objects

**No OCB.** TR1X, TR2X and TR3X levels carry no OCB values. Named **properties** do that job. Set them on one item
(`objects.set-lua-properties`; `objects.get-lua-properties` lists what the slot knows, with defaults) or on the slot
in the wad for all items of it. Every property below can also be changed by a script.

**Start state.** An item runs when all five code bits of its triggers are set.
- All five bits set in the editor: the item runs from the start and its triggers work the other way round (a trigger
  turns it off). This is how a door starts open. It does not wake an enemy: an enemy needs a trigger.
- "Invisible" hides an item until it is triggered.
- **Enemies**: in TR2X and TR3X an enemy is not in sight until its trigger. In TR1X it is visible and stands still.
- At most 32 creatures think at the same time.

**Doors** open while triggered and close when the trigger ends. A closed door blocks Lara and enemies, in both
versions of a flip room. Property `crowbar`: Lara opens it herself with a crowbar (`crowbar_item`, needs a slot).

**Switches** need a trigger of type switch on their sector, with the switch as its object. Pulled again, the switch
turns its targets off. With a timer, the targets run for that many seconds and the switch goes back by itself. Wall
and underwater switches are in all three, small ones and buttons in TR2X and TR3X. The airlock wheel (TR2X) turns
only one way. TR3X: a switch whose trigger has one shot cannot be used again, except the underwater one. Jump
switches, underwater ceiling switches and the free `switch_type_generic_1` to `_6` (kind in the property
`switch_mode`) need a slot, see "Objects of another game".

**Keyholes and puzzle holes** need a trigger of type key on their sector. Action opens the inventory; the right item
is used up, and a puzzle hole turns into its "done" object. A `detonator_box` (TR2X, TR3X) needs its key item too.

**Pushable blocks** (`movable_block_1` to `_4`)
- One block high and part of the room: Lara stands on it and climbs it, and it carries another one. Only the top
  block of a stack can be moved.
- It needs a flat floor of the same height under its way. It does not go through doors, onto split floors or over
  static meshes. It falls when the floor under it gives way, and a falling block kills Lara while
  `enable_killer_pushblocks` is on.
- After each move it tests the **heavy** triggers of its sector: a heavy trigger is the "block is in place" test.
- Triggers aimed at the block: one with a timer puts it back to its first place, one with one shot removes it.

**Floors that move or open**
- Trapdoors open when triggered and drop a block that stands on them. `blocks_portal` makes a closed one block its
  opening. The kinds that Lara opens by hand (`floor_trapdoor_1`, `ceiling_trapdoor_1`) need a slot; with `auto_open`
  false only her hand opens them.
- Falling blocks: a model whose animation has the shaking state needs a trigger aimed at it. It falls when Lara stands
  on it while it is on, or by a heavy trigger without her, and it comes back when the trigger ends. A model without
  that state breaks under her after two seconds, without a trigger (`falling_block.c`).
- `lift` (TR2X, TR3X) is two by two sectors. While triggered it goes **down** by `travel_distance` (clicks) from
  where you placed it, and it comes back when the trigger ends. `wait_time` is in seconds.
- `moving_floor` (needs a slot) is two by two sectors and carries pushables. Triggered, it rises by `travel_distance`
  (half clicks) and stays up. With `is_pressure_plate`, once triggered, it sinks under Lara and rises when she leaves.
- TR2X, TR3X: a `zipline_handle` rides when Lara takes hold of it; a `springboard` throws her up while triggered.

**Traps**
- Rolling balls start when triggered, kill Lara when they roll over her, and set off heavy triggers on their way. An
  antitrigger puts a ball that has stopped back to its start.
- Spikes need no trigger: a fall onto them kills, running through hurts, walking is safe.
- Darts, discs, blades, flame emitters, swinging traps and crushing ceilings run while triggered. Damage and speed
  are properties. Flame emitters of the side kind have `interval`, the fire head has `blow_time` (both TR3X).
- `sentry_gun` (TR3X) needs its own trigger and then the alarm of a security laser, or a hit. With `requires_alert`
  false the trigger alone wakes it.

**Things that break or happen**
- TR2X, TR3X: `smashable_1` and `_4` break by a shot at any time, and by a vehicle or Lara at a run once they were
  triggered. `smashable_2` and `_3` break when triggered.
- A `fuse_box` (TR3X) that is shot sets off the heavy triggers of its sector, and so does a triggered `mine` (TR2X)
  when a boat is over it.
- `earthquake` shakes while triggered and may start flames and falling ceilings, unless `trigger_items` is false.
- `kill_all_triggered` (TR3X) removes the running items of the level, except Lara, pickups, doors, key places, save
  crystals and items that started with all five bits.
- `animating_1` to `_6` (TR3X) are for free use: they play their animation while triggered.

**Vehicles**: boat and skidoo in TR2X; kayak, rubber boat, quad bike, mine cart, mounted gun and underwater vehicle
in TR3X. Lara gets on with action. Vehicles set off the triggers that she would, and also heavy triggers (property
`is_heavy`; the mounted gun and the mine cart lack it). The mine cart reads its curves and stops from the mine cart
flags of the sectors.

**Pickups**: property `pickup_mode` picks the animation (0 normal, 1 and 2 low and high pedestal, 3 reach into a
wall, 4 crowbar, 5 sarcophagus, 6 scion pedestal). `respawn`: it comes back once she has none left.

**Enemies**
- Health and damage are properties (`max_hit_points` and values that end in `_damage`).
- **Something to drop**: in TR2X and TR3X, place the pickup exactly at the enemy's position. In TR1X, list it under
  `item_drops` of the level in the game flow (`enemy_num` is the number of the enemy). `enable_tr2_item_drops`: true
  gives TR1X the first way.
- **AI objects** (TR3X only: guard, ambush, patrol 1 and 2, modify, follow): one at the same spot as the enemy gives
  it the behaviour. Further markers with the same rotation are where it walks. They must be reachable for it.
  Reaching a patrol or ambush marker sets off the heavy triggers there. An enemy with an ambush marker leaves for it only
  when it is hurt, or at once with a modify marker beside it.
- **Allies** need a script line, also the monks: `trx.creatures.add_ally(trx.catalog.objects.monk_1)` at the top of
  the level script (set later, they still count in the statistics). `add_ally_target` names the kinds that fight them.

**Objects of another game**: add a line `slot number, name` to `catalog_objects.csv` in the game folder, and put the
model into that slot in WadTool. "Needs a slot" in this guide means this. So TR1X can have a lift or a zipline.

## Triggers

Commands: `triggers.options`, `triggers.add`. One sector holds one set of conditions with a list of targets.

| Type | Goes off when |
| --- | --- |
| trigger | Lara is in the sector, at any height |
| pad, antipad | her feet are on the floor; antipad turns off |
| switch, key, pickup | the switch is used, the hole is filled, the item is taken |
| heavy, heavy antitrigger | an object does it: moved block, ball, vehicle, flyby camera, enemy at its AI marker |
| heavy switch | as heavy, but only when the code bits of that object equal those of the trigger |
| combat | she holds a drawn weapon |
| monkey, crawl, climb | she hangs from the ceiling, is crouched or crawls, climbs a wall or hangs from an edge |
| antitrigger | she is in the sector: turns the targets off |
| dummy | never |

- **When an enemy dies**: a switch trigger with the enemy as its first object runs once, if Lara is in its sector.
- **Several conditions for one door**: give each trigger only some of the five code bits. The door opens when all are
  set. Triggers add bits, a switch flips them. An antitrigger takes away its own bits, in TR3X all of them.
- **Timer**: seconds that the item stays on. A timer of exactly 1 is one single frame, not a second.
- **One shot**: afterwards the item stays as it is, and later triggers do nothing to it. In TR3X an antitrigger still
  turns it off.

**Targets**: object, camera, look-at target, flyby, sink, flip map, flip on, flip off, flip effect, sound track,
secret, finish.

- **Secret**: each number counts once and plays the secret tune. In TR2X and TR3X the secret pickups (dragons and the
  like) count as secrets too and need no trigger.
- **Finish**: ends the level. A number above 0 names the next level by its place in `levels` (the first is 1); with 0
  the next one follows.
- **Sink**: pulls Lara through water with its strength. In TR3X straight to the sink; in TR1X and TR2X along the
  pathfinding boxes, so the way must be connected water.
- **Flip effect**: runs a small built-in effect by number (`catalog_item_actions.csv` in the game folder names them;
  the numbers differ between the three). Most are only a sound or a shake. In all three 4 ends the level. Many are
  made for animations and misbehave on a trigger, because it runs its effect every frame until the effect ends
  itself: 0 does nothing there, 1 never stops shaking, 12 keeps emptying her hands, 13 flips back and forth.

## Flip maps

How to build them: level-building guide, "Rooms that change: flip maps".

- **Without the setting** all flip rooms of the level change together, whatever number the trigger has. Each number
  still collects its own code bits. Use only 0 to 9: the engine does not check, and a higher number is not safe.
- **With groups** (0 to 9) each group flips alone. Switch it on in the level settings (`trxUseAlternateGroups`), then
  give rooms their group with `flipMaps.set-group`; as long as every room has group 0, all still flip together. Higher
  groups are dropped with a warning when the level is compiled. A script can do the same, only at the top of the level
  script: `trx.rooms.flip_groups({[33]=1, [37]=2})`.
- Target **flip map** adds its code bits to its number and flips once all five are set. A **switch** pulled again
  takes bits away, and so flips back. An **antitrigger does not flip back**: it counts like a normal trigger. **Flip
  on** and **flip off** go one way and set no bits: they do nothing until a flip map target has completed the bits.
- A flip effect on the same trigger runs only when the flip really happened.
- **What stays**: items, with their position and state. **What changes**: shape, textures, lights, water, triggers.
  From TR2X on, bodies of dead enemies in the flipping room are gone.
- `big_bowl` (TR2X) and `portacabin` (TR1X) flip by themselves, the number in the property `flip_slot`.

## Cameras and flybys

- **Camera** target with a timer in seconds; a look-at target on the same trigger says what it watches. Looking
  around or drawn weapons on an enemy break a camera, unless it is locked. A combat trigger starts none. The glide of
  a camera needs `enable_glide_cameras`.
- **Flybys work in all three.** They are kept as long as the level setting "convert flybys to cinematic frames" is
  off (its default; if it is on, no flyby plays). Make them with `flybys.add`, start them with the target flyby or
  `trx.camera.play_flyby(number)`.
- Camera options that work: cut from and to the game camera, look at Lara, look at an item (the timer is the item
  number), loop, hold, jump to another camera, follow the path with Lara, take away or keep control of Lara, set off
  triggers. **Fade in and fade out do nothing.**
- A flyby camera with the trigger option sets off only **heavy** triggers in its sector (title level: all).
- **The player can skip a flyby** with the look key, also an unbreakable one while `enable_cinematic_skips` is on,
  but not one that follows Lara along its path. Skipped cameras still set off their triggers, but `on_flyby_end` does
  not run. Lara loses no health or air meanwhile.
- **Title level**: leave out `main_menu_picture` in the game flow, and the title level plays behind the menu.

## Water, weather, sky, light

- **Room types**: water and quicksand. In quicksand Lara wades slowly and sinks; deep in it she loses air fast.
- **Cold** only shows her breath. **Damage** drains a warmth bar, faster in water, and then her health; the numbers
  are in `trx.rules.exposure.*`. **Outside** is wind: hair and smoke move there.
- **Rain and snow**: `weather_type` of the level in the game flow is `rain` or `snow`; without it the weather is dry.
  A script can change it from `on_game_start` on: `trx.weather.set(trx.weather.Type.RAIN)` (`SNOW`, `NONE`) and
  `trx.weather.severity` from 0 to 4, 1 at the start. It falls only in rooms with the outside flag. Without
  `enable_weather` the player sees none.
- **Sky**: the skybox object of the wad, fully bright and without fog, where a room shows it (`rooms.set-flag`).
- **Fog** is distance fog: `fog_start`, `fog_end` (in sectors) and `fog_color` in the game flow, for all levels or
  one. With `fog_transparency` the distance fades into the sky and the colour is not used.
- **Water colour**: `water_color`, for all levels or one. **Dust in water** as in the third game: `water_particles`;
  it also needs the injection `sparks_gfx`, which only the TR3X game folder lists by default.
- **Death sectors** kill at once. `death_tile` says how it looks: `lava` (when left out), `rapids` or `electric`.
- **Lights**: in TR1X and TR2X light has only brightness, no colour. TR3X has coloured suns and bulbs. `rules.get`
  says what a level may use. The room effects flicker, glow and sunset move only in TR2X and TR3X.
- **Sunset**: the event `enable_sunset` in the level's sequence darkens the sky over 20 minutes of play (TR1X and
  TR2X), and in TR2X and TR3X the rooms with the sunset effect. Without the event they keep their light.
- **Light and effect objects** while triggered: flame emitters (`flame_emitter`; TR3X: big, small, jet, side), and in
  TR3X coloured, pulse, strobe and beacon lights, smoke and steam. `waterfall_mist` is in all three.
- Also in the sequence: `setup_lens_flare` (needs `sparks_gfx`), `setup_mirror` (room and plane of a mirror) and
  `disable_floor` (a height below which Lara falls to her death: an abyss).

## Sound and music

- `music_track` of the level in the game flow is its background. It loops, and so do the tracks in `ambient_tracks`.
  Every other track plays once, and then the background comes back.
- **Trigger with a sound track** (`triggers.add`): TR1X needs all five bits and stops the track when they are taken
  away. TR2X takes the timer as a delay in seconds while Lara stays on the trigger. In TR3X one shot counts for each
  different set of bits, so the same track can be used at several places.
- The track that played last does not start again. An antitrigger with track 0 stops the music.
- Script: `trx.music.play(id)`, `trx.sound.play(id, { pos = ... })`. The names are in `trx.catalog.music` and
  `trx.catalog.samples`; a number of the level goes through `trx.music.tracks[n]:play()`.

## Inventory, levels and saving

- **The first level starts with the default weapon and nothing else.** Give more with `give_item` events
  (`object_id`, `quantity`) before `loop_game`. `remove_weapons`, `remove_ammo`, `remove_medipacks`, `remove_flares`
  take things away; removing always comes before giving.
- **Between levels** Lara keeps weapons, ammunition, medipacks, flares and quest items. Keys and puzzle items stay
  behind, unless a script sets `trx.rules.inventory.keep_plot_items = true`. She is healed, unless
  `disable_healing_between_levels` is fixed to on.
- **Levels remember their state only when some level has the event `reset_hub`** (`level_idx`); else a level starts
  new when Lara comes back. With it, the placed items and the flips are as she left them; items spawned by a script
  are gone. The event itself makes the game forget: when she goes on from its level to `level_idx`, all levels start
  new and she loses keys and puzzle items. Within a hub she keeps those only with `keep_plot_items`.
- A finish trigger can choose her start spot: add `lara_start_pos` to `catalog_objects.csv` and place such objects.
  The timer of the finish trigger is their number, in the order of the level.
- A normal level sequence is `loop_game`, `level_stats`, `level_complete`. Other useful events: `play_fmv`,
  `play_cutscene`, `display_picture`, `loading_screen`, `play_music`, `add_secret_reward` (given at the
  last secret pickup of the level; secret triggers alone do not give it).
- Level type `bonus` opens only when all secrets of the normal levels were found; else the game goes to the title.
  `globe_select` offers a choice of levels.
- **A saved game** holds items with their properties, flips, rules, weather, fog colour and the script's own store. It
  holds no zones and no room fields that a script has set (such as `underwater`).
- Names and texts are in `strings.json5`, weapons (as the engine's documentation says) in `weapons.json5`.

## Scripts (Lua)

`scripts/<level file name>.lua` in the game folder runs by itself for the level of that name, so `temple.tr2` has
`scripts/temple.lua`. `scripts/_game.lua` runs once for the whole game. The game folders for Tomb Editor bring a
`_game.lua` that sets up menus and save crystals: add to it, or keep its lines. Shared code goes into `modules/` and
is loaded with `require`. Give items a name in Tomb Editor (`objects.rename`, `objects.generate-lua-names`).

**The level script runs before the level is loaded.** Attach handlers, boxes, spheres and allies there. Items, rooms,
weather, fog colour and `trx.zones.tile` belong in `on_game_start`: set earlier, weather and fog are lost. It runs at
each start and after each loaded save.

```lua
trx.events.on_game_start(function(is_save)
  trx.rooms[12].underwater = false -- not in the saved game, so each time
end)
trx.events.on_kill(function(item)
  if item.name == "guardian" then trx.items["exit_door"]:trigger() end
end)
local hall = trx.zones.box({ x = 51200, y = -2048, z = 30720 }, { x = 53248, y = 0, z = 32768 })
hall:on_enter(function(item) trx.camera.play_flyby(1) end)
trx.events.on_flip_effect(70, function(timer, item_num)
  if trx.store.level.wolf then return end -- the trigger calls this every frame
  trx.store.level.wolf = true
  trx.items.spawn(trx.catalog.objects.wolf, trx.items["cave"].pos, 0, { activate = true })
end)
```

- **Events**: `on_game_start`, `on_level_unload`, `before_control` and `after_control` (each game frame, 30 a
  second), `on_pickup`, `on_trigger`, `on_activate`, `on_deactivate`, `on_finish`, `on_hit`, `on_kill`, `on_destroy`,
  `on_room_change`, `on_flyby_end`, `on_flip_effect`. Most also exist for one item: `trx.items["x"]:on_kill(...)`.
- **Zones** take the place of volumes. The `volumes.*` and `eventSets.*` commands are not for TRX: make zones in the
  script with `trx.zones.box`, `.sphere` or `.tile(pos)` (one sector in one room). They watch Lara, or every item
  with `{ watch = "items" }`. Hooks: `on_enter`, `on_exit`, `on_tick`, `on_flyby_enter`.
- **From a trigger into a script**: a trigger with a flip effect number that nothing uses, claimed with
  `on_flip_effect`. The timer of the trigger arrives as a number. It is called **every frame** while Lara stands
  there, so remember that it is done. The built-in effect of that number no longer runs.
- **Items**: `trx.items["name"]` or by number, counted from 0. `:trigger({ timer = 3, one_shot = true })`,
  `:destroy()`, `:die()`, `:take_damage(n)`, `.pos`, `.rot`, `.hit_points`, `.is_visible`, `.properties.<name>`. Use
  `:trigger()` for whatever a level would trigger, such as a door: `:activate()` sets no code bits.
- **Rooms**: `trx.rooms[n]` with `underwater`, `swamp`, `cold`, `damaging`, `wind`; `trx.rooms.flip(group)`,
  `trx.rooms.flip_effect(name)` with a name from `trx.catalog.flip_effects`.
- **Lara**: `trx.lara.item`, `trx.lara.teleport(pos, room)`, `trx.inventory.give/take/has/count(object)`.
- **Effects**: `trx.camera.shake(n)`, `trx.fx.explosion{...}`, `trx.fx.splash(item)`. `emit_light` (white in TR1X and
  TR2X) and `emit_fog` last one frame: call them again each frame in `after_control`.
- **Game**: `trx.game.end_level()`, `trx.game.play_level(n)`, `trx.config.override("gameplay.enable_sprint", false)`
  (no effect on an option that the game flow fixes).
- **Memory**: `trx.store.level` for this level, `trx.store.game` for the whole playthrough. Both are saved. They take
  numbers, texts, true/false and tables of those, never an item itself: store its number.
- **Trying it out**: the console of the game has `/tp room 12`, `/flip`, `/trigger`, `/give`, `/play` and `/lua`.
- The Lua interface still changes between releases. `trx.api.strict(true)` checks the arguments of each call.

## What surprises people

- `on_game_start` also runs after a loaded save (`is_save` is true) and when she comes back to a level of a hub
  (`is_save` is false). Give first values only once: mark it in `trx.store.level`, which both bring back.
- An enemy that walks through a sector normally sets off no trigger, not even a heavy one.
- A script variable that holds an item gives an error once that item is gone: ask `:is_valid()` first.
- Tomb Editor writes only properties that it knows for the slot and that differ from the default.
- The game flow events `enable_lightning` and the sky layers of `setup_horizon` do nothing here: they are for TR4.

## What it cannot do, and the usual way round

- **No rain or snow for one room**: it falls in all outside rooms. `trx.weather.set` in a zone changes it on the way.
- **No placed fog bulbs, shadow lights or spot lights**: distance fog, and `trx.fx.emit_fog` or `emit_light`.
- **No cutscene from a trigger**: flybys, or a cutscene level started with `trx.game.play_cutscene(n)`.
- **No moving walls from the geometry**: a flip map, a door, a pushable, or an animating object.
- **No new object with its own behaviour in the wad**: take a free slot (`general` in TR2X, `animating_1` to `_6` in
  TR3X) and drive it from a script, or make a new one with `trx.catalog.mint` and `trx.objects.declare`.

## Common practice

These are only ideas that often work well. What the user wants always comes first.

- Many creators fix only the moves that the level cannot do without, and leave everything else to the player.
- Water that rises or drains, a wall that opens, a hall that burns: a flip map with a camera on it is a common way.
  When only the water changes, a line in a script can be enough.
- A heavy trigger under the goal of a pushable is a common puzzle, and code bits spread over two or three triggers
  make "all switches first" doors without a script.
- A `reset_hub` design can suit back-and-forth play; single levels are simpler without it.
