# TRNG 1.3: what the engine can do

TRNG is the engine of the fourth game (TR4) with a library, "next generation", on top. Everything TR4 does is still
there; the library adds hundreds of trigger effects, new objects and a much larger script. A level creator changes
three things: the **level** (rooms, objects, OCBs, triggers), the **wads and sounds** (models, animations, sprites,
samples), and the **script**, a text file (`SCRIPT.TXT`) with commands, plus the text files with the words of the game
(`ENGLISH.TXT`). There is no Lua, and there are no volumes, event sets or nodes. The program itself is ready-made:
everything here works without touching it. This text was read from version 1.3.1.0 of the library. Scripting in depth
is a second part of this guide: ask for it with `scripting` true when a setup needs more than a few script lines.

Names such as `triggers.add` are commands of Tomb Editor. Limits and sizes come from `rules.get` (`movement`, `jumps`,
`limits`, `moves`). Rooms, doors and flip maps are built as the level-building guide (`rules.guide`) says. A frame here is
one of 30 in a second. One click is 256 units, one sector 1024.

## The four building blocks

| Block | What it does | In `triggers.add` |
|---|---|---|
| **Flip effect** (F47, ...) | acts on the game, Lara or the level | `targetType` `flipEffect`, number in `target` |
| **Action** (A43, ...) | acts on **one object** | `targetType` `actionNg`, object in `target`, number in `timer` |
| **Condition** (C2, ...) | asks: true or false | **type** `conditionNg`, subject in `target`, number in `timer` |
| **Script command** | holds data, groups, watches all the time | a line in the level's part of the script |

A flip effect has its first choice in `timer`; for all three kinds a further choice sits in `extra`.
`triggers.options` lists every number with its words: ask with `choices` `target` and a `filter` for flip effects,
`choices` `timer` for actions and conditions. Which one does a job need?

- *Something happens where Lara walks, and always the same*: a trigger alone (flip effect or action).
- *Only if something is so*: a `conditionNg` trigger on the sector, or a condition inside a TriggerGroup.
- *Several things at once, or a choice between two*: a **TriggerGroup**, started by flip effect F118.
- *One after another, with pauses*: an **Organizer**, started by F127.
- *It belongs to no place* (an item used, an enemy killed, health low, a game loaded): a **GlobalTrigger**.
- *A new move for Lara*: an **Animation** command. *New settings for what is there*: **Customize**, **Enemy**.

### Triggers on sectors

- `trigger` works from floor to ceiling, also while she jumps over it. `pad` and `antipad` need her feet on the
  ground, and a bridge or platform on that sector counts as ground. `combat` needs a drawn weapon.
- `heavy`, `heavySwitch` and `heavyAntitrigger` never react to Lara on foot. A pushable at the end of a push, a
  rolling ball, an enemy that reaches its patrol or ambush object, a flyby camera with flag 14 and a shattered static
  set them off, and leave the other types alone. A vehicle sets off both sorts. F101 sets off the one under Lara.
- **A sector has one trigger type.** Several triggers on it share the type of the first one, and `switch`, `key`,
  `pickup`, heavy types and `conditionNg` come before the plain ones; the others only add their targets.
- `switch`, `key` and `pickup` wait for the object in their first target. A switch trigger with a `timer` returns the
  switch after that many seconds.
- `timer` counts seconds, but 1 on an object means a single frame. A negative timer on an object starts it late by
  that time.
- `codeBits`: an object or flip map runs only when all five bits are set; several triggers may each give some. An
  object that has all five set in the editor starts **switched on**, and a trigger then switches it off.
- One trigger may hold several flip effects and actions: all run, the old ones (1 to 46) too. Of several **flip maps**
  one flips in each frame, the last in the list that has to change. While Lara stays on a plain trigger the others
  follow at once; a switch, key or pickup trigger and one with `oneShot` act in one frame only, and the rest is lost.
- **How often**: most effects run once while Lara stays on the sector and are ready again when she has left it. Those
  that push, or hold something, run in every frame. `oneShot` makes it once for the whole level.
- A condition trigger is asked in every frame. When it is true, the targets that follow in it run; when not, none do.
  With `oneShot` it falls silent after its first "true".
- A **trigger triggerer** (sector flag plus object) keeps the triggers of its sector asleep until it is triggered.

### TriggerGroup: several triggers and conditions in one

`TriggerGroup= Id, first, second, third, first, second, third, ...` Each trigger is three values. The trigger window
of Tomb Editor shows them for the user; they can also be written by hand:

| Kind | First | Second | Third |
|---|---|---|---|
| Flip effect | `$2000` | flip effect number | timer + 256 x extra |
| Action on a moveable | `$5000` | script id of the object | action number + 256 x extra |
| Action on a static | `$4000` | script id of the static | action number + 256 x extra |
| Condition on a moveable | `$9000` | script id of the object | condition number + 256 x extra |
| Any other condition | `$8000` | the number of the subject | condition number + 256 x extra |

`objects.assign-script-id` gives an object its script id. Flags are added to the first value with `+`:

- Conditions one after another must all be true. `TGROUP_OR` joins two so that one is enough, `TGROUP_NOT` turns one
  round, `TGROUP_ELSE` starts the part that runs when the conditions before it were false.
- `TGROUP_SINGLE_SHOT` on the first trigger lets the group run once in the level; F345 wakes it again. A try with
  a false condition uses up the one time too.
- `TGROUP_USE_TRIGGER_ITEM_INDEX`, `TGROUP_USE_FOUND_ITEM_INDEX` (what a condition or global trigger found) and
  `TGROUP_USE_ITEM_USED_BY_LARA_INDEX` say which object an effect works on when it speaks of the "current object".
  On a flip effect the found item is a static, on an action or condition a moveable.
- `TGROUP_COMMAND` lines steer the group itself: jump, leave, pause, or take a value from a variable.

Example: Lara needs the item in puzzle slot 175 of the wad to open door 57; without it, a text shows for 4 seconds.

    TriggerGroup= 1, $8000, 175, $0002,  $5000, 57, $002B,  $2000+TGROUP_ELSE, 64, $0400

(C2 item present, A43 activate, F64 print text 0 of `[ExtraNG]`.) Put it on a sector with F118, `timer` 1. The
subject of C1 to C4 is not always the slot number: read it from `triggers.options`. The `extra` of F118: 0 again in
every frame while Lara stays, 1 once, 2 on and on until F192 stops the group; F371, F372 and F373 are the same choice
as effects of their own. F118 takes only groups up to number 255, the other three any. C15 asks a group that holds
only conditions.

### GlobalTrigger: things without a place

`GlobalTrigger= Id, flags, GT_ kind, parameter, condition group, group when true, group when false`. `IGNORE` stands
for no condition group and no group when false; the group when true must always be given. The engine asks each one in
every frame; a kind that names an event (item used, key pressed) at that event.

- Common kinds: `GT_USED_INVENTORY_ITEM` (slot of the item), `GT_ENEMY_KILLED`, `GT_COLLIDE_ITEM`, `GT_COLLIDE_SLOT`,
  `GT_DISTANCE_FROM_ITEM` (object id + units x 8192), `GT_LARA_HP_LESS_THAN`, `GT_LARA_HOLDS_ITEM`,
  `GT_LOADED_SAVEGAME`, `GT_FMV_COMPLETED`, `GT_KEYBOARD_CODE`, `GT_ALWAYS`, and `GT_CONDITION_GROUP`, which asks only
  the condition group. Kind 41 is "item picked up"; the list of constants has no name for it.
- It goes on running as long as it is true. Add `FGT_SINGLE_SHOT` for once in the level, or `FGT_SINGLE_SHOT_RESUMED`
  for once each time it becomes true. `FGT_NOT_TRUE` turns the question round, but not for `GT_ALWAYS`,
  `GT_CONDITION_GROUP` and the kinds of keys. The "false" group runs in every frame too, and with `FGT_SINGLE_SHOT`
  it uses up the one shot if it comes first. Do not put one beside `FGT_SINGLE_SHOT_RESUMED`, nor for
  `GT_USED_INVENTORY_ITEM`, where it runs for every other item. `FGT_DISABLED` starts it asleep; F374 wakes one and
  F375 stops it.
- A used item stays in the inventory until the group removes it with F47.

### Organizer, Switch and variables

- `Organizer= Id, flags, IGNORE, time, group, time, group, ...`: each time is the wait **since the step before**, in
  seconds, or in frames with `FO_TICK_TIME`. In seconds the first wait can be up to one second short. `FO_LOOP`
  starts again at the end, `FO_ENABLED` begins with the level. F127 starts, F128 stops, F290 and F376 to F378 go on.
- `Switch` runs one of a list of groups by the value of a variable (F289), for example the number typed on a keypad.
- **Variables**: numbers and texts, local or global. F231 to F263 set, add and copy them, C38 to C48 test them, F264
  to F270 run a clock, shown or not. Global ones go along to the next level; local ones are there again when Lara
  comes back.

## Plugin triggers

A plugin is an extension that a level builder adds to the game. It brings flip effects, actions and conditions of its
own.

A plugin trigger is an ordinary trigger whose effect comes from a plugin instead of the engine. In the trigger window
the user chooses the plugin in the field Plugin, and the lists below it then show what this plugin offers. Plugin 0,
`Tomb_NextGeneration`, is the engine itself.

1. **See what is installed:** `plugins.list` in TombIDE. A missing one is added with `plugins.install` from the zip
   file or folder that the user names.
2. **Find its number:** `triggers.options` with `targetType` `flipEffect` and `choices` `plugin`.
3. **Read what it offers:** `triggers.options` with that number as `plugin`. `choices` `target` lists the flip
   effects. For actions (`targetType` `actionNg`) and conditions (`type` `conditionNg`, `targetType` `parameterNg`)
   `choices` `timer` lists them.
4. **Read the other values** of the one you want: ask again with its number as `target` or `timer`, and with
   `choices` for the parameter that is still open. The words come from the author of the plugin; its manual tells
   more.
5. **Place it:** `triggers.add` with the same values and `plugin` with `number`.

- A plugin counts in Tomb Editor when `Script.txt` names it with a `Plugin=` line and its `.trg` file lies in the
  folder `Plugins` of the project. `plugins.install` does both. A script that is open with unsaved changes must be
  saved first.
- `triggers.add` refuses a plugin that is not there. Do not take the trigger with the same number from plugin 0
  instead: it is another effect.

## Lara

- **Moves of TR4**: walk, run, sprint with dive, roll, all standing and running jumps, swan dive, crouch, crawl, climb
  walls, ladders and round corners while hanging, monkey swing, ropes, poles, zip line, swim and wade. Quick numbers:
  sprint lasts 120 frames; air 60 seconds under water, then health falls; on the surface air returns fast.
- **New with TRNG**: tight rope and parallel bars (objects, below). Lara grabs a bar out of a jump with Action.
- **A move of your own** is an animation added to Lara's slot plus an `Animation` command with, in this order: number
  of the animation, `KEY1_` keys, `KEY2_` keys, `FAN_` flags, `ENV_` surroundings, distance, extra, and a list of
  states or animations. It plays when the keys are held, Lara is in one of the states (or animations, written
  0 or negative), and the surroundings fit: `ENV_NO_BLOCK_IN_FRONT`, `ENV_MONKEY_CEILING`, `ENV_ITEM_EXTRA_IN_FRONT`,
  `ENV_FREE_HANDS` and many more. Several surroundings at once: `ENV_MULT_CONDITION` with a `MultEnvCondition`; an
  exact place at an object: `ENV_ITEM_TEST_POSITION` with a `TestPosition`. With `FAN_PERFORM_TRIGGER_GROUP` it runs a
  group in place of an animation, so a key press can do anything. `AnimationSlot` does the same for other objects.
- **By trigger**: F77, F80, F169 to F171 play an animation, F79 moves her to a `LARA_START_POS` with a given OCB, F89
  and F90 take and give health, F91 makes her safe for a time, F104 gives endless air, F113 and F114 poison and heal,
  F121 and F122 forbid and allow a skill, F107 forbids weapons, F99 and F105 change her look, F51 and F52 lock keys.
- `YoungLara= ENABLED` in the script is for the young Lara: two plaits, no weapon chosen at the start, no flares by
  key.

## Objects

The slot decides what an object does; the OCB (`ocb` in `objects.edit`) chooses among its ways. Numbers in this part
are OCB values, and those that are listed as bits are added together.

### Things Lara uses

- **Wall switches** (the ordinary slots): 0 lever, 1 and 2 a hole she reaches into, 3 a small button that works one
  way. A number above 3 is **the animation Lara plays**, and the switch works once; + 8192 makes it flip back and
  forth, using that animation and the next one; + 4096 is for a switch whose other state is the start. **16384 +
  code** turns it into a keypad that opens with the code (`KeyPad` changes animation and sound; C19 reads what was
  typed). A negative OCB cannot be used.
- Other switches: jump switch, pulley (OCB = number of pulls), turn switch, underwater levers, crowbar switch, the
  sequence switches with their doors, and the cog wheel: its door is the **second** target of the trigger under it.
- **Key and puzzle holes** take the item of the same number; Action opens the inventory when she has it. A negative
  OCB on a puzzle hole is the animation she plays. 999: no box in the way once it is filled.
- **Pickups**: 0 lying free, 1 out of a hole in the wall, 2 pried off with the crowbar, 3 from a high and 4 from a low
  plinth. The engine **does not drop them to the floor**: with 0, 3 and 4 the underside rests at the height where the
  object was placed. Add **64** when a `pickup` trigger must work: without it the object is gone too early and the
  trigger never fires. 128: ammunition that comes back when Lara has none left (its `pickup` trigger never fires).
  256: cannot be seen, and taking it takes away all others of that slot too.
- **A pickup on the same spot as an enemy** (same sector and centre, less than a click apart in height) is carried by
  the enemy and dropped when it dies. The scorpion carries nothing.
- **Pushables** (`PUSHABLE_OBJECT`): plain, they are pushed and pulled on level floor; a negative OCB locks them.
  **All bits count only together with 64.** The lowest five are the height in clicks of a top she can stand on (64 + 4
  for a block of a full sector; no trigger needed); 32 may go over an edge and fall; 128 no pulling; 256 no pushing;
  512 no east-west; 1024 no north-south; 2048, 4096, 8192, 16384 climbable on the west, north, east, south side.
- **Tight rope** (needs its Lara animations): with 1 and 2 the player must catch her balance with the right key at the
  right moment, 3 makes her fall. **Parallel bar**: the OCB is the force of the jump.
- **Doors** open when triggered. 1 is lifted a little by each turn of a cog wheel and sinks again; 2 is opened with
  the crowbar. The push, pull and kick doors open by hand. **Trapdoors**: the ceiling kind opens with a jump and
  Action, the floor kind with Action, the plain kind by trigger. A closed one covers the opening between two rooms;
  in mid-air it is no floor.
- **Elevator**: with an `Elevator` command in the level, every `TWOBLOCK_PLATFORM` of that level becomes a lift with
  floors, doors and an inner keypad. A27 sends it to a floor.

### Floors and traps

- **An object that Lara stands on needs a trigger.** A bridge, a falling block and a two block platform give a floor
  only on sectors where a trigger has them as a target. It stands on the solid floor at the bottom: where rooms lie
  above each other, in the lowest one. A `dummy` trigger is enough and does nothing else.
- **Bridges** flat to tilt 4 and a custom one (497) with its tilt in the OCB. 64 lets Lara hang from its edge. Steeper
  than 2 clicks she slides, unless 128 is added. `Enemy= slot, ...` with `NEF_SET_AS_BRIDGE_FLAT` gives an animating
  the floor of a bridge.
- **Falling block**: drops when Lara stands on it, only with 0, and only with a `dummy`: an ordinary trigger makes it
  break at once. **Two block platform**: moves only after an ordinary trigger: 0 sinks half a click under her weight
  and comes back; clicks x 16 + speed rises that far. **Raising blocks** lift the floor itself, the first kind by 4
  clicks, the second by 8.
- **Rolling ball**: runs down the slope when triggered and always sets off heavy triggers. Bits: 1 silent, 2 kills
  enemies, 4 Lara gives it the first push, 8 Lara pushes it again and again, 16 breaks shatter statics, 32 knows
  water, 64 sets off ordinary triggers too.
- **Teeth spikes**: the lowest four bits are the direction, 16 stay out, 32 come out once. **Flame emitter**: 0 a
  fire, -2 a steady jet, -8 x seconds a jet that comes and goes with that pause. The second flame emitter: 2 a flame
  that moves, negative turns the flip map of that number. **Darts**: the OCB is the id of a `Customize= CUST_DARTS`.
- Also ready-made: blades of many kinds, chain, plough, spike ball, hammer, burning floor, falling ceiling, mines,
  sprinklers.
- **Animating** slots are the free objects. 2 hides one when its trigger ends; to hide it before, set `invisible` with
  `objects.edit`. In slots 427 to 458 the OCB is also the speed of the move actions (0: the usual speed).

### Statics

With TRNG a static has an OCB (bits): 4 Lara walks through it; 8 looks like glass, 16 like ice; 32 hurts, 64 burns,
128 blows up and kills, 256 poisons at a touch; 512 exact collision, for very large ones; 1024 pistols, Uzis and
revolver do not break it; 2048 a touch sets off the heavy trigger under it. **4096** lets its size change and stands
alone: the bits 4 to 1024 no longer count, its collision is exact, and a touch always sets off the heavy trigger. The
shatter statics (slots 50 to 59) break when shot and set off the heavy trigger under them. Most of F160 to F191 change
statics in the game, F352 scales them; the saved game keeps the changes.

### Vehicles and enemies

- **Jeep, motorbike** (TR4): Lara gets on with Action, standing beside it. The jeep needs the item in `PUZZLE_ITEM1`
  as its key; for the motorbike that item is only the booster. `CUST_SET_JEEP_KEY_SLOT` names another key; put it in
  the `[Level]`, in `[Title]` it changes the number of secrets instead. **Motor boat, rubber boat, kayak** (TRNG) each
  need a second slot with Lara's animations (`MOTOR_BOAT_LARA` and so on). Bits of the two boats, not of the kayak: 1
  light, 2 no heavy triggers, 4 no Lara triggers, 32 uses fuel, 64 anchored, 128 shows the fuel.
- **Enemies** wait unseen until a trigger wakes them. Only **five are awake at a time**; a sixth takes the place of
  the one farthest from the camera, if that is farther than the sixth, and the replaced one vanishes until there is
  room.
- **AI objects** on the same spot as an enemy give it orders: `AI_GUARD`, `AI_AMBUSH`, `AI_PATROL1`, `AI_MODIFY`,
  `AI_FOLLOW`. Where to go is a second object with the same OCB elsewhere: again `AI_AMBUSH` or `AI_FOLLOW`, and
  `AI_PATROL1` with `AI_PATROL2`. Some enemies have start poses by OCB: skeleton 0 to 3, mummy 2, dog and scorpion 1.
- `Enemy= slot, health, NEF_ flags, ...` changes a kind for the level: health, damage, blood or sparks, explode at the
  end, not to be aimed at, mortal or not, `NEF_EASY_HEAVY_ENABLING` for heavy triggers wherever it walks.
- **New**: frogman (bits 1 to 64 for how and where it shoots and swims), enemy submarine, hydra, laser head, fish
  shoals (one emitter; its OCB is the number, kind and temper of the fish).
- By trigger: A14 kills, A38 hurts, A39 and A90 set the state, A15 to A17 the animation, A40 moves to a start
  position, A58 freezes one, F347 all, A61 takes the collision away, F46 removes all enemies that are awake.
- Slots 498 to 507 (cleaner robot, mech warrior, mine cart and others) have a name but no behavior.
- `AssignSlot= your slot, kind` gives the behavior of one slot to another, so there can be more objects of a kind.

### Moving objects without animations

Actions A29 to A36 and A63 to A68 move an animating by clicks or units, A1 to A12 and A18 to A25 turn it, A80 leads it
round a circle, A47 stops it. For speed, sound, gravity, a loop or a heavy trigger at the end, use F167 (object) or
F166 (static) with `Parameters= PARAM_MOVE_ITEM`, and F173, F172 with `PARAM_ROTATE_ITEM`. For a heavy trigger at the
goal of a moveable take `FMOV_HEAVY_ALL`; `FMOV_HEAVY_AT_END` works for statics only. `ItemGroup` with F137 to
F147 moves many together, as a cart made of several pieces. An `AddEffect` command puts smoke, flame, blood, mist or
light on a mesh (A48, F87).

## Rooms, camera, look and sound

- **Flip maps**: `flipMap` target flips when all five code bits are set; under a `switch` trigger each pull turns it.
  `flipOn` and `flipOff` do nothing until all five bits of that map have been set before. **F125 and F126 set the bits
  themselves and are the sure way** to say "on" or "off"; both do nothing when the map is already there. F333 flips to
  and fro by itself. Several maps in one trigger: use F125 and F126 for each of them.
- **Room types**: besides water, TRNG has quicksand, rain and snow (`rooms.edit` `type`), and the flags `damage` and
  `cold` (`rooms.set-flag`). A **cold room works only in water**; a damage room hurts everywhere or, with
  `DMG_ONLY_PAD`, only on the floor. `Damage` sets time, bar and text. F115 and F116 change a room's type in the game.
- **Water**: Lara swims when she drops into more than 474 units; when she wades in, she floats from 730 units on.
- **Rain and snow** need the script as well: `Rain= RAIN_SINGLE_ROOMS` or `RAIN_ALL_OUTSIDE`, `Snow=` alike. Without
  the command rain rooms stay dry. They fall only in rooms with the outside flag. F117, F156 and F157 change them.
- **Sky**: `Horizon= ENABLED`, `Layer1= red, green, blue, speed`, `Layer2`, `ColAddHorizon`, `Lightning`, `LensFlare`.
  F150 to F155 change layers and lightning.
- **Fog**: `FOG= red, green, blue` sets the color, `FogRange= start, end` in sectors the reach of the distance fog.
  The color shows only while "volumetric effects" are off; while they are on, far things fade to black and fog bulbs
  can be seen. The player can switch them; `ForceVolumetricFX` settles it, F61 and F62 change it in the game. F194 to
  F198 and F224 to F230 move the fog.
- `LevelFarView= sectors` lets the player see farther; [Options] needs a `WorldFarView` at least as large.
- **Mirror**: `MirrorEffect= room in front, hidden room, kind, animatings` works for walls, floors and ceilings.
- **Cameras**: a `camera` target with a `timer`, and a `target` target for what it looks at. In a group: A41 and A42.
  F119 moves the `camera` target of the same trigger along with Lara, F214 with `Parameters= PARAM_SET_CAMERA` changes
  the view behind her, `CUST_CAMERA` for the whole level.
- **Flybys** (`flybys.add`): one trigger starts the whole sequence; a second one cannot start while one runs. While
  Lara stays on the trigger it starts over at the end: use `oneShot`. Flags that count on the **first** camera: 0
  begin with a cut, 2 loop, 5 look at Lara, 6 cut back, **9 the player cannot break it off with Look**. On any camera:
  7 jump to a camera, 8 hold for the timer, 10 Lara cannot move, 11 she can again, 14 heavy trigger. While Lara has no
  control, her health and air stand still.
- **Pictures and film**: F217 shows an `Image`, F405 plays a film, F84 and F85 fade, F369 shows cinema bars, F357
  sprites.
- **Moving textures**: `UVRotate` in the script gives the speed; F56 to F60 and `TextureSequence` control single
  ranges.
- **Sound**: a `playAudio` target plays a track; tracks 97, 102 and 105 to 111 are loops for the background, the
  others play once for each code bit. TRNG reads wav, mp3 and ogg and has **two channels**: loops on the first, single
  tracks on the second, over the background. F68 and F129 play on a chosen channel, F130 stops, F133 sets the volume,
  F70 and F71 play a sample. A sample that is not in the level stays silent.

## Inventory, texts and saving

- The first level starts with pistols, 3 small and 1 large medipack, 3 flares and binoculars. Later levels keep what
  Lara has. `Equipment= slot, amount` sets an item in the level where the game starts; what she brings to a later
  level takes its place. F47 to F50 change the inventory in the game.
- **Puzzle, key, pickup and examine items** need a line in the script (`Puzzle= number, name, position...`) for name
  and place in the menu; the name must also stand in the language file. `PuzzleCombo`, `KeyCombo` and `PickupCombo`
  are halves that make one; `CombineItems` joins any two. `CUST_SET_INV_ITEM` keeps an item after use.
- C1 to C4 ask what she has, F306 opens the inventory to choose an item, C59 asks which was chosen.
- **Weapons**: `CUST_WEAPON` and `CUST_AMMO` change damage, speed, amount and effects.
- **Texts**: F64 prints a text of `[ExtraNG]` for a time, F203 with `Parameters= PARAM_PRINT_TEXT` for color, size and
  place, F148 stops the game until Escape. `WindowsFont` with F363 uses fonts of the system. `Diary` with F219 to F222
  is a book that fills up. `CUST_BAR` and F331 show bars of your own.
- **Leaving a level**: `finishLevel` with the level number; its `timer` is the number of a `LARA_START_POS` in the
  next level, counted from 1 in the order of their OCBs. F82 loads a level after some seconds.
- **Coming back** to a level finds it as Lara left it. `ResetHUB= level` forgets all that when she goes on to that
  level, and her keys, puzzle, pickup and examine items too, unless `PreserveInventory= ENABLED` stands there. F97 and
  F98 save and load without a menu.
- Saved are objects, flip maps, variables, organizers, global triggers, groups that ran, changed OCBs, meshes and
  statics. Not saved by itself: hidden meshes (`NEF_SAVE_MESH_VISIBILITY`) and locusts (`CUST_SAVE_LOCUST`).

### The script file

- `[Options]` for the game, `[Title]`, then one `[Level]` for each level in order: `Name=`, `Legend=`, the look, the
  items, TRNG commands, and `Level= DATA\NAME, track` with the background track.
- A command counts **only for its level**. `Customize` in `[Title]` counts for all levels, but not `CUST_RAIN`.
- Ids of groups, organizers and the rest are small free numbers, each kind for itself, different within a level.
- `script.check` finds mistakes, `project.buildScript` builds the script. A changed script needs no new level file,
  but a changed OCB, trigger or script id does.

## What surprises people

- **`flipOn` does nothing** on a map that no trigger has filled before (see flip maps; F125 works).
- **The pickup trigger** needs OCB 64 on the pickup.
- **Lara falls through a bridge** that no trigger on the sector below names (a `dummy` will do).
- **Flipping keeps** the moveables and effects of the base room; shape, room type, statics, lights and triggers
  change. A pushable in a room that is flipped away loses its collision.
- **Monkey triggers are gone**: TRNG uses that trigger type for conditions. Use a `conditionNg` trigger with C5,
  subject 12, to ask whether she swings.
- **A group without conditions counts as true**, and a group that ran once with `TGROUP_SINGLE_SHOT` does too.
- **A wrong group id** does nothing; only the log file of the game tells.
- **A GlobalTrigger repeats** in every frame without a single-shot flag: sounds stutter, texts never leave.
- **TGROUP_COMMAND pause** stops the whole game, not only the group. Use an Organizer to wait.
- **Rain, snow and fog** depend on script and player settings, not on the room alone.
- **Look ends a flyby**: the player can break it off with that key. Set flag 9 for one that must be seen.
- Tomb Editor lists flip effects to F411, actions to A95, conditions to C97. Engine 1.3.1.0 knows some more (F412 to
  F437, A96 to A102, C98); `triggers.options` does not show them.

## What it cannot do, and the usual way round

- **No Lua and no free programs.** Groups, organizers, variables and global triggers do that work. Ready-made
  **plugins** (`plugins.list`, `plugins.install` in TombIDE) add objects and triggers.
- **No volumes.** For part of a sector use the "fragmented trigger" conditions C6 to C8 and C60 to C80, for a height
  C9 to C11, for a distance `GT_DISTANCE_FROM_ITEM`, for a touch `GT_COLLIDE_ITEM`.
- **No moving rooms and no water that rises smoothly.** Flip maps change a room at once; several in a row by an
  Organizer look like a rising level. A moving floor is a bridge, a raising block or an elevator.
- **A static or an animating is no floor.** Raise the floor of the room under a static. An animating gets the floor of a
  bridge with `NEF_SET_AS_BRIDGE_FLAT`. F310 to F329 do nothing, although their words speak of the collision of a sector.
- **No more than five thinking enemies.** Wake them in groups; kill or hide the far ones with a trigger.
- **A key fits only the hole of its number.** For anything else that an item should do, use `GT_USED_INVENTORY_ITEM`.

## Only in TRNG Community Edition

The Community Edition (`rules.get` answers `engine` `trngce`) is an engine of its own that takes the place of the TRNG
library in a TRNG project. The script and the triggers are those of TRNG. Its list of changes names:

- Mended: `NEF_SET_AS_BRIDGE_TILT1`, the pigtail of `HAIR_ONE_TR5_PONYTAIL`, `CUST_SET_JEEP_KEY_SLOT` in `[Title]`,
  texts that contain variables, the shoal of the fish after loading, `IGNORE` for the angle of `StandBy`, bodies that
  stay with `CUST_KEEP_DEAD_ENEMIES`.
- Left out: the setting `SET_BLIND_SAVEGAMES`, the crash resume system, the warm-up log files.
- Added: the game shows in Discord what is played.

## Common practice

Only suggestions from the way such levels are often made. What the user wants always comes first.

- A plain trigger or a ready-made object first, then a group, then a global trigger can make faults easier to find.
- Give each group a comment line in the script (after `;`) that says what it does and which objects its ids mean.
- `#DEFINE` can name ids and slots, so that a script reads like words.
- A door behind a lever often gets a short camera, so that the player sees what has changed.
- A quiet background loop in `Level=` often goes with single tracks at events.
- Flip maps are popular for collapses, floods and burnt rooms; an animating with a move action suits what should be
  seen moving.
- Keypads and switches with an animation of their own can bring variety.
