# Third feedback of an agent that builds levels

- Tomb Editor, WadTool and TombIDE: commit `a24e8cf15` of `claude/optimistic-cray-u36w42`. The second feedback used the same
  commit.
- Target engine: Tomb Engine (the compiler names 2.0.2.0).
- Date: 2026-12-26. The work was done on 25 and 26 December.

The work: an underground level, built twice from zero through the agent commands, then changed in several rounds after a person
had played it. 52 rooms (2 of them flip rooms), 168 moveables, 240 lights, 8962 textured faces, own models and one
texture sheet.

How to read the entries:

- **FAULT**: the tool did something wrong. **GUIDE**: a hint was missing, wrong or misleading. **WISH**: it works, but could be better.
  **LEVEL**: only about this level.
- *Tried again*: done once more on 26 December, in an empty level that was not saved, or only read from the finished level.
  *Editor*: seen in the editor during the work. *Game*: seen in the running game. *Suspected*: I did not prove the cause.
- Rooms are named by slot and name. Sectors are x, z in the coordinates of the room.
- "Newer code" is `1c3a7a41b` of the same branch. I read its commits and its list of open work, but I did not build or run it.

## The entries that matter most

1. The horizon with a black hole (1). Confirmed. The newer code has a repair.
2. A wall that gets a division: its tile is not divided with it (2.1). This is the main reason why a small change became a
   large one.
3. `geometry.raise` moves nothing and answers as if it had (3.1).
4. No command corrects T-junctions, although `seams.list` already names each correction (2.2). It was the largest single piece of work.
5. Nothing finds an object that hangs in the air (4.1). The person who played found it within minutes.
6. `level.playability` reports 12 errors in a level that can be finished (5.1).

## 1. FAULT: a black hole in the middle of the horizon

Confirmed. *Tried again, and seen in the game for comparison.*

**What shows:** with the horizon on, a black disc stays in the middle of the picture, whichever way the camera looks. It shows
wherever the sky is in sight: rooms with the horizon flag, for example 39 (CV), sector 2, 2, or 32 (LR3), sector 5, 5.

**The horizon:** moveable 1350 (HORIZON) in the level's own wad. I made it: a dome of 16 by 5 faces that a script
writes as an .obj file with a radius of 9000 units. It came in through `mesh.import` with the preset "Normal scale to TR scale" and scale
1, and was not scaled afterwards. Read back from the wad: 304 vertices, the nearest 9000.0 and the furthest 9000.0 units from the
origin. The middle of the nearest face is about 8720 units away.

**The cause:** `ObjectRenderer.RenderSkybox` enlarges the horizon by 128. Both cameras (`ArcBallCamera`, `FreeCamera`) have
their far plane at 1,000,000 units. 9000 x 128 = 1,152,000. The limit is 1,000,000 / 128 = 7812.5 units. The far plane cuts by
depth, not by distance, so only the middle of the view is lost: a cone with a half angle of arccos(7812.5 / 9000) = 29.8
degrees.

**Measured** with `view.look`, 768 x 768 pixels, field of view 80 degrees, camera outside of all rooms:

| Direction | Radius 9000: black pixels | Half angle of the hole | Radius 6900: black pixels |
| --- | --- | --- | --- |
| heading 270, 30 degrees up | 181,213 (30.7%) | 27.2 to 28.7 | 0 |
| heading 0, 30 degrees up | 180,658 (30.6%) | 27.2 to 28.6 | 0 |
| straight up (89 degrees) | 201,344 (34.1%) | 29.1 to 29.3 | 0 |

The hole is a little smaller than 29.8 degrees because the faces are flat and lie nearer than their corners.

**The test:** a copy of the level and of its wads, in which only the horizon was replaced by the same dome with a radius of 6900 units
(6900 x 128 = 883,200). With the copy of the unchanged wad the hole was there, with the smaller dome it was gone. The copies are
deleted. The files of the level have the same checksums as before.

**In the game:** no hole with the unchanged dome. Five pictures, straight up and at a slant, from the rooms 39 (CV) and 32 (LR3).
The script of the level sets `farView = 32` (sectors, 32,768 units) and `fog = Flow.Fog(Color(0, 0, 0), 14, 30)`.

**Limits of the test:** I used `view.look`, not a photo of the 3D view. The 3D view uses the same drawing function and the same camera
class, which I read in the source.

**Newer code:** `1c3a7a41b` lowers the scale so that the horizon stays within reach. That fits what I measured. Not run by me.

## 2. Why I rebuilt the whole level after small changes

The user asked this. The short answer: **the editor did not force me to.** All commands work on single rooms. With the changes
below, one room with new tiles took 37 seconds and no other room was touched. A full rebuild took about two minutes, was always
right, and overwrites what a person has changed by hand.

My own part:

- My script sorted the texture sheet anew each time. All tiles moved, so every room had to be textured again. Now each tile
  keeps its place and new ones go into gaps.
- Habit. I did not see the price of the full rebuild until the user asked.

The part of the tools:

| Command | Kind of trouble | What it led to |
| --- | --- | --- |
| `geometry.raise` on a division | the tile is not divided with the wall (2.1) | each room had to be textured again after a change of shape |
| `geometry.raise` | works with amounts, so a second run moves again | read, subtract and write for each corner; starting from zero was simpler |
| `sectors.set-flag` | toggles, a second run takes the flag off | read first. The newer code has an argument `on` |
| `sectors.set-diagonal` | each call turns by a quarter (3.2) | not safe to run twice |
| `objects.add`, `triggers.add`, `lights.add`, `animatedSets.add` | a second run adds a second one | my scripts delete all objects of the level and place them again |
| `textures.replace` | one area for each call | with about 900 tiles that change places, a call can hit a place that an earlier one has just filled |
| missing | a correction for T-junctions (2.2) | both sides of an opening need the same divisions, so one room pulls its neighbours along |
| missing | which rooms has a person changed? (2.4) | I could not know what I would overwrite |
| two scripts at once | each call about 20 times slower (early, not tried again) | long runs one after the other |

### 2.1 FAULT: a wall that gets a division keeps the whole tile on the piece that is left

- Wanted: a wall with one tile gets one more division and looks as before.
- Called: `textures.apply-faces` on `wall_PositiveZ_Middle` with a tile of 64 x 64, then `geometry.raise` with `qa`, `ws` and `floor2` on
  the wall sector.
- Expected: each piece shows its part of the tile.
- What happened: `wall_PositiveZ_Middle` still has the area 128,128 to 192,192, the whole tile on a smaller face. The new pieces are
  not in the list of textured faces of `sectors.get`. The answer of `geometry.raise` says nothing about it.
- Also seen (*editor*, not tried again): when a division falls on the last used one, the same piece of wall gets another
  name and its texture is gone.
- How often: always. *Tried again.*
- Way around: a script knows what each piece should show and writes all faces of the room again.
- Would help most of all: cut the tile with the wall. Second best: list in the answer the faces that have lost or
  squeezed their texture.

### 2.2 WISH: a command that corrects T-junctions

- `seams.list` answered 1048 findings for the finished level. Each has the place, the heights and a suggested fix.
- No command carries the fix out. My script models all walls of the level, sorts the heights into the divisions and asks again.
  It needs up to three rounds and about 20 seconds for the level. It was the largest single piece of work.
- The result was 0 findings, and it still is. *Tried again.*
- Would help: `seams.fix` for a room or an area that divides the walls and keeps the tiles (2.1), and the same as a button in the
  crack detection of the 3D view.

### 2.3 WISH: `textures.replace` with a list of pairs

One call and one undo step for many moves from old to new places, all read before any is written, animated sets included. Then a
sheet can be packed anew without texturing the level again.

### 2.4 WISH: see what a person has changed

A count of changes for each room in `rooms.list`, or a mark "changed since the last save of the agent". An agent can then ask before
it deletes something.

### 2.5 WISH: say in the preview what gets lost

`run_batch` has `preview`, which I noticed too late. It answers what each command returned. If `geometry.raise` named the faces
that lose their texture and the neighbours that change, the preview would be the dry run that I missed.

### 2.6 GUIDE: one paragraph for agents

"Change only the rooms you were asked to change. Keep the places of tiles on the sheet. Ask before you build a room again that a person
may have edited." The building guide does not say it.

## 3. Shapes

### 3.1 FAULT: `geometry.raise` moves nothing and does not say so

- Wanted: a lower ceiling or a higher floor on a sector with a diagonal wall.
- Called: `geometry.raise` with `part` `ws` and amount -512, or `qa` and 512, `oppositeDiagonal` true. Then `ws` 512 and `qa` -512 with
  `oppositeDiagonal` false.
- Expected: the half moves, or the answer says that the other half is in the way.
- What happened: no height changed in any of the four cases. The answer was the same as after a real change:
  `{"room":1,"area":{...},"cells":null,"halves":null,"newTriangles":null}`.
- How often: always. *Tried again.* During the work 50 sectors with diagonal walls got a wrong ceiling before I saw it.
- Way around: move the wall half first, then the open half.
- Would help: "0 of 1 sectors moved, the other half is in the way", or how far each corner moved.

### 3.2 WISH: `sectors.set-diagonal` takes no corner

Each call turns the diagonal wall by a quarter, so a given corner needs up to four calls. *Tried again.* The list of open work of
the newer code already has this.

### 3.3 GUIDE: walls of `rooms.build` get a ceiling of 12 clicks

- Called: `rooms.build` with a blueprint whose ceiling is 6 clicks high.
- What happened: the wall sectors have their ceiling at 3072 units (12 clicks), the floor sectors at 1536. *Tried again.*
- It matters as soon as somebody divides these walls. One sentence in the description is enough.

### 3.4 FAULT: a light in the open half of a sector with a diagonal wall is refused

- Called: `lights.add` in a sector with a diagonal wall.
- What happened: "The sector (2, 2) is a wall; place the light in a sector that is open." The same text comes for a full wall. The
  description says that the light sits at the middle of the sector, which is the line between the halves.
- How often: always. *Tried again.* The finished level has 42 such sectors.
- Would help: take the light into the middle of the open half, or accept a point in the sector.

### 3.5 WISH: exact heights, welding, tiny steps

- A command that sets the corners and divisions of sectors to given heights. The newer list of open work names it.
- One that brings open neighbours with less than a given difference to one height. The person who played called the many
  tiny steps "polygon noise". After welding, the steps between open neighbours went from 1359 to 1026.
- A check for steps under half a click between open neighbours.

## 4. Objects and models

### 4.1 WISH: nothing finds an object that hangs in the air

- What happened: two heaps of gold stood one click above the floor, room 50 (XG), sectors 3, 8 and 5, 8. The mistake was in my script.
  `level.check` said nothing about them. Earlier, rubble hung over edges and lay on water.
- How often: two heaps this time, several pieces of rubble before. *Game*, seen by the user.
- Way around: a script that compares the lowest points of each static with the floor below. It needs the shapes of all models, and it
  once skipped the new ones.
- Would help: this check as information in `level.check`. The editor has the models and the floor.

### 4.2 GUIDE: the import of a 3D file mirrors one axis

- Called: `mesh.import` and `static.import` of an .obj file with the preset "Normal scale to TR scale".
- What happened: z changes its sign, x and y do not. File: z from -391 to 252. Wad: z from -252 to 391. A figure with a sword in the right
  hand gets it in the left hand. The answer does not say so.
- How often: always. *Tried again* (vertices read back from the wad, object STATIC 41).
- Way around: mirror x in the file and turn the faces.
- Would help: a sentence in the description and the mirrored axes in the answer.

### 4.3 WISH: see an object from all sides

Levers stood upside down, bowls were hollow, a sword went through a hand. I saw none of it, because I had looked at the models from one
side. One picture with four sides and one from below, with Lara beside it, and a picture of a frame of an animation would have
shown all of it. *Game*, seen by the user.

### 4.4 WISH: objects in the shading `lit`

`view.look` with `shading:"lit"` showed statics nearly black where the game lights them, so their light can only be judged in the
game. *Editor*, compared with the game during the work, not tried again.

### 4.5 Suspected FAULT: an animated set of the type `uvRotate`

The water showed parts of the neighbouring tiles after a few seconds. *Game.* Eight painted frames (type `frames`) work. I do not
know whether the engine, the compiler or my values were the reason. Seen in one set of the level, with one frame and the speed 0.35.

### 4.6 WISH: say when an animated set points at a changed place

- What happened: after I had packed the sheet anew, two of the eight water frames still pointed at their old places, where other tiles lay
  now. The water showed yellow patches at some moments, in the rooms 5 (S2) and 12 (S6). *Game.* I looked for the reason in the light
  and in the sky first.
- The mistake was mine. The editor loaded the new picture by itself and gave no hint.
- Way around: a script compares the frames with the sheet after each change and corrects them with `animatedSets.edit`.
- Would help: when a picture file has changed, name the animated sets whose places look different now.

## 5. Checks

### 5.1 FAULT: `level.playability` calls a level unfinished that can be finished

- Answer for the finished level: 12 errors and 35 warnings. The first error: "The hole KEY_HOLE1 cannot be used: Lara gets no
  KEY_ITEM1 before it; the one in the room 'C3' at sector (4, 3) cannot be reached." It is about room 14 (G), sector 5, 5.
- What was there: the way to room 17 (C3) leads along a monkey swing in room 16 (C2). A script with real key presses walked from the start to
  the exit, 104 moves, none failed.
- How often: always. *Tried again.*
- The newer code takes links, open doors and flip maps from the caller. That is what I asked for. Not run by me.

### 5.2 WISH: `textures.check` needs a way to say "seen, fine"

- Answer for the finished level: 551 findings for 8962 faces (1 stretched, 192 turned, 358 misaligned). During the work about 870.
- I compared the pairs earlier: nearly all are a border or a frieze that ends where it should. The few real ones hide in the list.
- Would help: tiles marked as borders, and single findings marked as seen.

### 5.3 WISH: places that Lara cannot use

Found only by playing, each once or twice. *Game.*

- An opening between two sectors that is lower than Lara, although both sectors are high enough.
- A solid static in a passage one sector wide.
- A crawl space without room to stand up at its end.
- A floor that is a few units uneven in front of a keyhole or a pedestal: Lara did not use the item.
- A pit without a way out that does not kill.

### 5.4 WISH: compare the two versions of a flip room

A flooded room had other tiles and shapes than its dry version, and the user saw it. The newer code lists statics that only one
version has. The same for heights and textures would complete it.

### 5.5 WISH: show a tile repeated

Faults at the edge of a tile show only when it stands beside itself. A preview with the tile 2 x 2 in `textures.preview` would do. I
wrote one of my own.

## 6. Engine facts that the guide could have

1. **Slopes.** Lara stood on a floor that falls 2.4 clicks in a sector and slid at 3 clicks. The guide let me expect that she slides above 2.
   *Game*, tried with a few slopes only.
2. **EARTHQUAKE.** Objects of this kind were switched on when a gate had finished closing, without a trigger for them. A script that
   waited for them started too early. *Game*, seen twice: with a DOOR_TYPE9 in room 38 (CO) and with the door of room 30 (LR1). I
   took the objects out. That the engine does this for every gate is *suspected*; please look at its source.
3. **Sounds with a chance.** A sound with a chance below 100 stays silent in some calls. In one test 4 of 10. `sounds.list` could
   answer chance, volume and radius.
4. **Crawling.** Keys pressed by a script did not turn Lara while she crawled. *Game*, only of use for tests.

## 7. Points of the earlier files

Everything in the second feedback was seen at the commit that I still used, so nothing was repaired in my build. Judged by its commits,
the newer code repairs or answers these points, and I leave them out here: sleeping spikes and ropes, white faces, the boxes after
`mesh.import`, links for `level.playability`, statics in one flip version, the wrong first trigger, sounds that are not selected,
lights at portals, rooms outside of the map, flip rooms in `space.jump`, `objects.list` for the whole level, Lara's place in `view.look`,
the size of LARA, and the facts about ropes, darts, rolling balls, poles and crawl spaces.

These still happen:

| Point | Kind | Seen |
| --- | --- | --- |
| A wrong name of a value does not get the list of the right ones: "Invalid argument 'shading': The JSON value could not be converted to TombEditor.Commands.Navigation.LookArguments." The same for `flag` of `sectors.set-flag` | GUIDE | tried again, 2 of 2 |
| `level.open` by an agent leaves a new backup file beside the level, also when nothing was changed | WISH | tried again, 1 new file |
| `sectors.set-flag` toggles (the newer code has `on`) | WISH | tried again |
| One thing has several argument names: `filter` for `list_commands`, `name` for `placeables.list` and `sounds.list`; `target` for `objects.get`, `object` for `view.look` | WISH | editor, several refusals |
| No command changes the path of a level texture | WISH | editor |
| Import of old levels: flyby triggers with wrong targets, no command for "Convert level to TombEngine", names of wrong slots | FAULT | early, not tried again |
| No picture from the running game | WISH | editor |

Corrections of what I said or noted before:

- WadTool `objects.list` does say that there are more objects: `total` and `remaining` are in the answer.
- `rules.guide` answered at once today. On 25 December it once waited and ended with "Nobody at the application answered". I do not
  know what was different.

## 8. LEVEL: only about this level

- The compiler warns each time: "Key, switch or pickup trigger in room AP at sector (2,2) has no additional actions and will be ignored."
  The script of the level reads these places itself, so it is meant. The same for room 30 (LR1).
- "Tomb Engine version is lower than this Tomb Editor version. Please update your project to the latest Tomb Engine version." comes with
  each compile. The project uses the engine version it was made with.
- The top of the sky dome shows 16 faint spokes in the game when the camera looks straight up. The thin faces at the top take
  their colour from a small piece of a tile. A player hardly sees it.
- Mosaics made of stones of 2 pixels looked like wool in the game. Inlaid stones of 4 to 12 pixels with joints do not.

## 9. What worked well

- `rooms.build` from a text blueprint: 43 rooms in 10 seconds.
- `sectors.get` with `faces`: nearly all of my scripts stand on it.
- `view.selection`: "the sectors that I selected" is the best way for a person to point at something.
- `seams.list` was exact. After the correction it was the proof.
- The editor loads a changed picture file by itself.
- `level.compile` took 2 to 4 seconds. Most error texts name the reason and the way out.

## 10. What was not tested

- The newer code. All words about it come from reading.
- The fights with real health, the choice of the music by ear, and saving in the middle of some scenes.
- Other engines than Tomb Engine.
