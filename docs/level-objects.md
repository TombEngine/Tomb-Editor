# Objects

What the objects of a level are for, what each brings along, what it still needs, and whether Lara can stand on it.
The editor hands these entries out by `placeables.describe`; a person can correct them here.

One chapter for each engine. An entry begins with its slots: names as in the catalog of the engine, "NAME1 to 4" for
a row, "*" for any number. Where the names of a catalog are not unique (TR1, TR2, TR3, TR5), the line "slots" gives
the numbers. Then one line each: "wish" (words a builder may use, for the search), "for" (short), "brings", "needs",
"ocb", "place" and "stand". A line "stand" before the first entry of a group holds for all its entries that have
none. The list at the end of a chapter names slots that are not worth placing. TRNG takes the entries of TR4 where it
has none itself. Write only what was read in the source of that very engine.

# TombEngine

The slot makes an object what it is, the OCB chooses among its ways. An object that "needs a trigger" sleeps until a
trigger names it, and an antitrigger or the end of a timer stops it again, unless its entry says otherwise. Set all
`codeBits` in `objects.edit` to have it on from the start. Angles and speeds that an entry does not name are those of
the model and its animations.

## The start of the level

### LARA
- wish: start, start point, begin, spawn, player, lara
- for: the place where the level starts, and the direction in which Lara looks
- brings: Lara herself, with the shape of the slot in the wad
- needs: one in each level. `objects.move-lara` moves the one that is there.
- place: on the floor of a sector she can stand on
- stand: no

## Fire, smoke, water and light

### FLAME_EMITTER
- wish: fire, flame, torch, brazier, campfire, burn, jet of flame, fire trap
- for: a fire that burns Lara: a torch, a brazier, a fire on the ground, or a jet of flame
- brings: the flame and a flickering light, both in the color of the tint, and its own sound; it sets Lara and
  enemies alight. She can light a torch at it, or light it with a burning torch. Add no light and no sound to it.
- needs: a trigger, or all `codeBits` on the object to burn from the start
- ocb: 0 a fire, in one size. Negative a jet: -2 without a pause, -16 with pauses of 2 to 3 seconds. A jet burns Lara
  but no enemies.
- place: the flame starts 64 units above the object, so place it that much lower than the rim of a bowl. The object
  itself is never drawn: put a model (a bowl, a holder) under it. Not in water. Lara catches fire when her box comes
  within 128 units of it (`Objects/Effects/flame_emitters.cpp`): in play at up to 0.4 sectors from the middle, when
  she ran straight at it, and a solid bowl did not keep her out. Leave half a sector free around it, and put none
  where she cannot steer: where a jump or a slide ends, at an edge that she climbs, beside a lever. Take
  FLAME_EMITTER2 there. A jet blows opposite to the way the object faces: look at it in the game.
- stand: no, she passes through and burns

### FLAME_EMITTER2
- wish: small fire, candle, torch, harmless flame, lamp flame
- for: a flame for looks only, in several sizes
- brings: the flame and its sound; it burns nobody. Only with OCB 0 and 2 it also has a light. The tint colors the
  flame and the light.
- needs: a trigger; for the smaller sizes a point light, when it should light the room
- ocb: 0 large, 1 smaller, 3 half, 4 a quarter; 2 a flame that crawls along the ground, against the way the object
  faces. A negative number flips the flip map group of that number once.
- place: turned by 0, 90, 180 or 270 degrees, the flame stands a quarter of a sector in front of the middle, the way
  the object faces (80 units with OCB 2), and 64 units higher
- stand: no, she passes through

### FLAME_EMITTER3
- wish: burning ground, sea of fire, electric arc, lightning, sparks
- for: a patch of small fires on the ground, or an electric arc for looks
- brings: OCB 0: flames in a sector around it with their sound; they hurt Lara and set her alight. Other OCB:
  blue-green arcs with a sound, harmless.
- needs: a trigger; a point light, when it should light the room
- ocb: 0 the fires, 1 the arcs
- stand: no, she passes through and burns

### BURNING_TORCH_ITEM
- wish: torch to carry, light a fire, light in the dark
- for: a torch that Lara picks up, to light the dark, a FLAME_EMITTER, a FIREROPE or a BURNING_FLOOR
- brings: when lit a flame, a light and a sound; water puts it out. It starts unlit.
- needs: LARA_TORCH_ANIM in the wad, and a burning FLAME_EMITTER to light it at
- place: exactly where it should lie: it does not drop to the floor by itself
- stand: no, she passes through

### FIREROPE
- wish: burn a rope, fuse, burn through
- for: a rope that Lara burns through with a lit torch, to let something else happen
- brings: flames that spread along it. When it is burnt through it sets off the heavy trigger at its place and is
  gone. No light and no damage.
- needs: a BURNING_TORCH_ITEM, and a heavy trigger at its place for what should happen
- ocb: the seconds until it is burnt through, 0 is 5
- stand: no, she passes through; to swing on a rope take ROPE

### BURNING_FLOOR
- wish: burn a floor, floor that burns away, wooden floor
- for: a floor cover that burns away when a lit torch lies on it, and opens a flip map
- brings: growing fires with their sound; Lara catches fire near them. After about 15 seconds it flips its flip map
  and is gone.
- needs: a trigger first, then a BURNING_TORCH_ITEM that she drops on it; a flip map whose second version has the
  hole
- ocb: the number of the flip map group
- stand: no: she stands on the floor of the room below it, which the flip map takes away

### SMOKE_EMITTER, SMOKE_EMITTER_WHITE, SMOKE_EMITTER_BLACK
- wish: smoke, steam, steam jet, vapor, bubbles, hot steam trap
- for: smoke, a jet of steam, or bubbles under water
- brings: OCB 0: smoke, silent and harmless. Any other number: a jet of steam with its sound that hurts Lara, or not
  when the number is negative.
- needs: a trigger
- ocb: 0 smoke. 1 a jet without pause, 16 and more a jet that comes and goes (a pause of OCB / 16 frames); negative
  the same without harm. Under water 1 is a steady stream.
- place: a jet blows opposite to the way the object faces: look at it in the game. The tint colors only
  SMOKE_EMITTER.
- stand: no, she passes through

### EMBER_EMITTER
- wish: sparks, embers, glowing ash, lava sparks
- for: a spray of sparks or embers that rise
- brings: glowing particles that hurt Lara a little. No sound and no light.
- needs: a trigger
- ocb: 0 or a size (10 is the usual one) for a fountain. Negative for embers over an area: -23 is 2 by 3 sectors. Not
  -20, -30 and so on: with a 0 at the end the game would stop.
- stand: no, she passes through

### WATERFALL1 to 6, WATERFALLSS1, WATERFALLSS2
- wish: waterfall, falling water
- for: the sheet of water of a waterfall
- brings: only the moving water; no sound, no mist, no damage
- needs: a WATERFALLMIST at its foot, which brings the mist and the sound
- stand: no, she passes through

### WATERFALLMIST
- wish: waterfall, mist, spray, foam, water sound
- for: the mist at the foot of a waterfall
- brings: the mist and the sound of the water
- needs: a trigger
- ocb: the last two digits are the size, the hundreds the width in units: 1064 is one sector wide, 0 is fine too. The
  last two digits must not be 00 (100, 1000): the game hangs.
- place: the line of mist runs along the way the object faces, so turn it a quarter against the waterfall
- stand: no, she passes through

### WATERFALL_EMITTER
- wish: waterfall, falling water, pouring water, leak
- for: water that pours out of an edge or a pipe, without a model of a waterfall
- brings: falling water, mist where it lands, the sound
- needs: a trigger, and WATERFALL_SPRITES in the wad
- ocb: the width in clicks
- place: at the upper edge, facing the way the water flows out. The tint colors the water.
- stand: no, she passes through

### FIREFLY_EMITTER
- wish: fireflies, insects, flies, swarm for looks
- for: small insects that fly around a place, for looks
- brings: 20 insects, two of them with a small light. No sound, no damage.
- needs: a trigger, and FIREFLY_SPRITES in the wad
- ocb: the size of the area, up to 8; negative for dark flies without a light
- stand: no, she passes through

### LENS_FLARE
- wish: glare, lens flare, bright lamp, shine
- for: the glare of a bright lamp
- brings: only the glare, in the color of the tint. No light and no sound.
- needs: a trigger, and a light of the room beside it
- ocb: the distance in sectors at which it fades out, 0 is 64
- stand: no, she passes through

### COLOR_LIGHT, PULSE_LIGHT
- wish: light, colored light, light that switches on, pulsing light, glow, turn on a lamp
- for: a light that a trigger switches on: COLOR_LIGHT steady, PULSE_LIGHT slowly up and down
- brings: a light in the color of the tint; nothing is seen but its light, no sound
- needs: a trigger, and a tint
- stand: no, she passes through

### STROBE_LIGHT, BLINKING_LIGHT
- wish: light, warning light, alarm light, rotating lamp, beacon, flashing light
- for: a warning lamp: STROBE_LIGHT turns, BLINKING_LIGHT flashes once a second
- brings: a light in the color of the tint, no sound. The model of BLINKING_LIGHT is not drawn.
- needs: a trigger, and a tint
- stand: no, she passes through

### ELECTRICAL_LIGHT
- wish: light, flickering lamp, neon tube, broken lamp
- for: a lamp that flickers when it comes on, or all the time
- brings: a light in the color of the tint; with OCB 0 it also crackles
- needs: a trigger; the model is not seen before it
- ocb: 0 flickers all the time, 1 flickers at the start and then stays on
- stand: no, she passes through

### ELECTRICAL_CABLES
- wish: electric cables, live wire, electric shock, electric water
- for: hanging cables that are live
- brings: sparks, a blue light, a sound. An end that hangs low kills whoever touches it, and in water it hurts
  everybody in that water.
- needs: a trigger
- stand: no, she passes through and dies

### EARTHQUAKE
- wish: earthquake, shaking ground, tremor, rumble, collapse
- for: ground that shakes, with rumble
- brings: the shaking of the camera and the sound; no damage
- needs: a trigger
- ocb: the seconds it lasts, once. Negative: only the sound, for so many seconds. 0 shakes, now stronger and now
  weaker, until an antitrigger.
- place: anywhere. It is no sign for a script (engine guide, Objects).
- stand: no, she passes through

### EXPLOSION
- wish: explosion, blast, blow up, bomb
- for: one explosion
- brings: the blast with its sounds; it hurts Lara within a sector, and breaks SMASH_OBJECT slots and breakable
  static meshes within 2 sectors
- needs: a trigger
- ocb: 0 the usual one. The last two digits are a delay (each 7 frames), the hundreds the size, 1000 adds a
  shockwave.
- stand: no, she passes through

## Lasers and electricity

### LASER_BARRIER
- wish: laser, laser barrier, alarm, light barrier, laser door
- for: a wall of laser beams that kills Lara or sets off an alarm
- brings: the beams, a light, a sound, in the color of the tint
- needs: a trigger; for an alarm also a heavy trigger on its sector
- ocb: the width in sectors: 1 kills Lara, -1 only sets off the heavy trigger when she touches it; 0 sets it off too
- place: at the floor: the beams fill the height from the object up to the ceiling
- stand: no, she passes through

### LASER_BEAM
- wish: laser, laser beam, alarm, trip wire
- for: one straight beam that kills Lara or sets off an alarm
- brings: the beam up to the next wall, a light at its end, a sound, in the color of the tint
- needs: a trigger; for an alarm also a heavy trigger on its sector
- ocb: how thick it is: positive kills Lara; negative, and 0 too, only sets off the heavy trigger when she touches it
- place: at the wall it comes from, turned the way it shines
- stand: no, she passes through

### MOVING_LASER
- wish: moving laser, patrolling laser
- for: a laser that goes to and fro
- brings: a red light and a sound; it hurts Lara badly while she touches it
- needs: a trigger
- ocb: how many sectors it goes, the way it faces; 0 stands still
- stand: no, she passes through while it runs

### ELECTRIC_BALL, ELECTRIC_BALL_IMPACT_POINT
- wish: electric ball, lightning, tesla, zap
- for: a ball that strikes Lara with lightning when she comes within 3 sectors and in sight
- brings: the lightning, a blue light, sounds, damage
- needs: a trigger; impact points in the same room, which it strikes while she is far
- ocb: the same number for the ball and its points
- stand: no, solid

### ELECTRIC_CLEANER
- wish: cleaner robot, electric machine, patrolling machine
- for: a machine that drives through corridors and turns at walls
- brings: sparks, a blue light, a sound; its wires kill Lara and enemies. It sets off the heavy triggers it drives
  over.
- needs: a trigger. An antitrigger stops it for good.
- ocb: 0 stops when it has killed Lara, any other number goes on
- stand: no, solid

## Traps

### TEETH_SPIKES
- wish: spikes, spike pit, spikes from the floor, wall spikes, pit with spikes
- for: spikes that come out of a floor, a wall or a ceiling
- brings: their sound and the damage; a fall onto them kills, and so do spikes that rise under her. They are neither
  seen nor dangerous before the trigger.
- needs: a trigger that Lara meets before, or all `codeBits` for a pit of spikes that are out from the start
- ocb: 0 they come and go, 1 they stay out, 2 once, any other number is the pause in frames. With 1, once they are
  out, she stands and walks among them unharmed, and running costs 8 health a frame; with every other number each
  touch harms (`ControlTeethSpikes`, `Objects/TR4/Trap/tr4_teethspike.cpp`).
- place: one in each sector of a pit; turn it for a wall or a ceiling. With OCB 1 a pit that looks deadly can be a
  hidden way for somebody who walks.
- stand: no, she falls through onto the floor and is hurt

### DART_EMITTER, HOMING_DART_EMITTER
- wish: darts, dart trap, arrow trap, poison darts, shooting wall
- for: a hole in a wall that shoots darts
- brings: a dart about once a second with its sound and smoke
- needs: a trigger, and DARTS in the wad
- ocb: the damage of a dart, 0 is 25; a negative number also poisons her. The darts of HOMING_DART_EMITTER fly
  straight too.
- place: 2 clicks above the floor she walks on: the darts leave 230 units above the object, so from 3 clicks up they
  pass over her. They fly opposite to the way it faces: look at it in the game.
- stand: no, she passes through

### DISK_SHOOTER
- wish: discs, disc trap, blade shooter
- for: a wall that shoots discs
- brings: the discs with their sound and damage
- needs: a trigger, and DISK in the wad. Delay, damage and poison are properties.
- place: it shoots the way it faces
- stand: no, she passes through

### ROLLINGBALL
- wish: boulder, rolling ball, rolling stone
- for: a boulder that rolls down a slope
- brings: its way down by the slope of the floor, a thud and a shake where it lands; it kills Lara and sets off heavy
  triggers on its way
- needs: a trigger, and a slope: it does not start on a level floor
- ocb: 0; 1 makes it silent
- place: on the slope, or above it
- stand: no, solid; it kills while it rolls

### CLASSIC_ROLLING_BALL, BIG_ROLLING_BALL, ROLLING_BARRELS, MULTIPLE_BOULDERS
- wish: boulder, barrel, snowball, rolling ball on level floor
- for: a boulder or barrels that roll straight ahead, also on a level floor
- brings: the rolling sound and a shake; it kills Lara and sets off heavy triggers. It stops at a step up. An
  antitrigger puts one that has stopped back to its start.
- needs: a trigger
- ocb: 0; 1 makes it silent
- place: facing down the corridor
- stand: no, solid; it kills while it rolls

### SPIKY_WALL
- wish: closing walls, wall of spikes, crushing wall, moving wall
- for: a wall of spikes that closes in
- brings: its sound and the damage; it kills enemies, breaks breakable static meshes, and stops at a wall, a step or
  another spiky wall
- needs: a trigger
- ocb: the speed in units for each frame, 0 is 8
- stand: no, solid

### SPIKY_CEILING
- wish: ceiling comes down, crushing ceiling, spikes from above
- for: a ceiling of spikes that comes down
- brings: its sound and the damage; it stops at the floor and stays there
- needs: a trigger
- ocb: the speed in units for each frame, 0 is 5
- stand: no, solid

### SWINGING_SANDBAG, SWINGING_BOX, SWINGING_SPIKE_BAG, SWINGING_IRON_ANCHOR
- wish: swinging weight, pendulum, sandbag, anchor
- for: a weight that swings
- brings: the swing; it pushes Lara and hurts her by the OCB
- needs: a trigger, and an OCB: with 0 it hurts nobody
- ocb: the damage for each touch
- stand: no, only the weight is solid

### SWINGING_BLADE, OVERHEAD_PULLEY_HOOK, FIRE_PENDULUM
- wish: swinging blade, axe, hook, pendulum, fire pot
- for: something sharp, heavy or burning that swings
- brings: the swing and the damage. FIRE_PENDULUM has its own flame and light and sets her alight.
- needs: a trigger
- stand: no

### SETH_BLADE
- wish: timed blades, blade corridor, blades one after another
- for: blades that strike at a rhythm, several with different numbers for a corridor
- brings: a deadly strike
- needs: a trigger
- ocb: 0 one strike. Above 0 it strikes again after so many frames. Below 0 one strike after so many frames.
- stand: no, solid

### CATWALK_BLADE, PLINTH_BLADE, BIRD_BLADE, MOVING_BLADE, SPIKEBALL, FLOOR_4BLADES, CEILING_4BLADES, CHAIN, PLOUGH
- wish: blade, blades, chain, plough, spike ball, machine trap
- for: machines of blades and spikes that strike while they are on
- brings: the strike and the damage, only in the moments it strikes
- needs: a trigger
- ocb: only CHAIN reads one: 0 hurts less, any other number more
- stand: no, solid

### WALL_MOUNTED_BLADE, ROTATING_KNIFE_DISK, STATUE_WITH_BLADE
- wish: blade from the wall, knife wheel, statue with a sword
- for: a blade out of a wall, a wheel of knives, a statue that slashes
- brings: the strike and the damage, only while it strikes
- needs: a trigger
- stand: no, solid

### TURNING_WALL_BLADE, TURNING_CEILING_BLADE, DRILL_BIT, SPIKED_FRAME
- wish: turning blades, drill, spiked frame, machine
- for: turning blades, a drill or a frame with spikes
- brings: the damage while it runs
- needs: a trigger
- stand: no; while it is off she even passes through, solid while it runs

### CIRCULAR_SAW, ROLLING_SPINDLE, SLICER_DICER, STARGATE
- wish: saw, rolling blade, rolling drum, ring of blades, circle of blades
- for: a saw, a drum of blades that rolls to and fro, a blade on a large circle, a ring of blades
- brings: their sounds and heavy damage; CIRCULAR_SAW kills
- needs: a trigger. SLICER_DICER does not stop by an antitrigger.
- ocb: only SLICER_DICER reads one: the angle at which it starts
- stand: no

### SLAMMING_DOORS
- wish: slamming doors, crushing doors, jaws
- for: two halves that slam together and crush her
- brings: the damage
- needs: a trigger
- stand: no, solid

### SQUISHY_BLOCK_HORIZONTAL, SQUISHY_BLOCK_VERTICAL, HEAVY_STAMPER, HAMMER, ROME_HAMMER
- wish: crusher, press, stamper, hammer, crushing block
- for: a block, a press or a hammer that crushes her
- brings: the damage; the vertical block rumbles for 2 seconds before it falls, and HEAVY_STAMPER shakes the camera
- needs: a trigger
- ocb: SQUISHY_BLOCK_HORIZONTAL: the speed, 0 plays its animation in place. HAMMER: 0 runs all the time, 3 one strike
  for each trigger, 4 a strike every 2 seconds.
- stand: no, solid

### FALLING_SPIKES, DAMOCLES_SWORD
- wish: falling spikes, icicle, sword from the ceiling, falls on her
- for: something sharp that falls when Lara comes near
- brings: the fall when she is within 1.5 sectors, a shake, the damage
- needs: a trigger that arms it before she is there
- place: under the ceiling
- stand: no, solid

### FALLING_CEILING, FALLING_SANDBAG
- wish: falling ceiling, falling rock, falling load
- for: a load that falls at once when it is triggered
- brings: the fall and the damage; it stays where it lands
- needs: a trigger
- place: under the ceiling
- stand: no, solid; it is no floor after it has landed

### THOR_HAMMER_HANDLE
- wish: hammer, thor, falling hammer
- for: a great hammer that falls over
- brings: its head by itself; under the head is death
- needs: a trigger, and THOR_HAMMER_HEAD in the wad. Place only the handle.
- ocb: 0 strikes once, 1 goes back up, 2 strikes again and again
- stand: no, solid

### WRECKING_BALL
- wish: wrecking ball, crane, ball that hunts her
- for: a ball on a rail in the ceiling that follows Lara and drops on her
- brings: its motor, two lights, a shake, death or damage; anchor and chain by itself
- needs: a trigger, WRECKING_BALL_ANCHOR and WRECKING_BALL_CHAIN in the wad, and a level ceiling: it moves only under
  one height
- stand: no, solid

### TUNNEL_BORER
- wish: drill from above, borer
- for: a great drill that comes down until it meets the floor
- brings: its sound; it hurts her at a touch, also before it runs
- needs: a trigger. It stops for good at the floor.
- stand: no, solid

### FAN, LARGE_FAN, AIRPLANE_PROPELLER
- wish: fan, propeller, deadly fan
- for: a fan that kills
- brings: death at a touch while it turns. The engine adds no sound; its animation may have one.
- needs: a trigger
- stand: no; while it is off she even passes through

### PROPELLER_H, PROPELLER_V
- wish: wind, stream of air, updraft, fan that blows
- for: a stream of air that pushes Lara: H along the way it faces, V up or down
- brings: the push and dust, no harm and no sound
- needs: a trigger
- ocb: how many sectors it reaches, below 2 is 3
- stand: no, she passes through

### COG
- wish: gear, cog wheel, machine for looks
- for: a cog wheel that turns
- brings: a little damage at a touch while it turns
- needs: a trigger
- ocb: 2 hides it while it is off
- stand: no, solid

### JOBY_SPIKES
- wish: turning spikes, spike column
- for: a column of turning spikes that grows from the floor to the ceiling
- brings: its sound and damage
- needs: a trigger
- stand: no, she passes through and is hurt

### MINE
- wish: mine, mine field, hidden mine
- for: a mine in the ground
- brings: with an OCB other than 0 it kills her at a touch and cannot be seen; with 0 it is only the model of a mine,
  and a trigger makes it burn and explode
- needs: nothing for the hidden one
- ocb: 1 hidden and deadly, 0 seen and harmless
- stand: no, she passes through

### TRAIN
- wish: train, subway, runs over
- for: a train that drives through and runs her over
- brings: a light, its sound, death; it is gone where the floor ends
- needs: a trigger
- place: facing the way it drives
- stand: no, it kills her

### GEN_SLOT1, GEN_SLOT3
- wish: special machine
- for: set pieces of the original game with fixed rules; take ANIMATING for one of your own
- brings: GEN_SLOT1 kills near one moment of its animation
- needs: a trigger
- stand: no

## Floors, bridges and blocks

These are the slots that Lara stands on. They are floor and ceiling at once, in the shape of their collision box,
also in mid-air: they need no trigger on the sector, no portal and no second room below. A `pad` trigger does not
feel her on them. No other slot is a floor.

### BRIDGE_FLAT, BRIDGE_TILT1 to 4
- wish: bridge, plank, walkway, thin floor in mid-air, slanted bridge, catwalk
- for: a bridge or a plank that is always there, level or slanted
- brings: a floor on top and a ceiling below
- needs: nothing: no trigger
- place: the top of its collision box is the floor. The number of a TILT is how many clicks it rises over its length.
- stand: yes, always

### TRAPDOOR1 to 3
- wish: trapdoor, floor that opens, hatch, open the floor, fall through
- for: a floor that opens when a trigger says so
- brings: the floor, and its sound from its animations
- needs: a trigger; an antitrigger or the end of a timer closes it again
- ocb: 0; negative: a trigger never opens it
- stand: yes, while it is closed

### FLOOR_TRAPDOOR1 to 2, CEILING_TRAPDOOR1 to 2
- wish: hatch, trapdoor she opens by hand, attic, cellar door
- for: a hatch that Lara opens herself: in the floor from its edge, in the ceiling by a jump from below
- brings: the floor, a camera while it opens
- needs: nothing; no trigger
- place: she opens a floor hatch from 2.5 clicks beside its middle. A ceiling hatch hangs about 4 clicks above the
  ground she jumps from, measured from her feet in the jump.
- stand: yes, while it is closed

### FALLING_BLOCK, FALLING_BLOCK2
- wish: falling tile, breaking floor, floor that breaks under her, collapsing floor
- for: a tile that breaks away under Lara
- brings: the crumbling with its sounds, about 2 seconds after she steps on it; then it is gone for good
- needs: nothing with OCB 0. With another OCB a trigger.
- ocb: 0 when she steps on it, or by a trigger. Above 0 only by a trigger, after so many frames.
- place: the origin is the height she walks on. Below it must be a way down.
- stand: yes, until it falls

### CRUMBLING_FLOOR
- wish: falling platform, platform that drops, sinking slab, collapsing floor
- for: a platform that shakes and drops in one piece
- brings: the shaking, the fall; the wreck stays below. No sound from the engine.
- needs: nothing with OCB 0 or above. With a negative OCB a trigger.
- ocb: the delay in frames, 0 is 36; negative: only a trigger starts it, after so many frames
- stand: yes, until it falls; the wreck is no floor

### RAISING_BLOCK1 to 4
- wish: moving floor, block that rises, step that comes up, floor that rises, pillar that rises, lift
- for: a block that grows out of the floor, as a step or to close a way
- brings: the movement of about 2 seconds with its sound; it sinks again after an antitrigger
- needs: a trigger
- ocb: 0; any other number shakes the camera; not a negative one: it would not grow
- place: on the floor, where it is flat before it rises
- stand: yes, its floor follows its height

### EXPANDING_PLATFORM
- wish: moving floor, moving platform, ledge that slides out, platform out of the wall, bridge that extends
- for: a ledge that slides out of a wall
- brings: the movement of about 2 seconds with its sound; it pushes Lara along when she stands in front of it, and
  slides back after an antitrigger
- needs: a trigger
- ocb: 0; above 0 shakes the camera
- place: facing one of the four directions, not slanted
- stand: yes, on the part that is out

### TWOBLOCK_PLATFORM
- wish: moving floor, moving platform, lift, elevator, platform that rises, rising platform, sinking under her weight
- for: a platform that rises once and stays up
- brings: the movement with its sound
- needs: a trigger. An antitrigger only stops it, it does not go down again.
- ocb: the clicks it rises x 16, plus the speed from 1 to 15: 132 is 8 clicks at speed 4. 0 does not rise: it sinks
  half a click under her weight and comes back.
- stand: yes

### PUSHABLE_OBJECT_CLIMBABLE1 to 10
- wish: block to push, crate to push, pushable, pull a block, block to climb, puzzle with blocks
- for: a block that Lara pushes, pulls, climbs and stacks
- brings: the sounds; where it comes to rest it sets off a heavy trigger. It falls when the floor below it is gone.
- needs: a level floor along its way; for "the block is in its place" a heavy trigger on that sector
- ocb: 0; add 1 when it may be pushed over an edge, 4 when it floats in water, 8 for the animations of the older
  games; negative: it cannot be moved
- stand: yes, while it rests

### PUSHABLE_OBJECT1 to 10
- wish: statue to push, pushable that she cannot climb
- for: something to push and pull that is not climbed, such as a statue
- brings: the same as PUSHABLE_OBJECT_CLIMBABLE1
- needs: a level floor along its way; for "it is in its place" a heavy trigger on that sector
- ocb: 0; add 1 when it may be pushed over an edge, 2 when Lara need not stand in its middle, 4 when it floats in
  water, 8 for the animations of the older games; negative: it cannot be moved
- stand: no, solid. To climb or stand on it take PUSHABLE_OBJECT_CLIMBABLE1.

## Doors

### DOOR_TYPE1 to 30
- wish: door, gate, open a door, portcullis, crowbar door, winch gate
- for: a door or a gate that a trigger opens
- brings: its sound from its animations. While it is closed the sector behind it is wall for Lara and enemies, in
  both versions of a flip room.
- needs: a trigger, best from a switch, a key hole or a pickup: `build.door` makes both. No trigger with OCB 2.
- ocb: 0 a trigger opens it. 2 Lara opens it with the crowbar, once. 1 a COG_SWITCH winds it up, and a trigger never
  opens it.
- place: on the sector in front of the opening, against it: it closes the sector it faces away from her
- stand: no, solid

### PUSHPULL_DOOR1 to 4, KICK_DOOR1 to 4, DOUBLE_DOORS1 to 4
- wish: door she opens by hand, push a door, kick a door, double door, wooden door
- for: a door that Lara pushes, pulls or kicks open herself
- brings: her animation; it opens once and stays open. DOUBLE_DOORS open from one side only.
- needs: nothing. No trigger: one would open the way without moving the model.
- stand: no, solid

### UNDERWATER_DOOR1 to 4
- wish: door under water, hatch under water
- for: a door that Lara opens while she swims
- brings: her animation; it opens once
- needs: water; no trigger
- stand: no, solid

### BREAKABLE_WALL
- wish: break a wall, weak wall, kick through a wall
- for: a weak wall that Lara breaks through with Action
- brings: her animation; the way is closed until then
- needs: nothing
- stand: no, solid

### SEQUENCE_DOOR1, SEQUENCE_SWITCH1 to 3
- wish: combination lock, press buttons in the right order, code
- for: a door that opens when three buttons are pushed in the right order
- brings: the test of the order; a wrong one resets the buttons
- needs: one of each of the three switches with OCB 0, 1 and 2, and the door
- ocb: the order at the door: 0 is 0-1-2, 1 is 0-2-1, 2 is 1-0-2, 3 is 1-2-0, 4 is 2-0-1, 5 is 2-1-0
- stand: no, solid

### LIFT_DOORS1 to 2
- wish: elevator doors
- for: the doors of an elevator
- brings: the movement of the model; the model itself does not stop her
- needs: a trigger
- stand: no

### STEEL_DOOR
- wish: steel door
- for: nothing to build with: no trigger opens it. Take DOOR_TYPE1.
- brings: a model that pushes Lara away
- needs: nothing; it never opens
- stand: no, solid

## Switches

### SWITCH_TYPE1 to 16
- wish: switch, lever, button, wall switch, valve, open a door
- for: a lever, a button or a valve on a wall
- brings: her animation and the sound of its own animation. With a timer in the trigger it goes back by itself when
  the time is up.
- needs: a trigger of the type `switch` on its sector: first the switch, then what it works
- ocb: how she uses it: 0 large lever, 1 small lever, 2 small button, 3 large button, 4 giant button, 5 valve, 6 hole
  in the wall, 7 custom (by `SetItemFlags`). Any other number is an animation of hers, and the next one is for
  switching off. 3 and 4 work once, unless the trigger has a timer. Negative: she cannot use it. The OCB must fit the
  model.
- place: in the sector in front of the wall, facing it, on the floor height she stands on. Only 3 works under water.
- stand: no, solid

### WALL_SWITCH1 to 2
- wish: underwater switch, underwater lever, switch under water
- for: a lever on a wall under water
- brings: her animation; each pull turns it over
- needs: a trigger of the type `switch` on its sector
- stand: no

### CEILING_SWITCH1 to 2
- wish: ceiling switch, pull chain, rope to pull from above
- for: a handle in the ceiling that she pulls, swimming or with a jump
- brings: her animation and a camera; it works once and stays pulled
- needs: a trigger of the type `switch` on its sector. Not for a door on a timer: she could be locked out for good.
- stand: no

### JUMP_SWITCH
- wish: jump switch, switch high up, lever high on the wall
- for: a lever high on a wall that she reaches with a jump
- brings: her animation; with a timer in the trigger it goes back by itself
- needs: a trigger of the type `switch` on its sector
- stand: no, she passes through

### LEVER_SWITCH
- wish: floor lever, big lever, rail switch
- for: a large lever on the ground that she pushes over
- brings: her animation; from the other side she pushes it back
- needs: a trigger of the type `switch` on its sector. Not for a door on a timer: the lever stays where it is.
- stand: no, solid

### PULLEY
- wish: pulley, pull a rope, pull several times, chain hoist
- for: a rope that she pulls, once or several times
- brings: her animation; with a timer in the trigger it goes back
- needs: a trigger of the type `switch` on its sector
- ocb: how many pulls, 0 is one; not negative: its trigger would never go off
- stand: no, solid

### COG_SWITCH
- wish: winch, crank, wind up a gate, turn a wheel to raise a door
- for: a wheel that she turns to wind up a door, which sinks when she lets go
- brings: her animation
- needs: a DOOR_TYPE with OCB 1 as the first thing after it in the `switch` trigger on its sector
- ocb: 0; with any other number she can turn it without a door
- stand: no, solid

### AIRLOCK_SWITCH
- wish: valve wheel, airlock, turn a wheel
- for: a wheel that she turns once
- brings: her animation; it turns one way only
- needs: a trigger of the type `switch` on its sector
- stand: no, solid

### CROWBAR_SWITCH
- wish: crowbar lever, switch with a crowbar
- for: a switch that needs the crowbar
- brings: her animation
- needs: a trigger of the type `switch` on its sector, and a CROWBAR_ITEM that she finds before
- stand: no, solid

### SHOOT_SWITCH1 to 4
- wish: target to shoot, shoot a switch, bell, shoot to open
- for: something that she shoots to set off something else
- brings: SHOOT_SWITCH1 breaks when it is shot; it works once
- needs: a trigger of the type `switch` on its sector. It sets off objects only, no camera and no flip map.
- stand: no, she passes through

### FUSEBOX_SWITCH
- wish: fuse box, shoot the electricity off, sparks
- for: a fuse box that she shoots
- brings: a blast, sparks, a flickering light and a crackle for 10 seconds
- needs: a trigger of the type `switch` on its sector. It sets off objects only, no camera and no flip map.
- stand: no, solid

### CROWDOVE_SWITCH
- wish: switch to dive at, bird statue
- for: a statue that she jumps at and breaks
- brings: her animation; it breaks with its sound
- needs: a trigger of the type `switch` on its sector
- stand: no, solid

### TURN_SWITCH
- wish: capstan, turn a column
- for: a capstan she walks round. For a gate that she opens by turning, take COG_SWITCH.
- brings: it moves only the first object of its trigger and sets off nothing else; her animation and a scraping sound
- needs: a trigger of the type `switch` on its sector
- stand: no, solid

### MINECART_SWITCH
- wish: track switch, points of a mine cart
- for: a lever that she hits with a wrench from the MINECART
- brings: nothing by hand: she cannot use it on foot
- needs: a MINECART track beside it, and a heavy trigger on its sector
- stand: no, solid

## Keys, puzzles and pickups

### KEY_HOLE1 to 16
- wish: key hole, lock, keyhole, needs a key
- for: a lock that takes the key of the same number
- brings: the inventory at the right key, and her animation; the key is used up
- needs: a trigger of the type `key` on its sector: without one it does nothing. With the type `switch` the hole can
  be used again. KEY_ITEM with the same number somewhere before.
- ocb: 0. Any other number is an animation of hers: above 0 she keeps the key, below 0 the key is used up.
- place: in the sector in front of the wall, facing it, on the floor height she stands on
- stand: no; 1 to 5 are solid, through 6 to 16 she passes

### PUZZLE_HOLE1 to 16
- wish: puzzle hole, socket, put something in, place an artefact, altar
- for: a place that takes the puzzle item of the same number
- brings: the inventory at the right item, and her animation; then it turns into PUZZLE_DONE of the same number
- needs: a trigger of the type `key` on its sector, PUZZLE_ITEM of the same number somewhere before, and PUZZLE_DONE
  of that number in the wad. With the type `switch` the piece can be taken out again.
- ocb: 0; a negative number is the animation she plays; 999 when the filled one should not be solid
- place: against the wall or free, facing as she stands before it
- stand: no, solid

### PUZZLE_DONE1 to 16
- wish: filled puzzle hole
- for: the filled hole, which the game puts in place of PUZZLE_HOLE by itself; do not place it
- brings: nothing when you place it, it is decoration then
- needs: to be in the wad for each PUZZLE_HOLE of its number
- stand: no, solid

### KEY_ITEM1 to 16, PUZZLE_ITEM1 to 16, KEY_ITEM*_COMBO*, PUZZLE_ITEM*_COMBO*
- wish: key, puzzle item, artefact, gem, find an item, two halves
- for: what Lara finds and uses at the hole of the same number
- brings: the two COMBO halves of a number are joined to it in the inventory; it is taken with Action. No light and
  no sound: a model that glows needs a light of the room.
- needs: the hole of the same number. A `pickup` trigger, when taking it should set off something: then add 64 to the
  OCB.
- ocb: counts for every pickup. 0 drops to the floor below when the level starts and leans with the slope. 1 sits in
  a hole in a wall. 2 is prised off with the crowbar, which must be in the inventory. 3 lies on a high, 4 on a low
  pedestal and keeps its height. 5 is hidden until a trigger names it, and is then where it was placed. 6, 7, 8 lie
  on the ground, on a high, on a low pedestal and are animated once a trigger switches them on. 9 is prised out of
  the wall without a crowbar, and is the crowbar then. 10 cannot be taken by hand. 11 is taken from the ground but
  keeps the height at which it was placed. Add 64 for a `pickup` trigger, never together with 128. Add 128 for
  ammunition that comes back when Lara has none left of it; any other item with 128 is gone for good.
- place: on furniture not with 0: it would end up inside it. With 0 an item inside a pushable or a raising block goes
  to the floor under it, and one above a bridge lands on the bridge. With 3, 4, 7, 8 and 11 place it at the height of
  the pedestal itself, with 64 added as well: the engine lifts it by the lower edge of its model (`InitializePickup`,
  `Game/pickup/pickup.cpp`). A model whose middle is its origin then sinks into the pedestal in the editor and is
  right in the game; one that looks right in the editor floats in the game.
- stand: no, she passes through

### PICKUP_ITEM1 to 16, EXAMINE1 to 8, PICKUP_ITEM*_COMBO*, EXAMINE*_COMBO*
- wish: quest item, collect items, secret item, note, letter to read
- for: things to find that fit no hole: PICKUP_ITEM to collect, EXAMINE to look at in the inventory
- brings: a script or a `pickup` trigger can react to it; it is taken with Action
- needs: a `pickup` trigger, when taking it should set off something: then add 64 to the OCB
- ocb: as for KEY_ITEM1: 0 on the floor, 3, 4 and 11 keep their height; add 64 for a `pickup` trigger
- stand: no, she passes through

### PISTOLS_ITEM, PISTOLS_AMMO_ITEM, UZI_ITEM, UZI_AMMO_ITEM, SHOTGUN_ITEM, SHOTGUN_AMMO1_ITEM, SHOTGUN_AMMO2_ITEM,
  REVOLVER_ITEM, REVOLVER_AMMO_ITEM, CROSSBOW_ITEM, CROSSBOW_AMMO1_ITEM, CROSSBOW_AMMO2_ITEM, CROSSBOW_AMMO3_ITEM,
  HK_ITEM, HK_AMMO_ITEM, GRENADE_GUN_ITEM, GRENADE_AMMO1_ITEM, GRENADE_AMMO2_ITEM, GRENADE_AMMO3_ITEM,
  ROCKET_LAUNCHER_ITEM, ROCKET_LAUNCHER_AMMO_ITEM, HARPOON_ITEM, HARPOON_AMMO_ITEM
- wish: weapon, gun, ammunition, ammo, shotgun, uzi, grenade
- for: weapons and their ammunition
- brings: it is taken with Action
- needs: nothing
- ocb: as for KEY_ITEM1: 0 on the floor, 3, 4 and 11 keep their height; add 64 for a `pickup` trigger, or 128 to
  ammunition that comes back when she has none left
- stand: no, she passes through

### SMALLMEDI_ITEM, BIGMEDI_ITEM, FLARE_INV_ITEM, LASERSIGHT_ITEM, SILENCER_ITEM, BINOCULARS_ITEM, COMPASS_ITEM,
  DIARY_ITEM, STOPWATCH_ITEM, CROWBAR_ITEM, HAMMER_ITEM, GOLDROSE_ITEM, PC_LOAD_INV_ITEM, PC_SAVE_INV_ITEM
- wish: medipack, health, flares, crowbar, binoculars, laser sight, equipment, golden rose
- for: health and equipment to find
- brings: it is taken with Action. HAMMER_ITEM and GOLDROSE_ITEM do nothing more: they are for a script.
- needs: nothing; CROWBAR_ITEM for every door, switch and pickup that needs a crowbar
- ocb: as for KEY_ITEM1: 0 on the floor, 3, 4 and 11 keep their height; add 64 for a `pickup` trigger
- stand: no, she passes through

### WATERSKIN1_EMPTY, WATERSKIN1_1, WATERSKIN1_2, WATERSKIN1_3, WATERSKIN2_EMPTY, WATERSKIN2_1, WATERSKIN2_2,
  WATERSKIN2_3, WATERSKIN2_4, WATERSKIN2_5
- wish: waterskin, carry water, fill with water, measure water
- for: a small (3 liters) and a big (5 liters) waterskin, for SCALES and ELEMENT_PUZZLE
- brings: she fills it in deep enough water, and pours from one into the other
- needs: water in the level, all sizes of that skin in the wad
- place: place only the empty ones
- stand: no, she passes through

### CLOCKWORK_BEETLE, CLOCKWORK_BEETLE_COMBO1, CLOCKWORK_BEETLE_COMBO2
- wish: clockwork beetle, mechanical scarab
- for: the clockwork beetle that runs ahead and sets off traps; the two COMBO parts are joined in the inventory
- brings: it follows its direction over sectors with the flag for the beetle and sets off their triggers
- needs: sectors with the beetle flag; MAPPER at the end, when it should start the projector
- stand: no, she passes through

### SEARCH_OBJECT1 to 4, SARCOPHAGUS
- wish: search furniture, cupboard, drawer, shelf, chest, coffin, sarcophagus, treasure chest
- for: furniture that she opens and searches: 1 cabinet, 2 drawers, 3 shelf, 4 chest, and a coffin
- brings: her animation, and it hands her the pickup that lies on the same spot
- needs: a pickup at exactly the same place and height, with OCB 0; no trigger
- stand: no, solid

### STATUE_PLINTH
- wish: put an item on a statue, plinth
- for: a statue that takes a puzzle item and then shows it
- brings: it shows the parts that were hidden and sets off the heavy trigger on its sector
- needs: a trigger on its sector: without one it does nothing. The PUZZLE_ITEM of its OCB somewhere before.
- ocb: the number of the PUZZLE_ITEM, 1 to 16
- stand: no, solid

### SCALES, ELEMENT_PUZZLE
- wish: scales, pour water, element bowls, water fire earth
- for: SCALES want an exact amount of water. ELEMENT_PUZZLE is a bowl that wants water, fire or earth.
- brings: her animation; when it is right it sets off the heavy trigger on its sector
- needs: a waterskin for water; PICKUP_ITEM2 and a lit torch for fire; PICKUP_ITEM1 for earth. A wrong amount in the
  SCALES wakes a dead AHMET.
- ocb: SCALES the liters; ELEMENT_PUZZLE 0 water, 1 fire, 2 earth
- stand: no, solid

### OBELISK, OBELISK_CAGE, MAPPER, RAISING_COG, HIGH_OBJECT1, WHEEL_OF_FORTUNE, GAME_PIECE1 to 3, ENEMY_PIECE,
  GOD_HEAD
- wish: obelisk puzzle, senet, board game, projector
- for: set pieces with fixed rules; for a puzzle of your own take other slots and triggers
- brings: OBELISK is a puzzle of three; winning the board game works on fixed rooms of the original level
- needs: the parts and the rooms of the original
- stand: no

## Ways to move

### ROPE
- wish: rope, swing on a rope, swing over a gap, rope swing
- for: a rope that she jumps to and swings on
- brings: the rope, about 3 sectors long, from the ceiling of its sector down, and its creak
- needs: a trigger: without one it is not there. An easy way is all `codeBits`.
- ocb: 0; -1 hangs rolled up and falls down when it is triggered
- place: in the sector under the ceiling it hangs from. She catches it in the falling half of a jump, with Action
  held, at a point 2 clicks below the top of her head and within an eighth of a sector (5/16 in a jump straight up):
  its end must hang that low.
- stand: no, she hangs on it

### POLEROPE
- wish: pole, climbing pole, slide down a pole
- for: a pole that she climbs and slides down
- brings: her animations and the sliding sound
- needs: nothing; stack several for a long pole
- stand: no, she climbs it

### TIGHT_ROPE
- wish: tightrope, balance over a rope, walk a wire
- for: a rope that she walks over with care
- brings: her balance, but no rope: it cannot be seen
- needs: two of them, one at each end, both facing the way she goes, and a model of a rope between them
- stand: no, she walks it by her own animation

### PARALLEL_BARS
- wish: bar, swing from a bar, horizontal bar, gymnastics
- for: a bar that she swings from and jumps off
- brings: her animations
- needs: nothing
- place: about 3 clicks above her feet at the moment she reaches for it, across the way she jumps
- stand: no, she swings from it

### ZIPLINE_HANDLE
- wish: zip line, cable slide, death slide
- for: a handle that she rides down a cable
- brings: the ride forward and slightly down with its sounds; no cable: it cannot be seen
- needs: a model of the cable; no trigger. A trigger puts the handle back to its start.
- place: facing the way of the ride. She takes hold of it with Action, standing under it.
- stand: no, she rides it

### SPRINGBOARD
- wish: jump pad, spring, throw her up
- for: a plate that throws her up
- brings: the throw
- needs: a trigger that arms it
- place: on the floor: she stands on the floor of the room, not on the plate
- stand: no: the floor of the room under it carries her

### TELEPORTER
- wish: teleport, move Lara elsewhere, warp
- for: putting Lara at another place of the level at once
- brings: the jump there and the camera
- needs: a trigger where she is
- ocb: 0
- place: where she should arrive; she then looks opposite to the way it faces
- stand: no, it cannot be seen

### LADDER_ONE_SIDED, LADDER_DOUBLE_SIDED
- wish: ladder, climb
- for: the look of a ladder. What she climbs is a flag of the sector in front of the wall (`sectors.set-flag`).
- brings: only the model
- needs: a climbable wall behind it
- stand: no

## Vehicles

A vehicle needs no trigger. Its `_LARA_ANIMS` slot must be in the wad (BIGGUN: LARA_BIGGUN_ANIM). Lara gets on with
Action. No vehicle is a floor.

### QUAD, JEEP, MOTORBIKE, SNOWMOBILE
- wish: vehicle, car, drive, quad bike, motorbike, jeep, skidoo, snowmobile
- for: a vehicle on land
- brings: driving, engine sounds, lights; it sets off triggers as she drives, heavy ones too, but QUAD only plain
  ones. Deep water destroys it with her.
- needs: room to turn, slopes without high steps
- place: she gets on from the left or the right, MOTORBIKE from one side only
- stand: no, she drives it

### SPEEDBOAT, RUBBER_BOAT, KAYAK
- wish: boat, ship, motor boat, kayak, rapids
- for: a boat
- brings: driving; it sets off triggers, heavy ones too, but KAYAK only plain ones
- needs: water
- place: on the surface of the water. She gets on from the left or the right, or with a jump into one of the two
  motor boats.
- stand: no, she drives it

### UPV
- wish: underwater vehicle, diving scooter, submarine
- for: a vehicle under water
- brings: driving; it sets off plain triggers and is damaged out of water
- needs: water
- place: she gets on from behind
- stand: no, she drives it

### MINECART
- wish: mine cart, rail ride, track
- for: a ride on a track, with curves, jumps and enemies to hit
- brings: the ride; it sets off plain triggers. Falls, walls and low beams kill.
- needs: a track made of sector flags: the trigger triggerer flag turns left, the beetle flag turns right, both
  together stop it
- place: she gets on from the left or the right
- stand: no, she drives it

### BIGGUN
- wish: mounted gun, cannon, rocket launcher on a stand
- for: a gun on a stand that she fires
- brings: the rockets; it does not move
- needs: nothing
- place: she gets on from behind
- stand: no

## Decoration and helpers

### ANIMATING1 to 128
- wish: moving machine, decoration that moves, animation, statue that moves, anything without a slot of its own
- for: anything that only has to move or to be there: one slot for each model of your own
- brings: it plays its animation while it is on, with the sounds of that animation
- needs: a trigger, when it should move; without one it stands still
- ocb: 0; 2 hides it again after an antitrigger
- stand: no, solid, however flat it looks: raise the floor of the room under it, or take a trapdoor or a platform
  slot

### SMASH_OBJECT1 to 16
- wish: break glass, window to shoot, breakable, shatter
- for: a window or another thing that breaks
- brings: the breaking with its sound; enemies walk round it until then
- needs: a shot for 1 to 8, or an EXPLOSION for all. Never a trigger: that breaks another object of the level
  instead.
- stand: no, solid until it breaks

### CORPSE
- wish: dead body, corpse with flies
- for: a dead body with flies, on the ground or hanging
- brings: the flies. Fish and COMPSOGNATHUS eat from it.
- needs: nothing
- ocb: 0 lies, 1 hangs and falls when it is shot down
- stand: no

### CAMERA_TARGET
- wish: camera looks at, camera target
- for: a point in the room that a camera looks at
- brings: nothing that can be seen
- needs: a trigger target `target` in the trigger of the camera
- stand: no, it cannot be seen

### LARA_START_POS
- wish: start at another place, second start, several ways into a level
- for: another place where Lara starts, when she comes from another level
- brings: nothing that can be seen
- needs: the level end trigger or the script that asks for its number
- ocb: the number that is asked for, not 0
- stand: no, it cannot be seen

### TRIGGER_TRIGGERER
- wish: switch a trigger on, trigger that works only later, block a trigger
- for: holding back the triggers of one sector until something has happened
- brings: nothing that can be seen
- needs: the flag for the trigger triggerer on that sector, and a trigger elsewhere that switches this object on
- place: in the sector whose triggers wait
- stand: no, it cannot be seen

### AI_GUARD, AI_AMBUSH, AI_PATROL1, AI_PATROL2, AI_MODIFY, AI_FOLLOW, AI_X1, AI_X2
- wish: patrol, guard, enemy walks a route, ambush, lead the way, follow
- for: a task for an enemy, when it stands on the same spot as the enemy; or the goal of that task
- brings: AI_GUARD stands watch. AI_PATROL1 walks to and from AI_PATROL2. AI_AMBUSH runs to its goal. AI_FOLLOW goes
  to its goal until it is hit. A heavy trigger at a patrol or ambush goal goes off on arrival.
- needs: an enemy that obeys AI objects (its entry says so); for a way also a goal: AI_PATROL2, or a second AI_AMBUSH
  or AI_FOLLOW
- ocb: the same number at the enemy and at the goal
- place: in the same room as the enemy, less than half a sector from it; the goal on ground it can reach
- stand: no, it cannot be seen

## Enemies, friends and other creatures

An enemy is not in the game before a trigger names it, then it appears where it stands; those that "wait in sight"
are seen before. An antitrigger hides it without killing it. A land creature dies in deep water. It drops the pickup
that lies on the same spot, at the same height. One that obeys AI objects takes its task from an object such as
AI_GUARD. Health is the property `HitPoints`. `pathfinding.reach` tells where it can go.

- stand: no

### WOLF, BEAR, TIGER, LION
- wish: wolf, bear, tiger, lion, animal, predator
- for: land animals that run at Lara and bite
- brings: health: WOLF 6, BEAR 20, TIGER 24, LION 40. They climb one click up and drop two down, no more.
- needs: a trigger
- ocb: only WOLF reads one: 1 starts asleep

### DOG, HUSKIE, DOBERMAN
- wish: dog, guard dog
- for: dogs
- brings: health: DOG 18, HUSKIE 24, DOBERMAN 18. DOG and HUSKIE obey AI_GUARD, AI_PATROL1 and AI_MODIFY.
- needs: a trigger
- ocb: 0 stands, 1 sits or lies and waits; such a DOG waits in sight

### APE, YETI, BIRDMONSTER
- wish: gorilla, ape, yeti, monster, big enemy
- for: strong animals; APE and YETI climb 2 clicks after her
- brings: a hard hit takes 200 of her 1000. Health: APE 22, YETI 30, BIRDMONSTER 200.
- needs: a trigger

### CROCODILE
- wish: crocodile, alligator
- for: a crocodile on land and in water
- brings: 120 damage for a bite, health 36; it obeys AI objects
- needs: a trigger

### RAT, BIG_RAT, SMALL_SPIDER, BIG_SPIDER, SMALL_SCORPION, BIG_SCORPION, BIG_BEETLE
- wish: rat, spider, scorpion, beetle, small enemies
- for: vermin, one by one
- brings: scorpions poison her. SMALL_SPIDER climbs 2 clicks, BIG_RAT swims, BIG_BEETLE flies and wakes when she is
  near. SMALL_SCORPION obeys only AI_GUARD.
- needs: a trigger
- ocb: 0. BIG_SCORPION with 1 begins in a fight with a TROOPS that has OCB 1 in the same room.

### RATS_EMITTER, BATS_EMITTER, LITTLE_BEETLE, LOCUSTS_EMITTER, SPIDERS_EMITTER
- wish: swarm, rats, bats, beetles, locusts, spiders, many small animals
- for: a swarm that pours out of a hole
- brings: the swarm with its sounds; each animal that touches her takes a little health
- needs: a trigger; LOCUSTS in the wad for the LOCUSTS_EMITTER. RATS_EMITTER and SPIDERS_EMITTER do not stop by an
  antitrigger.
- ocb: how many: 20 is a good start, 0 is none (for LOCUSTS_EMITTER 0 is as many as there can be). SPIDERS_EMITTER
  counts in another way: -240 is 10. Try it in the game.
- place: at the hole, facing the way they come out

### BATS_EMITTER_TR3
- wish: bats fly up, harmless bats
- for: a cloud of bats that flies up once, for looks
- brings: the bats and their sound, no damage
- needs: a trigger

### BAT, CROW, EAGLE, HARPY, WASP_MUTANT
- wish: bat, bird, flying enemy, harpy, wasp
- for: enemies that fly
- brings: health: BAT 5, CROW 15, EAGLE 20, WASP_MUTANT 24, HARPY 60. HARPY also throws fire and poisons her. BAT,
  HARPY and WASP_MUTANT obey AI objects.
- needs: a trigger
- place: CROW and EAGLE start sitting on the ground; the others may hang in the air

### SHARK, BARRACUDA, HAMMERHEAD, SCUBA_DIVER, REAPER
- wish: shark, fish that bites, diver, enemy in water
- for: enemies under water
- brings: SHARK bites hard (400 of her 1000), SCUBA_DIVER shoots harpoons. REAPER only swims.
- needs: a trigger and water; SCUBA_HARPOON in the wad for the diver

### FISH_EMITTER
- wish: fish, school of fish, piranha
- for: a school of fish, for looks or as piranhas
- brings: 24 fish; the property `HitPoints` is their number
- needs: a trigger and water
- ocb: the number of the fish mesh; negative: piranhas that bite

### WHALE
- wish: whale, orca
- for: a whale that swims by, for looks; it cannot be hurt
- brings: it swims only while Lara is in the water or in a vehicle
- needs: a trigger and water

### RAPTOR, TYRANNOSAUR, COMPSOGNATHUS
- wish: dinosaur, raptor, t-rex, small dinosaurs
- for: dinosaurs
- brings: TYRANNOSAUR kills with one bite, health 800. RAPTOR 100, COMPSOGNATHUS 10; both obey AI objects.
- needs: a trigger; much room for the TYRANNOSAUR
- ocb: only RAPTOR reads one: 1 lets it jump

### COBRA
- wish: snake, cobra
- for: a snake that sleeps, rises when she comes near and poisons her
- brings: it stays at its place; she cannot aim at it while it sleeps
- needs: a trigger

### WILD_BOAR, HORSE, HORSEMAN
- wish: boar, rider, horse, knight on a horse
- for: a wild boar; a rider who fights from his horse
- brings: WILD_BOAR has health 40 and obeys AI_GUARD. HORSEMAN is thrown off once and goes on on foot.
- needs: a trigger; for the rider also a HORSE
- ocb: the same number for HORSEMAN and HORSE

### MONKEY
- wish: monkey, thief, steals a key
- for: a monkey that steals a medipack or a key; it leaves her alone until she hurts it
- brings: health 8; it obeys AI objects. On AI_MODIFY it takes KEY_ITEM4 and carries it to AI_AMBUSH with OCB 0.
- needs: a trigger, MESHSWAP_MONKEY_MEDIPACK and MESHSWAP_MONKEY_KEY in the wad

### BABOON_NORMAL, BABOON_INV, BABOON_SILENT
- wish: baboon, ape
- for: baboons; BABOON_NORMAL leaves her alone until she hurts it
- brings: 70 damage, health 30; they obey AI_GUARD, AI_PATROL1 and AI_FOLLOW
- needs: a trigger; BABOON_NORMAL in the wad for all three
- ocb: only BABOON_SILENT reads one: how often it comes back after its death

### COWBOY, KOLD, SKATEBOARD_KID, LARSON, PIERRE
- wish: gunman, cowboy, man with a gun, rival
- for: men with guns who only walk; LARSON and PIERRE can flee
- brings: health: COWBOY 150, KOLD 200, SKATEBOARD_KID 125, LARSON and PIERRE 60
- needs: a trigger; SKATEBOARD in the wad for the kid
- ocb: LARSON, PIERRE: 0 can be killed. Another number: he flees when he is hurt, to the AI_AMBUSH with that OCB.

### GOON_SILENCER1 to 3, WORKER_SHOTGUN, WORKER_MACHINEGUN, WORKER_DUAL_REVOLVER, WORKER_FLAMETHROWER, KNIFETHROWER,
  MERCENARY_UZI, MERCENARY_AUTOPISTOLS1 to 2
- wish: thug, worker, gunman, flamethrower, knife thrower, mercenary, man with a gun
- for: men with weapons who walk and do not climb
- brings: health 20 to 60, only WORKER_DUAL_REVOLVER 150. The flame of WORKER_FLAMETHROWER sets her alight. They obey
  no AI objects.
- needs: a trigger; GOON_SILENCER1 in the wad for 2 and 3, MERCENARY_AUTOPISTOLS1 for 2, KNIFETHROWER_KNIFE for the
  knives

### MP_WITH_GUN, MP_WITH_STICK, OILRED, WHITE_SOLDIER, SWAT_GUN, LONDON_MERCENARY, MERCENARY, PUNK,
  TRIBESMAN_WITH_AX, TRIBESMAN_WITH_DARTS, FLAMETHROWER_BADDY
- wish: soldier, police, guard, mercenary, punk, tribesman, islander
- for: guards and fighters who patrol, watch and climb
- brings: health 20 to 40; they obey AI objects. MP_WITH_GUN cannot climb. The darts of the tribesman poison her.
  FLAMETHROWER_BADDY leaves her alone until she hurts him.
- needs: a trigger; DARTS in the wad for TRIBESMAN_WITH_DARTS
- ocb: only PUNK reads one: with a number he carries a burning flare that sets her alight at that hit

### BADDY1, BADDY2
- wish: mercenary, swordsman, ninja, enemy who climbs and jumps
- for: men with an uzi (BADDY1) or a sword (BADDY2) who follow her nearly everywhere
- brings: they climb, jump and swing along ceilings; health 25; they obey AI objects
- needs: a trigger, MESHSWAP_BADDY1 or MESHSWAP_BADDY2 in the wad
- ocb: how he comes in: 0 stands. BADDY1: 1 rolls right, 2 jumps left, 3 ducks, 4 climbs up. BADDY2: 1 jumps right, 2
  rolls left, 3 crouches, 4 climbs up.

### SAS_CAIRO, SAS, SWAT, SWAT_PLUS, GUARD1 to 3, MAFIA, MAFIA2, CHEF
- wish: guard, soldier, sleeping guard, security, cook, commando
- for: guards and soldiers. All but SAS_CAIRO, MAFIA2 and CHEF have a choice of poses at the start.
- brings: health 24 to 40; they obey AI objects. A shot in the head kills SWAT, GUARD1 to 3, MAFIA and MAFIA2.
- needs: a trigger; SWAT or GUARD1 in the wad for GUARD1 to 3, SWAT_PLUS, MAFIA; MESHSWAP_MAFIA2 for MAFIA2
- ocb: SAS, SWAT, SWAT_PLUS, GUARD1 to 3, MAFIA: 0 stands, 1 loads his gun, 2 kicks a door in, 4 sleeps in a chair, 5
  comes down on a rope, 6 leans at a wall, 7 works at a computer, 11 runs

### SNIPER
- wish: sniper, shoots from a window
- for: a man who rises from cover, shoots and hides again
- brings: 100 damage for a shot, health 35; he does not walk
- needs: a trigger
- place: he appears one sector to his side and 2 clicks lower than where you place him: look at it in the game

### SENTRY_GUN, TWIN_AUTO_GUN, AUTO_GUN_VCI
- wish: sentry gun, automatic gun, turret
- for: a gun that shoots by itself
- brings: shots when it sees her. SENTRY_GUN also has a flame and is destroyed only by a shot at its fuel can;
  TWIN_AUTO_GUN has health 28; AUTO_GUN_VCI cannot be destroyed.
- needs: a trigger
- ocb: only SENTRY_GUN reads one: 0 works, 1 is broken

### GUARD_LASER, CYBORG
- wish: heavy guard, robot, cyborg, strong guard
- for: strong guards that ordinary shots do not kill
- brings: GUARD_LASER hits for 250 and dies only by a shot in the head. CYBORG cannot be shot dead: he dies in water.
- needs: a trigger; MESHSWAP_CYBORG in the wad for CYBORG

### SCIENTIST, CIVVY, PRISONER, WINSTON, SAS_DYING, SAS_DRAG_BLOKE, JEAN_YVES, TROOPS, MONK1 to 2
- wish: friend, ally, civilian, monk, soldier who helps, butler, wounded man, people
- for: people who are no enemies until she hurts them. TROOPS and the monks fight her enemies.
- brings: CIVVY, PRISONER, SCIENTIST and TROOPS obey AI objects. WINSTON follows her. SAS_DYING plays a scene and
  then sets off the heavy trigger under him. SAS_DRAG_BLOKE and JEAN_YVES are only figures for a scene.
- needs: a trigger
- ocb: WINSTON: 0 the butler, 1 the one in a uniform who can be shot at

### GUIDE, VON_CROY
- wish: guide, somebody leads the way, companion
- for: a companion who walks ahead and shows the way; VON_CROY also jumps and climbs
- brings: he goes from one AI_FOLLOW to the next and waits for her; at a goal a heavy trigger goes off
- needs: a trigger, and AI_FOLLOW objects with OCB 0, 1, 2 and so on, the first where he stands; MESHSWAP2 in the wad
  for GUIDE

### MUMMY, SKELETON
- wish: mummy, skeleton, undead, only explosives kill
- for: undead that only explosive ammunition kills
- brings: health 15. The shotgun throws a SKELETON back, also over an edge; it jumps, and it obeys AI_GUARD,
  AI_PATROL1 and AI_FOLLOW.
- needs: a trigger; explosive ammunition, an edge or a way past them
- ocb: SKELETON: 0 rises out of the ground, 1 jumps out to the right, 2 to the left, 3 lies in sight and stands up.
  MUMMY: 0 stands with crossed arms, 2 lies in sight and rises when she is near.

### SWORD_GUARDIAN, SPEAR_GUARDIAN, SHIVA
- wish: statue that comes to life, stone guard, living statue
- for: statues that wake and fight
- brings: they wait in sight as statues and cannot be hurt until they wake. Health 80 to 100.
- needs: a trigger; the slot with the same name and `_STATUE` in the wad

### LASERHEAD, LASERHEAD_BASE, LASERHEAD_TENTACLE
- wish: stone head, boss, deadly beam, statue with laser eyes
- for: a stone head that shoots deadly beams
- brings: it dies when both eyes are shot, and then sets off the heavy trigger under it
- needs: a trigger; one LASERHEAD_BASE and eight LASERHEAD_TENTACLE around the head, turned to 0, 45, 90 degrees and
  so on

### GLADIATOR, ROMAN_GOD1, ROMAN_GOD2
- wish: gladiator, roman statue, living statue, boss
- for: a gladiator with a shield; living statues that break apart
- brings: health: GLADIATOR 20, ROMAN_GOD 300. ROMAN_GOD sets off the heavy trigger under it when it dies.
- needs: a trigger; MESHSWAP_ROMAN_GOD1 or MESHSWAP_ROMAN_GOD2 in the wad for the statues
- ocb: ROMAN_GOD: 1 also shoots. GLADIATOR: 1 has another skin.

### CENTAUR_MUTANT, WINGED_MUMMY, GIANT_MUTANT, NATLA
- wish: mutant, centaur, flying mutant, boss
- for: mutants that shoot and explode when they die; NATLA and GIANT_MUTANT are bosses
- brings: health: WINGED_MUMMY 50, CENTAUR_MUTANT 120, NATLA 400, GIANT_MUTANT 500. GIANT_MUTANT can kill at once,
  and sets off the heavy trigger under it when it dies.
- needs: a trigger; PROJ_BOMB in the wad for all but GIANT_MUTANT, PROJ_SHARD also for WINGED_MUMMY and NATLA
- ocb: only WINGED_MUMMY reads one, added up: 1 starts flying, 2 waits until it sees her, 8 has no wings, 16 no
  darts, 32 no bombs

### CLAW_MUTANT, SEAL_MUTANT, HYBRID_MUTANT, LIZARD, BROWN_BEAST, IMP
- wish: mutant, lizard man, beast, imp, goblin
- for: mutants and beasts; SEAL_MUTANT blows gas, CLAW_MUTANT shoots, IMP can throw stones
- brings: health: CLAW_MUTANT 130, SEAL_MUTANT 50, HYBRID_MUTANT 90, LIZARD 36, BROWN_BEAST 100, IMP 12. All but
  LIZARD obey AI objects.
- needs: a trigger; MESHSWAP_IMP and IMP_ROCK in the wad for IMP
- ocb: IMP: 1 climbs in, 2 rolls in, 3 throws stones. SEAL_MUTANT: 1 is only a gas trap.

### BOO_MUTANT
- wish: mutant spits gas
- for: a figure that spits gas when it is triggered; it is no enemy and cannot be shot
- brings: the animation and the gas
- needs: a trigger

### DOPPELGANGER, DOPPELGANGER_ORIGIN
- wish: mirror image, doppelganger, copy of lara
- for: a copy that mirrors her moves and dies only by a fall
- brings: shots at it hurt her. It falls when the floor under it is more than 4 clicks lower than hers, and sets off
  the heavy trigger where it lands.
- needs: a trigger; DOPPELGANGER_ORIGIN in the middle between the two halves of the room
- ocb: the same number for both

### LARA_DOUBLE
- wish: statue of lara, copy
- for: a statue of her: shots at it hurt her
- brings: it does not move
- needs: a trigger

### DRAGON_FRONT, MARCO_BARTOLI
- wish: dragon, boss
- for: a dragon that breathes fire; MARCO_BARTOLI is the scene in which it appears
- brings: health 300. The back of the dragon comes by itself. MARCO_BARTOLI sets off the heavy trigger under him at
  the end of his scene.
- needs: a trigger; DRAGON_BACK, DRAGON_BONE_FRONT, DRAGON_BONE_BACK in the wad; for the scene SPHERE_OF_DOOM, 2 and
  3, and a heavy trigger under him for the DRAGON_FRONT
- ocb: DRAGON_FRONT: 0 dies when its health is gone; 1 she must pull the dagger out of it

### TONY_BOSS, PUNA_BOSS, SOPHIA_LEIGH_BOSS, WILLARD
- wish: boss, fire boss, final fight
- for: bosses, each with its own way to fight
- brings: TONY_BOSS throws fire, wakes within 4 sectors and drops what lies on his spot. PUNA_BOSS sits, strikes with
  lightning and calls the LIZARDs of the room. SOPHIA_LEIGH_BOSS shoots bolts. WILLARD gets up again until she has
  PICKUP_ITEM13 to 16.
- needs: a trigger; TONY_BOSS_FLAME in the wad for TONY_BOSS; LIZARD without a trigger in the same room for
  PUNA_BOSS; for WILLARD a ring of AI_X1 as his way and AI_X2 as junctions in his room
- ocb: SOPHIA_LEIGH_BOSS: 0 fights as others do

### SETHA, DEMIGOD1 to 3, KNIGHT_TEMPLAR, SPHINX, CROCODILE_GOD, INVISIBLE_GHOST
- wish: enemy that cannot be killed, god, knight, sphinx, ghost, run away
- for: enemies to run from
- brings: they cannot be killed, except DEMIGOD2 and DEMIGOD3 with health 200. SPHINX and KNIGHT_TEMPLAR break
  breakable static meshes in their way and set off the heavy trigger there.
- needs: a trigger, and a way out for her
- ocb: only SPHINX reads one: 0 wakes when she is near, 1 at once

### AHMET
- wish: demon, fire demon
- for: a demon that comes back when the water in the SCALES is wrong
- brings: health 80; it obeys AI_GUARD and AI_PATROL1, and sets off heavy triggers wherever it walks
- needs: a trigger

### WRAITH1 to 4, WRAITH_TRAP
- wish: ghost, wraith, spirit, fire ghost, ice ghost
- for: ghosts that chase her and cannot be shot: 1 fire, 2 ice, 3 white, 4 by properties
- brings: 1 and 2 destroy each other, both die in water; 3 dies at a WRAITH_TRAP
- needs: a trigger, and what ends it: water, the other one or the trap
- ocb: WRAITH2: the flip map that is flipped when it dies in water

### HYDRA, LAGOON_WITCH
- wish: hydra, sea monster, water witch
- for: HYDRA heads that bite and spit from their place; LAGOON_WITCH hunts under water
- brings: HYDRA has health 30, LAGOON_WITCH 100 and obeys AI objects
- needs: a trigger; water for LAGOON_WITCH
- ocb: HYDRA: 0, 1 and 2 for three heads side by side

### ATTACK_SUB, GUNSHIP, ENEMY_JEEP, SNOWMOBILE_DRIVER
- wish: submarine, helicopter, enemy vehicle, enemy on a snowmobile
- for: enemies in vehicles
- brings: ATTACK_SUB, GUNSHIP and ENEMY_JEEP cannot be destroyed. SNOWMOBILE_DRIVER brings his own snowmobile; when
  he is dead she can drive it.
- needs: a trigger; TORPEDO in the wad for ATTACK_SUB, GRENADE and a way of AI objects for ENEMY_JEEP, SNOWMOBILE_GUN
  for the driver
- ocb: ATTACK_SUB: the frames between two torpedoes, 0 is 120. GUNSHIP: 1 flies along the other axis.

## No behavior

The engine does nothing with these slots. Do not place them.

- BRIDGE_CUSTOM, SCALING_TRAPDOOR, ONEBLOCK_PLATFORM, LIFT, LIFT_TELEPORTER, PORTAL, KILL_ALL_TRIGGERS, GEN_SLOT2,
  GEN_SLOT4
- BURNING_ROOTS, ELECTRIC_FENCE, ROLLINGBARREL, SPIKY_FLOOR, UNDERWATER_MINE, FISHTANK, PLANET_EFFECT, BUTTERFLY,
  STEAM_LASERS
- FLOOR_LASERS, VEHICLE_SMASHABLE_FLOOR, VEHICLE_SMASHABLE_WALL, LIGHTING_CONDUCTOR, MINE_DETECTOR, XRAY_CONTROLLER,
  MAP
- SECRET_MAP, SETH_DOOR, HORUS_STATUE, CHAFF, SAS_CAPTAIN, WASP_MUTANT_EMITTER, MUTANT2, WILLOWISP

## Used by the engine itself

Do not place these. Keep them in the wad when the object they belong to is used.

- FLAME, DARTS, DISK, THOR_HAMMER_HEAD, WRECKING_BALL_ANCHOR, WRECKING_BALL_CHAIN, SKATEBOARD, KNIFETHROWER_KNIFE
- SCUBA_HARPOON, TONY_BOSS_FLAME, PROJ_SHARD, PROJ_BOMB, IMP_ROCK, LASER_BOLT, LOCUSTS, SNOWMOBILE_GUN, DRAGON_BACK
- DRAGON_BONE_FRONT, DRAGON_BONE_BACK, SPHERE_OF_DOOM, SPHERE_OF_DOOM2, SPHERE_OF_DOOM3, SPEAR_GUARDIAN_STATUE,
  SWORD_GUARDIAN_STATUE
- SHIVA_STATUE, BOSS_SHIELD, BOSS_EXPLOSION_SHOCKWAVE, BOSS_EXPLOSION_RING, CROSSBOW_BOLT, GRENADE, ROCKET, HARPOON,
  TORPEDO, BUBBLES
- FLARE_ITEM

# TRX

These entries hold for TR1X, TR2X and TR3X. The heading gives the name that TRX uses, the line "slots" the number of
the slot in a level of each game. There is no OCB; named properties do that job.

## The start of the level

### lara
- slots: TR1 0; TR2 0; TR3 0
- wish: start, start point, begin, spawn, player, lara
- for: the place where the level starts, and the direction in which Lara looks
- brings: Lara herself, with the shape of the slot in the wad
- needs: one in each level. `objects.move-lara` moves the one that is there.
- place: on the floor of a sector she can stand on
- stand: no

## Fire, smoke, water and light

### flame_emitter
- slots: TR1 179; TR2 253
- wish: fire, flames, burning, torch flame, brazier, campfire, fireplace, heat
- for: a burning flame on a floor, a torch or a brazier
- brings: its own fire sound and a flickering light (the player can turn the light off), burns Lara when she comes
  near. Do not add a sound source.
- needs: a trigger, or all five code bits to burn from the start. The wad must hold the flame sprites.
- stand: no, she burns

### flame_emitter_big, flame_emitter_small, flame_emitter_jet
- slots: TR3 330-332
- wish: fire, flames, burning, torch flame, brazier, campfire, gas jet, heat
- for: a flame: a big fire, a small flame that does not hurt, a jet that bursts
- brings: its own fire sound and a flickering light (the player can turn the light off). The big one and the jet burn
  Lara when she comes near, the small one does not. Do not add a sound source.
- needs: a trigger, or all five code bits to burn from the start
- stand: no; the big one and the jet burn her, the small one lets her through

### flame_emitter_side
- slots: TR3 333
- wish: flamethrower, fire from the wall, fire trap, burst of fire
- for: a trap: bursts of fire that shoot sideways, with a pause between them
- brings: its own fire sound and a light; it burns Lara when a burst reaches her
- needs: a trigger. The property "interval" is the pause between the bursts in seconds.
- stand: no, she burns

### fire_head
- slots: TR3 282
- wish: dragon head, fire breathing statue, fire trap, stone head
- for: a stone dragon head that breathes fire
- brings: its own sound and light; it burns Lara in front of it
- needs: a trigger. The property "blow_time" is how many seconds it blows.
- stand: no, solid

### ember_emitter
- slots: TR1 177; TR2 251; TR3 317
- wish: lava, sparks, volcano, embers, glowing
- for: glowing drops that jump out of lava
- brings: its own sound of bubbling lava. Each drop hurts Lara a little.
- needs: a trigger
- stand: no, she passes through

### smoke_emitter_white, smoke_emitter_black, steam_emitter, gas_emitter_green
- slots: TR3 334-337
- wish: smoke, steam, chimney, exhaust, gas, fog from a pipe
- for: a cloud of white or black smoke, of steam or of green gas
- brings: only the look; no sound and no harm
- needs: a trigger. Add a sound source when it should hiss.
- stand: no, she passes through

### waterfall_mist
- slots: TR1 170; TR2 244; TR3 305
- wish: waterfall, spray, mist, water sound, splash
- for: the spray at the foot of a waterfall
- brings: the spray. In TR2X and TR3X also the sound of a waterfall, in TR1X no sound.
- needs: a trigger. The falling water itself is an animated texture on a wall or on a thin room.
- place: at the height of the water, where the falling water meets it
- stand: no, she passes through

### electrical_light, pulse_light, beacon_light, red_light, green_light, blue_light, amber_light, white_light
- slots: TR3 319, 321, 322, 324-328
- wish: flickering light, lamp, neon, pulsing light, beacon, colored light, broken lamp
- for: a light that flickers, pulses or blinks, or that is only on while triggered
- brings: light on the walls around it, no model and no sound
- needs: a trigger. A light that is always on and never changes is a normal light of the room.
- stand: no, nothing to see

### strobe_light
- slots: TR3 318
- wish: alarm, warning light, rotating light, siren
- for: a turning alarm light with a siren
- brings: a light that turns and the sound of an alarm
- needs: a trigger. With the property "requires_alarm_active" it also waits for an alarm, for example of a laser.
- stand: no, she passes through

### earthquake
- slots: TR1 183; TR2 264; TR3 365
- wish: earthquake, shaking, collapse, rumble, tremor
- for: shakes the camera with a rumble
- brings: the shaking and the sound. It may also start flames and falling ceilings, unless the property
  "trigger_items" is false.
- needs: a trigger; an antitrigger ends it
- stand: no, nothing to see

### lightning_emitter
- slots: TR1 46
- wish: lightning, electric ball, electricity, shock
- for: a trap: lightning that strikes Lara near it
- brings: 400 damage for a hit. While it strikes, it flips flip map 0.
- needs: a trigger. Keep flip map 0 free of anything else.
- stand: no

### lava_wedge
- slots: TR1 180
- wish: flowing lava, lava stream, chase
- for: a wall of lava that flows forward and kills
- brings: it moves straight on until the floor changes its height; a touch kills Lara
- needs: a trigger; a flat floor in its way
- stand: no, she burns

## Traps

### spikes
- slots: TR1 37; TR2 59; TR3 87
- wish: spikes, pit, punji, deadly floor
- for: spikes for the floor of a pit
- brings: a fall onto them kills, running through them hurts, walking is safe. No sound of their own.
- needs: no trigger
- stand: no, she passes through

### falling_block_1 to 3
- slots: TR1 35; TR2 55, 57; TR3 83
- wish: collapsing floor, crumbling floor, breaking floor, falling tile
- for: a floor tile that gives way under Lara
- brings: it shakes and falls when she stands on it. A model whose animation has the shaking state comes back when
  its trigger ends. One without that state breaks two seconds after she steps on it and is gone.
- needs: a trigger on its sector that is aimed at it; a heavy trigger drops it without her. A model without the
  shaking state needs no trigger, unless the property "requires_heavy_trigger" is true. Leave a room or a pit below
  it.
- place: at the height of the floor on which she should walk
- stand: yes, until it falls

### falling_ceiling_1, falling_ceiling_2
- slots: TR1 53, 54; TR2 79; TR3 107
- wish: falling ceiling, falling rock, collapse, cave in
- for: a piece of the ceiling that falls on Lara
- brings: 300 damage while it falls onto her
- needs: a trigger where she should be hit. It goes back up when the trigger ends.
- place: at the ceiling
- stand: no

### rolling_ball_1 to 4
- slots: TR1 38; TR2 60, 83, 101; TR3 88, 89
- wish: boulder, rolling ball, rolling stone, barrels, snowball, chase
- for: a boulder, or drums, that rolls down a slope and kills
- brings: it kills Lara when it rolls over her, and it sets off heavy triggers on its way
- needs: a trigger a few sectors ahead of it, and a way that goes down in the direction that it faces
- stand: no

### dart_emitter, disc_emitter, poison_dart_emitter
- slots: TR1 40; TR2 62; TR3 91
- wish: darts, arrows, dart trap, disc, blowpipe, shooting wall
- for: a trap in a wall that shoots darts or discs
- brings: it shoots again and again while triggered
- needs: a trigger; the slot of the thing it shoots (dart, disc or poison dart) in the wad
- place: against the wall, facing into the room
- stand: no, solid

### swinging_axe, pendulum_1, pendulum_2
- slots: TR1 36; TR2 58, 96; TR3 86, 121
- wish: pendulum, swinging blade, axe, swinging log, sandbag, timing
- for: a heavy blade, bag or box that swings across the way
- brings: damage as long as it touches Lara (the axe 100, the others 50)
- needs: a trigger; it stops when the trigger ends
- place: at the point where it hangs, and look with a picture that it swings across the way
- stand: no

### teeth_trap
- slots: TR1 42; TR2 64; TR3 94
- wish: slamming doors, snapping teeth, crushing, jaws
- for: two halves that slam together
- brings: 400 damage when Lara is between them
- needs: a trigger
- stand: no

### damocles_sword
- slots: TR1 43
- wish: hanging sword, falling sword, blade from the ceiling
- for: a sword on the ceiling that falls when Lara comes near
- brings: 100 damage when it hits her
- needs: a trigger
- place: at the ceiling
- stand: no

### thors_handle, thors_head
- slots: TR1 44, 45
- wish: hammer, giant hammer, thor, crushing
- for: a giant hammer that falls on the sector in front of it
- brings: it kills Lara under the head
- needs: a trigger under the head. Place only thors_handle; the engine adds the head. The wad must hold both.
- stand: yes, on the head when it lies down

### blade, killer_statue
- slots: TR2 81, 82; TR3 111
- wish: blade in the wall, knife, cutting statue
- for: a blade in a wall, or a statue, that cuts across the way
- brings: damage while the blade touches Lara (the blade 100, the statue 20)
- needs: a trigger
- place: against the wall, facing into the room
- stand: no

### spinning_blade
- slots: TR2 80; TR3 108
- wish: rolling blade, spinning blade, saw, rolling spindle
- for: a blade that rolls to and fro on the floor between two walls
- brings: 100 damage while it touches Lara; its own sound
- needs: a trigger; a flat straight way with a wall at each end
- stand: no

### power_saw, propeller_1, propeller_2, propeller_3
- slots: TR2 76, 77, 94, 95; TR3 119, 120
- wish: saw, fan, propeller, ventilator, turbine, spinning
- for: a saw, an aircraft propeller, an underwater fan or an air fan that cuts
- brings: damage while it touches Lara; its own sound
- needs: a trigger; it stops when the trigger ends
- stand: no

### spike_wall
- slots: TR2 85; TR3 114
- wish: moving wall, spiked wall, closing in, crushing
- for: a wall of spikes that moves toward Lara
- brings: it moves straight on until it meets a wall, 20 damage for each frame that it touches her
- needs: a trigger; it goes back when the trigger ends. The property "speed" sets how fast it is.
- stand: no, solid

### ceiling_spikes
- slots: TR2 87; TR3 116
- wish: lowering ceiling, spiked ceiling, crushing ceiling
- for: a ceiling of spikes that comes down
- brings: it sinks until it meets the floor, 20 damage for each frame that it touches Lara
- needs: a trigger; it goes back when the trigger ends. The property "speed" sets how fast it is.
- place: at the ceiling
- stand: no

### hook
- slots: TR2 78; TR3 106
- wish: hook, swinging hook, crane
- for: a hook on a rail that swings through the room
- brings: 50 damage while it touches Lara
- needs: a trigger
- stand: no

### icicle
- slots: TR2 84; TR3 113
- wish: icicle, falling ice, ice cave
- for: an icicle that breaks off and falls
- brings: 200 damage; its own sound when it breaks
- needs: a trigger below it
- place: at the ceiling
- stand: no

### mine
- slots: TR2 222
- wish: mine, water mine, explosion, boat trap
- for: a floating mine that blows up a boat above it
- brings: it destroys the boat and kills Lara in it, then sets off the heavy trigger on its own sector and all other
  mines
- needs: a trigger; it is only for the boat of TR2X
- stand: no, solid

### electric_fence
- slots: TR3 292
- wish: electric fence, electricity, live wires, deadly fence
- for: a deadly field of electricity across the way
- brings: sparks; a touch kills Lara at once
- needs: a trigger; an antitrigger turns it off. The fence that is seen is a model or a texture of its own.
- stand: no, she dies

### security_laser_alarm, security_laser_deadly, security_laser_killer
- slots: TR3 66-68
- wish: laser, tripwire, alarm, laser barrier, security
- for: a laser across the way: it raises the alarm, hurts, or kills
- brings: all three set off the heavy trigger on their own sector and raise the alarm for each sentry gun and strobe
  light that its own trigger has started. The deadly one also hurts, the killer one kills.
- needs: a trigger. The timer of the trigger is the number of beams above each other (1 to 7).
- stand: no

### rotating_laser
- slots: TR3 291
- wish: laser, sweeping laser, moving laser
- for: a laser column that glides to and fro over five sectors
- brings: 25 damage for each frame that it touches Lara; a red light
- needs: a trigger; free floor of two and a half sectors before and behind it
- stand: no

### sentry_gun
- slots: TR3 64
- wish: sentry gun, turret, automatic gun
- for: a gun on a stand that shoots at Lara
- brings: 10 damage for each hit, 100 health
- needs: a trigger, and then an alarm from a security laser. With the property "requires_alert" false the trigger
  alone is enough.
- stand: no, solid

### electric_cleaner
- slots: TR3 58
- wish: robot, cleaning machine, patrol machine, electric
- for: a machine that drives its round and kills with electricity
- brings: its own sound and sparks. It stops for good where it meets a heavy trigger.
- needs: a trigger; a flat floor with walls or steps that make its way
- stand: no

### train
- slots: TR3 110
- wish: train, subway, tunnel, tracks
- for: a train that races through a tunnel and kills
- brings: its own sound and light; it drives straight on, and is gone when its way ends
- needs: a trigger; a long straight tunnel in the direction that it faces
- stand: no, it kills her

## Floors, bridges and blocks

### bridge_flat, bridge_tilt_1, bridge_tilt_2
- slots: TR1 68-70; TR2 117-119; TR3 142-144
- wish: bridge, walkway, gangway, planks, crossing
- for: a bridge of one sector: flat, or rising by one or two clicks
- brings: a floor in midair for Lara and enemies
- needs: no trigger, and no opening under it
- place: one item for each sector. Turn a tilted one so that it rises the right way.
- stand: yes

### trapdoor_1 to 3
- slots: TR1 65, 66; TR2 114-116; TR3 139-141
- wish: trapdoor, hatch, opening floor, pit trap
- for: a hatch in the floor that falls open
- brings: a floor while it is closed, also in midair. A block that stands on it falls when it opens. With the
  property "blocks_portal" a closed one also blocks the opening between two rooms.
- needs: a trigger to open it. It closes when the trigger ends.
- place: at the height of the floor
- stand: yes, while it is closed

### drawbridge
- slots: TR1 41; TR2 63
- wish: drawbridge, folding bridge, castle bridge
- for: a bridge that folds down when triggered
- brings: a floor while it is down, a wall while it is up
- needs: a trigger
- stand: yes, while it is down

### movable_block_1 to 4
- slots: TR1 48-51; TR2 67-70; TR3 97-100
- wish: push block, crate to push, puzzle block, movable stone
- for: a block that Lara pushes and pulls
- brings: it can be climbed and stacked, and it sets off the heavy trigger where it comes to rest
- needs: a flat floor of the same height along its way. It does not go through doors or over static meshes.
- place: in the middle of a sector, on the floor
- stand: yes, while it does not move

### sliding_pillar
- slots: TR1 52
- wish: moving pillar, sliding block, column that moves away
- for: a tall pillar that slides out of the way by itself
- brings: it is part of the room like a block
- needs: a trigger; it slides back when the trigger ends
- stand: yes, on its top while it does not move

### lift
- slots: TR2 65
- wish: lift, elevator, moving platform
- for: a cage of two by two sectors that goes down and up
- brings: a floor that carries Lara
- needs: a trigger. While triggered it goes down by the property "travel_distance" (in clicks), and it comes back
  after.
- stand: yes

### springboard
- slots: TR2 86
- wish: springboard, trampoline, jump pad, high jump
- for: a board that throws Lara, or a skidoo, into the air
- brings: a high jump forward when she stands on it
- needs: a trigger, or all five code bits to work from the start
- place: on the floor, in the middle of a sector
- stand: no, it throws her up

## Doors

### door_1 to 8
- slots: TR1 57-64; TR2 106-113; TR3 131-138
- wish: door, gate, locked door, exit, grille
- for: a door that a trigger opens
- brings: a closed door stops Lara and enemies. It closes when the trigger ends.
- needs: a trigger; an opening between two rooms on the wall where it stands. All five code bits make it start open.
- place: on the sector of the opening, turned so that it lies in it. A second one at the same place makes a double
  door.
- stand: no, solid

## Switches

### switch_type_normal, switch_type_small, switch_type_button
- slots: TR1 55; TR2 93, 103, 104; TR3 118, 128, 129
- wish: switch, lever, button, open a door
- for: a lever or a button on a wall that Lara uses
- brings: used again, it turns its targets off. With a timer it goes back by itself.
- needs: a trigger of type switch on its sector that names it, and the thing it opens as a second object
- place: against a wall, facing into the room
- stand: no, solid

### switch_type_uw
- slots: TR1 56; TR2 105; TR3 130
- wish: underwater switch, underwater lever
- for: a lever under water
- brings: used again, it turns its targets off
- needs: a trigger of type switch on its sector that names it; a room with water
- place: against a wall under water
- stand: no, solid

### switch_type_airlock, switch_type_wheel
- slots: TR2 92; TR3 117
- wish: wheel, valve, turn a wheel, airlock
- for: a wheel on a wall that Lara turns
- brings: the wheel of TR2X turns only one way
- needs: a trigger of type switch on its sector that names it
- place: against a wall, facing into the room
- stand: no, solid

### fuse_box
- slots: TR3 373
- wish: fuse box, shoot a switch, electricity box, power off
- for: a box on a wall that Lara shoots
- brings: sparks; it sets off the heavy trigger on its sector when it is shot
- needs: a heavy trigger on its sector for the thing it changes
- place: against a wall
- stand: no, solid

### bell
- slots: TR2 88
- wish: bell, shoot a bell, ring
- for: a hanging bell that Lara shoots
- brings: it swings and sets off the heavy trigger on its sector
- needs: a heavy trigger on its sector
- stand: no

## Keys, puzzles and pickups

### key_hole_1 to 4, puzzle_hole_1 to 4
- slots: TR1 118-121, 137-140; TR2 182-185, 201-204; TR3 213-216, 232-235
- wish: keyhole, lock, puzzle, insert an item, statue slot
- for: a place where Lara uses a key or a puzzle item
- brings: the item is used up. A puzzle hole then shows its "done" model.
- needs: a trigger of type key on its sector that names it, and the item with the same number somewhere in the level.
  For a puzzle hole also the slot "puzzle done" of that number in the wad.
- place: against a wall, facing into the room
- stand: no, solid

### puzzle_done_1 to 4
- slots: TR1 122-125; TR2 186-189; TR3 217-220
- wish: finished puzzle, filled slot
- for: the look of a puzzle hole after the item is in
- brings: the engine puts it there by itself
- needs: nothing; keep it in the wad, do not place it
- stand: no, solid

### pistols_item, shotgun_item, desert_eagle_item, uzis_item, harpoon_gun_item, mp5_item, rocket_gun_item,
  grenade_gun_item, pistols_ammo_item, shotgun_ammo_item, desert_eagle_ammo_item, uzis_ammo_item,
  harpoon_gun_ammo_item, mp5_ammo_item, rocket_ammo_item, grenade_ammo_item, small_medipack_item,
  large_medipack_item, flares_box_item, flare_item, magnums_item, magnums_ammo_item, autos_item, autos_ammo_item,
  m16_item, m16_ammo_item
- slots: TR1 99-106, 108, 109; TR2 152, 157-173; TR3 160-179
- wish: weapon, gun, ammunition, medipack, health, flares, pickup, supplies, reward
- for: a weapon, ammunition, a medipack or flares to pick up
- brings: Lara picks it up with action
- needs: no trigger. In TR3X the wad also needs the menu item of the same name.
- place: on the floor. On a pedestal place it at that height and set the property "pickup_mode": 1 a low and 2 a high
  pedestal. 3 is a hole in the wall, 4 needs the crowbar, 5 lies in a sarcophagus, 6 on the pedestal of the scion.
  With "respawn" it comes back once she has none left.
- stand: no, she passes through

### key_item_1 to 4, puzzle_item_1 to 4, pickup_item_1, pickup_item_2, quest_item_1 to 4, lead_bar_item, scion_item_1
- slots: TR1 114-117, 127, 133-136, 148-150; TR2 178-181, 197-200, 207, 208; TR3 205-208, 224-227, 236, 237, 240-243
- wish: key, puzzle item, pickup, quest item, treasure, secret, reward
- for: a key, a puzzle item or a treasure to pick up
- brings: Lara picks it up with action. A key fits the key hole of the same number, a puzzle item the puzzle hole of
  the same number.
- needs: no trigger. In TR3X the wad also needs the menu item of the same name.
- place: on the floor. On a pedestal place it at that height and set the property "pickup_mode": 1 a low and 2 a high
  pedestal. 3 is a hole in the wall, 4 needs the crowbar, 5 lies in a sarcophagus, 6 on the pedestal of the scion.
  With "respawn" it comes back once she has none left.
- stand: no, she passes through

### secret_1 to 3
- slots: TR2 120, 121, 133
- wish: secret, secret area, dragon statue, hidden reward
- for: the three dragon statues that are the secrets of TR2
- brings: Lara picks one up as a secret
- needs: no trigger
- stand: no, she passes through

### save_crystal_item
- slots: TR1 83; TR3 180
- wish: save, save crystal, checkpoint
- for: a crystal at which the player saves
- brings: how it works follows the settings of the game
- needs: no trigger
- stand: no

### detonator_box
- slots: TR2 227; TR3 295
- wish: detonator, explosion, plunger, blow up
- for: a box with a plunger; Lara needs its key item to press it
- brings: an explosion sound and a shake of the camera
- needs: a trigger of type key on its sector that names it, and its key item in the level
- place: on the floor
- stand: no, solid

### gong
- slots: TR2 226
- wish: gong, ring a gong, temple
- for: a gong that Lara strikes with its hammer
- brings: her own move for it; it works once
- needs: a trigger of type key on its sector that names it, and its key item in the level
- stand: no, solid

### midas_touch
- slots: TR1 128
- wish: midas, turn to gold, golden hand
- for: the hand that turns lead bars into gold, and Lara too when she climbs on it
- brings: action near it opens the inventory for a lead bar
- needs: lead bars in the level
- stand: no, she turns to gold and dies

### scion_item_3, scion_item_4, scion_holder
- slots: TR1 145-147
- wish: scion, artefact, end of the level
- for: the scion on its holder
- brings: scion_item_3 is shot and then sets off the heavy trigger on its sector; scion_item_4 is taken by hand
- needs: a trigger on the sector; take them only for a story with the scion
- stand: no

## Things that break or happen

### smashable_1 to 4
- slots: TR2 72, 73; TR3 101, 102
- wish: window, breaking glass, boarded window, break through
- for: a window or boards that break
- brings: 1 and 4 break by a shot, and by a run of Lara or a vehicle once they are triggered. 2 and 3 break when they
  are triggered. Whole, they block the way.
- needs: a trigger for 2 and 3; none for a window that is shot
- place: on the sector of the opening
- stand: no, solid

### alarm_sound, lara_alarm, ding_dong, clock_chimes, bird_tweeter_1, bird_tweeter_2
- slots: TR2 212, 213, 215, 216, 257, 258; TR3 285, 357, 358
- wish: alarm, siren, doorbell, clock, birds, dripping water, sound
- for: a sound without a picture: alarms, a doorbell, a clock, dripping water, birds
- brings: only the sound (alarm_sound also a light that blinks)
- needs: a trigger. For another sound take a sound source of the editor.
- stand: no, nothing to see

### copter, mini_copter, general, moored_boat, portacabin, area_51_rocket, big_bowl, carcass, gondola
- slots: TR1 162, 182; TR2 24, 66, 71, 228, 259; TR3 38, 312
- wish: helicopter, boat, small submarine, cabin, rocket, bowl, carcass, gondola, story scene
- for: things of one scene: they fly away, fall, pour or sink when triggered
- brings: each plays its one scene. The cabin and the bowl change a flip map (property "flip_slot").
- needs: a trigger
- stand: no

### kill_all_triggered
- slots: TR3 24
- wish: remove enemies, clean up, new part of the level
- for: takes all running enemies and traps out of the level at once
- brings: Lara, pickups, doors, key places, and things that started with all five code bits stay
- needs: a trigger
- stand: no, nothing to see

### cog_1 to 3, moving_bar, animating_1 to 6, animating_ext_1
- slots: TR1 47, 74-76; TR3 349-354, 370
- wish: machine, gears, moving decoration, animation, light shaft
- for: a moving decoration that plays its animation while triggered
- brings: only the look; no harm
- needs: a trigger. An animating slot is free for any model of your own.
- stand: no

### camera_target
- slots: TR1 169; TR2 243; TR3 304
- wish: camera target, look at, point of view
- for: the point at which a camera looks
- brings: nothing that is seen
- needs: a trigger with a camera and this target
- stand: no, nothing to see

### assault_target
- slots: TR3 30
- wish: shooting range, target, practice
- for: a target for shooting
- brings: it falls over when it is hit often enough
- needs: a trigger
- stand: no

### combat_end
- slots: TR2 262
- wish: last fight, end of the level, final battle
- for: ends the level after a last fight with one boss
- brings: when the other enemies are dead it wakes the nearest cult_3, and when that one is dead the level ends
- needs: a trigger; a cult_3 in the level
- stand: no, nothing to see

## Ways to move

### zipline_handle
- slots: TR2 102; TR3 127
- wish: zipline, cable ride, death slide, rope across
- for: a handle on a cable that Lara rides down
- brings: it rides straight on, going down by one part in four, until a wall or a floor stops it. She falls when the
  player lets go of action.
- needs: free air on its way. No trigger for the ride; a trigger brings the handle back to its start. The cable that
  is seen is a model of its own.
- place: at the start, where she can reach it, in the direction of the ride
- stand: no

## Vehicles

### skidoo_fast, skidoo_armed
- slots: TR2 13, 51
- wish: skidoo, snowmobile, vehicle, snow, ride
- for: a snowmobile, the black one with guns
- brings: it drives over snow and jumps from ramps, and sets off heavy triggers
- needs: no trigger; wide ways and slopes that are not too steep
- stand: no, she gets on with action

### boat, rib
- slots: TR2 14; TR3 15
- wish: boat, motorboat, speedboat, vehicle, water
- for: a motorboat, or a rubber boat with an engine
- brings: it drives on water and sets off heavy triggers
- needs: no trigger; a wide water surface
- place: at the surface of the water
- stand: no, she gets on with action

### kayak
- slots: TR3 14
- wish: kayak, canoe, river, rapids, vehicle
- for: a kayak for a river
- brings: the current of the water carries it
- needs: no trigger; a room with water
- place: at the surface of the water
- stand: no, she gets on with action

### quad_bike
- slots: TR3 16
- wish: quad, quad bike, vehicle, desert, ride
- for: a bike with four wheels
- brings: it climbs slopes, jumps gaps and sets off heavy triggers
- needs: no trigger; wide ways
- stand: no, she gets on with action

### mine_cart
- slots: TR3 17
- wish: mine cart, rails, ride, mine
- for: a cart on rails
- brings: it drives by itself; the flags of the sectors tell it where to turn and to stop
- needs: no trigger; mine cart flags on the sectors of the rails
- stand: no, she gets on with action

### mounted_gun
- slots: TR3 18
- wish: big gun, cannon, rocket gun, turret for lara
- for: a gun on a stand that Lara fires herself
- brings: rockets while she sits at it
- needs: no trigger
- stand: no, she gets on with action

### upv
- slots: TR3 19
- wish: underwater scooter, diving, vehicle, underwater
- for: an underwater scooter with harpoons
- brings: light and speed under water
- needs: no trigger; a deep room with water
- stand: no, she gets on with action

## Enemies, friends and other creatures

Health and damage are properties: "max_hit_points" and the ones that end in "_damage". Every enemy needs a trigger.
In TR2X and TR3X it is not in sight until then, in TR1X it stands there and waits.

- stand: no

### wolf, bear, lion, lioness, puma, ape, dog, tiger, huskie, patrol_dog, spider, big_spider, compy, raptor, trex,
  trex_alpha, lizard, cobra, monkey, yeti
- slots: TR1 7, 8, 12-15, 18, 19; TR2 15, 36, 37, 39, 45, 214; TR3 22, 28, 34, 35, 41, 69, 71, 287, 288
- wish: animal, wolf, bear, lion, tiger, dog, ape, spider, dinosaur, raptor, snake, monkey, wild, jungle, cave
- for: a wild animal that hunts Lara on the ground
- brings: its own sounds; it comes close and bites
- needs: a trigger; a floor that it can reach. A trex needs a high and wide room.

### crocodile, alligator, rat, vole, mouse
- slots: TR1 10, 11, 16, 17; TR2 21; TR3 23, 32
- wish: crocodile, rat, water animal, river, sewer
- for: an animal for land and water: crocodile and alligator, rat and vole
- brings: crocodile and rat are the land kinds, alligator and vole the water kinds. In TR1X one turns into the other
  at the water.
- needs: a trigger; for the change both slots in the wad

### bat, crow, eagle, vulture, wasp_mutant
- slots: TR1 9; TR2 38, 47; TR3 27, 29, 44
- wish: bird, bat, eagle, crow, flying, cave, sky
- for: an animal that flies at Lara
- brings: its own sounds
- needs: a trigger; free air to fly

### shark, eel, big_eel, barracuda, orca, diver
- slots: TR2 25-29; TR3 25, 26
- wish: shark, fish, eel, whale, diver, underwater enemy
- for: a creature under water: shark, eels, fish, a killer whale, a diver with a harpoon
- brings: the orca only swims about. The diver shoots.
- needs: a trigger; a deep room with water

### piranhas, tropical_fish
- slots: TR3 338, 339
- wish: fish, shoal, piranha, aquarium, reef
- for: a shoal of 24 small fish; piranhas bite, tropical fish do not
- brings: they swim around their place
- needs: a trigger; a room with water

### bat_emitter
- slots: TR3 347
- wish: swarm of bats, bats fly out, scare
- for: a swarm of bats that flies past
- brings: only the look and the sound
- needs: a trigger

### larson, pierre, skate_kid, cowboy, baldy, cult_1, cult_1a, cult_1b, cult_2, cult_3, worker_1 to 5, bandit_1,
  bandit_2, bandit_2b, tribe_axeman, tribe_pipeman, sthpac_mercenary, rx_worker_1 to 3, swat_1, swat_3, punk_1,
  security_guard, mp_1, mp_2, skidoo_driver
- slots: TR1 27, 28, 30-32; TR2 16-20, 30-34, 48-50, 52; TR3 20, 21, 37, 39, 40, 50, 51, 53, 56, 60, 61, 63
- wish: man, guard, gunman, soldier, thug, cultist, worker, human enemy, tribesman, flamethrower
- for: a human enemy: some shoot, some strike, some throw knives or fire
- brings: he drops a pickup that lies exactly at his place (TR2X, TR3X)
- needs: a trigger; a floor that he can reach. The driver needs a skidoo_armed in the wad.

### mummy, dino_mutant, centaur, atlantean_winged, atlantean_shooter, atlantean_ground, hybrid_mutant, claw_mutant,
  crawler_mutant, dying_mutant, bird_guardian
- slots: TR1 20-25; TR2 46; TR3 31, 42, 45, 46
- wish: monster, mutant, mummy, centaur, creature, atlantis
- for: a monster or a mutant
- brings: the flying and shooting atlanteans take their model from atlantean_winged
- needs: a trigger; for the other atlanteans also atlantean_winged in the wad

### xian_spearman, xian_spearman_statue, xian_knight, xian_knight_statue, centaur_statue, pods, big_pod
- slots: TR1 161, 163, 181; TR2 41-44
- wish: statue comes alive, stone guard, egg, hatching, surprise
- for: a statue or an egg out of which an enemy comes
- brings: the statue breaks and the enemy is there
- needs: a trigger. Place the statue or the egg; the slot of the enemy must be in the wad.

### natla, torso, dragon_front, dragon_back, bartoli, tribe_boss, sophia, tony, willard, shiva
- slots: TR1 33, 34; TR2 22, 23, 40; TR3 36, 49, 57, 70, 73
- wish: boss, dragon, final enemy, big fight
- for: a boss
- brings: much health and its own way to fight. bartoli turns into the dragon.
- needs: a trigger; a wide room. For the dragon place bartoli and keep dragon_front and dragon_back in the wad.

### bacon_lara
- slots: TR1 6
- wish: double of lara, mirror, twin
- for: a double that does all that Lara does, mirrored
- brings: shots at it hurt Lara. It dies when the floor under it is four clicks or more lower than the floor under
  her.
- needs: a trigger; the property "anchor_room": the room whose middle is the point of the mirror. Build the room the
  same on both sides.

### monk_1, monk_2, civilian, prisoner
- slots: TR2 53, 54; TR3 62, 65
- wish: friend, ally, monk, helper, civilian
- for: people who can be on the side of Lara
- brings: they fight when they are attacked
- needs: a trigger. To make them allies the level script names them: `trx.creatures.add_ally` (engine guide,
  "Objects").

### winston, winston_army
- slots: TR2 260; TR3 360, 361
- wish: butler, house, mansion, friend
- for: the butler who follows Lara
- brings: his own sounds; he is no enemy
- needs: a trigger

### raptor_emitter, wasp_mutant_emitter
- slots: TR3 47, 48
- wish: endless enemies, enemies keep coming, nest, spawn
- for: a place from which enemies keep coming
- brings: for the raptors: up to three raptors that lie in the level with an AI modify marker come back here again
  and again. For the wasps the timer of the trigger is how many come.
- needs: a trigger with a timer

### dying_monk
- slots: TR2 256
- wish: dying friend, story, end of the level
- for: a dying man; the level ends when Lara reaches him after the fight
- brings: it waits until the enemies in his room are dead
- needs: a trigger

### ai_guard, ai_ambush, ai_patrol_1, ai_patrol_2, ai_modify, ai_follow, ai_x1 to 3
- slots: TR3 74-82
- wish: patrol, guard a place, ambush, follow, behaviour of enemies
- for: a task for an enemy, when it stands on the same spot as the enemy; or the goal of that task
- brings: ai_guard stands watch. ai_patrol_1 walks to and from ai_patrol_2. ai_ambush runs to its goal, but only once
  the enemy is hurt, or at once with an ai_modify on the same spot. ai_follow goes to its goal until it is hit. A
  heavy trigger at a patrol or ambush goal goes off on arrival.
- needs: an enemy on the same spot; for a way also a goal: ai_patrol_2, or a second ai_ambush or ai_follow
- place: the goal with the same rotation as the first marker, on ground that the enemy can reach
- stand: no, nothing to see

## No behavior

They are only seen, or do nothing by themselves.

- dragon_bones_1, area_51_rocket_support
- slots: TR2 217; TR3 314

## Used by the engine itself

Do not place these. Keep them in the wad when the object they belong to is used.

- player_1, player_2, player_3, player_4, player_5, player_6, player_7, player_8, player_9, player_10, skidoo_track,
  mesh_swap_1, mesh_swap_2, mesh_swap_3, text_box, boat_bits, missile_knife, dragon_bones_2, dragon_bones_3,
  poison_dart, area_51_rocket_blast
- slots: TR1 77-80; TR2 91, 97-100, 123-132, 218, 219, 221, 247; TR3 90, 122-124, 148-156, 313

# TR4

These entries hold for TR4 and TRNG. Where TRNG does more, the next chapter says so. A floor made of an object only
carries Lara on a sector where a trigger names that object as its target. Where rooms lie above each other, that
trigger is on the solid floor of the lowest one. A trigger of type dummy is enough.

## The start of the level

### LARA
- wish: start, start point, begin, spawn, player, lara
- for: the place where the level starts, and the direction in which Lara looks
- brings: Lara herself, with the shape of the slot in the wad
- needs: one in each level. `objects.move-lara` moves the one that is there.
- place: on the floor of a sector she can stand on
- stand: no

## Fire, smoke, water and light

### FLAME_EMITTER
- wish: fire, flames, burning, brazier, campfire, fireplace, gas jet, heat
- for: a big burning fire, or a jet of flame
- brings: its own fire sound and a flickering light; it burns Lara when she comes near. Do not add a sound source or
  a light.
- needs: a trigger
- ocb: 0 a fire. -2 a steady jet of flame. -8 x seconds: a jet that comes and goes with that pause.
- place: at the point where the flames start; the bowl or the wood under it is another object
- stand: no, she burns

### FLAME_EMITTER2
- wish: small fire, torch flame, candle, wall torch, lamp flame
- for: a small flame for a torch or a lamp; with an OCB a flame that runs away
- brings: its own fire sound, with OCB 0 and 2 also a light. The small flame does not burn Lara.
- needs: a trigger
- ocb: 0 a small flame. 2 a flame that moves forward over the floor. A negative number flips the flip map of that
  number once.
- place: at the point where the flame starts
- stand: no, she passes through

### FLAME_EMITTER3
- wish: gas fire, burning field, electric arc, lightning between two points
- for: flames that jump over a square; with an OCB arcs of electricity
- brings: with OCB 0 fire sound, a light, and it burns Lara. With another OCB the sound of electricity.
- needs: a trigger
- ocb: 0 the flames. 2 arcs forward.
- stand: no, she burns

### SMOKE_EMITTER_WHITE, SMOKE_EMITTER_BLACK, STEAM_EMITTER
- wish: smoke, steam, chimney, exhaust, bubbles
- for: a cloud of white or black smoke or of steam
- brings: only the look; no sound and no harm. STEAM_EMITTER under water makes bubbles.
- needs: a trigger. Add a sound source when it should hiss.
- ocb: only STEAM_EMITTER: 8 + 16 x frames blows steam sideways, with pauses that long
- stand: no, she passes through

### WATERFALLMIST
- wish: waterfall spray, mist, water sound
- for: the spray at the foot of a waterfall
- brings: the sound of a waterfall
- needs: a trigger
- place: at the height of the water, where the falling water meets it
- stand: no, she passes through

### WATERFALL1 to 3
- wish: waterfall, falling water, falling sand
- for: a sheet of falling water or sand
- brings: the moving picture; a sound only with the right OCB
- needs: a trigger
- ocb: 0 no sound. 777 the sound of water. 668 the sound of sand, and it hides when its trigger ends. 2 hides when
  its trigger ends.
- stand: no, she passes through

### RED_LIGHT, GREEN_LIGHT, BLUE_LIGHT, AMBER_LIGHT, WHITE_LIGHT, BLINKING_LIGHT
- wish: light, colored light, flickering light, pulsing light, warning light, broken lamp
- for: a light that is on while triggered: red, green, blue, pulsing amber, flickering white, a blinking lamp
- brings: light on the walls around it, no sound
- needs: a trigger. A light that is always on and never changes is a normal light of the room.
- stand: no

### LENS_FLARE
- wish: sun, glare, bright light
- for: the glare of a sun or a strong lamp
- brings: only the look
- needs: no trigger
- stand: no, nothing to stand on

### EARTHQUAKE
- wish: earthquake, shaking, rumble, collapse
- for: shakes the camera with a rumble
- brings: the sound and the shaking; it may light a FLAME_EMITTER in its own room
- needs: a trigger; an antitrigger ends it
- ocb: 0 goes on until its trigger ends. 888 one strong shake of five seconds.
- stand: no, nothing to see

### SPRINKLER
- wish: sprinkler, water spray, put out a fire
- for: a sprinkler that sprays water for twenty seconds
- brings: its own sound; it works once
- needs: a trigger
- place: on the ceiling side of the room; the spray starts almost four clicks above the point where it is placed
- stand: no, she passes through

### LIGHTNING_CONDUCTOR
- wish: lightning rod, electricity, storm
- for: a rod that lightning strikes
- brings: its own sound of electricity; with OCB 1 it kills Lara under it
- needs: a trigger; made for one puzzle, so test it
- stand: no

## Traps

### TEETH_SPIKES
- wish: spikes, spike trap, pit, deadly floor
- for: spikes that shoot out of the floor, a wall or the ceiling
- brings: its own sound. Lara dies when she falls onto them; walking into them hurts.
- needs: a trigger
- ocb: the direction in the lowest four bits (0 is the floor kind). 16 they stay out. 32 they come out once.
- place: on the surface out of which they come. Look with a picture when they come out of a wall.
- stand: no, she passes through

### FALLING_CEILING
- wish: falling ceiling, collapse, falling rock
- for: a piece of the ceiling that falls on Lara
- brings: 300 damage
- needs: a trigger where she should be hit
- place: at the ceiling
- stand: no

### ROLLINGBALL
- wish: boulder, rolling ball, rolling stone, chase
- for: a boulder that rolls down a slope and kills
- brings: its own sound; it follows the slope of the floor
- needs: a trigger; a way that goes down
- place: on the floor at the top of the slope
- stand: no

### DART_EMITTER, HOMING_DART_EMITTER
- wish: darts, arrows, dart trap, blowpipe, shooting wall
- for: a trap in a wall that shoots darts
- brings: a dart about each second, 25 damage for each, its own sound
- needs: a trigger; DARTS in the wad
- ocb: 0; in TRNG the id of a `Customize= CUST_DARTS` line of the script, which sets speed, rhythm and effect of the
  darts
- place: at the wall, facing into the room; the dart starts two clicks above the point where it is placed
- stand: no

### DARTS
- wish: dart, arrow
- for: the dart itself
- brings: the emitter makes it
- needs: nothing; keep it in the wad, do not place it
- stand: no

### CHAIN, PLOUGH, SPIKEBALL, HAMMER, COG, FLOOR_4BLADE, ROOF_4BLADE, BIRD_BLADE, CATWALK_BLADE, MOVING_BLADE,
  PLINTH_BLADE, SETH_BLADE, SPIKEY_FLOOR, STARGATE
- wish: blades, swinging trap, crushing, saw, hammer, chain, machine trap, spinning
- for: moving traps of many kinds that hurt or kill at a touch
- brings: they move and hurt while triggered
- needs: a trigger
- ocb: SETH_BLADE: frames between two cuts, 0 for once. Leave the others at 0.
- place: look at the animation with a picture first, so that it crosses the way
- stand: no

### JOBY_SPIKES, SLICER_DICER
- wish: spinning spikes, big saw, rolling blades
- for: a turning column of spikes, or a wheel of blades
- brings: its own sound; damage while it touches Lara
- needs: a trigger; high rooms, both are large
- stand: no

### SQUISHY_BLOCK1, SQUISHY_BLOCK2
- wish: crushing block, stone falls, moving wall
- for: a block that slides from side to side, or one that falls from above, and crushes
- brings: it kills Lara. The falling one shakes the room first.
- needs: a trigger
- stand: no

### BURNING_FLOOR
- wish: burning floor, burn through, torch puzzle
- for: a wooden floor that Lara sets on fire with a torch
- brings: when it has burned down it flips flip map 0; Lara burns if she stays
- needs: a trigger, a torch that is lit, and flip map 0 for the open floor
- place: on the floor
- stand: no

### MINE
- wish: mine, explosion, mine field
- for: a mine that kills at a touch
- brings: an explosion
- needs: no trigger; the look of the mine is its model
- ocb: 0 only; another number makes it harmless
- place: on the floor
- stand: no, it kills her

### SENTRY_GUN
- wish: sentry gun, turret, automatic gun
- for: a gun that shoots at Lara
- brings: it holds its fire while Lara carries PUZZLE_ITEM5; it breaks when its fuel is shot
- needs: a trigger; an empty number 5 among the puzzle items when it should always shoot
- stand: no, solid

### SMASHABLE_BIKE_WALL, SMASHABLE_BIKE_FLOOR
- wish: break through, vehicle, weak wall, weak floor
- for: a wall or a floor that breaks when Lara drives into it
- brings: its own sound; the wall also sets off the heavy trigger on its sector
- needs: a trigger; Lara must be on a vehicle
- stand: yes, the floor until a vehicle comes; the wall is solid

## Floors, bridges and blocks

### BRIDGE_FLAT, BRIDGE_TILT1, BRIDGE_TILT2
- wish: bridge, walkway, gangway, planks, crossing
- for: a bridge of one sector: flat, or rising by one or two clicks
- brings: a floor in midair
- needs: a trigger of type dummy on the solid floor below it that names the bridge
- place: one item for each sector. Turn a tilted one so that it rises the right way.
- stand: yes, with its trigger

### TRAPDOOR1 to 3
- wish: trapdoor, hatch, opening floor, pit trap
- for: a hatch that falls open when triggered
- brings: closed, it closes the opening between two rooms
- needs: a trigger to open it, and an opening in the floor under it. In midair it is no floor.
- ocb: 0 only; a negative number keeps it shut
- place: exactly at the lowest floor or the highest ceiling of its room, over the opening
- stand: yes, while it is closed

### FLOOR_TRAPDOOR1, FLOOR_TRAPDOOR2
- wish: hatch, trapdoor by hand, cellar
- for: a hatch in the floor that Lara opens by hand
- brings: closed, it closes the opening between two rooms
- needs: an opening in the floor under it, and a trigger on its sector that names it
- place: exactly at the lowest floor of its room, over the opening
- stand: yes, while it is closed

### CEILING_TRAPDOOR1, CEILING_TRAPDOOR2
- wish: hatch in the ceiling, attic, pull down
- for: a hatch in the ceiling that Lara pulls open with a jump
- brings: closed, it closes the opening between two rooms
- needs: an opening in the ceiling above it, and a trigger on its sector that names it
- place: exactly at the highest ceiling of its room, under the opening
- stand: yes, while it is closed, in the room above

### FALLING_BLOCK, FALLING_BLOCK2
- wish: collapsing floor, crumbling floor, breaking floor, falling tile
- for: a floor tile that breaks under Lara
- brings: it shakes for two seconds and breaks; its own sound
- needs: a trigger of type dummy on the solid floor below it that names it. An ordinary trigger breaks it at once.
- ocb: 0 only; with another number it does not fall
- place: at the height of the floor on which she should walk
- stand: yes, until it breaks

### TWOBLOCK_PLATFORM
- wish: moving floor, moving platform, lift, rising platform
- for: a platform of two by two sectors that sinks under Lara or rises
- brings: its own sound
- needs: a trigger on the floor below it that names it. With type dummy it carries her but stands still; an ordinary
  trigger moves it.
- ocb: 0 sinks half a click under her and comes back. Clicks x 16 + speed (1 to 15): rises that far.
- stand: yes, with its trigger

### RAISING_BLOCK1, RAISING_BLOCK2
- wish: moving floor, rising block, pillar out of the floor, raise the floor
- for: a block that rises out of the floor, by four clicks or by eight
- brings: it lifts the floor of its sector itself; its own sound
- needs: a trigger; it goes back when the trigger ends
- ocb: 0 no shaking. Another number shakes the camera while it moves; 2 also starts it raised.
- place: on the floor, in the middle of a sector
- stand: yes

### PUSHABLE_OBJECT1 to 5
- wish: push block, crate to push, puzzle, statue to move, movable stone
- for: a block, a crate or a statue that Lara pushes and pulls
- brings: where it comes to rest it sets off the heavy trigger under it
- needs: a flat floor of the same height along its way
- place: in the middle of a sector, on the floor
- stand: no, solid

### EXPANDING_PLATFORM
- wish: moving floor, moving platform, platform out of the wall, sliding ledge
- for: a ledge that slides out of a wall
- brings: it lifts the floor of its sector by four clicks
- needs: a trigger
- stand: yes, when it is out

## Doors

### DOOR_TYPE1 to 8
- wish: door, gate, locked door, exit, grille
- for: a door that a trigger opens
- brings: a closed door closes the opening between the rooms. It shuts when the trigger ends.
- needs: a trigger; an opening between two rooms on the wall where it stands
- ocb: 0 for a normal door. 1 is lifted by a cog wheel. 2 is opened with the crowbar.
- place: on the sector of the opening, turned so that it lies in it
- stand: no, solid

### PUSHPULL_DOOR1, PUSHPULL_DOOR2, KICK_DOOR1, KICK_DOOR2, DOUBLE_DOORS
- wish: door by hand, push a door, kick a door, house door
- for: a door that Lara opens herself, by pushing, pulling or kicking
- brings: it stays open
- needs: no trigger; an opening between two rooms on the wall where it stands
- place: on the sector of the opening
- stand: no, solid

### UNDERWATER_DOOR
- wish: underwater door, hatch under water
- for: a door that Lara pulls open under water
- brings: it stays open
- needs: no trigger; an opening between two rooms with water
- stand: no, solid

### SEQUENCE_DOOR1, SEQUENCE_SWITCH1 to 3
- wish: puzzle, three buttons, right order, combination
- for: a puzzle of three buttons: the order in which Lara presses them opens one of the doors
- brings: a door for each of the six orders
- needs: all three switches, and a trigger of type switch under each one
- ocb: the door has the number of its order, 0 to 5. The switches need the numbers 0, 1 and 2.
- stand: no, solid

## Switches

### SWITCH_TYPE1 to 6
- wish: switch, lever, button, hole in the wall, open a door
- for: a lever, a button or a hole in a wall that Lara uses
- brings: used again, a lever turns its targets off
- needs: a trigger of type switch on its sector that names it, and the thing it opens as a second object
- ocb: 0 a lever. 1 and 2 a hole she reaches into. 3 a small button that works one way.
- place: against a wall, facing into the room
- stand: no, solid

### SWITCH_TYPE7, SWITCH_TYPE8
- wish: shoot a switch, target, shooting puzzle
- for: a target that Lara shoots
- brings: it breaks and sets off the heavy trigger on its sector
- needs: a heavy trigger on its sector for the thing it changes
- stand: no

### UNDERWATER_SWITCH1, UNDERWATER_SWITCH2
- wish: underwater switch, underwater lever
- for: a lever under water, on a wall (1) or on the ceiling (2)
- brings: she pulls it while she swims
- needs: a trigger of type switch on its sector that names it; a room with water
- stand: no, solid

### TURN_SWITCH
- wish: turn a wheel, capstan, push a bar round
- for: a big wheel on the floor that Lara pushes round, left or right
- brings: the way she turns it decides which target is set off
- needs: a trigger of type switch on its sector that names it, with the doors as further objects
- place: on the floor, with free sectors around it
- stand: no, solid

### COG_SWITCH
- wish: cog wheel, crank, open slowly, gate
- for: a wheel on a wall; each turn lifts its door a little
- brings: the door sinks again when she lets go
- needs: a trigger of type switch on its sector: first the wheel, then the door as the second object; the door has
  OCB 1
- place: against a wall
- stand: no, solid

### LEVER_SWITCH
- wish: big lever, rail lever, floor lever
- for: a big lever on the floor
- brings: Lara pushes or pulls it with her whole body
- needs: a trigger of type switch on its sector that names it
- place: on the floor
- stand: no, solid

### JUMP_SWITCH
- wish: jump switch, pull down, lever high on the wall
- for: a lever high on a wall that Lara grabs with a jump
- brings: her own move for it
- needs: a trigger of type switch on its sector that names it
- place: against a wall, high enough for a jump
- stand: no

### CROWBAR_SWITCH
- wish: crowbar, break open, pry
- for: a lever that needs the crowbar
- brings: her own move for it
- needs: a trigger of type switch on its sector that names it; CROWBAR_ITEM somewhere before it
- place: against a wall
- stand: no, solid

### PULLEY
- wish: pulley, pull a rope, raise a gate
- for: a rope on a pulley that Lara pulls several times
- brings: its targets are set off when she has pulled often enough
- needs: a trigger of type switch on its sector that names it
- ocb: how many pulls it takes
- place: on the floor under a high ceiling
- stand: no

## Keys, puzzles and pickups

### KEY_HOLE1 to 12, PUZZLE_HOLE1 to 12
- wish: keyhole, lock, puzzle, insert an item
- for: a place where Lara uses the key or the puzzle item of the same number
- brings: the item is used up. A puzzle hole then turns into PUZZLE_DONE of its number.
- needs: a trigger of type key on its sector that names it, the item of the same number in the level, and for a
  puzzle hole PUZZLE_DONE of its number in the wad
- ocb: 0; at a puzzle hole a negative number is the animation she plays, and 999 lets her through once it is filled
- place: against a wall, facing into the room
- stand: no, solid; KEY_HOLE7 to 12 let her through

### PUZZLE_DONE1 to 12
- wish: finished puzzle, filled slot
- for: the look of a puzzle hole after the item is in
- brings: the engine puts it there by itself
- needs: nothing; keep it in the wad, do not place it
- stand: no, solid

### KEY_ITEM1 to 12, PUZZLE_ITEM1 to 12, KEY_ITEM*_COMBO*, PUZZLE_ITEM*_COMBO*, PICKUP_ITEM1 to 4,
  PICKUP_ITEM*_COMBO*, QUEST_ITEM1 to 6, EXAMINE1 to 3, MAP, SECRET_MAP
- wish: key, puzzle item, pickup, quest item, treasure, note, reward
- for: a key, a puzzle item or something else to pick up
- brings: Lara picks it up with action. COMBO1 and COMBO2 of a number are put together in the inventory.
- needs: no trigger; its name in the texts of the game
- ocb: how she takes it: 0 from the floor, 1 out of a hole in the wall, 2 with the crowbar, 3 from a high and 4 from
  a low plinth. Add 64 when a `pickup` trigger must work, 128 for ammunition that comes back when she has none left
  (never both), 256 when it cannot be seen and taking it takes all others of its slot too.
- place: on the surface that is seen; it does not fall. With OCB 0, 3 and 4 its underside comes to the height at
  which it was placed.
- stand: no, she passes through

### PISTOLS_ITEM, UZI_ITEM, SHOTGUN_ITEM, CROSSBOW_ITEM, GRENADE_GUN_ITEM, SIXSHOOTER_ITEM, PISTOLS_AMMO_ITEM,
  UZI_AMMO_ITEM, SHOTGUN_AMMO1_ITEM, SHOTGUN_AMMO2_ITEM, CROSSBOW_AMMO1_ITEM, CROSSBOW_AMMO2_ITEM,
  CROSSBOW_AMMO3_ITEM, GRENADE_GUN_AMMO1_ITEM, GRENADE_GUN_AMMO2_ITEM, GRENADE_GUN_AMMO3_ITEM, SIXSHOOTER_AMMO_ITEM,
  BIGMEDI_ITEM, SMALLMEDI_ITEM, LASERSIGHT_ITEM, BINOCULARS_ITEM, FLARE_INV_ITEM, CROWBAR_ITEM, DIARY_ITEM,
  COMPASS_ITEM
- wish: weapon, gun, ammunition, medipack, health, flares, crowbar, supplies, reward
- for: a weapon, ammunition, a medipack, flares or a tool to pick up
- brings: Lara picks it up with action
- needs: no trigger
- ocb: how she takes it: 0 from the floor, 1 out of a hole in the wall, 2 with the crowbar, 3 from a high and 4 from
  a low plinth. Add 64 when a `pickup` trigger must work, 128 for ammunition that comes back when she has none left
  (never both), 256 when it cannot be seen and taking it takes all others of its slot too.
- place: on the surface that is seen; it does not fall. With OCB 0, 3 and 4 its underside comes to the height at
  which it was placed.
- stand: no, she passes through

### BURNING_TORCH_ITEM
- wish: torch, light, carry fire, set on fire
- for: a torch that Lara carries and lights at a flame
- brings: a light while it burns
- needs: a FLAME_EMITTER where she lights it, or a stand with torches
- place: on the floor
- stand: no, she passes through

### WATERSKIN1_EMPTY, WATERSKIN2_EMPTY
- wish: water puzzle, carry water, measure water
- for: two skins that Lara fills with water, 3 and 5 liters
- brings: she fills them where she stands in water
- needs: no trigger; SCALES and the filled skins in the wad for the puzzle
- stand: no, she passes through

### SARCOPHAGUS
- wish: sarcophagus, coffin, treasure, tomb
- for: a sarcophagus that Lara opens by hand
- brings: she takes the item that lies inside it
- needs: the item at the same place as the sarcophagus
- stand: no, solid

### MINE_DETECTOR, CLOCKWORK_BEETLE, CLOCKWORK_BEETLE_COMBO1, CLOCKWORK_BEETLE_COMBO2
- wish: mine detector, mechanical beetle, puzzle tool
- for: tools of single puzzles: finds mines, or a beetle that runs to a marked place
- brings: Lara uses them from the inventory
- needs: MINE for the detector; MAPPER for the beetle. Test it.
- stand: no, she passes through

## Ways to move

### ROPE
- wish: rope, swing, swinging over a gap
- for: a rope on which Lara swings over a gap
- brings: she jumps on, swings, climbs up and down and jumps off
- needs: no trigger; a high room
- place: at the ceiling; it hangs down from there
- stand: no

### POLEROPE
- wish: pole, climb a pole, slide down, column to climb
- for: a pole that Lara climbs and slides down
- brings: she can turn on it and jump off backward
- needs: no trigger; one item for each piece of the height
- stand: no

### DEATH_SLIDE
- wish: zipline, cable ride, death slide
- for: a handle on a cable that Lara rides down
- brings: it rides straight on, going down by one part in four, until a wall or a floor stops it
- needs: free air on its way. No trigger for the ride; a trigger brings the handle back to its start. The cable that
  is seen is a model of its own.
- place: at the start, where she can reach it, in the direction of the ride
- stand: no

## Vehicles

### MOTORBIKE, JEEP
- wish: motorbike, jeep, car, vehicle, ride, desert
- for: a motorbike, or a jeep
- brings: Lara gets on with action beside it, and it sets off heavy triggers
- needs: no trigger. The jeep needs PUZZLE_ITEM1 as its key. VEHICLE_EXTRA in the wad.
- place: on the floor, with wide ways
- stand: no, she gets on with action

## Things that break or happen

### SMASH_OBJECT1 to 8
- wish: window, breaking glass, break through, weak wall
- for: a window or a wall that breaks
- brings: whole, it closes its sector for enemies and stops Lara
- needs: a trigger, or a shot
- place: on the sector of the opening
- stand: no, solid

### ANIMATING1 to 16, ANIMATING*_MIP
- wish: machine, moving decoration, animation, custom object
- for: a free slot for any model of your own that moves
- brings: it plays its animation while triggered
- needs: a trigger; for a sound a sound command in its animation
- ocb: 0. 2 hides it when its trigger ends.
- stand: no; the floor of the room carries her

### KILL_ALL_TRIGGERS
- wish: remove enemies, clean up, new part of the level
- for: takes all running enemies and traps out of the level at once
- brings: it also ends running effects
- needs: a trigger
- stand: no, nothing to see

### TRIGGER_TRIGGERER
- wish: switch a trigger off, lock a trigger, later
- for: keeps the trigger on its sector from working until this object is triggered
- brings: nothing that is seen
- needs: a trigger elsewhere; it stands on the sector of the trigger it locks
- stand: no, nothing to see

### CAMERA_TARGET
- wish: camera target, look at
- for: the point at which a camera looks
- brings: nothing that is seen
- needs: a trigger with a camera and this target
- stand: no, nothing to see

### LARA_START_POS
- wish: start position, second entrance, come back
- for: another place where Lara starts
- brings: the level before chooses it by its number
- needs: the number in the OCB and in the finish trigger of the other level
- ocb: the number
- stand: no, nothing to see

### OBELISK, MAPPER, STATUE_PLINTH, HORUS_STATUE, SETH_DOOR, GOD_HEAD, ELEMENT_PUZZLE, SCALES, WHEEL_OF_FORTUNE,
  GAME_PIECE1 to 3, ENEMY_PIECE, PLANET_EFFECT, FIREROPE, SAS_DRAG_BLOKE, SAS_DYING
- wish: puzzle machine, statue, story scene, board game, obelisk
- for: parts of single puzzles and scenes that work only together with others
- brings: each has its own fixed way to work
- needs: other objects at fixed places; test it, or use an animating with triggers in its place
- stand: no, solid

## Enemies, friends and other creatures

An enemy is not in sight until a trigger wakes it. Only five are awake at a time.

- stand: no

### SKELETON, MUMMY, KNIGHTS_TEMPLAR, DEMIGOD1 to 3, HORSEMAN, HORSE, WRAITH1 to 4
- wish: skeleton, mummy, ghost, undead, tomb guard, knight
- for: the undead and the guards of tombs
- brings: a skeleton only falls apart for good by an explosion or when it falls. A wraith is not killed by shots.
- needs: a trigger. The horseman needs his horse beside him.
- ocb: 0 for a normal start; SKELETON 0 to 3 and MUMMY 2 start in another way

### BADDY_1, BADDY_2, TROOPS, SAS, SAS_CAPTAIN
- wish: guard, gunman, soldier, human enemy
- for: human enemies: fighters with sword and gun, soldiers
- brings: he drops the pickup that lies at his place
- needs: a trigger; a floor that he can reach
- ocb: 0 for a normal start

### CROCODILE, HAMMERHEAD, SCORPION, SMALL_SCORPION, WILD_BOAR, DOG, BAT, BABOON_NORMAL, BABOON_INV, BABOON_SILENT
- wish: animal, crocodile, shark, scorpion, boar, dog, bat, monkey, wild
- for: animals that hunt Lara
- brings: the hammerhead needs water, the crocodile lives on land and in water
- needs: a trigger
- ocb: 0; DOG 1 sleeps at the start, SCORPION 1 also starts in another way

### SPHINX, HARPY, MUTANT, SETHA, AHMET
- wish: boss, monster, sphinx, harpy, god
- for: monsters and bosses
- brings: some are not killed by ordinary shots
- needs: a trigger; a wide room

### LITTLE_BEETLE, LOCUST_EMITTER, BIG_BEETLE
- wish: beetles, swarm, scarabs, insects, scare
- for: a swarm of beetles or of locusts; a big beetle
- brings: the swarm comes out of its place; its own sound
- needs: a trigger
- ocb: LITTLE_BEETLE: how many come

### GUIDE, VON_CROY, JEAN_YVES, LARA_DOUBLE
- wish: guide, friend, companion, story person
- for: people of the story
- brings: they follow their markers. LARA_DOUBLE is an enemy.
- needs: a trigger; AI markers for the way they walk

### ENEMY_JEEP
- wish: chase, enemy vehicle, jeep
- for: an enemy who drives before Lara and throws grenades
- brings: it follows its markers
- needs: a trigger; AI markers along its way

### AI_GUARD, AI_AMBUSH, AI_PATROL1, AI_PATROL2, AI_MODIFY, AI_FOLLOW, AI_X1, AI_X2
- wish: patrol, guard a place, ambush, follow, behaviour of enemies
- for: a task for an enemy, when it stands at the place of the enemy; or the goal of that task
- brings: AI_GUARD stands watch. AI_PATROL1 walks to and from AI_PATROL2. AI_AMBUSH runs to its goal. AI_FOLLOW goes
  to its goal until it is hit. A heavy trigger at a patrol or ambush goal goes off on arrival.
- needs: an enemy at exactly the same place, in the same room; for a way also a goal: AI_PATROL2, or a second
  AI_AMBUSH or AI_FOLLOW. Not every kind of enemy obeys.
- ocb: the same number at the enemy's AI object and at the goal
- place: the goal on ground that the enemy can reach
- stand: no, nothing to see

## No behavior

They do nothing. Do not place them.

- TRIPWIRE, SCALING_TRAPDOOR, ONEBLOCK_PLATFORM, SARCOPHAGUS_CUT, BUTTERFLY

## Used by the engine itself

Do not place these. Keep them in the wad when the object they belong to is used.

- VEHICLE_EXTRA, FLAME, BUBBLES, GUNSHELL, SHOTGUNSHELL, GUN_FLASH, BODY_PART, CROSSBOW_BOLT, GRENADE, FLARE_ITEM,
  WATERSKIN1_1, WATERSKIN1_2, WATERSKIN1_3, WATERSKIN2_1, WATERSKIN2_2, WATERSKIN2_3, WATERSKIN2_4, WATERSKIN2_5

# TRNG

These entries hold for TRNG only, and take the place of the entry of TR4 for the same slot.

## Traps

### ROLLINGBALL
- wish: boulder, rolling ball, rolling stone, chase
- for: a boulder that rolls down a slope and kills
- brings: its own sound; it follows the slope of the floor and sets off heavy triggers on its way
- needs: a trigger; a way that goes down
- ocb: bits: 1 silent, 2 kills enemies, 4 Lara gives it the first push, 8 she pushes it again and again, 16 breaks
  shatter statics, 32 knows water, 64 sets off ordinary triggers too
- place: on the floor at the top of the slope
- stand: no

## Floors, bridges and blocks

### BRIDGE_FLAT, BRIDGE_TILT1 to 4, BRIDGE_CUSTOM
- wish: bridge, walkway, gangway, planks, crossing, ramp
- for: a bridge of one sector: flat, or rising by one to four clicks
- brings: a floor in midair. She slides down one that is steeper than two clicks.
- needs: a trigger of type dummy on the solid floor below it that names the bridge
- ocb: 64 lets Lara hang from its edge, 128 stops the sliding on a steep one. BRIDGE_CUSTOM (slot 497) has its tilt
  in clicks in the OCB, 0 to 63.
- place: one item for each sector. Turn a tilted one so that it rises the right way.
- stand: yes, with its trigger

### PUSHABLE_OBJECT1 to 5
- wish: push block, crate to push, puzzle, statue to move, movable stone
- for: a block, a crate or a statue that Lara pushes and pulls
- brings: where it comes to rest it sets off the heavy trigger under it
- needs: a flat floor of the same height along its way
- ocb: 0 plain; a negative number locks it. 64 + its height in clicks: she can stand on it, without a trigger (68 for
  a block of a full sector). More bits, only together with 64: 32 falls over an edge, 128 no pulling, 256 no pushing,
  512 not east or west, 1024 not north or south, 2048, 4096, 8192, 16384 climbable on the west, north, east, south
  side.
- place: in the middle of a sector, on the floor
- stand: yes, with OCB 64 + its height in clicks; else no

## Switches

### SWITCH_TYPE1 to 6
- wish: switch, lever, button, hole in the wall, keypad, code, open a door
- for: a lever, a button, a hole in a wall or a keypad that Lara uses
- brings: used again, a lever turns its targets off
- needs: a trigger of type switch on its sector that names it, and the thing it opens as a second object
- ocb: 0 a lever. 1 and 2 a hole she reaches into. 3 a small button that works one way. A number above 3 is the
  animation she plays, and the switch works once; add 8192 to flip it back and forth, with that animation and the
  next one; add 4096 for a switch whose other state is the start. 16384 + code: a keypad that opens with the code
  (`KeyPad` in the script changes its animation and sound). Negative: she cannot use it.
- place: against a wall, facing into the room
- stand: no, solid

## Ways to move

### TIGHT_ROPE
- wish: tightrope, balance, cross a gap
- for: a rope that Lara balances across
- brings: her moves for it
- needs: the animations of Lara for it in the wad (LARA with them). The rope that is seen is a model of its own.
- ocb: 0 no danger. 1 and 2 she must catch her balance. 3 makes her fall.
- stand: no, she balances on it

### PARALLEL_BARS
- wish: horizontal bar, swing on a bar, acrobatics
- for: a bar on which Lara swings and jumps off
- brings: her moves for it
- needs: the animations of Lara for it in the wad
- ocb: how far she jumps
- stand: no

## Vehicles

### MOTOR_BOAT, RUBBER_BOAT
- wish: boat, motorboat, speedboat, rubber boat, vehicle, water
- for: a motorboat or a rubber boat
- brings: Lara gets on with action, and it sets off her triggers and heavy triggers
- needs: no trigger; MOTOR_BOAT_LARA or RUBBER_BOAT_LARA in the wad; a wide water surface
- ocb: bits: 1 light, 2 no heavy triggers, 4 no triggers of Lara, 32 uses fuel, 64 anchored, 128 shows the fuel
- place: at the surface of the water
- stand: no, she gets on with action

### KAYAK
- wish: kayak, canoe, river, rapids, vehicle
- for: a kayak for a river
- brings: the current of the water carries it; it sets off the triggers of Lara, but no heavy ones
- needs: no trigger; KAYAK_LARA in the wad; a room with water
- ocb: bits: 2 she can get on with a jump, 4 also from land or very shallow water, 8 it sets off heavy triggers in
  place of those of Lara. Without 2 and 4 she gets on while she swims.
- place: at the surface of the water
- stand: no, she gets on with action

## Things that break or happen

### ANIMATING1 to 16, ANIMATING*_MIP
- wish: machine, moving decoration, animation, custom object, moving platform
- for: a free slot for any model of your own that moves
- brings: it plays its animation while triggered; triggers can also move and turn it
- needs: a trigger; for a sound a sound command in its animation
- ocb: 0. 2 hides it when its trigger ends. In slots 427 to 458 the OCB is also the speed of the move actions, 0 the
  usual speed.
- stand: no; with an Enemy command and NEF_SET_AS_BRIDGE_FLAT it gets the floor of a bridge

## Enemies, friends and other creatures

- stand: no

### FROG_MAN, ENEMY_SUB_MARINE, HYDRA, LASER_HEAD
- wish: diver, submarine, stone head, boss, underwater enemy
- for: a diver with a harpoon, a small submarine, a head with three necks, a stone head with beams
- brings: they shoot at Lara
- needs: a trigger; FROG_MAN_HARPOON, SUB_MARINE_MISSILE or HYDRA_MISSILE in the wad; for LASER_HEAD also
  LASER_HEAD_BASE and LASER_HEAD_TENTACLE
- ocb: FROG_MAN, bits: 1 it shoots only from near, within n sectors when 256 x n is added; 4 it never shoots; 8 it
  leaves her alone while she is on land; 32 for dry rooms

### FISH_EMITTER
- wish: fish, shoal, piranha, aquarium, reef
- for: a shoal of fish
- brings: fish that swim around their place, also ones that bite
- needs: a trigger; a room with water, with a number up to 255
- ocb: 1 to 127 how many. Add 128 slow, 256 peaceful, 512 each fish on its own, 1024, 2048, 4096, 8192 for the fish
  of mesh 0, 1, 2, 3 of the slot (more than one mixes them), 16384 fish that jump out of the water. 0 stands for
  1032: 8 biting fish of mesh 0.

## No behavior

They have a name but do nothing. Do not place them. The slots NEW_SLOT are free: an AssignSlot command of the script
gives one the behavior of another slot.

- ROBOT_CLEANER, ROBOT_STAR_WARS, MECH_WARRIOR, MECH_WARRIOR_LARA, UW_PROPULSOR, UW_PROPULSOR_LARA, MINE_CART,
  MINE_CART_LARA, CLASSIC_ROLLINGBALL, TRIPWIRE, NEW_SLOT6, NEW_SLOT7, NEW_SLOT8, NEW_SLOT9, NEW_SLOT10, NEW_SLOT11,
  NEW_SLOT12, NEW_SLOT13, NEW_SLOT14, NEW_SLOT15, NEW_SLOT16, NEW_SLOT17, NEW_SLOT18

## Used by the engine itself

Do not place these. Keep them in the wad when the object they belong to is used.

- MOTORBIKE_LARA, MOTOR_BOAT_LARA, RUBBER_BOAT_LARA, KAYAK_LARA, HYDRA_MISSILE, ENEMY_SUB_MARINE_MIP,
  SUB_MARINE_MISSILE, FROG_MAN_HARPOON, LASER_HEAD_BASE, LASER_HEAD_TENTACLE, CUSTOM_sprite_sequences, PANEL_BORDER,
  PANEL_MIDDLE, PANEL_CORNER, PANEL_DIAGONAL, PANEL_STRIP, PANEL_HALF_BORDER1, PANEL_HALF_BORDER2,
  PANEL_MIDDLE_CORNER

# TR5

Only a part of the objects of TR5 is described here. A floor made of an object only carries Lara on a sector where a
trigger names that object as its target. Where rooms lie above each other, that trigger is on the solid floor of the
lowest one. A trigger of type dummy is enough.

## The start of the level

### LARA
- slots: 0
- wish: start, start point, begin, spawn, player, lara
- for: the place where the level starts, and the direction in which Lara looks
- brings: Lara herself, with the shape of the slot in the wad
- needs: one in each level. `objects.move-lara` moves the one that is there.
- place: on the floor of a sector she can stand on
- stand: no

## Fire, smoke, water and light

### FLAME_EMITTER
- slots: 121
- wish: fire, flames, burning, brazier, campfire, fireplace, gas jet, heat
- for: a big burning fire, or a jet of flame
- brings: its own fire sound and a flickering light; it burns Lara when she comes near. Do not add a sound source or
  a light.
- needs: a trigger
- ocb: 0 a fire. -2 a steady jet of flame. -8 x seconds: a jet that comes and goes with that pause. 33 a fire that
  does not burn Lara.
- place: at the point where the flames start; the bowl or the wood under it is another object
- stand: no, she burns

### FLAME_EMITTER2
- slots: 122
- wish: small fire, torch flame, candle, wall torch, lamp flame
- for: a small flame for a torch or a lamp
- brings: its own fire sound and a light
- needs: a trigger
- ocb: 0 a small flame. A negative number flips the flip map of that number.
- stand: no, she passes through

### FLAME_EMITTER3
- slots: 123
- wish: gas fire, burning field, electric arc
- for: flames that jump over a square; with an OCB arcs of electricity
- brings: with OCB 0 fire sound, a light, and it burns Lara
- needs: a trigger
- ocb: 0 the flames. 2 arcs forward.
- stand: no, she burns

## Floors, bridges and blocks

### BRIDGE_FLAT, BRIDGE_TILT1, BRIDGE_TILT2
- slots: 448, 450, 452
- wish: bridge, walkway, gangway, planks, crossing
- for: a bridge of one sector: flat, or rising by one or two clicks
- brings: a floor in midair
- needs: a trigger of type dummy on the solid floor below it that names the bridge
- place: one item for each sector. Turn a tilted one so that it rises the right way.
- stand: yes, with its trigger

### TRAPDOOR1 to 3, FLOOR_TRAPDOOR1, FLOOR_TRAPDOOR2, CEILING_TRAPDOOR1, CEILING_TRAPDOOR2
- slots: 106-112
- wish: trapdoor, hatch, opening floor, pit trap
- for: a hatch between two rooms: opened by a trigger, or by hand from above or from below
- brings: closed, it closes the opening between the two rooms
- needs: an opening in the floor or the ceiling at its place, and a trigger that names it. In midair it is no floor.
- ocb: 0; a negative number keeps the plain kind shut
- place: exactly at the lowest floor or the highest ceiling of its room, at the opening
- stand: yes, while it is closed

### FALLING_BLOCK, FALLING_BLOCK2, CRUMBLING_FLOOR
- slots: 103-105
- wish: collapsing floor, crumbling floor, breaking floor, falling tile
- for: a floor tile that breaks under Lara
- brings: its own sound
- needs: a trigger of type dummy on the solid floor below it that names it
- ocb: 0 only; with another number it does not fall
- place: at the height of the floor on which she should walk
- stand: yes, until it breaks

### TWOBLOCK_PLATFORM
- slots: 133
- wish: moving platform, lift, rising platform
- for: a platform of two by two sectors that sinks under Lara or rises
- brings: its own sound
- needs: a trigger on the floor below it that names it
- ocb: 0 sinks a little under her and comes back. Clicks x 16 + speed (1 to 15): rises that far.
- stand: yes, with its trigger

### RAISING_BLOCK1, RAISING_BLOCK2
- slots: 134, 135
- wish: rising block, pillar out of the floor, raise the floor
- for: a block that rises out of the floor, by four clicks or by eight
- brings: it lifts the floor of its sector itself
- needs: a trigger; it goes back when the trigger ends
- ocb: 0. A number above 0 shakes the camera.
- place: on the floor, in the middle of a sector
- stand: yes

# TR3

Only a part of the objects of TR3 is described here. A floor made of an object only carries Lara on a sector where a
trigger names that object as its target. Where rooms lie above each other, that trigger is on the solid floor of the
lowest one.

## The start of the level

### lara
- slots: 0
- wish: start, start point, begin, spawn, player, lara
- for: the place where the level starts, and the direction in which Lara looks
- brings: Lara herself, with the shape of the slot in the wad
- needs: one in each level. `objects.move-lara` moves the one that is there.
- place: on the floor of a sector she can stand on
- stand: no

## Fire, smoke, water and light

### flame_emitter_big, flame_emitter_small, flame_emitter_jet, flame_emitter_side
- slots: 330-333
- wish: fire, flames, burning, torch flame, brazier, campfire, gas jet, flamethrower, heat
- for: a flame: a big fire (330), a small one (331), a jet (332), bursts to the side (333)
- brings: its own fire sound and a flickering light. All but the small one burn Lara. Do not add a sound source or a
  light.
- needs: a trigger
- place: at the point where the flames start; the bowl or the wood under it is another object
- stand: no; all but the small one burn her

### waterfall_mist
- slots: 305
- wish: waterfall, spray, mist, water sound
- for: the spray at the foot of a waterfall
- brings: the sound of a waterfall
- needs: a trigger
- place: at the height of the water, where the falling water meets it
- stand: no, she passes through

## Traps

### spikes
- slots: 87
- wish: spikes, pit, punji, deadly floor
- for: spikes for the floor of a pit
- brings: a fall onto them kills, running through them hurts, walking is safe. No sound of their own.
- needs: no trigger
- stand: no, she passes through

## Floors, bridges and blocks

### bridge_flat, bridge_tilt_1, bridge_tilt_2
- slots: 142-144
- wish: bridge, walkway, gangway, planks, crossing
- for: a bridge of one sector: flat, or rising by one or two clicks
- brings: a floor in midair
- needs: a trigger on the solid floor below it that names the bridge
- place: one item for each sector. Turn a tilted one so that it rises the right way.
- stand: yes, with its trigger

### trapdoor_1, trapdoor_2
- slots: 139, 140
- wish: trapdoor, hatch, opening floor, pit trap
- for: a hatch in the floor that falls open
- brings: a floor while it is closed
- needs: a trigger on the floor below it that names it
- place: at the height of the floor
- stand: yes, while it is closed and with its trigger

### falling_block_1
- slots: 83
- wish: collapsing floor, crumbling floor, breaking floor, falling tile
- for: a floor tile that gives way under Lara
- brings: it falls when she stands on it
- needs: a trigger on the floor below it that names it
- place: at the height of the floor on which she should walk
- stand: yes, until it falls

# TR2

Only a part of the objects of TR2 is described here.

## The start of the level

### lara
- slots: 0
- wish: start, start point, begin, spawn, player, lara
- for: the place where the level starts, and the direction in which Lara looks
- brings: Lara herself, with the shape of the slot in the wad
- needs: one in each level. `objects.move-lara` moves the one that is there.
- place: on the floor of a sector she can stand on
- stand: no

## Fire, smoke, water and light

### flame_emitter
- slots: 253
- wish: fire, flames, burning, torch flame, brazier, campfire, fireplace, heat
- for: a burning flame on a floor, a torch or a brazier
- brings: its own fire sound; it burns Lara when she comes near. No light: place one at the flame. Do not add a sound
  source.
- needs: a trigger
- stand: no, she burns

## Floors, bridges and blocks

### bridge_flat, bridge_tilt_1, bridge_tilt_2, trapdoor_1 to 3, falling_block_1, falling_block_3, lift
- slots: 117-119, 114-116, 55, 57, 65
- wish: bridge, trapdoor, collapsing floor, lift, floor in midair
- for: floors made of an object: bridges, closed trapdoors, falling floors, the lift
- brings: a floor for Lara
- needs: a trigger on the solid floor below that names the object, as in TR3. This is not proven for TR2: try it in
  the game.
- stand: yes
