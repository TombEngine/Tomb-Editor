# TRNG: scripting in depth

This is the second part of the guide on TRNG, for a setup that needs more than a few simple script lines. The first
part (the guide itself) explains the building blocks, the three values of a trigger and what the objects do; read it
first. The facts come from the source of TRNG 1.3.1.0 and of the TR4 engine below it. Nothing here was tried in a
running game: test each setup before you build on it. "Fnnn" is a flip effect, "Annn" an action, "Cnnn" a condition;
`triggers.options` answers their names and values.

## Planning a setup

Choose the building block by the question "what starts it?":

| Wish | Building block |
|---|---|
| Lara stands on a sector | trigger on the sector; F118 or F371 when it needs a condition or several effects |
| An event without a place: item used, enemy dead, timer over | `GlobalTrigger` |
| Several things in a fixed order, with waits | `Organizer` |
| One of many results, by a number or at random | `Switch` |
| Remember or count something | variable |
| A key does something, or Lara gets a new move | `Animation` |
| An effect needs more numbers than a trigger can hold | `Parameters` |
| Change a rule of the engine for a level | `Customize` |

Build in this order, and test after each step:

1. Place the objects. Give each object that the script names a script id (`objects.assign-script-id`). Check with a
   plain trigger that the door, trap or enemy works at all.
2. Write the `TriggerGroup` with only the effects. Start it from a test sector with F371.
3. Add the conditions.
4. Put the real start in place: sector, `GlobalTrigger` or `Organizer`.
5. Add texts, sound and camera last.

Where things live: objects and sector triggers in the level, all commands of this guide in the `[Level]` section of
the script, texts in the `[ExtraNG]` part of the language file. A `Customize` line in `[Title]` counts for all levels
as a default, except `CUST_ADD_DEATH_ANIMATION`, `CUST_RAIN`, `CUST_BACKGROUND` and `CUST_ROLLING_BOAT`.

Each kind of command has its own ids, so `TriggerGroup= 1` and `Organizer= 1` can stand side by side. The limits for
one level:

| Command | Number | Id below |
|---|---|---|
| `TriggerGroup` | 1000, of 64 triggers each | 10000 |
| `GlobalTrigger` | 500 | 5000 |
| `Organizer` | 500, of 100 steps each | 5000 |
| `Switch` | 128 | 1280 |
| `Animation` | 256 | no id |
| `MultEnvCondition` | 256 | 2560 |
| `TestPosition` | 100 | 1000 |
| `Parameters` | 100 of each kind | 1000 |
| `ColorRGB` | 200 | 2000 |
| `ItemGroup`, `AddEffect` | 100 | 1000 |

Some triggers reach only small ids: F118 up to 255, F109 up to 127. Use low ids for groups that sectors start, or F371
to F375, which take the full range.

## TriggerGroup in depth

A group is read from top to bottom. Effects may stand between conditions; an effect above a false condition has
already run.

**Conditions**

- Conditions one after another must all be true. `TGROUP_OR` stands on the second condition of a pair and joins it to
  the one directly before: A, B with OR, C means (A or B) and C. There are no brackets.
- `TGROUP_NOT` turns one condition round.
- A false condition without an OR after it sends the group to the next `TGROUP_ELSE`. Without one the group ends and
  answers false.
- `TGROUP_ELSE` on an effect starts the "else" part. On a condition it is an "else if". Several of them make a chain;
  one part of it runs.
- When a part has run and the next `TGROUP_ELSE` is reached, the group ends. There is no "end if": an effect that has
  to run in every case goes to the top, or into another group.

**The answer of a group** counts for C15, for the condition group of a `GlobalTrigger` and for
`ENV_CONDITION_TRIGGER_GROUP`. A group with only effects answers true. So does a group whose ELSE part ran: do not use
ELSE in a group that is asked as a condition, or end the parts with `TGROUP_COMMAND, TCMD_EXIT, 1` and `..., 0`. An id
that does not exist answers false and writes a line to the log.

**Once only**

- `TGROUP_SINGLE_SHOT` is read from the first trigger of the group. It switches the group off before the
  conditions are asked, so a try with a false condition uses up the one shot. A group that is switched off answers
  true. F345 wakes it again.
- For "once, as soon as the conditions are true", use a `GlobalTrigger` with `FGT_SINGLE_SHOT`, or put the effects
  into a second group with `TGROUP_SINGLE_SHOT` and start that one from the first with F371.
- `TGROUP_SINGLE_SHOT_RESUMED` (once for each visit) works only for a group that a sector starts with F118, F371, F372
  or F373.

**Which object an effect works on**

| Flag on the first value | Object |
|---|---|
| none, or `TGROUP_USE_TRIGGER_ITEM_INDEX` | the object that the trigger names |
| `TGROUP_USE_FOUND_ITEM_INDEX` on an action or condition | the moveable that a condition or global trigger found |
| `TGROUP_USE_FOUND_ITEM_INDEX` on a flip effect | the static that was found |
| `TGROUP_USE_ITEM_USED_BY_LARA_INDEX` | the switch, vehicle, pushable, rope, pole, bar, ball or keypad last used |
| `TGROUP_USE_EXECUTOR_ITEM_INDEX` | the object that set off the heavy trigger |
| `TGROUP_USE_OWNER_ANIM_ITEM_INDEX` | the object whose animation command started the group |

- A43 sets all five code bits of an object at once and starts it; A44 clears them. Its extra is the time in seconds, 0
  for no end, 64 and more for a negative time (64 = -1).
- Put the flag on each action that needs it; it does not carry over.
- A flip effect that speaks of the "current object" takes the object of the action or condition before it. To give it
  a found moveable, put an action or condition with the found flag in front.
- The found moveable is set by C26 to C28, `GT_COLLIDE_ITEM`, `GT_COLLIDE_SLOT`, `GT_COLLIDE_CREATURE`,
  `GT_CREATED_NEW_ITEM`, `TestPosition` and the `ENV_ITEM_EXTRA_...` surroundings. It stays until something else is
  found. `GT_DISTANCE_FROM_ITEM` and `GT_ENEMY_KILLED` do not set it: name the object there.
- The found static is set reliably only by `GT_COLLIDE_STATIC_SLOT`.
- F166 with a found static does not work: it takes the number of the static for the id of the `Parameters` line.

**Commands**: `TGROUP_COMMAND, TCMD_ kind, value`

| Kind | Effect |
|---|---|
| `TCMD_GOTO` | goes on at a trigger of the group; the first one is 0 |
| `TCMD_EXIT` | leaves; 1 answers true, 0 false |
| `TCMD_TIMER_FIELD` | the time for the A41, A43 and A44 (and the like) that follow in the group |
| `TCMD_SET_TIMER` | puts a variable (0 to 255) into the timer of the next trigger |
| `TCMD_SET_EXTRA_TIMER` | puts a variable (0 to 127) into the extra of the next flip effect or action |
| `TCMD_SET_FULL_TIMER` | puts a variable into timer and extra together |
| `TCMD_SET_OBJECT` | puts a variable into the second value of the next trigger |
| `TCMD_SET_EXTRA_CONDITION` | puts a variable into the extra of the next condition |
| `TCMD_LOG` | script log on (1) or off (0) |
| `TCMD_PAUSE` | stops the whole game; not a wait inside a scene. For that take an `Organizer` |

Only one SET command counts for a trigger. `TGROUP_USE_TRIGGER_ITEM_INDEX` and `TGROUP_USE_FOUND_ITEM_INDEX` must not
be added together: their sum is `TGROUP_COMMAND`.

**How often a group runs**

| Started by | Runs |
|---|---|
| F118 extra 0, F372 | in every frame while Lara is on the sector |
| F118 extra 1, F371 | once per visit |
| F118 extra 2, F373 | in every frame from then on, until F192 stops it |
| `GlobalTrigger` | in every frame in which it is true, if no single shot flag stands there |
| `Organizer` | once at its step |
| `Animation` with `FAN_PERFORM_TRIGGER_GROUP` | once per key press |

A41 (camera) and A42 (target) are read first when they stand in one group, wherever they stand in it and also when a
condition above them is false. Put a camera that depends on a condition into a group of its own.

## GlobalTrigger in depth

`GlobalTrigger= Id, flags, GT_ kind, parameter, condition group, group when true, group when false`. The engine asks
them at the end of each frame in the order of the script. For the condition group and the false group `IGNORE` means
none. Give a group for true in every case: `IGNORE` is not checked there.

| Kind | Parameter | True |
|---|---|---|
| `GT_USED_INVENTORY_ITEM` | slot of the item | when the player uses it; event |
| `GT_SCREEN_TIMER_REACHED` | seconds | from that time of the screen timer on |
| `GT_ENEMY_KILLED` | id of the object | from its death on, for ever: add `FGT_SINGLE_SHOT` |
| `GT_LARA_HP_LESS_THAN`, `GT_LARA_HP_HIGHER_THAN` | health, 1000 is full | while it is so |
| `GT_LARA_POISONED` | strength of the poison | while it is higher |
| `GT_USING_BINOCULAR` | not read | while she looks; "not looking" needs `FGT_NOT_TRUE` |
| `GT_CONDITION_GROUP`, `GT_ALWAYS` | not read | when the condition group is true |
| `GT_DISTANCE_FROM_ITEM` | id + units x 8192, `GTD_IGNORE_HEIGHT` | while Lara is that near |
| `GT_COLLIDE_ITEM` | id of the object | while Lara touches it; found moveable |
| `GT_COLLIDE_SLOT` | slot | while Lara touches one of the slot; found moveable |
| `GT_COLLIDE_CREATURE` | not read | while Lara touches an enemy or animal; found moveable |
| `GT_COLLIDE_STATIC_SLOT` | slot of the static | while Lara touches one of the slot; found static |
| `GT_LARA_HOLDS_ITEM` | `HOLD_` | while it is in her hands |
| `GT_LOADED_SAVEGAME`, `GT_SAVED_SAVEGAME` | not read | once after it |
| `GT_KEYBOARD_CODE` | scan code | in every frame while the key is down |
| `GT_TRNG_L_TIMER_EQUALS` | ticks, 30 a second | when the running local clock shows it; 0 = countdown over |
| `GT_TRNG_G_TIMER_EQUALS` | the same | the same for the global clock |
| `GT_KEYPAD_SHOWED`, `GT_KEYPAD_REMOVED` | id of the keypad | event |
| `GT_CREATED_NEW_ITEM` | slot | event; found moveable |
| `41`, item picked up | slot | event |

`GT_LOADED_SAVEGAME`, `GT_FMV_COMPLETED` and the elevator kinds are taken by the first line that asks. Have one line
of each kind in a level and do everything in its group.

**Flags**

- `FGT_SINGLE_SHOT` switches the trigger off after its first run. The false group counts as a run too.
- `FGT_SINGLE_SHOT_RESUMED` runs once, and again after the question was false in between. Do not combine it with a
  false group: then the true group does not run after a frame that was false. Write two lines, one with
  `FGT_NOT_TRUE`.
- `FGT_NOT_TRUE` turns only the question of the kind, not the condition group. It does nothing for `GT_ALWAYS`,
  `GT_CONDITION_GROUP` and the kinds of keys; there put `TGROUP_NOT` into the condition group.
- `FGT_DISABLED` starts asleep; F374 wakes the trigger, F375 stops it, also after a single shot.
- `FGT_REMOVE_INPUT` takes the key away from the game (kinds of keys only).
- `FGT_HIDE_IN_DEBUG` keeps a trigger that is asked in every frame out of the log.

The false group runs in every frame in which the question is false. For an event with a parameter, another value
counts as false: the false group of `GT_USED_INVENTORY_ITEM` runs for every other item and the game takes that use as
done. Leave it `IGNORE` there.

## Organizer, Switch and variables in depth

**Organizer**: `Organizer= Id, flags, IGNORE, time, group, time, group, ...`

- Each time is the wait since the step before. One step runs per frame, and the organizer stands still while the
  inventory or the pause screen is open.
- Without `FO_TICK_TIME` the engine counts whole seconds, so the first wait can be up to a second short. Use ticks (30
  a second) when the steps have to fit a sound or an animation.
- `FO_LOOP` starts again after the last step. A loop with one step is a slow clock: a group every few seconds.
- F127 starts from the beginning. F128 stops and keeps the place; F378 goes on with the next wait, F377 goes on at
  once, F376 starts again at the first step.
- `FO_DEMO_ORGANIZER` ties the steps to a recorded demo; its number is the third field, and F127 cannot start it.

**Switch**: `Switch= Id, variable, flags, group, group, ...`, performed by F289.

- Value 1 takes the first group. With `SWT_BASE_ZERO`, 0 takes the first. A value outside the list does nothing.
- `IGNORE` as variable takes the last number that was entered on a keypad or in an input box.
- `SWT_RANDOM_MODE` picks a group at random and does not read the variable.

**Variables**

- A byte holds 0 to 255 without a sign and starts over at the ends: 0 minus 1 is 255. For signs or bigger numbers take
  a short or a long one.
- Local variables belong to a level, global ones go along. The code of a local variable is that of the global one +
  64: Global Byte Alfa1 is 0, Local Byte Alfa1 is 64.
- To count, add with F231 and ask with C41 (at least a value to 30). To remember which of several things was done, set
  a bit for each with F234 and ask with C44; doing the same thing twice then does no harm.
- F232 sets a number to 127, F263 a bigger one from `Parameters= PARAM_BIG_NUMBERS`. C38 to C40 compare with one.
- F259 (set a bit in the memory of the selected item) replaces the whole value with that one bit.
- F303 sets a random number. C36 is true by chance: with extra 0 once per visit with n of 64, with extra 1 in every
  frame with n of 2048.
- The clock: F266 sets seconds, F268 ticks, F267 a big number. F264 starts it, extra 0 up and 1 down; a countdown
  stops at 0. F269 shows it, F270 hides it, F265 stops it. The local clock is number 0 in these effects, the global
  one 1.

## Parameters

`Parameters= PARAM_ kind, id, ...` holds the numbers of an effect that has more of them than a trigger. Each kind
counts its own ids. `IGNORE` takes the default where there is one.

| Kind | Started by | Fields after the kind |
|---|---|---|
| `PARAM_MOVE_ITEM` | F167 moveable, F166 static | id, `FMOV_`, object, `DIR_`, distance, speed, two sounds, extra |
| `PARAM_ROTATE_ITEM` | F173, F172 static | id, `FROT_`, object, `ROTH_`, angle, speed, `ROTV_`, angle, speed |
| `PARAM_COLOR_ITEM` | F191, statics | id, `COLTYPE_`, static id, first and second `ColorRGB`, frames for one way |
| `PARAM_SCALE_ITEM` | F352, statics; F353 stops | id, static, `FSCA_`, percent at the start, at the end, step |
| `PARAM_SHOW_SPRITE` | F357; F358 removes | id, `FSS_`, x, y, width, height, slot, sprite, `ColorRGB`, ... |
| `PARAM_SET_CAMERA` | F214; F215 ends it | id, `FSCAM_`, distance, vertical and horizontal angle, speed |
| `PARAM_PRINT_TEXT` | F203; F204 removes | id, `CL_`, `FT_`, blink time, seconds (`IGNORE` = stays), x, y |
| `PARAM_WTEXT` | F363; F364 removes | id, `WTF_`, `WindowsFont`, frames, left, top, right, bottom |
| `PARAM_LIGHTNING` | F359; F362 ends it | id, `LGTN_`, from object, to object, `ColorRGB`, intensity, ... |
| `PARAM_INPUT_BOX` | F409 | id, `Image` id, `WindowsFont` id, most characters, sound, `RIB_`, `PARAM_RECT` id |
| `PARAM_CIRCLE` | C80 | id, center x, y, radius: a trigger on a part of a sector |
| `PARAM_TRIANGLE`, `PARAM_QUADRILATERAL` | C78, C79 | id, then 3 or 4 points |
| `PARAM_BIG_NUMBERS` | C38 to C40, C55, F261 to F263, F267 | only numbers, no id; the first of the level is index 0 |

Sprites, windows texts and their boxes are measured in thousandths of the screen. The two sounds of a movement are the
one on the way and the one at the end; an object is named by its script id.

**Moving an object**

- The directions of the script are not those of Tomb Editor. `DIR_NORTH` is -X (west in the editor), `DIR_EAST` is +Z
  (north), `DIR_SOUTH` is +X (east), `DIR_WEST` is -Z (south). The walls of `ENV_DISTANCE_NORTH_WALL` and its
  neighbors use the same names.
- Distance is in units (1024 = one sector, 256 = one click), speed in units per frame. Choose a distance that the
  speed divides: the rest is lost. Speed 0 moves nothing.
- `FMOV_INFINITE_LOOP` goes to and fro. A47 ends the movement of a moveable, F177 that of a static. A second start in
  the same direction is ignored while the first runs.
- The falling and jumping flags (`FMOV_..._GRAVITY`) do nothing with the four plain directions at constant speed. They
  count with `DIR_FORWARD`, the other relative directions, and with a speed flag such as `FMOV_CAR_SPEED`.
- `FMOV_HEAVY_ALL` sets off the heavy triggers on the way. Use it for a moveable that has to start something at its
  goal, with a heavy trigger on the last sector. `FMOV_HEAVY_AT_END` works for statics but not for moveables.
- In `PARAM_ROTATE_ITEM` a full turn is `$10000`, so `$4000` is 90 degrees. Statics turn only horizontally. Give a
  speed other than 0 for each direction that is used.

**Texts**: a text of `PARAM_WTEXT` shows during a flyby, a fixed camera, an image, the inventory or the binoculars
only with the `WTF_OVER_` flag of it. `PARAM_PRINT_TEXT` needs both x and y, or neither.

## Customize

`Customize= CUST_ kind, ...` in `[Level]` changes a rule of the engine. The fields are in the reference of the script
editor.

| Wish | Kind |
|---|---|
| Camera behind Lara nearer, farther or higher | `CUST_CAMERA` |
| Place, size and color of a bar, bars of your own | `CUST_BAR` |
| Damage, shots and effect of ammunition | `CUST_AMMO` |
| Rate, range and flash of a weapon | `CUST_WEAPON` |
| Counter of the ammunition on the screen | `CUST_SHOW_AMMO_COUNTER` |
| Color and duration of flares | `CUST_FLARE` |
| Speed, rhythm, color and effect of darts | `CUST_DARTS` |
| Dead enemies stay | `CUST_KEEP_DEAD_ENEMIES` |
| An enemy that cannot die gets an animation for its death | `CUST_ADD_DEATH_ANIMATION` |
| More statics that break when shot | `CUST_SHATTER_RANGE`, `CUST_SHATTER_SPECIFIC` |
| Damage of statics that hurt | `CUST_SET_STATIC_DAMAGE` |
| An item stays after its use | `CUST_SET_INV_ITEM` |
| Text during flybys | `CUST_TEXT_ON_FLY_SCREEN` |
| Skip or pause a flyby by key | `CUST_ESCAPE_FLY_CAMERA`, `CUST_PAUSE_FLY_CAMERA` |
| Lara keeps her health into the next level | `CUST_KEEP_LARA_HP` |
| Other sound for a fixed event | `CUST_SFX` |
| Speed of the actions that move objects | `CUST_SPEED_MOVING` |

The first `CUST_SET_INV_ITEM` of a level replaces the whole list from `[Title]`. `CUST_SET_JEEP_KEY_SLOT` belongs into
`[Level]`: in `[Title]` the engine reads its number as the number of secrets.

## Animation, surroundings and positions

`Animation= animation, KEY1_, KEY2_, FAN_, ENV_, distance, extra, state or animation, ...` starts an animation of Lara
when the keys are held, the surroundings fit and she is in one of the states of the list.

- A positive number of the list is a state, a negative one an animation. When both kinds stand there, one of each must
  fit. Without a list every state fits. State 2 is standing still.
- All keys that are named must be held; `KEY1_RELEASED` asks that they are not. `IGNORE` for both means no key.
- The lines are asked in the order of the script, and the first that fits ends the asking: put the special one before
  the general one.
- With `FAN_PERFORM_TRIGGER_GROUP` the first number is a `TriggerGroup`, which runs once per key press. This is the
  way to give a key a function. It needs a key: without one it does not run a second time.
- `FAN_RANDOM` picks one of several animations; extra is how many follow the first. `FAN_SET_FREE_HANDS` empties her
  hands. `FAN_ALIGN_TO_ENV_POS` moves her to the exact place before the animation begins.
- `AnimationSlot= slot, action, ...` has the same fields after the two and does it for other objects.

Surroundings that carry most setups:

| `ENV_` | Asks |
|---|---|
| `ENV_FREE_HANDS`, `ENV_ONLAND`, `ENV_UNDERWATER`, `ENV_FLOATING` | what Lara does; wading is not "on land" |
| `ENV_NO_BLOCK_IN_FRONT`, `ENV_DISTANCE_CEILING`, `ENV_DISTANCE_FLOOR` | room for a move, distance in units |
| `ENV_ITEM_EXTRA_IN_FRONT` (`_OVER`, `_UNDER`, `_AT_LEFT`, `_AT_RIGHT`) | an object of the slot in extra is there |
| `ENV_ITEM_TEST_POSITION` | Lara stands as the `TestPosition` with the id in distance says |
| `ENV_CONDITION_TRIGGER_GROUP` | the group with the id in distance answers true |
| `ENV_HOLD_EXTRA_ITEM_IN_HANDS` | she holds the `HOLD_` thing in extra |
| `ENV_ROOM_IS` | the room with the number, or a kind of room, in distance |
| `ENV_FRAME_RANGE` | the animation is between two frames: first + 256 x last in distance |

- `ENV_NON_TRUE` added turns a question round.
- For several questions write `MultEnvCondition= id, ENV_, distance, extra, ENV_, distance, extra, ...` and put
  `ENV_MULT_CONDITION` (all) or `ENV_MULT_OR_CONDITION` (one is enough) with the id in distance.
- The `ENV_ITEM_...` questions see only objects in the room of Lara and leave the found moveable behind for the group.
- `TestPosition= id, TPOS_, slot, x from, to, y from, to, z from, to` and then the ranges of the three angles,
  measured from the object. Start with wide ranges and make them narrow when the move works.

## Other commands that setups lean on

- `ItemGroup= id, object, object, ...`: one trigger for many objects, with F137 to F147.
- `AddEffect= id, ADD_, FADD_, JOINT_, x, y, z, emit time, pause time, extra, ...`: fire, smoke, blood, mist or light
  on a mesh of an object. A48 adds it, A49 takes it away. A second A48 for the same object and id does nothing.
- `Enemy= slot, health, NEF_, TEF_, extra, damage, ...`: counts for all objects of the slot. The damage values replace
  the different values that the enemy has, in the order of the engine; `IGNORE` leaves one. `NEF_EXPLODE` lets it
  burst at its death, `NEF_NON_TARGET` keeps Lara from aiming, `NEF_EASY_HEAVY_ENABLING` lets it set off heavy
  triggers.
- `ColorRGB= id, red, green, blue`: each 0 to 255, for every command that asks for a color by its id. A missing id is
  written to the log.
- `Diary`, `Image`, `WindowsFont`, `Elevator`, `KeyPad` and `Detector` each stand on their own. `Diary` needs both
  font ids.

**Names of items**: these lines of the game itself give an item its name and place in the inventory. The text must
also stand in the language file.

    Puzzle=      number, name, height, size, three angles, flags          number 1 to 12
    PuzzleCombo= number, half, name, height, size, three angles, flags    1 to 8, half 1 or 2

`Key` goes to 12, `Pickup` to 4, `Examine` to 3, `KeyCombo` to 8 and `PickupCombo` to 4, with the same fields. The two
halves join in the inventory without a trigger. For other pairs write `CombineItems= first, second, result`.

## Worked setups: doors, items and counting

The numbers 57, 60 and so on are script ids of objects, 175 is the slot of the first puzzle item. Read the values for
your own level from `triggers.options`.

**A door that needs three things in any order.** On each of the three sectors: F234 with timer 64 (Local Byte Alfa1)
and extra 0, 1 and 2. Each sector sets a bit of its own, so using one twice does no harm.

    TriggerGroup= 1, $8000, 64, $002C,  $8000, 64, $012C,  $8000, 64, $022C
    TriggerGroup= 2, $5000, 57, $002B
    GlobalTrigger= 1, FGT_SINGLE_SHOT, GT_CONDITION_GROUP, IGNORE, 1, 2, IGNORE

C44 asks a bit, A43 opens door 57. Test: every order, one thing twice, and a savegame between two of them.

**A door with a reason.** Without the item the first text shows, with the item but a living enemy 60 the second,
otherwise the door opens.

    TriggerGroup= 3, $8000+TGROUP_NOT, 175, $0002,  $2000, 64, $0400, >
                     $9000+TGROUP_ELSE, 60, $020E,  $2000, 64, $0401, >
                     $5000+TGROUP_ELSE, 57, $002B

A `>` at the end of a line goes on with the command in the next line. Start it with F371. Test: all three cases.

**An item used at a place starts a scene.** Object 58 marks the place.

    TriggerGroup= 4, $9000, 58, $0436
    TriggerGroup= 5, $2000, 47, 0,  $2000, 127, 1
    GlobalTrigger= 2, IGNORE, GT_USED_INVENTORY_ITEM, 175, 4, 5, IGNORE

C54 asks whether Lara is within 4 clicks of object 58, F47 takes the item, F127 starts `Organizer` 1. Test: use the
item at the place, far from it, and use another item at the place.

**Things to collect by touch.** Every object of a slot (here 412, one with a collision) disappears when Lara touches
it, and the tenth opens the door.

    TriggerGroup= 6, $5000+TGROUP_USE_FOUND_ITEM_INDEX, 0, $010E,  $2000, 231, $0140
    GlobalTrigger= 3, IGNORE, GT_COLLIDE_SLOT, 412, IGNORE, 6, IGNORE
    TriggerGroup= 7, $8000, 64, $0A29
    GlobalTrigger= 4, FGT_SINGLE_SHOT, GT_CONDITION_GROUP, IGNORE, 7, 2, IGNORE

A14 with extra 1 removes the object that was found, F231 adds 1, C41 asks for at least 10. Use another variable than
the setup above when both are in one level. Test: two of the objects close together.

## Worked setups: scenes, clocks and choices

**An enemy whose death opens something.**

    GlobalTrigger= 5, FGT_SINGLE_SHOT, GT_ENEMY_KILLED, 60, IGNORE, 2, IGNORE

Test: kill it, save, load; the door stays open.

**A timed run with a clock on the screen.** Group 10 starts on a sector with F371, group 11 at the goal, group 12 runs
when the time is over.

    TriggerGroup= 10, $2000, 266, $3C00,  $2000, 264, $0100,  $2000, 269, $0200,  $5000, 57, $002B
    TriggerGroup= 11, $2000, 265, 0,  $2000, 270, 0
    TriggerGroup= 12, $5000, 57, $002C,  $2000, 270, 0
    GlobalTrigger= 6, IGNORE, GT_TRNG_L_TIMER_EQUALS, 0, IGNORE, 12, IGNORE

F266 sets 60 seconds, F264 with extra 1 counts down, F269 shows the clock at the top in the middle; A44 closes the
door again. The event comes once at 0, so the run can be tried again. Test: too late, in time, and a second try.

**A text sequence with voices.** Each group plays one track (F129) and shows one text (F64).

    TriggerGroup= 20, $2000, 129, 40,  $2000, 64, $0402
    TriggerGroup= 21, $2000, 129, 41,  $2000, 64, $0503
    TriggerGroup= 22, $5000, 57, $002B
    Organizer= 1, IGNORE, IGNORE, 1, 20, 4, 21, 6, 22

F127 starts it. The second text comes 4 seconds after the first, the door 6 seconds after that. Test: open the
inventory in the middle. The organizer waits there; whether a track goes on is not proven here, try it in the game.

**A keypad that picks one of several things.** A switch that is set up as a keypad (`placeables.describe` for
`SWITCH_TYPE1`) gets the OCB 26384 (16384 + 10000). With a code above 9999 the keypad takes any single digit. The
switch trigger of its sector performs F289 with timer 1.

    Switch= 1, IGNORE, SWT_BASE_ZERO, 30, 31, 32

Digit 0 runs group 30, 1 runs 31, 2 runs 32, the others nothing. Test: each digit, a digit without a group, and
leaving the keypad.

**One of several results at random.** The same with `Switch= 2, IGNORE, SWT_RANDOM_MODE, 40, 41, 42` and F289 with
timer 2, once per visit.

## Worked setups: movement and moves of Lara

**A platform that goes up and down.** Object 70 moves 2 sectors, 16 units in each frame, for ever.

    Parameters= PARAM_MOVE_ITEM, 1, FMOV_INFINITE_LOOP, 70, DIR_UP, 2048, 16, IGNORE, IGNORE, IGNORE
    TriggerGroup= 50, $2000, 167, 1
    TriggerGroup= 51, $5000, 70, $002F

Group 50 starts it, group 51 stops it with A47. The first part of the guide says which objects give Lara a floor and
why their sector needs a trigger. Test: ride it both ways, jump on while it moves.

**A new move at an object.** Animation 500 stands in the wad for Lara. It plays when she stands still in front of an
object of slot 412 and Action is pressed, and a group runs with the same key.

    Animation= 500, KEY1_ACTION, IGNORE, FAN_SET_FREE_HANDS, ENV_ITEM_EXTRA_IN_FRONT, IGNORE, 412, 2

Give the animation in WadTool a next animation that leads back to standing. When something has to happen in the
middle, let an animation command of that animation start it. If her place has to be exact, use
`ENV_ITEM_TEST_POSITION` with `FAN_ALIGN_TO_ENV_POS`. Test: from all sides, with a weapon drawn, and Action in front
of other things.

**A key with a function.** `Animation= 60, KEY1_ROLL+KEY1_WALK, IGNORE, FAN_PERFORM_TRIGGER_GROUP, IGNORE, IGNORE,
IGNORE, 2` runs group 60 once each time both keys are pressed while she stands still.

## What goes wrong most often

| What is seen | Look at |
|---|---|
| Nothing happens at all | an id that does not exist (log); no script id on the object |
| The wrong thing happens in a group | an object number that is not its script id; timer and extra exchanged |
| An effect hits the wrong object | the found flag is missing on this action, or stands on a flip effect |
| It worked once and never again | `TGROUP_SINGLE_SHOT` was used up by a false condition; `oneShot` on the sector |
| It runs in every frame | F118 with extra 0; a `GlobalTrigger` without a single shot flag |
| Both parts of an ELSE seem to run | an effect above the condition; or the group ran again after a change |
| A condition group is always true | it holds an ELSE or only effects, or its single shot is used up |
| An object goes the wrong way | the names of `DIR_` (see Parameters) |
| A sector does not start a high group | F118 ends at 255: use F371 to F373 |
| A `GlobalTrigger` runs a group that nobody named | `IGNORE` as the group for true |
| A new move never starts | a line above it fits first; the state is not in the list; the keys are not held together |

How to look for it:

1. Run `script.check` and correct what it finds. It knows the names and the fields, not the meaning.
2. Turn on the diagnostic in `[Options]`: `Diagnostic= ENABLED` and `DiagnosticType=
   DGX_ERRORS+DGX_LOG_SCRIPT_COMMANDS, IGNORE`. The game then writes each group with its triggers and their answers to
   its log; F9 turns this off and on. Messages such as a group that does not exist name the caller. Take both lines
   out before the level is given away.
3. Mark the triggers that are asked in every frame with `FGT_HIDE_IN_DEBUG`, or limit the log to one group with
   `TGROUP_COMMAND, TCMD_LOG, 1` at its start and `..., 0` at its end.
4. Put an F64 text in front of the effect in question: if the text shows, the start works and the fault lies behind
   it.
5. Take conditions out one at a time until it runs. The last one taken out is the one to look at.
6. Save and load in the middle of the setup, and enter the level a second time if it belongs to a hub.
