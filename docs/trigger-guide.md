# Triggers, volumes and currents

How to make something happen in a level: which trigger goes off when, what several triggers on one sector do
together, and the usual setups for doors, holes, pickups, enemies, cameras and currents. It covers all engines. An
engine is named where a line counts only for it; `TRX` stands for TR1X, TR2X and TR3X, and `TRNG` for the Community
Edition too.

- Names such as `triggers.add` are commands of Tomb Editor. "(guide: water)" is that section of `rules.guide`,
  "(engine: objects)" that section of `rules.engine-guide`.
- **Ask `triggers.options` once before the first trigger**, without a target type. It answers the trigger types of
  the level and what every target type takes. Ask again with a `type`, a `targetType` and `choices` for the names
  behind the numbers, such as the flip effects.
- The facts were read in the source of the engines: `Game/control/trigger.cpp` (TombEngine),
  `game/rooms/floor_data.c` and `game/rooms/triggers` (TRX), `game/control.cpp` (TR3, TR4, TR5). Another file is
  named beside its fact.

## How a trigger works

A trigger lies on one or more sectors and has three parts:

| Part | Says | In `triggers.add` |
|---|---|---|
| Type | when it goes off: Lara is there, a switch is used, an item is taken | `type` |
| Target | what it acts on: a door, a camera, a flip map, a sound track | `targetType`, `target` |
| Settings | for how long, how often, and whether it is only a part of a condition | `timer`, `oneShot`, `codeBits` |

- **The place counts, not the look.** A trigger is not tied to the object that stands on it. It is asked for the
  sector that Lara is in, and only while she is in it. This is also so for a switch, a hole or an item that she used.
  Only the `heavy` types are asked for an object instead.
- **A plain `trigger` reaches from the floor to the ceiling**, also over rooms that lie above each other. It stands
  in the lowest room, on the solid floor under Lara, also when she swims or jumps above it.
- **It is asked in every frame**, 30 times a second, as long as she stays. A door gets the same order again and
  again, which changes nothing. A timer starts again in each of these frames, so it runs only from the moment she
  leaves.
- A sector that is a wall from floor to ceiling holds no trigger. `triggers.add` names such sectors.
- `level.check` with `triggers` finds values that are lost, and with `sleeping` objects that nothing sets off.

## Several triggers on one sector

Most setups are more than one trigger on the same sectors: one for the door, one for the camera, one for what the
camera looks at. The level compiler joins them into a single trigger with one condition and a list of targets.

- **One trigger leads the sector.** The oldest `switch`, `key`, `pickup`, `heavy`, `heavySwitch`, `heavyAntitrigger`
  or `conditionNg` trigger leads. Without one of these, the oldest trigger does.
- **The leader decides when the sector goes off.** All the others then act in the same moment, whatever type they
  have themselves. A camera on the sector of a switch waits for the switch.
- **For a `switch`, `key` or `pickup`, the first target is what is waited for**: the switch, the hole or the item.
  What it acts on follows in triggers of their own.
- **Triggers that go off at different times need different sectors**: opening and closing a door, a `heavy` trigger
  and one for Lara, an antitrigger and a trigger.

| Value | Counts for |
|---|---|
| `timer` and `oneShot` of a camera, `oneShot` of a flyby | that trigger alone |
| `timer` of an event (it chooses the event), and of an effect of TRNG | that trigger alone |
| type, `codeBits`, `timer` and `oneShot` of everything else | the whole sector: the values of the leader |

Any number of objects can be on one sector. Of several flip maps one changes in a frame, and of several flip effects
only the last one runs; TRNG runs them all.

### Common sets

The triggers of a line stand on the same sectors, unless it says something else. Give all of them the same type.

| Wish | Triggers on the sector |
|---|---|
| A door opens as Lara comes | `trigger` with the door |
| Several things at once | one trigger for each object |
| A lever opens a door, a camera shows it | `switch` with the lever, the door, `camera` with a timer, `target` |
| A key opens a door, a camera shows it | the same with `key` and the hole |
| A fixed view of an area | `camera` with timer 0 on all sectors of the area |
| A room changes and is shown | `flipMap`, `camera` with a timer, `target` with an object at the changed place |
| An enemy comes with music | `trigger` with the enemy, then `playAudio`, both with `oneShot` |
| A door needs two levers | a set at each lever, each with a part of the `codeBits` |
| A door shuts behind her | `trigger` before the door, `antitrigger` with the same door on sectors behind it |

### Cameras in a set

- **`camera` alone** shows Lara from the place of the camera and follows her with the view. **With `target`** on the
  same sectors it looks at that object instead. Any moveable can be the object.
- **The view ends as soon as Lara leaves the sectors that name the camera**, or earlier when the timer is up. The
  rest of the timer is lost. When she comes back, the view starts again with the full time, unless the camera has
  `oneShot`.
- **One camera over a large area** is one trigger over all its sectors. Several triggers that lie next to each other
  and name the same camera work like one, and the time runs on.
- **At a switch, a hole or an item** Lara stands still, so a timer of 2 to 4 seconds shows the change and gives the
  view back. With timer 0 the view stays until she steps off the sector.
- **On a `heavy` trigger** the view runs its full time wherever Lara is. Give it a timer: with 0 it stays until
  another camera takes over.
- A drawn weapon that aims at an enemy, or the look key, breaks the view. `cameras.edit` with `mode` `locked`
  prevents that in TR4, TR5, TRNG, TRX and TombEngine. A `combat` trigger starts no fixed camera.
- **`target` without a camera** makes Lara turn her head to the object, once, when it is in front of her.
- **A flyby** needs no `target`. It runs to its end by itself. Give it `oneShot`, or it starts again whenever she
  comes back.

## The common types

| Type | Goes off when | Use it for |
|---|---|---|
| `trigger` | Lara is in the sector, at any height | doors, traps, enemies, cameras: the usual choice |
| `pad` | her feet are on the floor of the sector | pressure plates, floors that must be stepped on |
| `switch` | the switch of the first target was used | levers, buttons, underwater levers; an enemy that has died |
| `key` | the hole of the first target was filled | key holes and puzzle holes |
| `pickup` | the item of the first target was taken | traps and doors at an item |
| `heavy` | an object does it, not Lara | a block at its goal, a ball, an enemy at its goal |
| `antitrigger` | Lara is in the sector | switches its objects off: a door shuts, a trap stops |
| `antipad` | her feet are on the floor | as `antitrigger`, but only for steps |
| `dummy` | never | gives a bridge its floor where the engine needs that |
| `combat` | she is in the sector with a weapon in her hands | an enemy or a door that waits for her to draw |

- **`pad` and `antipad` on a bridge or trapdoor:** in TombEngine they do not feel Lara there. In TR3, TR4, TR5, TRNG
  and TRX they do.
- **What sets off `heavy`:** a pushable block at the end of a push, a rolling ball on its way, an enemy at the goal
  of its AI object, a flyby camera that is set to do so, a static mesh that is smashed, and some vehicles.
- **An antitrigger flips no room back**, and in TR1 it does not exist: the game takes it as a `trigger`. Use
  `antipad` there. In TR1X and TR2X it takes away only its own code bits, in the later engines all five.

The types for moves of Lara and for special conditions are in "Rare types" at the end.

## What a trigger acts on

| Target type | Does | Good to know |
|---|---|---|
| `object` | opens a door, starts a trap, wakes an enemy, lights a fire | the timer is how long it stays on |
| `camera` | shows the view of a fixed camera | see "Cameras in a set" |
| `target` | the object that the camera looks at | needs no timer |
| `flyByCamera` | starts a flyby | not in TR1, TR2, TR3; name any camera of the sequence |
| `flipMap` | changes the rooms of a flip group | groups 0 to 9 in TR1 to TR4 and TRX |
| `flipOn`, `flipOff` | changes them in one direction only | only after `flipMap` triggers have set all its bits |
| `playAudio` | plays a sound track | give it `oneShot`; TR4 and TombEngine play music once anyway |
| `secret` | counts a secret and plays its tune | each number once; not in TR5 |
| `finishLevel` | ends the level | see "End of the level" |
| `sink` | pulls Lara through water | see "Currents: sinks" |
| `flipEffect` | runs a small effect by its number | each engine has its own numbers; look for an object first |
| `volumeEvent`, `globalEvent` | runs an event of a set | only TombEngine; the timer chooses the event |
| `actionNg`, `parameterNg`, `fmvNg`, `timerfieldNg` | effects of TRNG | only TRNG; see its engine guide |

## Timer, code bits, one shot and OCB

- **`timer`** on an object is the number of seconds that it stays on, 0 for always. At a `switch` it runs from the
  pull, and the switch goes back when it ends. On a plain `trigger` it runs from the moment Lara leaves the sectors.
- **A timer of 1 is one frame**, not a second. Take 2 or more.
- **A negative timer** is a delay: the object starts after that many seconds. All engines but TR1 and TR2 have it.
  There the longest timer is 127, and the longest delay 128 seconds.
- **`codeBits`** are five parts of one condition, as a number from 0 to 31. An object starts when all five are set.
  All five (31) is the usual value. For two conditions give one trigger 7 and the other 24.
- A `switch` turns its bits round: the second pull takes them away again and shuts the door. Other types only add
  bits.
- **`oneShot`** on an object means that it stays as it is after this trigger, whatever comes later. On a camera, a
  flyby and a track it means "once in the level".
- **All `codeBits` set on the object itself** (`objects.edit`) turn it round: it is on from the start, and a trigger
  switches it off.
- **The OCB belongs to the object, not to the trigger.** One value matters here: in TR4, TR5, TRNG and TombEngine a
  `pickup` trigger sees only an item with 64 in its OCB. Add 64 to the value that the item has, and never use 128
  with it.

## Recipes

Every recipe says what is placed, on which sectors the triggers stand and what they name, in this order.

### Key hole and puzzle hole

- Place the hole on the wall, and a key or puzzle item with the same number somewhere before it.
- **Triggers:** on the sector in front of the hole, where Lara stands: `key` with the hole, then `key` with the door.
- A hole without a trigger of its own does nothing: the engine reads what to do from the sector of the hole
  (`Objects/Generic/puzzles_keys.cpp` in TombEngine). `build.door` with the opener `key` makes all of it.

### Switch on a wall

- **Triggers:** on the sector in front of the switch: `switch` with the switch, then `switch` with the door.
- `build.door` with the opener `switch` makes all of it. `oneShot` lets the switch work once.

### Underwater switch

- **Triggers:** as for a switch on a wall, on the sector where Lara swims while she pulls it. When the water is made
  of several rooms above each other, the triggers stand in the lowest one.

### Door on a timer

- **Triggers:** as for a switch on a wall, with a `timer` on the `switch` trigger that names the switch. The door
  shuts when the time is up, and the lever goes back.
- Measure the way with `space.route` and leave a player a few seconds more. In TombEngine not every kind of switch
  goes back by itself. (engine: objects)

### Door with two conditions

- **Triggers:** each switch has its own set on its own sector, and both sets name the door. The set of the first
  switch has `codeBits` 7, the set of the second 24.
- The conditions can be of different kinds, such as a switch and a `heavy` trigger for a block.
- In TR3 to TR5, TRNG, TR3X and TombEngine an antitrigger on the door takes all bits away, and Lara starts again.

### Item that sets something off

- Add 64 to the OCB of the item in TR4, TR5, TRNG and TombEngine.
- **Triggers:** on the sector of the item and on the ones beside it where Lara may stand: `pickup` with the item,
  then `pickup` with the trap or the door. The trigger goes off once, as soon as she is on one of these sectors.

### Item on a pedestal

- Place the item at the height of the top. TombEngine needs an OCB of 3 or 4 for it, with 64 added when a trigger
  must see it: 67 or 68. (guide: floors-that-open-and-items-on-furniture)
- **Triggers:** as for an item on the floor, on the sectors around the pedestal.

### Enemy that wakes

- **Triggers:** `trigger` with the enemy on sectors that Lara must cross, a moment before she sees it.
- One trigger over the whole width of a passage is surer than a single sector.

### Something happens when an enemy has died

- **Triggers:** `switch` with the enemy, then `switch` with the door, on all sectors where Lara may be or pass
  afterwards. Give it no timer. It goes off once, when she is on one of them.
- It works in TR4, TRNG, TRX and TombEngine. TombEngine and TRX can also do it in the level script.

### Pushed block

- **Triggers:** `heavy` with the door on the sector where the block belongs. It goes off at the end of the push.
- The door stays open when the block is moved on. Mark the goal in the floor, so that a player sees it.

### Rolling ball

- **Triggers:** `trigger` with the ball on the sectors where Lara starts it. Where the ball shall open or break
  something, `heavy` with that object on its way.

### Enemy with a task

- Place an AI object where the enemy stands, in the same room: with `AI_GUARD` it stands and watches, with
  `AI_PATROL1` it walks to an `AI_PATROL2` and back, with `AI_AMBUSH` it runs to a second `AI_AMBUSH`. A guard or a
  patrol gives up its task when it notices Lara. The AI object at the enemy and the goal have the same OCB, in TR3X
  the same rotation. The goal must be on ground that the enemy can reach (`pathfinding.reach`). TR4, TR5, TRNG, TR3X
  and TombEngine have AI objects, and not every kind of enemy obeys them. (engine: objects)
- **Triggers:** one that wakes the enemy. A `heavy` trigger on the goal of a patrol or an ambush goes off on its
  arrival.

### Trapdoor

- **Triggers:** `trigger` with the trapdoor where it shall open: on the trapdoor itself for a trap, or in the set of
  a switch for a way. A `timer` closes it again. Which trapdoors carry Lara in the air, and where they need a trigger
  to carry her, is in the toolbox under "Something to stand on".

### Room that changes, with a view of it

- **Triggers:** `flipMap` with the group, `camera` with a timer of 2 to 4 seconds, and `target` with an object at the
  changed place, all on the sector of the switch or the item, or where Lara walks.
- A switch that is pulled again flips the room back. `oneShot` prevents it. (guide: rooms-that-change-flip-maps)

### End of the level

- **Triggers:** `finishLevel` over the whole width of the last passage, so that nobody walks past it.
- TR3 and TR5 always go on with the next level. In TR4, TRNG, TRX and TombEngine the number names the level; 0 is the
  next one in TRX and TombEngine. The `timer` is the number of the start position in the new level (TR4, TRNG,
  TombEngine).

## Volumes

Only TombEngine has volumes. A volume is a box or a sphere anywhere in a room. It runs an event of its event set when
something comes in, stays inside or goes out.

- **Take a trigger** for what a classic trigger does with whole sectors: doors, switches, holes, items, enemies.
- **Take a volume** for a part of a sector or of its height, for a turned or round area, when coming in and going out
  do different things, and for a function of the level script.
- **Make it in two steps:** `eventSets.add` with the function that each event calls, then `volumes.add` with the
  shape, the size and the event set. Without an event set, or with an event that names no function, nothing happens.

| Setting | Meaning |
|---|---|
| `onVolumeEnter` | once, when something comes in |
| `onVolumeInside` | in every frame while it stays inside |
| `onVolumeLeave` | once, a moment after it has left |
| `activators` | who counts: Lara (also in a vehicle), enemies, other moveables, static meshes, flybys |
| `callCounter` | how often an event can run; 0 is without limit |
| `detectInAdjacentRooms` | needed when the volume reaches through a portal into the next room |

- A volume has no collision: Lara goes through it.
- It belongs to its room. In a room with a flip map it works only in the version that is active.
- A trigger can run an event too, with the target type `volumeEvent`. More, with an example:
  (engine: ways-to-make-something-happen)

## Currents: sinks

A sink is a point that pulls Lara while she swims. It needs a trigger with the target type `sink` on each sector
where the pull is felt.

- **The pull acts only as long as she is on these sectors.** Use a plain `trigger`. A `switch`, `key` or `pickup`
  trigger pulls for one frame only, and `timer`, `oneShot` and `codeBits` do nothing.
- **To switch a current on or off**, make a flip room with the trigger in one version only.
- She is pulled under water and on the surface, not while she walks or wades. A kayak and a UPV are pulled too.
- **She is also pulled to the height of the sink.** Place it where she shall swim: near the surface for a river,
  lower to draw her down. Under water she cannot stay more than 3 clicks above or below it.
- **TombEngine, TR3, TR4, TR5, TRNG and TR3X pull in a straight line**, also when a wall is in the way. Give each
  stretch of a bent channel its own sink. **TR1, TR2, TR1X and TR2X pull along the water**, round corners as well.

`sinks.edit` sets the strength from 1 to 32. With 1 there is no pull to the side. From these strengths on Lara cannot
swim against the current:

| Engine | Under water | On the surface |
|---|---|---|
| TombEngine | 14 | 6 |
| TR3, TR4, TR5, TRNG, TR3X | 14 | 5 |
| TR1, TR2, TR1X, TR2X | 10 | 4 |

The values are for the usual swimming speed (`Game/Lara/lara_collide.cpp` in TombEngine, `game/laraswim.cpp` in TR4,
`game/lara/control.c` in TRX).

- **A current along a channel:** cover a stretch with the trigger and place the sink 1 to 6 sectors beyond its end,
  in the same water. For a long channel let the next stretch name the next sink, so that she never reaches one: at
  the sink itself she hangs in place. Strength 5 to 9 is felt under water, and she can still turn back.
- **A way of no return:** the same with 15 to 25. Think of her air, and let the ride end in a place where she can
  breathe. (guide: water)
- **Keep her away from a place:** triggers on the sectors in front of it, and a sink of at least the strength in the
  table on the side she comes from.
- In the sample levels of TR4 half of the sinks have a strength of 13 or more, and one sink often serves several
  triggers.

## When nothing happens

| What you see | Look at |
|---|---|
| The hole takes the key, the door stays shut | the `key` triggers stand on another sector, or do not name the hole first |
| The switch moves, the door does not | the same for `switch`; or the door gets only a part of the `codeBits` |
| Taking the item sets nothing off | 64 is missing in its OCB, or Lara stood on a sector without the trigger |
| The door opens too early | a plain `trigger` with the door on a sector that she crosses before |
| The trigger never goes off, or together with others | another trigger leads the sector |
| The object is on for a blink | the timer is 1 |
| The camera ends at once | she leaves the sectors of the camera |
| Lara falls through a bridge | no trigger names it (TR3, TR4, TR5, TRNG) |
| The trap never starts | a trigger must reach it; look with `level.check`, `sleeping` |
| It works only before or only after the flip | the trigger stands in one version of the room |

## Plugin triggers

Only TRNG has them, the Community Edition included. A plugin is an extension that a level builder adds to the game.
It brings flip effects, actions and conditions of its own.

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

## Rare types

Types for a move of Lara, for a special condition or for one game. `triggers.options` lists those of the level.

| Type | Goes off when | Engines |
|---|---|---|
| `heavyAntitrigger` | an object does it, as with `heavy`; it switches off | TR4, TR5, TRNG, TRX, TombEngine |
| `heavySwitch` | an object with the same `codeBits` does it; acts like a `switch` | TR4, TR5, TRNG, TRX, TombEngine |
| `monkey` | Lara swings along the ceiling | TR4, TR5, TRX, TombEngine |
| `crawl` | she crouches or crawls | TR5, TRX, TombEngine |
| `climb` | she climbs a wall or hangs from an edge | TR5, TRX, TombEngine |
| `tightRope` | she is on a tightrope | TR5, TombEngine |
| `skeleton` | as `trigger`; made for a scene of the game | TR5 |
| `conditionNg` | its condition is true; the other triggers of the sector then act | TRNG |

**The trigger triggerer** keeps the triggers of a sector asleep until something wakes them: set the flag
`triggerTriggerer` on the sector (`sectors.set-flag`), place the object `TRIGGER_TRIGGERER` on it, and let another
trigger switch that object on. TR4, TR5, TRNG and TombEngine have the object.
