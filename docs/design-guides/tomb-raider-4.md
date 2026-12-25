# Tomb Raider 4: how the original sample levels are designed

Use this guide only when the user asks for a level in the style of Tomb Raider 4 (The Last Revelation), or for a
classic level without naming a game and agrees to this style. It is not about Tomb Raider 1, 2, 3 or 5, whose levels
are built differently.

These are loose suggestions. The wish of the user comes first, then the notes of the level (`rules.guide` carries
them), then this guide. A home, a walking level, a puzzle level or a level for a story can leave most of it aside.
Nothing here has to be reached: the numbers show what is usual, not what is right.

Where the numbers come from: the sample levels by Core Design that came with the Tomb Raider level editor, measured in
Tomb Editor. Six are levels to play: Settomb (traps, slides and puzzles), Karnak (exploring, swimming, keys), Coastal
(exploring outdoors), Catacombs (platforming), Cleopal (puzzles with locks, traps) and City (fighting, a vehicle). The
levels of the finished game may differ. The way through each level is the shortest one that a computer found, and
nobody played it: a player who looks around walks more, so in play the moves lie further apart. Lengths are in sectors
and clicks (one sector is 4 clicks wide, one click is 256 units, Lara is 3 clicks high). A step is one sector of
walking.

## What fills a level

- The main thing is finding the way. Walking, climbing and dropping carry the level, and jumps come in a few set
  pieces that stay in the memory.
- One main danger for each level: traps in Settomb, Coastal and Cleopal, enemies in Catacombs and City.
- The six levels have 1,000 to 1,900 sectors where Lara can stand, and a shortest way of 130 to 450 steps without
  secrets.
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
- Every platform has something under it, or belonged to something once: the tops of walls that broke off at the same
  height, a gallery with a gap, beams and balconies between columns, the base of a sarcophagus, a wooden scaffold.
  Outdoors it is rock ledges, fallen blocks and sand slopes against a wall. Nothing floats.
- Equal heights and an even grid of columns make it look built.

## Finding the way

- The shape leads, not a spotlight: a dark doorway in a lit wall, a broken edge, a different floor. The way on is as
  bright as the room behind it, or darker.
- Things to take lie in the normal light of the room. Strong light is kept for what is special: an altar, a plinth,
  the last door.
- Show the closed goal early, send Lara away, and bring her back above it or behind it. A fifth to a third of the
  steps go over known ground, so one hall that is crossed at two or three heights is worth more than three halls.
- A goal of one stretch comes into sight late, a few steps before Lara reaches it.

## Rooms

- Most rooms are small, up to about 20 floor sectors, and a hall is built from several rooms. A room has 2 neighbors
  as a rule; one in ten has 4 or more.
- Narrow and open parts take turns, 7 to 20 steps each. Narrow parts are 1 or 2 sectors wide with 6 to 8 clicks of
  headroom, open ones 5 sectors wide or more with 10 to 23 clicks, in great halls 30 and more. A low corridor before a
  hall makes the hall look large.
- Built places have flat floors. Ruins, caves and landscapes do not.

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
- Warm pools against cool ones, black corners, 1 to 2 lights for 10 floor sectors, and a source to be seen for each: a
  skylight, a fire, a lamp.

## Textures

- Few pieces, many times: roughly 150 to 300 in a level, 6 to 8 in one room, and the ten most used cover about half of
  all faces.
- A wall has a base of 2 to 4 clicks, the wall itself, and a band on top. A column has a foot, a shaft and a capital.
  There are clean and broken floors, and edge pieces between intact and broken.
- Most faces show a whole piece, and 4 clicks for 64 pixels is the most common scale on walls. Building walls in steps
  of 4 clicks keeps textures from being stretched.
