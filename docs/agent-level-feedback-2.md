# Second feedback of an agent that builds levels

Tested commit: `a24e8cf15` of `claude/optimistic-cray-u36w42`. Points marked (early) were seen at `878495597` or
`0dbfe5d3d` and not tried again.

The work: an underground temple for TombEngine, built only through the commands of Tomb Editor, WadTool and TombIDE.
45 rooms (7 of them flip rooms), 133 moveables, 77 statics, 109 triggers, four flip maps, 17 objects with own models and a
texture sheet of its own. A script then played the level in a test copy of the game with real key presses.

"What was there" is what I saw. Everything marked "Idea" is only a suggestion.

## 1. The points of the first feedback

| Point | Now | Example |
| --- | --- | --- |
| Nothing tells the size of Lara | better | `objects.get`, `placeables.list` and `object.get` answer `laraHeights`. The import commands name 420 units for a metre. The guide has a table of sizes. |
| Pictures without a scale | better | `view.look` puts Lara into the picture, but only on the middle of a sector (section 4). |
| Pictures full of icons, wrong brightness | better | `markers:false` and `shading:"lit"` give a clean picture that is close to the game. |
| Statics more than 32 sectors from their origin | better | `static.setProperties` names the limit of 32767. |
| Corners and tiny steps that were not meant | better | `level.check` has `diagonalSteps` and `wholeClicks`. |
| Two programs, one wad | better | `resources.reload` answered `"unchangedWads":[0,1]`, and its description says what that means: not saved in WadTool yet. |
| The same object in two wads | better | `placeables.list` and `objects.list` name the wad, and `wadCount` tells how many have it. |
| No paging and no name filter in WadTool, statics without a name | better | `objects.list` of WadTool has both and gives the mesh name. |
| One face that is not drawn stops `textures.apply-faces` | better | It is skipped and listed. |
| `animation.setFrames` cannot add frames | better | `animation.insertFrames` and `animation.deleteFrames` exist. |
| Doors that a script opens count as shut | the same | See 2.4. |
| Sounds without a sample file | the same | `level.check` says 0 for `sounds`. The log of the game says "Missing sound effect" for 27, 37 and 62. `sounds.list` shows `"samples":0` for 62, so the data is there. |
| Objects that poke through walls | the same | I found no check for them. |
| Pictures from the running game | the same | `game.start` and `game.readLog` are good. A picture still needs a tool of one's own. |

I found nothing that became worse.

## 2. New problems, the worst first

### 2.1 Spikes and ropes that need a trigger look finished, but do nothing

- Command: `objects.add` with TEETH_SPIKES (OCB 1) and with ROPE. Then `level.check`.
- Answer: added; 0 errors, 0 warnings.
- What was there: without a trigger the spikes and the rope were not even drawn in the game, and the spikes did not hurt.
  Twenty spikes in two pits and one rope had this fault.
- The engine guide says "OCB 1 stays out" for the spikes, which I read as "always there". It says of enemies that they are
  not in the game until something triggers them, but not of these two.
- Idea: the same sentence for traps and ropes, and a warning in `level.check`: "nothing triggers this object".

### 2.2 White faces that count as textured

- Command: changes of the shape in rooms that already had textures. Then `level.check`.
- Answer: `untextured` 0 errors, 0 warnings.
- What was there: 19 faces with texture 0 and the area 0,0 to 64,64, plain white strips in the game. The building guide
  tells to run `untextured` after such changes, because "raised or split sectors get new faces". It did not see these.
- What helped: a script over `sectors.get` with `faces:true`. It needs less than a second for the level.
- Idea: list faces that still have the texture they were born with.

### 2.3 `mesh.import` into a moveable keeps the old animation and its box

- Command: `mesh.import` into the slot of a puzzle item.
- Answer: imported, with a size.
- What was there: the key frames of the old object stayed, 629 units high and with 70 frames of turning. The game sets the
  height of a pickup by the box of the animation. The item lay 490 units below its place, and Lara could not take it.
  `wad.validate` and `level.check` were silent. The same for the plates in puzzle holes: one of two equal plates looked
  into the wall.
- What helped: `animation.deleteFrames`, `animation.setFrames`, `animation.setBoundingBoxes`.
- Idea: a warning in the answer when the box of an animation does not hold the new mesh. For statics the boxes already
  follow.

### 2.4 `level.playability` stops at the first rope, pole, monkey swing, flip map or script

- Answer for this level: not finishable, 736 of 3127 sectors, 10 of 35 pickups, 7 errors and 33 warnings.
- What was there: a script walked, climbed and swung past all these places.
- The 40 findings hide the real ones, and everything behind the first such place is unchecked.
- What helped: my own search for dead ends, with a list of links that I vouched for.
- Idea: arguments for such links ("from this sector to that one"), for open doors and for flip maps that are on. The
  answer has a field `allOpen`, but the command takes no such argument.

### 2.5 Statics that only one version of a flip room has

- Command: `objects.add` in a room that already had a flip room.
- Answer: added.
- What was there: a statue, an altar and bowls were gone in the game as soon as the flip map was on. Both guides say that
  statics belong to one version and that later changes are not copied. I still made the mistake, and nothing noticed it.
- Idea: a check "statics that only one of the two versions has", as information.

### 2.6 A switch, key or pickup sector accepts any object as its first trigger

- Command: `triggers.add` of type `switch` with a door as the first target.
- Answer: added; `level.check` silent. The compiler warned only where the sector had a single trigger.
- What was there: the switch itself must be the first target, and the door comes after it. The building guide says so for
  doors. `triggers.add` explains the setup trigger only for the type of the sector, not for its target.
- Idea: refuse it, or a finding in the check `triggers`.

### 2.7 Sounds that animations use are not in the level

- What was there: my level has a selection of sounds. Pushing a block gave "Missing sound effect 11", in the log of the
  game only.
- What helped: a script that compared the commands of all animations with `sounds.list`.
- Idea: a check "used by an animation, not selected".

### 2.8 Lights stop at the border between two rooms on top of each other

- What was there: a light near a portal in a floor or a ceiling left a hard edge there. The section "Lighting" of the
  building guide does not speak about it.
- What helped: the same light in both rooms.
- Idea: a line in the guide, or an argument "also in the rooms next to it".

### 2.9 Importing old levels (early)

- A .prj of the old editor stores the number of the flyby sequence in its triggers. The importer looks for an object with
  that id. One of four triggers was reported, two pointed to a static or to a wrong camera without a word.
- "Convert level to TombEngine" is a menu entry with a file dialog only. `wad.convertToTombEngine` changes the wad, but
  not the objects of the level.
- The converter gives Lua names of wrong slots: a flame emitter was called `crossbow_ammo3_item_77`.
- An animated texture set of type `uvRotate` with speed 0 has speed 1 after the conversion.
- `levels.import` answers health "Ok" although the wad, the texture and the sound catalog are missing, because their paths
  are relative to the old folder. I found no command that changes the path of a level texture.

## 3. The guides

`rules.guide` and `rules.engine-guide` were the best new help. The game agreed with nearly all that I used. I found no
sentence that was wrong. These things were missing or easy to misread, and the game taught me:

1. TEETH_SPIKES and ROPE sleep until they are triggered (2.1).
2. ROPE hung 12 clicks from the ceiling. Lara only caught it with a point about 1.4 clicks above her feet, so its low end
   must be near the height she jumps from. She missed it when she jumped 0.2 sector beside its line.
3. POLEROPE is 4 clicks high. A taller pole is a stack of them.
4. ROLLINGBALL started to roll only when it stood on a slope.
5. DART_EMITTER 3 clicks above the floor: the darts flew over Lara's head and never hit her. At 2 clicks they did.
6. LEVER_SWITCH worked from about 0.5 to 0.7 sector in front of it.
7. A flood while Lara stands left her about 0.4 click inside the floor, and she came free only when she swam up steeply. I
   lowered the floor by one click in the flooded version.
8. A decoration around an item (petals) needs an empty collision box, or Lara cannot reach the item.
9. For tests: `Inventory.SetUsedItem` before Action puts an item into its hole without the menu. The script of the level
   did not run while the menu was open.
10. A crawl space that ends one click above the next floor: crawling forward stops at the edge, Action or Jump gets
    Lara out. The guide says "keep its floor level", but not what the player can do.

## 4. Commands that failed or were awkward

| What I did | What I expected | What happened |
| --- | --- | --- |
| `sectors.set-flag` with `forceFloorSolid`, a name that `sectors.get` answers | the flag, or "this one cannot be set" | "Invalid argument 'flag': The JSON value could not be converted to ...SetSectorFlagArguments". The allowed names are not in the message. |
| `view.look` with `shading:"full"` | a list of the allowed values | the same kind of message |
| `sectors.set-flag` in a script that runs again | a way to say "on" | it is a toggle, as its description says; a second run would take the flag off, so the script must read first |
| `view.look` with Lara at 3.5, or on a take-off in another room | her place in world units, a height, a direction | whole sectors of the room that the look starts from |
| `objects.list` to find one object by its Lua name | one call for the level | one room at a time, 45 calls |
| `objects.list` to read OCB or rotation | fields | the OCB is only text in `description`, the rotation needs `objects.get` |
| naming a place | one system | `objects.list` answers units in the room, `view.look` takes world units, `sectors.get` takes sectors of the room |
| `space.jump` in a flip room | an answer for that version | refused with a clear message, so a jump that exists only after a flip map cannot be checked |
| `space.jump` to a landing 2 to 3 clicks higher (early) | an answer that fits `rules.get` | "tooHigh", although `rules.get` lists a gap for it |
| `placeables.list` for LARA | about 1.0 | 0.85, because the size comes from a running pose |
| the same thing under several names | one name | `index` or `set` for an animated texture, `target` or `object` for an object, `texture` + `area` or `area.texture` + `area.area` |
| `rooms.create` at x = -1 (early) | a refusal, or a finding of `level.check` | only the compiler warned "out of map bounds" |
| two scripts that wrote at the same time (early) | both a little slower | every call about 20 times slower, without a hint |
| `level.open`, nothing changed (early) | nothing | a new backup copy each time |
| a trigger camera inside a wall | a warning | nothing; a picture from its place showed it |

## 5. What was good

- `level.compile` took 2 to 4 seconds.
- Fingerprints kept my scripts from changing the wrong object.
- Many error texts say what to do: `space.jump` in a flip room names the base room, unknown arguments get the list of the
  right ones.
- Pushables, water, flip maps, cameras and Lua names worked in the game without Lua of my own for them.
- The game shows a hand at levers and holes, so a player sees what can be used.

## 6. How it was tested

- The script pressed real keys: four statues with 24 pushes, levers, two puzzle items, a rope, a pole, a monkey swing, a
  shimmy, ladders, slides, a flood and a long dive with an air pocket.
- The last run went from the first step to the exit without a break and without a failed move: 38,000 frames, about 21
  minutes. The script knew the way and skipped the secrets.
- 33 items were taken from four sides each, the other four in a crawl space and under water.
- Falls on purpose, and tests with darts, a rolling ball, lions, skeletons, scorpions and a crocodile.
- One fight was played with the pistols: two lions, which cost Lara 270 of 1000 health. In the long runs the script did
  not fight, and its health was filled up again below 600. The other fights are not tested.
- `space.jump` said "needsGrab" with a margin of 0 for one jump of 3 sectors. In the game it worked with a take-off 0.32
  and 0.42 sector before the edge and failed at 0.5. The answer was right and useful.
- Not tested: a person who plays without knowing the way, saving and loading, and the sound by ear.
