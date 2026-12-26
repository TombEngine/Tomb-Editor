# Triggers and currents

How to make something happen in a level: which trigger goes off when, what several triggers on one sector do together,
and the usual setups for doors, holes, pickups, enemies, cameras and currents. The text holds what counts for the
engine of this level.

- **Ask `triggers.options` once before the first trigger**, without a target type. It answers the trigger types of the
  level and what every target type takes. Ask again with a `type`, a `targetType` and `choices` for the names behind
  the numbers, such as the flip effects.
- [TombEngine] **For an area that is not a whole sector from floor to ceiling, or for a function of the level
  script,** take a volume with an event set instead of a trigger. (engine: ways-to-make-something-happen)
- [TRNG] **Effects, actions and conditions of TRNG** go into triggers too (engine: the-four-building-blocks), and so
  do those of a plugin (engine: plugin-triggers). What the script does without a trigger is told in
  `rules.engine-guide`, in depth with `scripting` true.
- Names such as `triggers.add` are commands of Tomb Editor. "(guide: water)" is that section of `rules.guide`.
- [TRNG, TRX, TombEngine] "(engine: objects)" is that section of `rules.engine-guide`.
- [TombEngine] The facts were read in the source of the engine, in `Game/control/trigger.cpp`. Another file is named
  beside its fact.
- [TRX] The facts were read in the source of the engine, in `game/rooms/triggers`. Another file is named beside its
  fact.
- [TR3, TR4, TR5, TRNG] The facts were read in the source of the game, in `game/control.cpp`. Another file is named
  beside its fact.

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
- **A plain `trigger` reaches from the floor to the ceiling**, also over rooms that lie above each other. It stands in
  the lowest room, on the solid floor under Lara, also when she swims or jumps above it.
- **It is asked in every frame**, 30 times a second, as long as she stays. A door gets the same order again and again,
  which changes nothing. A timer starts again in each of these frames, so it runs only from the moment she leaves.
- **A sector that is a wall** from floor to ceiling holds no trigger. `triggers.add` names such sectors.
- **Check**: `level.check` with `triggers` finds values that are lost, and with `sleeping` objects that nothing sets
  off.

## Several triggers on one sector

Most setups are more than one trigger on the same sectors: one for the door, one for the camera, one for what the
camera looks at. The level compiler joins them into a single trigger with one condition and a list of targets.

- **One trigger leads the sector**: the oldest `switch`, `key`, `pickup` or heavy trigger. Without one of these, the
  oldest trigger leads.
- [TRNG] A `conditionNg` trigger leads too.
- **The leader decides when the sector goes off.** All the others then act in the same moment, whatever type they have
  themselves. A camera on the sector of a switch waits for the switch.
- **For a `switch`, `key` or `pickup`, the first target is what is waited for**: the switch, the hole or the item.
  What it acts on follows in triggers of their own.
- **Triggers that go off at different times need different sectors**: opening and closing a door, a `heavy` trigger
  and one for Lara, an antitrigger and a trigger.

| Value | Counts for |
|---|---|
| `timer` and `oneShot` of a camera | that trigger alone |
| [TR4, TR5, TRNG, TRX, TombEngine] `oneShot` of a flyby | that trigger alone |
| [TombEngine] `timer` of an event (it chooses the event) | that trigger alone |
| [TRNG] `timer` of a flip effect, an action or a condition | that trigger alone |
| type, `codeBits`, `timer` and `oneShot` of everything else | the whole sector: the values of the leader |

- Any number of objects can be on one sector. Of several flip maps one changes in a frame.
- [TR1, TR2, TR3, TR4, TR5, TRX, TombEngine] Of several flip effects only the last one runs.
- [TRNG] All flip effects and actions of a sector run.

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
- **The view ends as soon as Lara leaves the sectors that name the camera**, or earlier when the timer is up. The rest
  of the timer is lost. When she comes back, the view starts again with the full time, unless the camera has
  `oneShot`.
- **One camera over a large area** is one trigger over all its sectors. Several triggers that lie next to each other
  and name the same camera work like one, and the time runs on.
- **At a switch, a hole or an item** Lara stands still, so a timer of 2 to 4 seconds shows the change and gives the
  view back. With timer 0 the view stays until she steps off the sector.
- **On a `heavy` trigger** the view runs its full time wherever Lara is. Give it a timer: with 0 it stays until
  another camera takes over.
- **What breaks the view**: a drawn weapon that aims at an enemy, or the look key. A `combat` trigger starts no fixed
  camera.
- [TR4, TR5, TRNG, TRX, TombEngine] `cameras.edit` with `mode` `locked` keeps the view in both cases.
- **`target` without a camera** makes Lara turn her head to the object, once, when it is in front of her.
- [TR4, TR5, TRNG, TRX, TombEngine] **A flyby** needs no `target`. It runs to its end by itself. Give it `oneShot`, or
  it starts again while she is there.

## The common types

| Type | Goes off when | Use it for |
|---|---|---|
| `trigger` | Lara is in the sector, at any height | doors, traps, enemies, cameras: the usual choice |
| `pad` | her feet are on the floor of the sector | pressure plates, floors that must be stepped on |
| `switch` | the switch of the first target was used | levers, buttons, underwater levers; an enemy that has died |
| `key` | the hole of the first target was filled | key holes and puzzle holes |
| `pickup` | the item of the first target was taken | traps and doors at an item |
| `heavy` | an object does it, not Lara | a block at its goal, a ball, an enemy at its goal |
| [TR2, TR3, TR4, TR5, TRNG, TRX, TombEngine] `antitrigger` | Lara is in the sector | switches its objects off: a door shuts, a trap stops |
| `antipad` | her feet are on the floor | as `antitrigger`, but only for steps |
| [TR3, TR4, TR5, TRNG] `dummy` | never | names a bridge, so that it carries Lara |
| [TR1, TR2] `dummy` | never | names a bridge, so that it carries Lara; not proven here, so try it in the game |
| [TRX, TombEngine] `dummy` | never | nothing; bridges carry Lara without it |
| `combat` | she is in the sector with a weapon in her hands | an enemy or a door that waits for her to draw |

- [TombEngine] **`pad` and `antipad`** do not feel Lara on a bridge or a trapdoor.
- [TR3, TR4, TR5, TRNG, TRX] **`pad` and `antipad`** feel Lara on a bridge or a trapdoor too.
- [TR1, TR2] **What sets off `heavy`:** a pushable block at the end of a push, a rolling ball on its way.
- [TR3] **What sets off `heavy`:** a pushable block at the end of a push, a rolling ball on its way, an enemy at the
  goal of its AI object, and some vehicles.
- [TRX] **What sets off `heavy`:** a pushable block at the end of a push, a rolling ball on its way, an enemy at the
  goal of its AI object, a flyby camera that is set to do so, and some vehicles.
- [TR4, TR5, TRNG, TombEngine] **What sets off `heavy`:** a pushable block at the end of a push, a rolling ball on its
  way, an enemy at the goal of its AI object, a flyby camera that is set to do so, a static mesh that is smashed, and
  some vehicles.
- [TR1] **There is no `antitrigger`:** `antipad` switches off. It flips no room back.
- [TR2] **An antitrigger** flips no room back.
- [TR1X, TR2X] **An antitrigger** takes only its own code bits away from the object, and it flips no room back.
- [TR3, TR4, TR5, TRNG, TR3X, TombEngine] **An antitrigger** takes all five code bits away from the object, and it
  flips no room back.
- [TR4, TR5, TRNG, TRX, TombEngine] The types for moves of Lara and for special conditions are in "Rare types" at the
  end.

## What a trigger acts on

| Target type | Does | Good to know |
|---|---|---|
| `object` | opens a door, starts a trap, wakes an enemy, lights a fire | the timer is how long it stays on |
| `camera` | shows the view of a fixed camera | see "Cameras in a set" |
| `target` | the object that the camera looks at | needs no timer |
| [TR4, TR5, TRNG, TRX, TombEngine] `flyByCamera` | starts a flyby | name any camera of the sequence |
| [TR1, TR2, TR3, TR4, TRX] `flipMap` | changes the rooms of a flip group | groups 0 to 9 |
| [TR5, TRNG, TombEngine] `flipMap` | changes the rooms of a flip group | see "Room that changes, with a view of it" |
| `flipOn`, `flipOff` | changes them in one direction only | only after `flipMap` triggers have set all its bits |
| [TR1, TR2, TR1X, TR2X] `playAudio` | plays a sound track | give it `oneShot` to play it once |
| [TR3, TR4, TR5, TRNG, TR3X, TombEngine] `playAudio` | plays a sound track | once for each trigger; see "Code bits" |
| [TR1, TR2, TR3, TR4, TRNG, TRX, TombEngine] `secret` | counts a secret and plays its tune | each number once |
| `finishLevel` | ends the level | see "End of the level" |
| `sink` | pulls Lara through water | see "Currents: sinks" |
| `flipEffect` | runs a small effect by its number | `triggers.options` names them; look for an object first |
| [TombEngine] `volumeEvent`, `globalEvent` | runs an event of a set | the timer chooses the event |
| [TRNG] `actionNg` | an action on one object | (engine: the-four-building-blocks) |
| [TRNG] `parameterNg` | the subject of a condition | only on a `conditionNg` trigger |
| [TRNG] `fmvNg`, `timerfieldNg` | a film; a time value | ask `triggers.options` |

## Timer, one shot and OCB

- **`timer`** on an object is the number of seconds that it stays on, 0 for always. At a `switch` it runs from the
  pull, and the switch goes back when it ends. On a plain `trigger` it runs from the moment Lara leaves the sectors.
- **A timer of 1 is one frame**, not a second. Take 2 or more.
- [TR3, TR4, TR5, TRNG, TRX, TombEngine] **A negative timer** is a delay: the object starts after that many seconds.
  The longest timer is 127, the longest delay 128 seconds.
- **`oneShot` on a camera** means once in the level.
- [TR1, TR2] **`oneShot` on an object** means that it stays as it is after this trigger, whatever comes later.
- [TR1X, TR2X] **`oneShot` on an object** means that it stays as it is after this trigger, whatever comes later
  (`game/items/trigger.c`).
- [TR3X] **`oneShot` on an object** means that later triggers do not change it, except a `switch` and an `antitrigger`
  or `antipad` (`game/items/trigger.c`). On the triggers of a switch, it works once.
- [TR3, TR4, TR5, TRNG, TombEngine] **`oneShot` on an object** means that later triggers do not change it, except a
  `switch` and an `antitrigger` or `antipad`. On the triggers of a switch, it works once.
- **The OCB** belongs to the object, not to the trigger.
- [TR4, TR5, TRNG] **A `pickup` trigger sees only an item with 64 in its OCB.** Without it the item is gone before the
  trigger can see that Lara took it. Add 64 to the value that the item has, so 3 for a pedestal becomes 67. With 128
  the trigger does not work (`game/pickup.cpp`).
- [TombEngine] **A `pickup` trigger sees only an item with 64 in its OCB.** Without it the item is gone before the
  trigger can see that Lara took it. Add 64 to the value that the item has, so 3 for a pedestal becomes 67. With 128
  the trigger does not work (`PickupTrigger`).

## Code bits

`codeBits` are five switches of one condition, as a number from 0 to 31: the sum of 1, 2, 4, 8 and 16. The usual value
is 31, all five. The object keeps the bits that it has been given, and it waits for the rest.

| Target | What the bits do |
|---|---|
| `object`, `flipMap` | it waits until all five are set, by one trigger or by several |
| `flipOn`, `flipOff` | they set no bits; `flipMap` triggers must have set all five of the group |
| [TR3, TR4, TR5, TRNG, TRX, TombEngine] `playAudio` | they work in a way of their own, see below |
| every other target | nothing: a camera, a flip effect or the end of the level does not wait for them |

- **Two conditions:** one trigger with 7, the other with 24. **Five conditions:** five triggers on the same object,
  with 1, 2, 4, 8 and 16.
- **A `switch` turns its bits round:** the second pull takes them away again and shuts the door. Other types only add
  bits.
- **The bits count for the whole sector.** With a part of them at a lever, the camera there shows the door at once,
  also when it is still waiting for the other lever.
- **All `codeBits` set on the object itself** (`objects.edit`) turn it round: it is on from the start, and a trigger
  switches it off.
- [TR3, TR4, TR5, TRNG, TR3X] **An audio track** remembers the bits that it has been played with, and `oneShot` as a
  sixth. It plays when the trigger brings one that is new, so the same trigger plays it once in the level. To play it
  again at another place, give that trigger another part of the bits. With 0 and no `oneShot` it stays silent. Tracks
  for the background ignore the bits.
- [TombEngine] **An audio track** remembers the bits that it has been played with. It plays when the trigger brings a
  new one, so the same trigger plays it once in the level. To play it again at another place, give that trigger
  another part of the bits. With 0 it plays each time. A looped track ignores the bits (`Sound/sound.cpp`).
- [TR1X] **An audio track** plays when all five bits are set, as an object does, and stops when a trigger leaves it
  with less (`game/music/common.c`).
- [TR2X] **An audio track** does not wait for all bits. With `oneShot` it remembers the bits of the trigger, and no
  trigger that shares one of them plays it again. A `timer` delays it while Lara stays (`game/music/common.c`).

## Recipes

Every recipe says what is placed, on which sectors the triggers stand and what they name, in this order.

### Key hole and puzzle hole

- Place the hole on the wall, and a key or puzzle item with the same number somewhere before it.
- **Triggers:** on the sector in front of the hole, where Lara stands: `key` with the hole, then `key` with the door.
- A hole without a trigger of its own does nothing: what it opens is read from its sector.
- `build.door` with the opener `key` makes all of it.

### Switch on a wall

- **Triggers:** on the sector in front of the switch: `switch` with the switch, then `switch` with the door.
- `oneShot` lets the switch work once.
- `build.door` with the opener `switch` makes all of it.

### Underwater switch

- **Triggers:** as for a switch on a wall, on the sector where Lara swims while she pulls it. When the water is made
  of several rooms above each other, the triggers stand in the lowest one.

### Door on a timer

- **Triggers:** as for a switch on a wall, with a `timer` on the `switch` trigger that names the switch. The door
  shuts when the time is up, and the lever goes back.
- Measure the way with `space.route` and leave a player a few seconds more.
- [TombEngine] Take a `SWITCH_TYPE` slot or a jump switch. A `LEVER_SWITCH` and the switches on the ceiling do not go
  back, and Lara can be locked out. (engine: objects)

### Door with several conditions

- **Triggers:** each switch has its own set on its own sector, and every set names the door. For two switches the sets
  have `codeBits` 7 and 24, for five switches 1, 2, 4, 8 and 16.
- The conditions can be of different kinds, such as a switch and a `heavy` trigger for a block.
- [TR3, TR4, TR5, TRNG, TR3X, TombEngine] An antitrigger on the door takes all bits away, and Lara starts again.

### Item that sets something off

- [TR4, TR5, TRNG, TombEngine] Add 64 to the OCB of the item.
- **Triggers:** on the sector of the item and on the ones beside it where Lara may stand: `pickup` with the item, then
  `pickup` with the trap or the door. The trigger goes off once, as soon as she is on one of these sectors.

### Item on a pedestal

- Place the item at the height of the top. (guide: floors-that-open-and-items-on-furniture)
- [TombEngine] The item needs an OCB of 3 or 4, with 64 added when a trigger must see it: 67 or 68.
- **Triggers:** as for an item on the floor, on the sectors around the pedestal.

### Enemy that wakes

- **Triggers:** `trigger` with the enemy on sectors that Lara must cross, a moment before she sees it.
- One trigger over the whole width of a passage is surer than a single sector.

### [TR4, TRNG, TRX, TombEngine] Something happens when an enemy has died

- **Triggers:** `switch` with the enemy, then `switch` with the door, on all sectors where Lara may be or pass
  afterwards. Give it no timer. It goes off once, when she is on one of them.
- [TRX, TombEngine] The level script can do it too.

### Pushed block

- **Triggers:** `heavy` with the door on the sector where the block belongs. It goes off at the end of the push.
- The door stays open when the block is moved on. Mark the goal in the floor, so that a player sees it.

### Rolling ball

- **Triggers:** `trigger` with the ball on the sectors where Lara starts it. Where the ball should open or break
  something, `heavy` with that object on its way.

### [TR3, TR4, TR5, TRNG, TR3X, TombEngine] Enemy with a task

- Place an AI object where the enemy stands, in the same room: with `AI_GUARD` it stands and watches, with
  `AI_PATROL1` it walks to an `AI_PATROL2` and back, with `AI_AMBUSH` it runs to a second `AI_AMBUSH`. A guard or a
  patrol gives up its task when it notices Lara. Not every kind of enemy obeys (`placeables.describe`).
- [TR4, TR5, TRNG, TombEngine] The AI object at the enemy and the goal have the same OCB.
- [TR3, TR3X] The AI object at the enemy and the goal have the same rotation. An ambush begins when the enemy is hurt,
  or at once with an `AI_MODIFY` beside the first `AI_AMBUSH`.
- The goal must be on ground that the enemy can reach (`pathfinding.reach`).
- **Triggers:** one that wakes the enemy. A `heavy` trigger on the goal of a patrol or an ambush goes off on its
  arrival.

### Trapdoor

- **Triggers:** `trigger` with the trapdoor where it should open: on the trapdoor itself for a trap, or in the set of
  a switch for a way. A `timer` closes it again.
- Which trapdoors carry Lara in mid-air, and which need a trigger to carry her, is in `rules.toolbox` under "Something
  to stand on".

### Room that changes, with a view of it

- **Triggers:** `flipMap` with the group, `camera` with a timer of 2 to 4 seconds, and `target` with an object at the
  changed place, all on the sector of the switch or the item, or where Lara walks.
- A switch that is pulled again flips the room back. `oneShot` prevents it. (guide: rooms-that-change-flip-maps)

### End of the level

- **Triggers:** `finishLevel` over the whole width of the last passage, so that nobody walks past it.
- [TR3, TR5] The game always goes on with the next level.
- [TR4, TRNG] The number names the level, and the `timer` is the number of the start position there.
- [TRX] The number names the level, 0 the next one.
- [TombEngine] The number names the level, 0 the next one, and the `timer` is the number of the start position there.

## Currents: sinks

A sink is a point that pulls Lara while she swims. It needs a trigger with the target type `sink` on each sector where
the pull is felt.

- **The pull acts only as long as she is on these sectors.** Use a plain `trigger`. A `switch`, `key` or `pickup`
  trigger pulls for one frame only, and `timer`, `oneShot` and `codeBits` do nothing.
- **To switch a current on or off**, make a flip room with the trigger in one version only.
- **When she is pulled**: under water and on the surface, not while she walks or wades.
- [TR3, TRX, TombEngine] A kayak and a UPV are pulled too.
- **She is also pulled to the height of the sink.** Place it where she should swim: near the surface for a river,
  lower to draw her down. Under water she cannot stay more than 3 clicks above or below it.
- [TR3, TR4, TR5, TRNG, TR3X, TombEngine] **The pull goes in a straight line**, also when a wall is in the way. Give
  each stretch of a bent channel its own sink.
- [TR1, TR2, TR1X, TR2X] **The pull goes along the water**, round corners as well.

### Strength

`sinks.edit` sets the strength from 1 to 32. With 1 there is no pull to the side.

- [TombEngine] From 14 on under water, and from 6 on at the surface, Lara cannot swim against it at her usual speed
  (`Game/Lara/lara_collide.cpp`).
- [TR3, TR4, TR5, TRNG, TR3X] From 14 on under water, and from 5 on at the surface, Lara cannot swim against it at her
  usual speed (`laraswim.cpp`).
- [TR1, TR2, TR1X, TR2X] From 10 on under water, and from 4 on at the surface, Lara cannot swim against it at her
  usual speed (TRX `game/lara/control.c`).
- [TR3, TR4, TR5, TRNG, TR3X, TombEngine] In the sample levels of TR4 half of the sinks have a strength of 13 or more,
  and one sink often serves several triggers.

### Setups

- **A current along a channel:** cover a stretch with the trigger and place the sink 1 to 6 sectors beyond its end, in
  the same water. For a long channel let the next stretch name the next sink, so that she never reaches one: at the
  sink itself she hangs in place. Strength 5 to 9 is felt under water, and she can still turn back.
- **A way of no return:** the same with 15 to 25. Think of her air, and let the ride end in a place where she can
  breathe. (guide: water)
- **Keep her away from a place:** triggers on the sectors in front of it, and a sink on the side she comes from, so
  strong that she cannot swim against it.

## When nothing happens

| What you see | Look at |
|---|---|
| The hole takes the key, the door stays shut | the `key` triggers stand on another sector, or do not name the hole first |
| The switch moves, the door does not | the same for `switch`; or the door gets only a part of the `codeBits` |
| [TR1, TR2, TR3, TRX] Taking the item sets nothing off | Lara stood on a sector without the trigger |
| [TR4, TR5, TRNG, TombEngine] Taking the item sets nothing off | 64 is missing in its OCB, or Lara stood on a sector without the trigger |
| The door opens too early | a plain `trigger` with the door on a sector that she crosses before |
| The trigger never goes off, or together with others | another trigger leads the sector |
| The object is on for a blink | the timer is 1 |
| The camera ends at once | she leaves the sectors of the camera |
| [TR3, TR4, TR5, TRNG, TR3X, TombEngine] The music stays silent | the track was played with these `codeBits` before; see "Code bits" |
| [TR3, TR4, TR5, TRNG] Lara falls through a bridge | no trigger names it |
| The trap never starts | a trigger must reach it; look with `level.check`, `sleeping` |
| It works only before or only after the flip | the trigger stands in one version of the room |

## [TR4, TR5, TRNG, TRX, TombEngine] Rare types

Types for a move of Lara or for a special condition.

| Type | Goes off when |
|---|---|
| `heavyAntitrigger` | an object does it, as with `heavy`; it switches off |
| `heavySwitch` | an object with the same `codeBits` does it; acts like a `switch` |
| [TR4, TR5, TRX, TombEngine] `monkey` | Lara swings along the ceiling |
| [TR5, TRX, TombEngine] `crawl` | she crouches or crawls |
| [TR5, TRX, TombEngine] `climb` | she climbs a wall or hangs from an edge |
| [TR5, TombEngine] `tightRope` | she is on a tightrope |
| [TR5] `skeleton` | as `trigger`; made for a scene of the game |
| [TRNG] `conditionNg` | its condition is true; the other triggers of the sector then act |

- [TR4, TR5, TRNG, TombEngine] **The trigger triggerer** keeps the triggers of a sector asleep until something wakes
  them: set the flag `triggerTriggerer` on the sector (`sectors.set-flag`), place the object `TRIGGER_TRIGGERER` on
  it, and let another trigger switch that object on.
