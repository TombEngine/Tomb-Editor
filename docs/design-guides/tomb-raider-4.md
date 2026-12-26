# Tomb Raider 4: how the original sample levels are designed

Use this guide only when the user asks for a level in the style of Tomb Raider 4 (The Last Revelation), or for a
classic level without naming a game and agrees to this style. It is not about Tomb Raider 1, 2, 3 or 5, whose levels
are built differently.

These are loose suggestions. The wish of the user comes first, then the notes of the level (`rules.guide` answers
them), then this guide. A home, a walking level, a puzzle level or a level for a story can leave most of it aside.
Nothing here has to be reached: the numbers show what is usual, not what is right.

The size, the platforms and the textures go wrong first. So begin with the order of work, the table and the examples
below, before anything about jumps.

- **Source of the numbers**: the sample levels by Core Design that came with the Tomb Raider level editor, measured in
  Tomb Editor. They are a selection, not all levels of the game, and the others may differ.
- **The six levels to play**: Settomb (traps, slides and puzzles), Karnak (exploring, swimming, keys), Coastal
  (exploring outdoors), Catacombs (platforming), Cleopal (puzzles with locks, traps) and City (fighting, a vehicle).
- **The way through each level** was walked by a script, not by a player. A player who looks around walks more, so in
  play the moves lie further apart.
- **Units**: lengths are in sectors and clicks. One sector is 4 clicks wide, one click is 256 units, Lara is 3 clicks
  high. A step is one sector of walking.
- **(C)** marks advice that is not measured: it comes from experience with classic levels in general.

More tables, level by level, stand in the reference of this guide: `rules.design-guide` with `reference` true. Read it
only when you plan enemies, pickups, cameras or sound in detail.

## Order of work

1. **Plan.** Answer the questions in "Questions for the plan" at the end. Then list the rooms: a name, inner size,
   headroom, the rooms below and above. Compare the list with the table. A plan with one line for each idea gives one
   large box for each idea, so split a hall into its 3 to 7 rooms.
2. **Build one or two bare rooms**, no more, without textures: a corridor and the hall behind it.
3. **Look and measure.** `view.look` from the height of Lara's eyes with `lara` in the picture, then `rooms.map`,
   `rooms.section` and `level.style` with `style` tomb-raider-4. Compare with the examples here, or with an original
   level when the user has one at hand. A number outside the range is a hint to look, not a fault.
4. **Show the pictures to the user and wait for the answer.** Two rooms are quickly changed, fifty are not.
5. **Build the rest in small groups of rooms**, and look again after each group. Run `level.style` once more before
   texturing.
6. **Texture and light one room as a pattern** when the shapes are right, look, and then do the others.

## Sizes

Six levels, each measured as a whole without flip rooms and water. Floor is counted in sectors where Lara can stand.
They have 75 to 136 rooms with 936 to 1,496 floor sectors. `level.style` answers these numbers for the open level
under the same names, and names the rooms to look at.

| Name | What | Lowest | Middle | Highest |
|---|---|---|---|---|
| `usualRoom` | Floor of the usual room (median), sectors | 5 | 5.5 | 11 |
| `largeRooms` | Rooms with more than 40 floor sectors, percent | 1.5 | 5.5 | 9.3 |
| `largestRoom` | Floor of the largest room, sectors | 49 | 99.5 | 227 |
| `narrowPlaces` | Floor in places 1 or 2 sectors wide, percent | 18.8 | 27.8 | 39 |
| `widePlaces` | Floor in places 10 sectors wide or more, percent | 2.6 | 14.8 | 25.5 |
| `narrowHeadroom` | Usual headroom of places 1 or 2 sectors wide, clicks | 6.5 | 8 | 10 |
| `openHeadroom` | Usual headroom of places 5 sectors wide or more, clicks | 12 | 13.5 | 22 |
| `longestWall` | Longest wall that runs straight on, sectors | 10 | 13.5 | 18 |
| `floorSteps` | Neighboring sectors with floors at two heights, percent | 23.1 | 47.4 | 58.1 |
| `ceilingSteps` | Neighboring sectors with ceilings at two heights, percent | 13.9 | 26.9 | 64.8 |
| `levelFloor` | Half of all floor lies in level pieces of up to, sectors | 1 | 2 | 23 |
| `levelCeiling` | Half of all ceiling lies in level pieces of up to, sectors | 1 | 10.5 | 31 |
| `platforms` | Floor that is a platform with open space below, percent | 2.2 | 4.4 | 10.6 |
| `texturePieces` | Different pieces of textures | 145 | 220.5 | 300 |
| `textureBreaks` | Edges of faces where the picture does not run on, percent | 12.8 | 14.4 | 22.6 |
| `lights` | Lights for 100 floor sectors | 19.1 | 26.4 | 46.5 |
| `audioTriggers` | Triggers that play an audio track | 5 | 9 | 24 |
| `fixedCameras` | Triggers that show a fixed camera | 0 | 5 | 9 |
| `flybys` | Flyby sequences | 0 | 2 | 6 |
| `enemies` | Enemies | 13 | 20 | 26 |
| `supplies` | Weapons, ammunition, medipacks and other items, without keys | 20 | 30.5 | 36 |
| `secrets` | Secrets | 0 | 3 | 5 |

A level is many small rooms, packed close: they lie over, under and around each other, and all of Cleopal fits into 49
by 49 sectors. A hall that looks small in the plan is probably right.

## Examples

Four sketches in these proportions. They show the scale and are not meant to be copied. The grids are floors in clicks
as `rooms.build` and `rooms.map` write them, borders included: `#` wall, a letter a portal, `0>1` a slope.

**A corridor** (14 sectors). It bends, rises 2 clicks and widens at the end. The ceiling is 7, with a beam at 6 above
x 2 and a shaft of 12 at the bend, where the light falls in.

```
z\x  0   1   2   3   4   5   6   7   8
6    #   #   #   #   #   #   #   #   #
5    #   #   #   #   #   #   2   2   #
4    #   #   #   #   #   #   2   2   #
3    #   #   #   0   #   #   #   2   #
2    #   0   0   0 0>1   1 1>2   2   #
1    #   0   #   #   #   #   #   #   #
0    #   #   #   #   #   #   #   #   #
```

**A small room** (16 sectors). The corners are drawn in, the end is one step up. Ceiling 9 along the walls, 11 over
the six sectors in the middle.

```
z\x  0 1 2 3 4 5 6
5    # # # # # # #
4    # # 1 1 1 # #
3    # 0 0 0 0 0 #
2    # 0 0 0 0 0 #
1    # # 0 0 0 # #
0    # # # # # # #
```

**A hall of four rooms** (119 sectors in all, 55 in the largest). Left the ground room, ceiling 12. Right the gallery
room on top of it, at y 12 clicks, its portal over the whole hall: what stands at 1 is a slab of one click with the
ground room open under it, `A` is open.

```
z\x  0 1 2 3 4 5 6 7 8 9 10          0 1 2 3 4 5 6 7 8 9 10
9    # # # # # # # # # # #           # # # # # # # # # # #
8    # 0 0 0 0 0 0 0 0 0 #           # 1 1 1 1 1 1 1 1 1 #
7    # 0 # 0 0 # 0 0 # 0 #           # 1 1 1 1 1 1 1 1 1 #
6    # 0 0 0 0 0 0 B B 0 C           # 1 A A A A A A A 1 #
5    # 0 0 0 0 0 0 B B 0 C           # 1 A A A A A A A 1 #
4    # 0 0 # 0 0 # 0 0 0 C           # 1 1 1 A A 1 1 1 1 #
3    # # 6 0 0 0 0 0 0 0 #           # 0 A A A A A A A 1 #
2    # # 3 1 0 0 0 0 0 0 #           # 0 A A A A A A A 1 #
1    # # # # 0 0 0 # # # #           # 0 0 0 1 1 1 0 0 0 #
0    # # # # # # # # # # #           # # # # # # # # # # #
```

Behind `C` lies an aisle of 2 by 6 sectors, 6 to 7 clicks high. Under `B` lies a crypt of 10 sectors, 8 clicks deep,
that goes on under the hall. The gallery has a ceiling of 9 along the walls and 11 in the middle. Lara walks under the
gallery between its pillars, climbs the fallen stones at x 2, grabs the broken beam 7 clicks above them, and jumps its
gap of 2 sectors. The hall has three storeys, and no platform in it is a raised floor.

**A ruin** (68 sectors, two rooms). Left the ground, ceiling 8. Right the room of the open sky on top, at y 8 clicks,
11 high. A cell keeps part of its roof (1), its walls broke off at 8 clicks, so their tops are a way, and rocks around
the edge hide the box shape of the room.

```
z\x  0   1   2   3   4   5   6   7   8    9  10       0 1 2 3 4 5 6 7 8 9 10
8    #   #   #   #   #   #   #   #   #    #   #       # # # # # # # # # # #
7    #   #   #   #   #   2   1   1   #    #   #       # # 4 3 0 A A A 1 # #
6    #   0   0   0   #   1 0<1   0   0    #   #       # 1 1 1 0 A A A A 2 #
5    #   0   0   0   5 0<1   0   0   0 -1<0   #       # 1 1 1 A A A A A A #
4    #   0   0   0   #   0   0   0 -1<0  -1   #       # 1 1 A 0 A A A A A #
3    #   #   0   #   #   0   0   0  -1   -1   #       # 0 A 0 0 A A A A A #
2    #   3   0   0   3   1   0   0   0   -1   #       # A A A A A A A A A #
1    #   5   2   1   0   0   0   0   #    #   #       # A A A A A A A 2 # #
0    #   #   #   #   #   #   #   #   #    #   #       # # # # # # # # # # #
```

## Platforms and halls

- **A hall is a stack of rooms.** Open spaces of 60 sectors and more are made of 3 to 7 rooms as a rule. A new room
  starts where a storey starts and where a side part opens. A storey is 10 to 13 clicks.
- **A platform is the floor of the room above**, not a raised floor of the room below. Half of all platforms are slabs
  1 click thick, most others 2 to 4, with 6 to 13 clicks of open space under them. Lara goes under them, over them
  and, where one broke, through them. `rules.guide` tells which commands build one.
- **What they look like**: a gallery 1 or 2 sectors wide along the walls around an open well, a beam on piers, a
  balcony over a door, a floor with a hole, a roof with a corner gone. Something carries them: a wall behind, piers or
  pilasters below. A plain slab 1 click thick has a band of trim on its edge.
- **Raised floors are for what is solid**: a plinth, a step, a heap of stones, a ledge of rock, the base of a statue.
  Most are low. A box with blocks of different heights in it is not a hall with platforms.
- **Catacombs is the model for platforming**: 11 of 100 floor sectors are such platforms. In the others it is 2 to 6.

## Ceilings

- **Shaped like a floor.** Along the walls a ceiling is often 2 clicks lower than in the middle, or it slopes up from
  the wall like a vault (most in Settomb and Catacombs). A corridor has a beam or an arch every few sectors.
- **Large level ceilings are rare.** When there is one, it carries a large picture over several sectors with plain
  plaster around it, or beams, or a skylight.
- **Low before high.** The lowest ceiling stands just before the highest one: 6 to 8 clicks in the doorway, then the
  hall.

## What to avoid

These give a level the look of an early custom level instead of an original one. Build in that style when the user
asks for it.

- One large box for each idea, with a level floor and a level ceiling.
- Raised blocks to jump on in place of platforms with space below.
- Corridors as high as halls. A place of 1 or 2 sectors needs 6 to 8 clicks, seldom more than 12.
- The same light everywhere.
- Pictures cut off at the edge of a face, and faces textured one by one by chance or by a noise.

## What fills a level

- **Finding the way comes first.** Walking, climbing and dropping carry the level, and jumps come in a few set pieces
  that stay in the memory.
- **One main danger for each level**: traps in Settomb, Coastal and Cleopal, enemies in Catacombs and City.
- **Length.** The six levels have 1,000 to 1,900 sectors where Lara stands or swims, and a way of about 290 to 490
  steps without secrets, levers and doors walked in their order.
- **Moves.** A move (jump, climb, drop, slide, ladder, rope) comes about every 10 steps, in every level between 7 and
  13. Without drops and slides it is one in 20, and one in 12 in Catacombs.
- **Going down is half of the rhythm.** A drop or a slide costs little and breaks up a long walk.
- **Climbing up is as common as jumping**, about 40 places each in the six levels together.
- **The model** for a level about platforming is Catacombs. For the others take a mix with fewer jumps.

## Jumps

- **Length.** Half of all jumps are standing jumps over 1 sector. A third are running jumps over 2 sectors, which is
  the real platforming move. A gap of 3 sectors is rare (one in ten), a highlight for once or twice in a level.
- **Height.** Six in ten land at the same height, the rest a bit higher or lower. Most have 10 clicks of air or more
  above them.
- **Grabs.** A grab at the end is kept for special places, about one jump in ten.
- **Margin.** Jumps are seldom at the limit of Lara. Half leave more than a sector to spare. Check each one with
  `space.jump`.
- **Landing.** Landing places range from a single sector to a whole floor. A place of 2 sectors or more after every 2
  or 3 moves lets the player rest.
- **Run-up.** A short one is normal: nearly half of the jumps have no level sector behind the take-off.
- **Groups.** Most moves stand alone. Groups of 3 to 5 moves close together are rare, and half of them are in
  Catacombs.
- **Difficulty** comes in waves: set piece, rest, set piece. The hardest jump does not wait for the end.
- **A miss** costs a few steps, or it kills (nearly half of the jumps). A long climb back is rare, and the player is
  never stuck.
- **Dangers.** A jump comes with an enemy near it or with a trap, hardly ever with both. Jumps against time are rare.

## Climbs, slides, ladders, swings

- **Climbs** on the way go up 2 to 7 clicks, 4 most often.
- **Ladders** are one sector wide and most often about 12 clicks high. One long ladder or pole (23 to 40 clicks) joins
  two storeys and shows the height of a hall.
- **Monkey swings** are 6 to 10 sectors long, and a scene of their own.
- **A shimmy** that leads somewhere is so rare that one is enough.
- **Slides** are short, 1 sector most often and 6 at most. Most simply run out on a floor and let Lara through in one
  direction only. A slide that ends in a jump is a rare highlight, for once or twice in a level.

## Why the way looks natural

- **Draw the building first**, whole. Then break it, and let the way run over what is left.
- **Every platform is part of something, or was once**: the tops of walls that broke off at the same height, a gallery
  with a gap, beams and balconies between columns, a wooden scaffold. Outdoors it is rock ledges, fallen blocks and
  sand slopes against a wall.
- **Open below is fine.** A gallery or a beam is not solid down to the ground (see Platforms and halls). Only a block
  without any reason seems to float.
- **Equal heights and an even grid of columns** make the way look built.

## Finding the way

- **The shape leads**, not a spotlight: a dark doorway in a lit wall, a broken edge, a different floor. The way on is
  as bright as the room behind it, or darker.
- **Strong light is kept for what is special**: an altar, a plinth, the last door. Things to take lie in the normal
  light of the room.
- **Show the closed goal early**, send Lara away, and bring her back above it or behind it. One hall of several rooms,
  crossed at two or three heights, is worth more than three halls.
- **The goal of one stretch** comes into sight late, a few steps before Lara reaches it.

## Rooms

- **Size.** Most rooms are small, up to about 20 floor sectors, and a hall is built from several rooms.
- **Neighbors.** A room has 2 as a rule; one in ten has 4 or more.
- **Narrow and open parts take turns**, 7 to 20 steps each. Narrow parts are 1 or 2 sectors wide with 6 to 8 clicks of
  headroom, open ones 5 sectors wide or more with 10 to 20. More than that is a stack of rooms, not a high box. A low
  corridor before a hall makes the hall look large, so the hall itself can stay small.
- **Straight walls end soon**, most after 1 to 3 sectors, and the longest of a level has 10 to 17. Piers, niches,
  doorways and drawn-in corners break them.
- **Floors.** Built places have floors that are level piece by piece: a step into the hall, a sunken middle, a raised
  end. Ruins, caves and landscapes slope and tilt.

## How a level is told

A level needs no plot. It needs a place, a goal and a row of moments.

### Beats

- **Plan the level as 10 to 20 beats** of 10 to 40 steps: a place, what Lara does there, what the player learns or
  gets, what is seen and heard. (C)
- **Tension and rest take turns.** About 35 steps lie between two groups of dangers, half of the pauses have 14 to 60,
  and the longest of each level 57 to 145. A rest holds something too: a view, a climb, a find.
- **Danger grows by adding, not by size.** Cleopal shows spikes alone, then the same spikes with an enemy near.
  Catacombs begins with a block to push and no danger. Other levels start their first trap without a lesson.
- **Start**: a corridor or a closed court with one way out, then the first wide view. The first danger comes after 11
  to 57 steps in 5 of 6 levels; City begins under fire.
- **End**: the last 35 to 99 steps are free of new fights in all six. After the last lock, lever or guards comes a way
  out that feels like leaving: a slide, a current, a drop, a gate, a vehicle.
- **Coming back** over known ground takes 16 to 28 percent of the steps, up to 37 in a row. Let something have changed
  by then: an open door, other light, a block risen from the water, an enemy where none was. (C)
- **One-way places** close a chapter: a drop, a slide, a current, a floor that breaks. Put a new place behind them,
  and check that nothing needed stays behind. (C)

### Puzzles

- **Plan each puzzle as a chain**: notice, try, understand, reward. Decide what is seen first, what is tried first,
  and what says that it was right. (C)
- **Number**: two to five real puzzles in a level, most of 1 to 3 acts, and 2 to 4 important items, each with its own
  place.
- **Kinds**: switches are in 5 of 6 levels, keys with their lock in 4, items in halves or several parts in 4. Tiles in
  an order, a timed run and two rooms that answer each other come once each.
- **The lock is seen before its key.** A key meets it 7 to 250 steps later, 64 in the middle, seldom right beside it.
- **Success shows in the place itself first**: it turns, burns, rises, opens. Then comes a camera if it is out of
  sight, then a sound.
- **A mistake costs a few steps or a life, never the level.** Empty holes and burning flames count what is still
  missing. (C)
- **One odd scene** that no other level has is worth more than a third lever: a double of Lara, a figure in a glass
  case. (C)

### Staging with cameras

- **Distance**: what a switch or a lock opens is close, 2 to 9 sectors away as a rule.
- **What is shown**: of the 24 openers in the six levels that move something out of sight, 12 are shown by a camera
  (11 fixed, 1 flyby); most of the others add one part to a sum. Of the 34 that move something in sight, 10 are shown.
- **A fixed camera** is for what opens out of sight. Leave it out for what moves in front of Lara, and for the parts
  of a sum: only the last part gets the picture.
- **Its time** is 2 to 4 seconds, at least as long as the thing moves (a door about 2). The thing starts at once with
  the switch. 5 or 6 seconds are for a whole mechanism.
- **Its place** is 2.5 to 4 sectors from the door, 3 to 7 clicks above it, aimed at it with a camera target, mostly
  near its axis. Keep the floor in front of it in the picture, so that the player knows the place again. Most cameras
  show one time only.
- **Flybys**: 15 in all, with 3 to 12 cameras each: 7 on reaching a place, 7 after an act that changes much or shows
  the goal, 1 when enemies wake. 14 of 15 start a track on the same trigger.
- **Speed of a flyby**: slow, 7 to 27 seconds, 3 to 33 sectors, mostly less than a sector a second. Long paths are for
  open land.
- **A flyby at the start** (2 of 6 levels) shows one hall or one far light, not the whole way.
- **A flyby camera can set off a trigger** as it passes, so a door can open just as the camera looks at it. These
  levels do it only once, in the training level. In the six the door starts with the flyby.
- **Out of the picture** stay a secret, an enemy that Lara has not met and the switch itself.

### Sound

- **Cues** are tracks played once: 3 to 11 triggers in a level, 45 in all. An act or a lock 10, a danger 10, a new
  place 7, an item 5, and 13 on a plain threshold. A cue starts with the enemy, not before it.
- **Silence is part of it**: about 30 steps between two cues, and 80 to 300 once in a level.
- **One meaning, one cue**: keep the same short cue, for example for "solved", in the whole level.
- **Loops** change at the doorway between two areas, and again on the way back (4 of 6 levels).
- **Sound sources** belong to a thing: water, a fountain, wind at an opening (4 of 6 levels).
- **What you cannot hear**: write what each cue should say, and let a person choose the track and judge length and
  loudness. (C)

### Things that make a place live

`rules.trigger-guide` tells how these triggers work.

- **Heavy triggers** let something else than Lara cause a thing: a jar breaks and its content appears, a guide reaches
  his mark, a block, a rolling ball. All six levels have some.
- **Antitriggers** put out what is behind: fires go on ahead of Lara and off behind her.
- **Trigger triggerers** wake a known place only after an act elsewhere (4 of 6 levels), which suits the way back.
- **One-shot** is for cameras, flybys, cues and secrets. No trigger of an enemy has it.

### World

- **One question for each level**: who built this, what for, and what happened to it since? Then each room gets a use:
  bath, store, garden, machine room, tomb, lane. (C)
- **Damage has a direction.** Water, sand, roots or a quake came from somewhere, and Lara uses the breaks they left.
  (C)
- **Few props**, and each says what the room was.
- **Contrasts** lie side by side with a narrow doorway between: sun and flooded dark, warm and green, village and
  vault.

## Enemies and pickups

### Where enemies stand and what wakes them

- **Number**: at most 2 to 6 enemies in one room.
- **Waking**: all sleep until a trigger wakes them. 88 of 108 triggers wake one enemy, 16 wake two; one kind each
  time, except where City begins.
- **From trigger to enemy**: 4 sectors in the middle. Skeletons 1.5 to 6.5, scorpions 2.5 to 4, dogs 5, flying ones 2
  to 9, crocodiles 3 to 10, soldiers with rifles 6 to 9, guns on a stand 11 to 16. What bites stands near, what shoots
  far.
- **Direction**: 6 in 10 wait in another room than the trigger and come through a door or over an edge. About 4 in 10
  come from ahead, 5 from the side, 1 or 2 from behind. From behind is for a special moment, such as an item that is
  taken.
- **Height**: about one in four stands lower than Lara, one in six higher.
- **Room for a fight**: it needs little, about 17 sectors, for skeletons 10. Leave a corridor or a step to go back to.
  (C)
- **Reason**: an enemy guards something, marks a new place or ends a rest. Leave out one without a reason. (C)

### Where pickups lie

- **Place**: at the edge, in a dead end, a corner, a niche, at the foot of a wall. Only 10 of 156 supplies lie in the
  open.
- **Small medipack**: 2 to 6 steps beside the way, 18 of 24 seen from it, more than half in the first third of the
  level.
- **Large medipack**: 2 to 26 steps aside, 6 of 21 in secrets, 4 in jars. 9 of the 12 near the way lie soon after a
  fight.
- **Ammunition**: 1 to 18 steps aside. Half of it lies soon after a fight, a fifth soon before one.
- **Weapon**: with time to spare. The next fight comes 13 to 61 steps later for 7 of 10, the first ammunition within
  about 40 steps for 8 of 11. City does the opposite once: the revolver lies right before the snipers that need it.
- **Key item**: at the end of its own room and on the way, in 3 of 6 levels 2 clicks up on a plinth, seen up to 14
  steps before. Taking it can change something: a door, a view, an enemy.
- **Secrets** hold ammunition and medipacks; 1 of 16 has a weapon. Most lie at most 20 steps from the way and only
  need a move that the player has to notice: a climb, a crawl, a dive. Many side rooms with one way in hold something
  to take too.
- **Jars** hold supplies in 3 of 6 levels, and once a needed item. Let the first one be easy to notice.

### Traps

- 23 to 35 traps in a level that is about traps, none in others. One or two at a time.

## Flip maps

- Flip maps change the shape of a room, or only its light and textures, which is very typical and takes little work.
- The change is instant, shown by a camera where it matters.
- In these levels none fills or drains water.

## Light

- **Ambient light** is low, 9 to 16 percent of normal indoors and at night, about 40 outdoors by day, and never quite
  gray without a reason: green-brown in Catacombs, deep orange in Cleopal.
- **Contrast.** The brightest place of a larger room is 3 to 7 times as bright as the darkest one. A room with even
  light looks modern.
- **Lights.** Warm pools against cool ones, black corners, 2 to 4 lights for 10 floor sectors, and a source to be seen
  for each: a skylight, a fire, a lamp.

## Textures

- **Few pieces, many times**: roughly 150 to 300 in a level, 6 to 8 in one room, and the ten most used cover 35 to 50
  percent of all faces.
- **A wall is a stack of bands**: a base of 2 to 4 clicks, the wall itself, a band on top. Each band runs on at the
  same height around the whole room, corners included, and has one piece or a row of pieces that belong together. Of
  two wall faces side by side, 8 of 10 show the same piece, its mirror image or its neighbor on the sheet.
- **One material for each surface.** A change of material has a reason and an edge: a pilaster, a door frame, a trim,
  a piece made for the change from intact to broken. A wall that changes between plaster and brick from face to face
  looks like a patchwork, however well each piece is laid.
- **Corners and ends** hold a pilaster, a column, a frame or a plain piece, not half a picture. A column has a foot, a
  shaft and a capital. The band of a slab edge is a piece of its own, one click high.
- **Heights that do not fit**: more than half of all wall faces are not a multiple of 4 clicks. The picture is not
  just cut there. Take a piece that has this height, let the plain part of the wall take the rest, cut along a line of
  the picture (a joint, the edge of a frame), or press a whole plain piece a little.
- **Floors** repeat one piece or lay out a large picture of 2 by 2 pieces and more, with an edge piece along the
  walls. Broken pieces lie together in patches, not scattered.
- **The usual scale** on walls is 64 pixels for 4 clicks.
- **Texture one room first**, look at it with `view.look` in the `textured` shading from the height of Lara's eyes,
  and only then go on. Where two pictures meet that have nothing to do with each other, `textures.check` finds nothing
  wrong, so look for such places yourself.

## Examples of moments

Three sketches in these proportions. Like the rooms above, they show the scale.

**A puzzle, two basins.** *Notice*: a dry fountain has two spouts, beside each a painted wheel, one blue, one red.
*Try*: the blue wheel in the next room fills the basin, and a wooden float rises, one step too low. *Understand*: a
second wheel is missing, and through a grating Lara sees it, red. *Reward*: with both turned the float reaches the
ledge that she has looked at since the start. Two acts, 30 steps apart, and 3 seconds of camera only for the second.

**A discovery, the dome.** A dark crawl of 3 sectors without a sound. Lara stands up on a broken balcony. A flyby of
15 seconds starts at the lamp chain in the dome and sinks along it for 12 sectors to the round door in the floor, the
goal of the level, shut. A track that is used only here, then silence. A medipack lies on the balcony, the way down is
a broken stair, and the first enemy waits until she touches the floor.

**A stretch as beats, the mill** (about 110 steps).

| Steps | Place and move | Seen and heard | Light | Given |
|---|---|---|---|---|
| 0-15 | Lane, climb of 4 clicks | Water grows louder | One lit window | Small medipack at the wall |
| 16-30 | Store, hole in the roof | A dog from the side door | Shaft on sacks | Shells, after the dog |
| 31-55 | Gallery, two jumps | Rest. The lever shows below | Warm slits | View of the goal |
| 56-70 | Drop to the lever | Wheel stops, 3 s on the hatch, cue "solved" | Green water | Way on |
| 71-90 | Back over the lane | Silence. Two men at the gate | Window is dark | Large medipack |
| 91-110 | Hatch, dive of 6 sectors | A new loop | Blue, then red | Next area |

## Questions for the plan

Answer these in the plan before you build, each in one to three lines, with rooms and numbers. "None" is an answer
when you say why.

1. **Place**: what is this place, who built it, what happened to it, and which rooms and breaks show that?
2. **Goal**: what is the goal, where does the player see it first, and how many steps later do they reach it?
3. **Beats**: which 10 to 20 beats has the way? For each: steps, move, what is seen and heard, light, what is given.
4. **Rest**: where are the pauses between dangers, how long are they, and what do they hold? Which one is the long
   one?
5. **Start and end**: what are the first 30 steps and the first danger? What is the last act, and how does leaving
   feel?
6. **Puzzles**: for each, what does the player notice, try and understand, how does the place show success, what does
   a mistake cost?
7. **Learning**: which danger or move comes back harder, and where does the player meet it alone first?
8. **Openers**: for each switch, lock and item: what opens, how far away, in sight or not, and which camera shows it
   (seconds, place, target), or why none?
9. **Flybys**: which few moments deserve one, what does each show, in how many seconds and sectors, and with which
   track?
10. **Sound**: where are the cues and what does each say, how long are the silences, where do loops change, what are
    the sources? What must a person listen to?
11. **Enemies and pickups**: for each fight: kind, number, trigger distance, direction, why there, and where Lara can
    step back. Where are medipacks, ammunition, weapons and secrets, how far aside, and before or after which fight?
12. **The way back**: where does Lara cross known ground, and what has changed by then? Which places are one-way, and
    is all that is needed on the right side?
