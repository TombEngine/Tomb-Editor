# Tomb Raider 4: how the original sample levels are designed

Use this guide only when the user asks for a level in the style of Tomb Raider 4 (The Last Revelation), or for a
classic level without naming a game and agrees to this style. It is not about Tomb Raider 1, 2, 3 or 5, whose levels
are built differently.

These are loose suggestions. The wish of the user comes first, then the notes of the level (`rules.guide` carries
them), then this guide. A home, a walking level, a puzzle level or a level for a story can leave most of it aside.
Nothing here has to be reached: the numbers show what is usual, not what is right.

The three things that go wrong first are the size, the platforms and the textures. So start with the order of work,
the table and the examples below, before anything about jumps.

Where the numbers come from: the sample levels by Core Design that came with the Tomb Raider level editor, measured in
Tomb Editor. Six are levels to play: Settomb (traps, slides and puzzles), Karnak (exploring, swimming, keys), Coastal
(exploring outdoors), Catacombs (platforming), Cleopal (puzzles with locks, traps) and City (fighting, a vehicle). The
levels of the finished game may differ. The way through each level is the shortest one that a computer found, and
nobody played it: a player who looks around walks more, so in play the moves lie further apart. Lengths are in sectors
and clicks (one sector is 4 clicks wide, one click is 256 units, Lara is 3 clicks high). A step is one sector of
walking.

## Order of work

1. **List the rooms** before building: a name, inner size, headroom, the rooms below and above. Hold the list against
   the table. A plan with a line for each idea gives a large box for each idea: split a hall into its 3 to 7 rooms.
2. **Build one or two bare rooms**, no more, without textures: a corridor and the hall behind it.
3. **Look and measure.** `view.look` from the height of Lara's eyes with `lara` in the picture, then `rooms.map`,
   `rooms.section` and `level.style` with `style` tomb-raider-4. Compare with the examples here, or with an original
   level when the user has one at hand. A number outside the range is a hint to look, not a fault.
4. **Show the pictures to the user and wait for the answer.** Two rooms are quickly changed, fifty are not.
5. Build the rest in small groups of rooms, and look again after each group. `level.style` once more before texturing.
6. When the shapes are right, texture and light one room as a pattern, look, and then do the others.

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

So a level is many small rooms, packed close: they lie over, under and around each other, and all of Cleopal fits into
49 by 49 sectors. When a hall looks small in the plan, it is probably right.

## Examples

Four sketches in these proportions, to show the grain, not to be copied. The grids are floors in clicks as
`rooms.build` and `rooms.map` write them, borders included: `#` wall, a letter a portal, `0>1` a slope.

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
that goes on under the hall. The gallery has a ceiling of 9 along the walls and 11 in the middle. Lara walks under
the gallery between its pillars, climbs the fallen stones at x 2, grabs the broken beam 7 clicks above them, and
jumps its gap of 2 sectors. One hall, three storeys, and no platform in it is a raised floor.

**A ruin** (68 sectors, two rooms). Left the ground, ceiling 8. Right the room of the open sky on top, at y 8 clicks,
11 high. A cell keeps part of its roof (1), its walls broke off at 8 clicks, so their tops are a way, and rocks around
the edge hide the box.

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
- **A platform is the floor of the room above**, not a raised floor of the room below. Half of all platforms are
  slabs 1 click thick, most others 2 to 4, with 6 to 13 clicks of open space under them. Lara goes under them, over
  them and, where one broke, through them. `rules.guide` tells which commands build one.
- **What they look like**: a gallery 1 or 2 sectors wide along the walls around an open well, a beam on piers, a
  balcony over a door, a floor with a hole, a roof with a corner gone. Something carries them: a wall behind, piers
  or pilasters below. A plain slab of one click has a band of trim on its edge.
- **Raised floors are for what is solid**: a plinth, a step, a heap of stones, a ledge of rock, the base of a statue.
  Most are low. A box with blocks of different heights in it is not a hall with platforms.
- Catacombs is the model for platforming: 11 of 100 floor sectors are such platforms. In the others it is 2 to 6.

## Ceilings

- A ceiling is shaped like a floor. Along the walls it is often 2 clicks lower than in the middle, or it slopes up
  from the wall like a vault (most in Settomb and Catacombs). A corridor has a beam or an arch every few sectors.
- Large level ceilings are rare. When there is one, it carries a large picture over several sectors with plain plaster
  around it, or beams, or a skylight.
- The lowest ceiling stands just before the highest one: 6 to 8 clicks in the doorway, then the hall.

## What to avoid

These make the look of a first custom level of 2001. Some people love that look; build it when the user asks for it.

- One large box for each idea, with a level floor and a level ceiling.
- Raised blocks to jump on in place of platforms with space below.
- Corridors as high as halls. A place of 1 or 2 sectors needs 6 to 8 clicks, seldom more than 12.
- The same light everywhere.
- Pictures cut off at the edge of a face, and faces textured one by one by chance or by a noise.

## What fills a level

- The main thing is finding the way. Walking, climbing and dropping carry the level, and jumps come in a few set
  pieces that stay in the memory.
- One main danger for each level: traps in Settomb, Coastal and Cleopal, enemies in Catacombs and City.
- The six levels have 1,000 to 1,900 sectors where Lara stands or swims, and a shortest way of 130 to 450 steps
  without secrets.
- A move (jump, climb, drop, slide, ladder, rope) comes about every 10 steps, in every level between 7 and 13. Without
  drops and slides it is one in 20, and one in 12 in Catacombs. Going down is half of the rhythm: a drop or a slide
  costs little and keeps a walk from being only a walk.
- Climbing up is as common as jumping, about 40 places each in the six levels together.
- For a level about platforming take Catacombs as the model, for the others a mix with fewer jumps.

## Jumps

- Half of all jumps are standing jumps over 1 sector. A third are running jumps over 2 sectors, which is the real
  platforming move. A gap of 3 sectors is rare (one in ten), a highlight for once or twice in a level.
- Six in ten land at the same height, the rest a bit higher or lower. Most have 10 clicks of air or more above them.
- A grab at the end is kept for special places, about one jump in ten.
- Jumps are seldom at the limit of Lara. Half leave more than a sector to spare. Check each one with `space.jump`.
- Landing places range from a single sector to a whole floor. A place of 2 sectors or more after every 2 or 3 moves
  lets the player breathe.
- A short run-up is normal: nearly half of the jumps have no level sector behind the take-off.
- Most moves stand alone. Groups of 3 to 5 moves close together are rare, and half of them are in Catacombs.
- Difficulty comes in waves: set piece, rest, set piece. The hardest jump does not wait for the end.
- A miss is honest: it costs a few steps, or it kills (nearly half of the jumps). A long climb back is rare, and the
  player is never stuck.
- A jump comes with an enemy near it, or with a trap, hardly ever with both. Jumps against time are rare.

## Climbs, slides, ladders, swings

- Climbs on the way go up 2 to 7 clicks, 4 most often.
- Ladders are one sector wide and most often about 12 clicks high. One long ladder or pole (23 to 40 clicks) joins two
  storeys and shows the height of a hall.
- Monkey swings are 6 to 10 sectors long, and a scene of their own.
- A shimmy that leads somewhere is so rare that one is enough.
- Slides are short, 1 sector most often and 6 at most. Most simply run out on a floor: a slide is a door that lets
  Lara through in one direction. A slide that ends in a jump is a rare highlight, for once or twice in a level.

## Why the way looks natural

- Draw the building first, whole. Then break it, and let the way run over what is left.
- Every platform is part of something, or was once: the tops of walls that broke off at the same height, a gallery
  with a gap, beams and balconies between columns, a wooden scaffold. Outdoors it is rock ledges, fallen blocks and
  sand slopes against a wall. That does not mean that it is solid down to the ground: a gallery or a beam is open
  below (see Platforms and halls), and only a block without any reason seems to float.
- Equal heights and an even grid of columns make it look built.

## Finding the way

- The shape leads, not a spotlight: a dark doorway in a lit wall, a broken edge, a different floor. The way on is as
  bright as the room behind it, or darker.
- Things to take lie in the normal light of the room. Strong light is kept for what is special: an altar, a plinth,
  the last door.
- Show the closed goal early, send Lara away, and bring her back above it or behind it. A fifth to a third of the
  steps go over known ground, so one hall of several rooms, crossed at two or three heights, is worth more than three
  halls.
- A goal of one stretch comes into sight late, a few steps before Lara reaches it.

## Rooms

- Most rooms are small, up to about 20 floor sectors, and a hall is built from several rooms. A room has 2 neighbors
  as a rule; one in ten has 4 or more.
- Narrow and open parts take turns, 7 to 20 steps each. Narrow parts are 1 or 2 sectors wide with 6 to 8 clicks of
  headroom, open ones 5 sectors wide or more with 10 to 20. More than that is a stack of rooms, not a high box. A low
  corridor before a hall makes the hall look large, so the hall itself can stay small.
- Straight walls end soon, most after 1 to 3 sectors, and the longest of a level has 10 to 17. Piers, niches, doorways
  and drawn-in corners break them.
- Built places have floors that are level piece by piece: a step into the hall, a sunken middle, a raised end. Ruins,
  caves and landscapes slope and tilt.

## Keys, switches and secrets

- 2 to 4 important items, each with its own place, and the lock seen before its key. From a key to its lock it is
  about 30 steps, seldom next to each other.
- What a switch or a lock opens is close, 2 to 6 sectors away. When it is out of sight, a camera shows it for 2 to 6
  seconds.
- 0 to 5 secrets, most of them at most 20 steps from the way. Often they only need a move that the player has to
  notice: a climb, a crawl, a dive. Many side rooms with one way in hold something to take.

## Flip maps and cameras

- Flip maps change the shape of a room, or only its light and textures, which is cheap and very typical. The change is
  instant, shown by a camera where it matters. In these levels none fills or drains water.
- 0 to 6 flybys for each level, with 3 to 12 cameras each.

## Enemies, traps, pickups

- About one enemy for 100 sectors: 13 to 28 in a level, and at most 2 to 6 in one room. Triggers wake them.
- 16 to 36 pickups, 4 to 12 of them medipacks.
- 23 to 35 traps in a level that is about traps, none in others. One or two at a time.

## Light

- Low ambient light, 9 to 16 percent of normal indoors and at night, about 40 outdoors by day, and never quite gray
  without a reason: green-brown in Catacombs, deep orange in Cleopal.
- The brightest place of a larger room is 3 to 7 times as bright as the darkest one. A room with even light looks
  modern.
- Warm pools against cool ones, black corners, 2 to 4 lights for 10 floor sectors, and a source to be seen for each: a
  skylight, a fire, a lamp.

## Textures

- Few pieces, many times: roughly 150 to 300 in a level, 6 to 8 in one room, and the ten most used cover 35 to 50
  percent of all faces.
- **A wall is a stack of bands**: a base of 2 to 4 clicks, the wall itself, a band on top. Each band runs on at the
  same height around the whole room, corners included, and has one piece or a row of pieces that belong together.
  Of two wall faces side by side, 8 of 10 show the same piece, its mirror image or its neighbor on the sheet.
- **One material for each surface.** A change of material has a reason and an edge: a pilaster, a door frame, a trim,
  a piece made for the change from intact to broken. A wall that changes between plaster and brick from face to face
  looks like a patchwork, however well each piece is laid.
- **Corners and ends** hold a pilaster, a column, a frame or a plain piece, not half a picture. A column has a foot, a
  shaft and a capital. The band of a slab edge is a piece of its own, one click high.
- **Heights that do not fit**: more than half of all wall faces are not a multiple of 4 clicks. The picture is not
  just cut there. Take a piece that has this height, let the plain part of the wall take the rest, cut along a line
  of the picture (a joint, the edge of a frame), or press a whole plain piece a little.
- **Floors** repeat one piece or lay out a large picture of 2 by 2 pieces and more, with an edge piece along the
  walls. Broken pieces lie together in patches, not scattered.
- The usual scale on walls is 64 pixels for 4 clicks.
- Texture one room, look at it with `view.look` in the `textured` shading from the height of Lara's eyes, and only
  then go on. Where two pictures meet that have nothing to do with each other, `textures.check` finds nothing wrong:
  look.
