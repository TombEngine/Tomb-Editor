# Reference: how the sample levels of Tomb Raider 4 are staged

The numbers behind the design guide of Tomb Raider 4: its sections on how a level is told, on enemies and on pickups.
They are for a level that the user wants in this style, and show what is usual, not what has to be. They come from the
six sample levels to play that shipped with the level editor, a selection and not all levels of the game. "Steps" are
sectors walked, on a way found by a script and not by a player (about 10 percent uncertain). "Middle" is the median,
the range after it holds the middle half. Lengths are in sectors, heights in clicks.

## Levels

| | Settomb | Karnak | Coastal | Catacombs | Cleopal | City |
|---|---|---|---|---|---|---|
| Steps of the way | 386 | 382 | 299 | 293 | 487 | 328 |
| Steps over known ground | 17 % | 23 % | 19 % | 26 % | 28 % | 16 % |
| Rooms on the way | 73 | 53 | 64 | 39 | 74 | 88 |
| First danger at step | 18 | 14 | 57 | 11 | 45 | 0 |
| Longest pause between dangers | 145 | 106 | 57 | 72 | 143 | 112 |
| Steps after the last fight | 59 | 99 | 55 | 62 | 35 | 87 |
| Enemies | 19 | 21 | 13 | 26 | 16 | 21 |
| Fixed cameras with a time, those of flip rooms too | 6 | 6 | 0 | 5 | 2 | 7 |
| Flybys | 6 | 2 | 4 | 1 | 2 | 0 |
| Triggers of cue tracks | 10 | 11 | 9 | 6 | 3 | 6 |
| Triggers of looped tracks | 0 | 10 | 15 | 0 | 2 | 3 |
| Sound sources | 0 | 23 | 17 | 0 | 4 | 1 |
| Medipacks, small and large | 12 | 8 | 5 | 8 | 6 | 10 |
| Secrets | 5 | 4 | 0 | 4 | 1 | 2 |
| Pairs of flip rooms | 35 | 10 | 0 | 5 | 3 | 4 |
| Places with heavy triggers | 17 | 6 | 6 | 19 | 10 | 5 |
| Antitriggers and antipads | 18 | 1 | 4 | 2 | 5 | 13 |
| Fog bulbs | 14 | 40 | 0 | 14 | 4 | 0 |
| Rooms with sky | 0 | 20 | 62 | 0 | 12 | 67 |

`level.style` leaves flip rooms out and counts every trigger that shows a fixed camera, so its number differs a little.
Catacombs has a second branch of about 80 steps that is not in its way.

## What opens, and how it is shown

58 openers of the six levels move something apart from themselves.

| | No camera | Fixed camera | Flyby | Distance without camera | Distance with fixed camera |
|---|---|---|---|---|---|
| In sight (34) | 24 | 7 | 3 | 2.6 (2-6) | 5.1 (4-9) |
| Out of sight (24) | 12 | 11 | 1 | 7.9 (5-13) | 9.0 (3-13) |

| Opener | Number | Fixed camera | Flyby | Nothing | Distance to what opens |
|---|---|---|---|---|---|
| Switch | 21 | 12 | 2 | 7 | 4.7 (3.4-9) |
| Pad or heavy trigger | 17 | 3 | 1 | 13 | 4.1 (2.5-5.4) |
| Floor | 13 | 1 | 0 | 12 | 5.7 (3.5-9.3) |
| Item taken | 4 | 1 | 1 | 2 | 6.6 |
| Lock | 3 | 1 | 0 | 2 | 1.4 |

Of the 12 out of sight without a camera, 7 add one part to a sum, 2 raise blocks, 3 are levers with a door 4 to 8
sectors away.

### Fixed cameras (the 20 that show something that opens)

| | Middle | Middle half | Extremes |
|---|---|---|---|
| Distance to the thing | 3.4 | 2.4-4.0 | 1.8-4.2 |
| Height above it | 4.2 | 3-7 | 1.5-13.5 |
| Angle beside its axis | 16 degrees | 0-56 | 0-90 (13 of 20 within 18) |
| Length | 3 s | 2-4 | 2-6: 2 s 8, 3 s 6, 4 s 4, 5 s 1, 6 s 1 |

A door moves for 2 s, the slowest 3.3 s. It starts with the trigger. 19 of 20 cameras have a clear line to it. Cameras
without a time (4 triggers, City only) hold a view as long as Lara stands there: exits and a street from above.

### Flybys

| Level | On | Seconds | Path | Shows |
|---|---|---|---|---|
| Settomb | start | 25.5 | 11 | first cave, a far light |
| Settomb | reaching a new part | 16.7 | 17 | the built corridor |
| Settomb | reaching a hall | 16.7 | 8 | the hall and its statue |
| Settomb | a guide at his mark | 22.7 | 22 | the way that is open now |
| Settomb | pulley | 25.8 | 10 | doors, new fog |
| Settomb | last lock | 26.7 | 23 | the hall that changes |
| Karnak | item taken | 24.7 | 20 | the hall where it belongs |
| Karnak | switch | 7.3 | 5 | what rises in the pool |
| Coastal | leaving the ruins | 16.7 | 33 | open land |
| Coastal | towers | 10 | 6 | the towers, each time again |
| Coastal | key used | 10 | 3 | the mechanism |
| Coastal | enemies wake | 18.1 | 13 | court and enemies |
| Catacombs | floor has broken | 7.4 | 13 | the hall below |
| Cleopal | start | 13.4 | 10 | pool and garden |
| Cleopal | item taken | 9.2 | 4 | the double of Lara |

Speed 0.7 sectors a second in the middle, 0.3 to 2. Usual flags: cut to the camera, cut back to Lara, black bars,
one-shot. Flyby cameras that set off a trigger: Settomb (fog color, guide, sound). A door opened so: once, in the
training level.

## Sound

- Moments of the 45 cue triggers: act, lock or lever 10, danger wakes 10, arrival or view 7, item taken 5, plain
  threshold 13.
- Between two cues on the way about 30 steps; longest 79 to 304 steps by level.
- Track 19 comes in all six levels, mostly with something solved or taken. Tracks 102, 105, 107, 108 and 110 are set
  again at doorways; that they are background loops is a conclusion from their places.
- Sources: water 17 and wind 6 (Karnak), wind 13 and water 4 (Coastal), 4 at one fountain (Cleopal), 1 wind (City).
  Water sources about 4 sectors apart, wind 5 to 7.

## Enemies

| Kind | Number | Trigger to enemy | Clear line at the trigger | Sectors of the room |
|---|---|---|---|---|
| Skeleton | 40 | 3.4 (1.4-6.5) | 27 | 10 |
| Small scorpion | 26 | 3.2 (2.6-4.1) | 12 | 21 |
| Soldier with rifle | 11 | 7.4 (6.0-8.9) | 2 | 15 |
| Human with sword | 6 | 2.9 (2.3-4.2) | 2 | 24 |
| Crocodile | 6 | 7.9 (3.4-10.2) | 2 | 29 |
| Bat | 6 | 4.3 (2.2-6.0) | 3 | 32 |
| Dog | 5 | 5.0 (4.4-5.2) | 0 | 5 |
| Gun on a stand | 4 | 11 (11-16) | 0 | 12 |
| Harpy | 4 | 6.1 (6-9) | 2 | 16 |
| Boar | 3 | 6.4 | 0 | 111 |
| Statue that wakes | 2 | 5.1 | 2 | 88 |

- Triggers: 88 wake one, 16 two, 2 three, 2 four. Waked by a plain step 98, pad 4, item 4, heavy 3, switch 3, lock 1,
  monkey swing 1.
- From the walk (66 on the way): ahead 25, side 31, behind 10. Same height 70, lower 26, higher 18 (of 114).
- In the same room as the trigger: 46 of 114.

## Pickups

"Aside" is the number of steps from the way, for those that the way comes near.

| Kind | Number | Aside | At most 3 steps | In a jar | In a secret | Most common places |
|---|---|---|---|---|---|---|
| Small medipack | 28 | 3 (2-6) | 13 of 24 | 2 | 2 | dead end 8, corner 6, wall 5 |
| Large medipack | 21 | 7 (2-26) | 7 of 17 | 4 | 6 | wall 6, dead end 4 |
| Shotgun ammunition | 44 | 7 (1-14) | 15 of 34 | 10 | 12 | dead end 18, wall 12 |
| Crossbow ammunition | 27 | 5 (1-14) | 8 of 24 | 7 | 6 | corner 9, wall 8 |
| Uzi ammunition | 16 | 7 (2-18) | 6 of 14 | 3 | 3 | dead end 4 |
| Grenades, revolver | 8 | 2 to 12 | 3 of 8 | 1 | 1 | |
| Flares | 12 | 5 (2-19) | 3 of 10 | 1 | 1 | dead end 5 |
| Key items | 22 | 0 | 18 of 21 | 1 | 0 | dead end 11, wall 5; 8 on a plinth |

| Within 15 steps of a fight | After it | Before it | Neither | Counted |
|---|---|---|---|---|
| Small medipack | 7 | 9 | 12 | 22 |
| Large medipack | 9 | 5 | 1 | 12 |
| Ammunition | 29 | 11 | 23 | 59 |
| Key item | 7 | 4 | 10 | 18 |

- By thirds of the way: small medipacks 14, 5, 5; large ones 8, 2, 7.
- First weapon of its kind, steps to the next fight: 13, 30, 36, 41, 42, 55, 61; at once 0, 1, 1. One has no fight
  after it.
- Under water: 12 pickups, 9 in Karnak.

## Water and moves

- 17 bodies of water, most 1 to 9 clicks deep, three of 16, 25 and 38. Longest swim without air on the ways 16 steps.
  Currents in 3 of 6.
- Stretches of a kind on the six ways: drops 60, climbs 52, jumps 16, swims 15, ladders 9, crawls 8, poles 3, ropes 2.
