# TombEngine: what the engine can do

TombEngine (TEN) brings the moves and objects of the first five games together. Its levels are `.ten` files made in
Tomb Editor, its game projects are kept in TombIDE, its script language is Lua. A level creator changes three things:
the **level** (rooms, objects, triggers, volumes, event sets), the **wads and sounds** and the **scripts**
(`Gameflow.lua`, `Settings.lua`, `Strings.lua` and one Lua file for each level). The program itself is ready-made:
everything here works without touching it. Read from version 2.0.2 of the source.

Names such as `triggers.add` are commands of Tomb Editor. Numbers such as step heights, jumps and engine limits come
from `rules.get` (`movement`, `jumps`, `limits`, `diagonalSteps`). How to build rooms, doors and flip maps is in the
level-building guide (`rules.guide`). A game frame here is one of 30 in a second. "Heavy" is a
trigger that Lara does not set off, but other things do.

## Ways to make something happen

There are four, and they mix freely. An event runs a function of the level script or a chain of **nodes**.

| Way | Good for | Made with |
|---|---|---|
| Trigger on a sector | doors, switches, keys, traps, enemies, cameras, flip maps | `triggers.add` |
| Volume with an event set | a box or sphere anywhere: enter, inside, leave | `volumes.add`, `eventSets.add` |
| Global event set | what has no place: level start, every frame, an item used | `eventSets.add`, `kind` `global` |
| Lua script of the level | everything else, and all of the above by name | `level.summary`, `paths.luaScript` |

### Triggers against volumes

- A trigger covers whole sectors from floor to ceiling: a plain `trigger` also fires while Lara jumps over it. `pad`
  and `antipad` need her feet on the floor itself; **on a bridge or a trapdoor they stay quiet**.
- `heavy`, `heavySwitch` and `heavyAntitrigger` are never set off by Lara. Pushables, rolling balls, some vehicles,
  enemies that reach an AI object, a flyby camera with the heavy flag and a breakable static mesh that is hit do.
- `dummy` does nothing. `monkey`, `tightRope`, `crawl` and `climb` need Lara in that move, `combat` a drawn weapon.
- A volume has any size and turn. Its event set names who sets it off (`activators`: player, npcs, otherMoveables,
  statics, flybys). `physicalObjects` is there for later and does nothing yet.
- A volume tests only its own room unless `detectInAdjacentRooms` is on: needed when it reaches over a portal.
- *Enter* runs once, as soon as the box around Lara touches the volume, *inside* in every frame after it, *leave* a
  moment after the last contact. `callCounter` limits how often an event runs; `enabled` switches it, also from a script.
  The count belongs to the event set, not to the volume, and is kept in a saved game (`Game/control/volume.cpp`): several
  volumes with one set and `callCounter` 1 play a piece of music once, whichever way she comes in.
- A volume has no collision: Lara goes through it. In a room with a flip map it works only in the version that is active.
- Without an event set, or with an event that names no function and has no nodes, nothing happens.
- A trigger can call an event of a set too: `targetType` `volumeEvent` or `globalEvent`. The chosen event of a volume
  set still needs a fitting activator.

Which to take is a suggestion, and one level can mix them:

- **Sector triggers** stay fine for doors, switches, keys, traps and enemies, and for a level in the classic way.
- **A volume with an event set** suits what is not a whole sector from floor to ceiling: a part of a room, one height, a
  turned or round area. Also when entering and leaving do different things, or when something other than Lara sets it
  off: an enemy or an object that is active, a static mesh as it breaks, a flyby camera on its way.
- It also suits what a script function does: a scene, staging, music, a camera at the right moment. Take it instead of
  asking for Lara's room or position in `OnLoop`, and instead of an object as a sign for the script (see `EARTHQUAKE`).
- **A background of its own for a part of the level**: a volume on each side of the doorways between two parts, whose
  *enter* event calls a function with `Sound.SetAmbientTrack` and the track of its side. The call does nothing while that
  track is playing (`PlaySoundTrack`, `Sound/sound.cpp`), so the rooms further in need no volume.
- **What happens only while she is in a place**, such as a camera that goes along with her or a glow, belongs in the
  *inside* event. What waits for a clock or for the state of an object stays in `OnLoop`.
- **The style of an old game is about look and play, not about old technique**: a level in the style of Tomb Raider 4
  can use volumes, unless the user wants classic triggers only.

Two calls make a scene that runs once, when Lara comes into the lower two clicks of three sectors. The first names the
function `LevelFuncs.Scene` of the level script, which you write there:

```
eventSets.add {"kind":"volume","name":"Scene","events":[{"type":"onVolumeEnter","function":"Scene","callCounter":1}]}
volumes.add {"room":0,"x":4,"z":6,"shape":"box","size":{"x":3072,"y":512,"z":1024},"eventSet":{"name":"Scene"}}
```

### Nodes: the way without Lua

The node editor of Tomb Editor (in the event set window) builds an event from ready-made conditions ("if ...") and
actions, in catalogs such as Moveables, Lara, Creatures, Statics, Flow, Inventory, View, Sound, Timers, Timespan
actions (move, turn, fade), Environment (fog, weather, sky), Text, Particles, Variables and Video.

- Only the user can build node chains, in the editor. `eventSets.edit` leaves them alone without `replaceNodes`.
- "Run script function" calls a function of the level script, "Run volume event" and "Run global event" another set.
- The game reads the node catalogs from `Scripts/Engine/NodeCatalogs`. Without that folder no node runs.

## The Lua script of a level

### Callbacks: when the engine calls you

Write a function into `LevelFuncs` with one of these names and the engine calls it:

| Function | When |
|---|---|
| `OnStart()` | the level begins, by a new game or from another level; also on coming back to a level of a hub |
| `OnLoad()` | after a saved game was loaded, in place of `OnStart` |
| `OnLoop()` | in every frame, before the objects and Lara move |
| `OnSave()` | just before a game is saved |
| `OnEnd(reason)` | the level ends; `Logic.EndReason` has `LEVEL_COMPLETE`, `DEATH`, `LOAD_GAME`, `EXIT_TO_TITLE` |
| `OnUseItem(objectID)` | the player uses an item of the inventory |
| `OnPickup(moveable)` | Lara has picked something up |
| `OnVehicleEnter(moveable)`, `OnVehicleLeave(moveable)` | Lara gets on or off |
| `OnFreeze()` | in every frame while the game is frozen, when `OnLoop` rests |

- A function that an event set calls gets two arguments: the moveable that set it off, and the text of the event. The
  first is `nil` for a static mesh or a flyby camera. The name must stand directly in `LevelFuncs`.
- **`LevelFuncs.Name` read in a script stands for the name, not for the function that is there now**
  (`GetLevelFuncsMember`, `LogicHandler.cpp`). So a function that is kept from there and called by its own replacement
  calls the replacement again, without end. Write it as a `local` function first and put that into `LevelFuncs`; the
  replacement then calls the local one.
- `Logic.AddCallback(Logic.CallbackPoint.PRE_LOOP, LevelFuncs.MyFunction)` adds further functions, `PRE_` or `POST_`,
  for the same moments. `Logic.RemoveCallback` takes them away. A saved game brings them back, so ask
  `Logic.HasCallback` before you add one in `OnLoad`.
- `Logic.HandleEvent(name, type, activator)` runs an event by name; `EnableEvent` and `DisableEvent` switch it.
- For one moveable: `SetOnHit`, `SetOnKilled`, `SetOnLoop`, `SetOnCollidedWithObject`, `SetOnCollidedWithRoom`.

### Variables that survive

| Table | Lives | In a saved game |
|---|---|---|
| `LevelVars` | until the level ends; in a hub they come back with the level | yes |
| `GameVars` | through all levels, until the title | yes |
| `GlobalVars` | for good, also after the game is closed | no, in a file of its own |

They hold numbers, booleans, strings, tables, `Vec2`, `Vec3`, `Rotation`, `Time` and `Color`. A function of
`LevelFuncs` may lie in a table inside them; put straight into `LevelVars` it ends the level with an error. An
ordinary Lua variable is new after every load. Never replace a table itself, and leave its `Engine` part alone.

### Getting hold of things

- By name: `Objects.GetMoveableByName`, `GetStaticByName`, `GetRoomByName`, `GetVolumeByName`, `GetCameraByName`,
  `GetSinkByName`, `GetAIObjectByName`. By kind: `GetMoveablesBySlot`, `GetStaticsBySlot`, `GetRoomsByTag`.
- Ask with the call of the right kind: `GetMoveableByName` with the name of a camera or a static mesh stops the script
  with an error (`GetByName`, `ObjectsHandler.h`).
- Give the names with `objects.rename` or `objects.generate-lua-names`. The object of Lara is there as `Lara`.
- A new one: `Moveable(objectID, name, position, rotation, room, ...)`. Its slot must be in the wads of the level.

### Moveable: the calls used most

| Call | Does |
|---|---|
| `Enable([seconds])`, `Disable()` | what a trigger and an antitrigger do, for doors, traps, enemies, lights |
| `SetVisible(bool)` | hidden means no collision, but a hidden bridge stays a floor; showing wakes an enemy |
| `SetPosition`, `SetRotation`, and `Get` | place and turn; the room follows, and a bridge takes its floor along |
| `SetAnim(number, slot, blendFrames)`, `GetFrame`, `GetEndFrame` | plays an animation, also one of another slot |
| `GetHP`, `SetHP`, `GetOCB`, `SetOCB`, `SetItemFlags(value, index)` | health and the numbers that steer an object |
| `SetProperty(name, value)`, `GetProperty(name)` | named settings, the newer way instead of an OCB |
| `SetColor`, `SetScale`, `SwapMesh`, `SetMeshVisible`, `SetEffect` | looks only; a scale does not change collision |
| `SetAdditionalJointRotation`, `SetJointOffset` | turn or move one bone, for the eye only; the bones that hang on it stay where they are, so each needs its own |
| `GetScale` | a `Vec3`, also for a static mesh, where `SetScale` takes a number too: a script that calculates with the answer as with a number stops with an error |
| `Shatter`, `Explode`, `Destroy` | away for good; the first two only if it is switched on, `Destroy` always |
| `ShowInteractionHighlight([type])`, `HideInteractionHighlight()` | the action icon, for this frame only |

### Lara: what comes on top

`Lara` has every call of a moveable, and also:

- `SetLocked(true)` takes the controls away, `UndrawWeapon()`, `GetHandStatus()`, `SetWeaponType(type, activate)`,
  `GetVehicle()`, `GetTarget()`, `GetAirborne()`, `IsTorchLit()`; `SetAir`, `SetPoison`, `SetStamina`, `SetExposure`.
- `Interact(moveable, animation, offset, minBox, maxBox, minTurn, maxTurn, action, itemNeeded, iconType)` lets her
  walk up to any moveable, line up and play an animation. Call it in **every frame**. It works while she stands idle,
  or floats idle under water, with free hands. With `itemNeeded` the inventory opens at that item, or she says "no".
  It does not use the item up: take it with `Inventory.TakeItem`. `TestInteraction` only asks if she stands right.

### Other tables

- `Flow`: `EndLevel(level, startPosition)`, `FlipMap(group)`, `GetFlipMapStatus(group)`, `AddSecret(number)`,
  `SaveGame(slot)`, `SetFreezeMode(mode)`, `GetSettings`, `SetSettings`, `GetCurrentLevel()`.
- `Inventory`: `GiveItem`, `TakeItem`, `GetItemCount`, `SetItemCount`, `GetUsedItem`, `ClearUsedItem`. `UseItem`
  uses an item as if the player had chosen it, `LevelFuncs.OnUseItem` included; `SetUsedItem` only notes it as the last one
  that was used and calls no function.
  For an item that only your script knows, call `ClearUsedItem` in `OnUseItem`, or Lara says "no" afterwards. With an
  item of the engine the same call takes away what it normally does (`UseItem`, `Game/gui.cpp`).
- `View`: `PlayFlyby(sequence)`, `FadeIn`, `FadeOut`, `SetCineBars`, `SetFOV`, `SetPostProcess`, `FlashScreen`,
  `PlayVideo`, `DisplaySprite`, `DisplayItem` (a model on the screen).
- `Sound`: `PlayAudioTrack`, `SetAmbientTrack`, `StopAudioTracks`, `PlaySound(id, position)`. Some sounds of the
  catalog have a chance and stay silent now and then, without a word (`SoundEffect`, `Sound/sound.cpp`). When a sound
  must come, ask `IsSoundPlaying(id)` and call `PlaySound` again, or play a track.
- `Effects`: `EmitLight`, `EmitSpotLight`, `EmitParticle`, `EmitFire`, `EmitLightningArc`, `EmitShockwave`,
  `EmitWaterfallMist`, `MakeExplosion`, `MakeEarthquake` and more. The lasting ones are called in every frame.
  `EmitFire(position, size)` is only the picture of a fire for one frame: no sound, no light, no harm, no trigger, no color,
  and nothing to see in the editor. For a fire in the level place a `FLAME_EMITTER` (Traps and effects); keep `EmitFire` for what
  the object cannot do, such as a fire that a script moves.
  Many glowing particles in one place turn yellow and white, whatever their color (seen in the game): take few, and a
  dark, pure color.
- `Strings.ShowString(DisplayString(text, position, scale, color, translated, flags), seconds)` for text (with
  `translated` true the text is a key of `Strings.lua`); `Input.IsKeyHit`, `IsKeyHeld`; `Collision.Probe` and `Collision.Ray` to
  ask about floors, walls and lines of sight.
- Ready modules: `require("Engine.Timer")`, `Engine.EventSequence`, `Engine.CustomBar`, `Engine.CustomDiary`.

### A scene with a clock, and a room that changes in it

For an event of a few seconds that a camera shows. Count its frames in `LevelVars`: a saved game keeps them, so the
scene goes on after loading, while a `local` counter would be lost. Start it with the event set of a volume.

```lua
local LAST = 120  -- 30 frames are a second
local CHANGE = 45 -- 1 hides the change in the cut of the camera, a later frame shows before and after

LevelFuncs.StartScene = function()
	if LevelVars.sceneFrame == nil then LevelVars.sceneFrame = 0 end
end

LevelFuncs.OnLoop = function()
	local frame = LevelVars.sceneFrame

	if frame == nil or frame >= LAST then return end

	frame = frame + 1
	LevelVars.sceneFrame = frame
	TEN.Objects.GetCameraByName("scene_camera"):Play(TEN.Objects.GetMoveableByName("scene_target"))

	if frame == CHANGE then TEN.Flow.FlipMap(1) end
end
```

- The number stays at its last value, so the scene runs once and never flips the room back.
- With the move timer 0 the camera cuts to its place. The room flips in a single frame: to hide it, flip while the
  camera shows something else, or in the frame of the cut.
- She can be hurt while the camera is away. Start it where nothing attacks her.

## Lara

- **Moves**: run, sprint (uses stamina), sprint dive, roll, swan dive, shimmy (also around corners), handstand,
  ladders, monkey swing, crouch, crawl, crouch roll, dive into a crawlspace, hang from one, wade, swim. With objects:
  rope, pole, tightrope, horizontal bar, zip line, pushables.
- **Moves that are off until `Settings.lua` turns them on**: `Animations.sprintJump`, `Animations.ledgeJumps`,
  `Animations.backJumpTurn`. The names `overhangClimb` and `slideExtended` are there, but do not work yet.
- **She begins with** pistols, medipacks, flares, binoculars and the like, each only if its model is in the wads. From
  one level to the next she keeps inventory, weapons and health; if she rides, she sits in a vehicle of the same kind
  there. `laraType` of a level is `Normal`, `Young` or `Divesuit`.
- **Death sectors** burn her only when her feet are on the real floor, not on a bridge above it.
- **Room settings**: `DAMAGE` takes health all the time, `COLD` counts in water and shows the exposure bar, `WIND`
  moves hair and particles, quicksand is a room type. `Room:SetFlag` changes them while the game runs.

- **Another figure or outfit for her**: `Lara:SetSkin(skin, joints, scream, hair1, hair2)` while the game runs, each a
  slot of the wad or `nil` to leave it as it is. `Lara:GetSkin()` answers the five in a table, and a saved game keeps
  them. (`LaraObject.cpp`)
  - The slots have as many meshes as the ones of Lara, or the engine refuses with a line in the log. The `MESHSWAP`
    slots are good for it. Build around her own bones, with parts that overlap a little at the joints.
  - Give the slot of the skin for `scream` too: from there comes the head while she fires.
  - The ponytail is tied to the corners of the head that `Hair[1].indices` of `Settings.lua` names by their numbers
    (`mesh.getVertices` of WadTool). A new head needs its hair tie at these numbers, or other numbers there.
  - With a weapon or a flare in her hand the engine shows the hand of that slot, such as `PISTOLS_ANIM`, with her old
    skin. A copy of the slot with other hands and `Lara:SwapMesh` in a `POST_LOOP` callback change it.

## Objects

An object in the right slot needs no script. `placeables.list` shows the slots; `objects.edit` sets `ocb`. **The OCB**
is one number whose meaning belongs to the slot. **Properties** are the newer way, with names and tips
(`objects.get-lua-properties`, `objects.set-lua-properties`): health of enemies (`HitPoints`), damage, effects. A
nonzero OCB can win over a property of the whole slot, never over one of the object itself.

### On, off and timers (all objects)

- An object is on when all five code bits are set, by one trigger alone or by several with a bit each.
- A **timer** above 0 switches the object off again after that many seconds, 127 at most. **Do not use 1**: it counts
  one frame, not a second, and the object is off before it did anything. **Below 0 it waits** that long, then goes on.
- All `codeBits` set on the object itself turn it round: it is on from the start, and a trigger switches it off.
- An antitrigger hides an enemy without killing it; a trigger brings it back.

### Switches

- `SWITCH_TYPE` slots, OCB: 0 large lever, 1 small lever, 2 small button, 3 big button, 4 giant button, 5 valve, 6
  wall hole, 7 custom (by `SetItemFlags`). Any other number is an animation of Lara, the next one is for switching
  off; below 0 she cannot use it. 3 and 4 work once, or again if the trigger has a timer. Only 3 works in water.
- Slots of their own: jump, underwater, ceiling, crowbar, turn, lever and airlock switches.
- **For a door that shuts again after a time take a `SWITCH_TYPE` or a jump switch**: they go back by themselves when the
  timer of their trigger runs out, and Lara can use them again. `LEVER_SWITCH` and the ceiling switches count the other
  way round (`SwitchTrigger`, `Game/control/trigger.cpp`): the door shuts, but they stay pulled. A ceiling switch is then
  of no use any more, and the lever can only be pushed back from its other side, which does not open the door at once.
  So Lara can be locked out.
- `PULLEY`: the OCB is the number of pulls, 0 is one. With a negative OCB its switch trigger never goes off.
- `COG_SWITCH` with OCB 0 winds up the door (with OCB 1) that comes right after it in its trigger; with any other OCB
  it can be turned without a door.
- `SHOOT_SWITCH1` breaks when shot and sets off the objects its switch trigger names, but no camera or flip map.
- Three `SEQUENCE_SWITCH1` to `3` buttons, with OCB 0, 1 and 2, open the `SEQUENCE_DOOR1` whose OCB (0 to 5) is the
  order in which they were pushed.

### Keys and puzzles

- `KEY_HOLE3` takes `KEY_ITEM3`, `PUZZLE_HOLE3` takes `PUZZLE_ITEM3`, and so on, 16 of each. Action opens the
  inventory at the right item; without it Lara says "no".
- **A key hole without a trigger on its sector does nothing.** Its trigger type is `key`. With the type `switch` the
  hole can be used again, and a puzzle piece can be taken out again.
- Key hole OCB: 0 usual, above 0 plays that animation of Lara and she **keeps** the key, below 0 plays it and the key
  is used up. Puzzle hole: a negative OCB is the animation.

### Pickups: OCB

| OCB | The item |
|---|---|
| 0 | drops to the floor below when the level starts and leans with the slope |
| 1 | sits in a hole in a wall |
| 2 | is prised off with the crowbar; the crowbar must be in the inventory |
| 3, 4 | lies on a high, a low pedestal and keeps its height |
| 5 | is hidden until it is triggered; then it is there, where it was placed, and Lara can take it |
| 6, 7, 8 | lies on the ground, on a high, on a low pedestal, and is animated once a trigger switches it on |
| 9, 10 | 9: is prised out of the wall without a crowbar, and is the crowbar then; 10: cannot be taken by hand |
| 11 | is taken from the ground but keeps the height at which it was placed |

- **A trigger of the type `pickup` only works when 64 is added to the OCB of the item**, and never with 128.
- Add 128 for ammunition that comes back when Lara has none left of it. Any other item with 128 is gone for good.
- With OCB 0 an item inside a pushable or a raising block goes to the floor under it: Lara finds it when the block is
  gone. An item above a bridge lands on the bridge.
- **The engine lifts the item by the lower edge of its bounds** with OCB 0, 3, 4, 7, 8 and 11, so its lowest point comes to
  the height at which the object was placed (`InitializePickup`, `Game/pickup/pickup.cpp`). So place the object at the
  height of the plinth itself, with 64 added to the OCB as well: a model whose middle is its origin then sinks into the
  plinth in the editor and is right in the game. One that looks right in the editor floats in the game.
- A pickup on the same spot and height as an enemy, a search object or a sarcophagus is **carried** by it: the enemy
  drops it when it dies, the search object gives it to Lara.
- The health of a pickup, if above 0, is the amount. `Flow.EnableMassPickup(true)`: one action takes all.

### Things Lara stands on

A model alone is no floor. These slots are floor and ceiling at once, in the shape of their collision box:

| Slot | Behaves like this |
|---|---|
| `BRIDGE_FLAT`, `BRIDGE_TILT1` to `4` | always there, no trigger needed; a script can move and turn them |
| `TRAPDOOR1` to `3` | a floor while closed; a trigger opens it (never with a negative OCB), an antitrigger shuts it |
| `FLOOR_TRAPDOOR1`, `CEILING_TRAPDOOR1` and `2` | Lara opens them by hand, from the edge or with a jump from below |
| `CRUMBLING_FLOOR` | shakes and falls under her; OCB is the delay in frames, a negative one waits for a trigger |
| `FALLING_BLOCK` | a floor without any trigger; falls when she steps on it or when triggered; with an OCB only when triggered, and that many frames later |
| `RAISING_BLOCK` | grows out of the floor when triggered and sinks again; any OCB other than 0 shakes the camera |
| `EXPANDING_PLATFORM` | slides out of the wall and pushes her along |
| `TWOBLOCK_PLATFORM` | triggered, it rises OCB / 16 clicks and stays; the rest is the speed. OCB 0 sinks a little under her and comes back |
| `PUSHABLE_OBJECT_CLIMBABLE1` to `10` | a block to push and to climb |

- `PUSHABLE_OBJECT1` to `10` are pushed too, but are no floor. OCB of both, added up: 1 may fall over edges, 2 Lara
  does not need to stand in the middle, 4 floats, 8 uses the animations of the older games. One that comes to rest on
  a heavy trigger sets it off.

### Doors

- `DOOR_TYPE` doors open with a trigger. OCB 1: raised by a cog wheel and sinks again. OCB 2: Lara opens it with the
  crowbar. Push, pull and kick doors, underwater doors and double doors are opened by hand.
- A door blocks the way in both versions of a flip room.

### Traps and effects

- `TEETH_SPIKES`: OCB 0 comes and goes, 1 stays out, 2 comes out once, any other number is the pause in frames. They
  may be turned to a wall or a ceiling. **Until a trigger switches them on they are neither seen nor dangerous**, with OCB 1
  too; all `codeBits` set on the object itself switch them on from the start.
  With OCB 1, once they are out, Lara stands and walks among them unharmed: running costs 8 health a frame, falling onto them
  kills, and so do spikes that rise under her. With every other OCB each touch harms (`ControlTeethSpikes`,
  `Objects/TR4/Trap/tr4_teethspike.cpp`). So a pit that looks deadly can be a hidden way for somebody who walks.
- `DART_EMITTER`: OCB is the damage (0 means 25), a negative one also poisons. Its darts leave 230 units above the emitter: 3 clicks
  above the floor they pass over Lara, who is 3 clicks tall, 2 clicks above it they hit her.
- `ROLLINGBALL`: OCB 1 is silent. Only a difference in floor height moves it, so on a level floor a trigger does not
  start it: put it on a slope.
- `ROPE` hangs only while triggered. Lara catches it in the falling half of a jump, with Action held, at a point 2 clicks
  below the top of her head and within an eighth of a sector (5/16 in a jump straight up): its end must hang that low.
- `LASER_BARRIER` and `LASER_BEAM`: a positive OCB kills Lara; a negative one, and 0 too, only sets off the heavy trigger under
  the laser when she touches it. The number is the width of a barrier in sectors, or how thick a beam is.
- **A fire is an object, not a script.** `FLAME_EMITTER`, OCB 0 a fire, negative a jet: it brings its own sound and its own
  flickering light, sets Lara on fire, and she can light a torch at it or light it with her torch. **Place no sound source and
  no light beside it.** Its model is never drawn in the game. It burns while a trigger has it switched on, or from the start with
  all `codeBits` set on the object (`Objects/Effects/flame_emitters.cpp`). The flame starts 64 units above the object, and with
  OCB 0 it has one size.
- **Lara catches fire beside a `FLAME_EMITTER`, not only in it**: her box has to come within 128 units of it. In a level
  that was played she caught fire at up to about 0.4 sectors from the middle when she ran straight at it, and the solid bowl
  around the flame did not protect her. Half a sector was enough. So put none where she cannot steer: where a jump or a slide
  ends, at an edge that she climbs, beside a lever. Take a `FLAME_EMITTER2` there.
- `FLAME_EMITTER2`: size by OCB 0, 1, 3, 4 (2 creeps along the floor, against the way it is turned); a negative number flips
  that group once. It has the sound at every size, but a light only with OCB 0 and 2, and it sets nobody on fire by itself. Turned by
  0, 90, 180 or 270 degrees, it burns a quarter of a sector ahead of its place, the way it is turned (80 units with OCB 2).
- **A colored fire needs no script either**: the color of a `FLAME_EMITTER` or `FLAME_EMITTER2` colors its flame and its light.
  `SetColor` changes it while the game runs.
- `SMOKE_EMITTER`: 0 smoke, other numbers steam jets, a negative one harmless; under water bubbles.
- `WATERFALLMIST`: the last two digits of the OCB are the size, the hundreds the width in units: 1064 is one sector
  wide. **The last two digits must not be 00** (100, 1000): the game hangs in an endless loop. OCB 0 is fine.
- `EARTHQUAKE`: shakes for OCB seconds, once; a negative number is only the sound; 0 shakes and rumbles without end, now
  stronger and now weaker, until an antitrigger.
  **Never use one as a sign for a script**: flip effect 7 (`RubbleFX`, `Game/control/flipeffect.cpp`) shakes the camera,
  but in a level with an `EARTHQUAKE` it switches on the first one instead. Doors play that effect: in the stock wad of
  TombEngine the closing animation of `DOOR_TYPE1`, `DOOR_TYPE4`, `DOOR_TYPE5` and `DOOR_TYPE8` to `DOOR_TYPE11` does.
  Better signs: the state of the switch (`GetState`), a hole that is filled (its `GetObjectID` goes from
  `PUZZLE_HOLE1` to `PUZZLE_DONE1`), or a value of your own in `LevelVars`.
- `ANIMATING1` to `128` play their animation when triggered; OCB 2 hides them again after an antitrigger.

### Enemies

- Enemies are **not in the game until something triggers them**, and then they appear where they stand. All `codeBits` set
  on the object wake one from the start. Some are seen before their trigger, asleep or as a statue: `SWORD_GUARDIAN`,
  `SPEAR_GUARDIAN`, `SHIVA`, `ROMAN_GOD1` and `2`, `AUTO_GUN_VCI`, `ENEMY_JEEP`, `DOG` with an OCB, `MUMMY` with OCB 2 and
  `SKELETON` with OCB 3.
- An AI object on the same spot gives an enemy a task: `AI_GUARD` stands watch, `AI_PATROL1` walks to and from
  `AI_PATROL2`, `AI_AMBUSH` runs to a place first, `AI_FOLLOW` goes to its goal until it is hit. The goal is a second
  `AI_AMBUSH` or `AI_FOLLOW` with the same OCB as the one under the enemy, on ground it can reach. A heavy trigger at
  an ambush or patrol goal goes off on arrival. Not every kind of enemy knows these tasks.
- `Objects.Creature(moveable)` in Lua, for an enemy that is awake: `SetMood`, `SetTarget` (also another enemy),
  `SetFriendly`, `SetPoisoned`; `SetLocationAI` only for the guide, Von Croy and Sophia Leigh.
- `Settings.Pathfinding` sets how they search their way; `moveableAvoidance` and `staticMeshAvoidance` start as off.

### Vehicles

- Skidoo, speedboat, quad bike, kayak, rubber boat, minecart, UPV, big gun, jeep and motorbike: Lara gets on with
  Action, or by falling onto one of the two boats. Most take her from the left or the right, the motorbike from one
  side only, the UPV and the big gun from behind.
- All but the big gun, which stands still, set off plain triggers as they drive. **Heavy ones only** the skidoo, the
  speedboat, the rubber boat, the jeep and the motorbike.

### Static meshes

- They have no OCB. One that is marked as breakable in the wad breaks when shot, by an explosion or when a fast
  vehicle hits it, and sets off a heavy trigger on its sector and volumes for statics. After `SetHP` above 0 only
  shots wear it down, and **each bullet that hits already sets off the trigger**, not only the last. From a script:
  `Enable`, `Disable`, `Shatter`, `SetPosition`, `SetScale`, `SetColor`, `SetCollidable` and more.

### The action icon

- The engine shows it by itself for pickups, switches, key and puzzle holes, trapdoors, pushables, search objects and
  crowbar doors. There are three: pickup, use and talk.
- It needs the sprites `INTERACTION_SPRITES` in a wad of the level. One shows at a time, close by and in sight, never
  in a vehicle, a flyby or with busy hands.

## The level around her

- **Flip maps**: `flipMap` in a trigger, a node, or `Flow.FlipMap(group)`. Many groups are possible. `flipOn` and
  `flipOff` work only after a `flipMap` trigger with full code bits has already reached the group. Volumes belong to
  the version they stand in. Sound sources can play in only one of the two states.
- **Cameras**: a fixed camera by trigger, with a timer in seconds and a `target` to look at. **Flybys** run a
  sequence; each camera can fade in or out, wait, change the depth of field, hide Lara (until the end), lock the
  controls (with black bars), jump to another camera, or set off heavy triggers and volumes where it passes. The first
  camera decides on looping, tracking Lara and the cut back to her. Look skips a flyby unless that camera forbids it.
- **The move timer of a fixed camera** (`moveTimer` of `cameras.edit`): 0 cuts to its place at once, a higher number
  glides there, the slower the higher. A script that moves a camera in each frame (`Camera:SetPosition`) wants 1: with 0 the
  engine turns the smoothing between two frames off (`RefreshFixedCamera`, `Game/camera.cpp`), and the picture stutters
  on a screen with more than 30 pictures a second. With 1 the camera follows its place a little behind.
- **Sinks** pull Lara through water; `Sink:SetStrength` changes how much.
- **Sky and weather** belong to the level in `Gameflow.lua`: two sky layers, two horizons, `starfield`, `lensFlare`,
  `fog`, `storm`, `weather` (`RAIN`, `SNOW`), `weatherStrength`, `farView`. A level script changes the same fields
  through `Flow.GetCurrentLevel()`, at any time. Weather starts only in rooms with the `WIND` flag.
- **Sound**: tracks are wav, mp3 or ogg files in the `Audio` folder, one for the background, one for events and one
  for voices at the same time. An `.srt` file of the same name gives subtitles to a voice track.
- **Videos** lie in the `FMV` folder and play on the full screen or on a texture in the level. A portal can be a
  **mirror** (`objects.edit`).

## The game and its settings

- `Gameflow.lua` lists the levels: name, level file, script file, loading screen, ambient track, sky. It also has
  `EnableLevelSelect`, `EnableHomeLevel`, `EnableLoadSave`, `EnableFlyCheat`, `EnableMassPickup`, `EnableLaraInTitle`.
- **Next level**: a `finishLevel` trigger, or `Flow.EndLevel(number, startPosition)`. Target 0 is the level after this
  one. The timer of the trigger, or the second number, is the OCB (above 0) of the `LARA_START_POS` she appears at.
- **Hubs**: a finished level is kept and is as she left it when she comes back, until a level with `resetHub`.
- `Settings.lua` has the switches of the whole game, by section:

| Section | For example |
|---|---|
| `Animations` | the moves above, `crouchRoll`, `crawlspaceSwandive`, `poseTimeout` |
| `Gameplay` | `enableInventory`, `killPoisonedEnemies`, `targetObjectOcclusion`, enemies that catch fire |
| `Hud` | `statusBars`, `pickupNotifier`, `interactionHighlighter`, `targetHighlighter`, `speedometer` |
| `Weapons`, `Flare` | damage, reach, rate of fire and ammunition of each weapon; colour, reach, time of a flare |
| `Physics`, `Effects`, `Graphics`, `Camera`, `Pathfinding`, `UI` | gravity, swimming speed, blood, menus |

For one level only: `local s = Flow.GetSettings()`, change a field, `Flow.SetSettings(s)`, written straight into the
level script and not only into `OnStart`.

## What surprises people

- **Order at the start of a level**: objects are set up, then the level script runs from top to bottom, then saved
  values come back, then `OnStart` or `OnLoad`, never both. `LevelFuncs.OnLoop` and its sisters are looked up once,
  after the script has run: a new one set later is ignored.
- **Settings that a script changed are not in a saved game**: after a load and at the next level those of the files
  are back. Level fields (fog, sky, weather) are saved; they go back to `Gameflow.lua` only at a new level.
- **A saved game of a level is refused after its rooms, models, textures or sounds were changed and compiled again**, and the
  game goes back to the title. `OnLoop` runs once before that without `OnStart` or `OnLoad` (`InitializeOrLoadGame`,
  `Game/control/control.cpp`), so a script that counts on its `LevelVars` can stop there with an error that means nothing.
- **A flip keeps** every moveable where it is. Bridges and closed trapdoors go on being a floor. It exchanges shape,
  statics, lights, triggers and volumes.
- **An antitrigger does not flip back.** With the target `flipMap` it does the same as a trigger; use `flipOff`.
- `Flow.FlipMap` switches over at each call, so in `OnLoop` it flips in every frame. `Flow.GetFlipMapStatus(group)`
  answers false for every group when the last flip, of any group, was one back: with more than one group, keep a note
  of your own in `LevelVars`.
- An audio trigger plays its track once for its code bits; looped tracks are the exception. A killed or picked up
  object is gone: neither a trigger nor `Enable` brings it back.
- `SetOnKilled` comes at the end of the dying animation. `SetOnHit` comes twice when both pistols hit.
- Triggers, volumes and `OnLoop` rest while the game is frozen (`Flow.SetFreezeMode`). Switching the inventory off
  (`enableInventory`) also closes the way to saving and loading by key.

## What it does not do, and the usual way round

| Not there | Way round |
|---|---|
| Physics of loose objects, `physicalObjects` | animations, or positions set in `OnLoop` or with timespan nodes |
| OCB on static meshes | properties, a name and a script, or a moveable in an `ANIMATING` slot |
| The dark edges (vignette) of a flyby: the flag only hides Lara | a sprite over the screen (`View.DisplaySprite`) |
| Flip effects of the old games: several numbers do nothing | the same effect from Lua or a node |

## Common practice

Loose suggestions only: **the wish of the user always comes first**, and a different way is just as good.

- Many start with a slot and a trigger, go on to a volume with nodes for more, and to Lua for the rest.
- For a room that changes, some like a flip map, others a moving bridge, a swap of statics or an animated object.
- It can help to ask whether the user would rather have nodes or Lua, if they want to change things later.
- A camera or flyby often shows what a switch did far away.
- In a level that was played, these worked: a pole higher than 4 clicks as a stack of `POLEROPE`, half a sector of room
  in front of a `LEVER_SWITCH`, and an empty collision box for a decoration around an item, so that Lara gets to it.
- Large set pieces often mix all of it: trigger, flyby, flip, and a script that times sounds, lights and shakes.
