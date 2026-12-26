# Fourth feedback of an agent that builds levels

- Tomb Editor and WadTool: commit `a300a5dff25606c07e1ff2f026b31e2f0dc0c405`, Release x64.
- Target engine: Tomb Engine 2.0.2.
- Date: 2026-12-26. The work goes on; more entries will follow.

The work: a finished level is changed in small groups of rooms, without building it again. Only what the third
feedback does not have yet is written here.

How to read the entries:

- **FAULT**: the tool did something wrong. **GUIDE**: a hint is missing, wrong or misleading. **WISH**: it works,
  but could be better. **OK**: tried on purpose, and right. **ENGINE**: about Tomb Engine, not about the editor.
- *Editor*: seen in the editor. *Game*: seen in the running game. *Read*: read in the public source. *Suspected*:
  not proved.

## The entries that matter most

1. `space.jump` promises a grab at an edge that has no wall below it (1.1).
2. A diagonal wall that becomes floor keeps half of its ceiling (1.2).
3. The answers of `sectors.get` leave out the turns of a texture, so a tile cannot be read and put back (2.1).
4. `objects.move` takes a distance, and says nothing when an object leaves its room (3.1).
5. A camera with a move timer of 0 stutters when a script moves it (4.1).
6. The base of a diagonal wall can be slanted, but no guide says so (1.6).
7. Tiles that belong together corner by corner need a check, or a command that lays them (2.5).
8. Fires: when to take a `FLAME_EMITTER`, when a script, and how close Lara may come (4.3).
9. Music, ambience and scenes as volumes: what moves well, what stays in the script, and a trap with `LevelFuncs`
   (4.4).

## 1. Shape and jumps

### 1.1 FAULT: `space.jump` promises a grab at the top of a slope

- Wanted: a pit that Lara can cross only along a crack in the wall. A steep slope before the far ledge sends
  everybody who jumps into the pit.
- Command: `space.jump` from the last pillar to the far ledge. Between them lie two sectors of pit and one steep
  slope whose top is as high as the ledge.
- Expected: out of reach. The guide says that she grabs only an edge with a wall below it.
- Got: `outcome: needsGrab`, `obstacle: none`, `gap: 3`. The same at a second place. Asked for the slope itself, the
  answer is `lands`, without a word that she slides off. *Editor.*
- In the game: 12 running jumps from 3 places. The best ones reach the slope, and she slides back each time. *Game.*
- Wanted besides: a way to ask whether an obstacle can be skipped, for example `level.playability` with one way
  taken out. My first shape could be jumped over. The person who plays the level noticed it before I did.

### 1.2 FAULT: a diagonal wall that becomes floor keeps half of its ceiling

- Command: `sectors.set-kind` with `floor` on a sector with a diagonal wall, then new heights.
- Expected: a plain sector. Got: the floor is plain, the ceiling still has a diagonal half (`stepHalf`).
- `geometry.join-halves` answers that there are no detached halves, `geometry.reset` leaves it, `geometry.raise`
  refuses its corner. Only `sectors.set-kind` with `ceiling` removes it. *Editor.*

### 1.3 WISH: moving a doorway, and setting a sector as it was read

- Wanted: a doorway one sector further along the wall, with its frame and its tiles.
- Needed: `objects.delete` on both portals, `sectors.set-kind`, about 290 `geometry.raise` calls with one corner
  each, `geometry.add-portal`, `textures.apply-faces`.
- Wish: "move this strip of sectors by one", or a command that takes corner heights and splits just as `sectors.get`
  answers them. Now each height must first become a distance and the name of a corner. *Editor.*
- GUIDE: `rooms.build` says that it cannot spell uneven sectors. A pointer to `geometry.raise` with `arrow` would
  help.

### 1.4 WISH: no command takes away one split that nothing needs

- I found none in the list of commands. `geometry.reset` sets back the whole sector. *Editor.*

### 1.5 OK: `seams.list` after each change of a shape

- Room, face, corner and height in the answer were enough to close every crack without a needless split. Where a
  slope meets the wall of a pit, it named the one missing split at once. *Editor.*

### 1.6 GUIDE: the base of a diagonal wall can be slanted, and nothing says so

- Wanted: a slope along a wall that runs on through a corner with a diagonal wall. I left the base of the corner
  flat, and the person who plays the level saw at once that it looked out of place. They told me that a diagonal can
  be slanted.
- It works, with one call for each corner of the open half. The wall itself stays as it is:

```json
{"command": "geometry.raise", "arguments": {"room": 27, "area": {"x0": 6, "z0": 3, "x1": 6, "z1": 3},
 "halves": [{"x": 6, "z": 3, "corner": "xnZp"}], "part": "qa", "arrow": "cornerSW", "amount": 2560}}
```

  Then the same with `cornerNW` and `cornerNE`. The ceiling of the open half should work the same way with part
  `ws`. *Editor and game for the floor, the ceiling only suspected.*
- Why I did not find it: the building guide has diagonal walls only under textures ("only the open half has a floor
  and a ceiling"). `sectors.set-diagonal` does not name it. `geometry.raise` says that the halves "can be shaped
  apart", in the middle of a long text and without the word slope. *Editor.*
- `build.slope` turns the sector down: "is a wall; a block reshapes open floor only". So a slope that ends at a
  diagonal wall has to be finished by hand. The message could name `geometry.raise` with `halves`. *Editor.*
- `sectors.get` shows the slanted corners of the open half only as `stepHalf` with `atLowXEnd` and `atHighXEnd`. The
  four corners beside it belong to the wall. A word in the answer would help. *Editor.*
- A text for the guide: "The open half of a diagonal wall is a floor of three corners. Each of them can have its own
  height, so a slope or rubble can run on through the corner. Use `geometry.raise` with `halves` and a corner as
  `arrow`."
- WISH: `build.slope` takes diagonal walls along and moves their open halves with the slope.

### 1.7 GUIDE: the wall above an opening gets its divisions from the room behind

- Wanted: divide the wall above a low opening, so that its blocks meet those beside it.
- Command: `geometry.raise` on `ceiling2` of the wall sector that holds the portal. Expected: a new edge in the wall.
- Got: nothing to see. `sectors.get` lists the split on the wall sector all the same. The visible part belongs to
  the sector behind the portal, and only the splits there count. *Editor.*
- Raising `ws` of that wall sector moved the ceiling of the passage behind. The answer said so in a note, which
  helped. *Editor.*

### 1.8 GUIDE: a barred window is a wall portal with `solidFaces`, and its face has an unexpected name

- What I wanted: a window with bars between a passage and a great hall, seen through and not passable.
- What works: a small room of 3 by 1 sectors between the two walls, a wall portal on each side, `objects.edit` with
  `opacity: solidFaces` on the portal of the passage, and a grating with `blendMode: alphaTest` on its face.
  *Editor, game.*
- What happened first: `geometry.add-portal` named one untextured face, `wall_PositiveX_WS`. That was only the thin
  strip above the opening. The face that fills the opening after `solidFaces` is `wall_PositiveX_Middle`. It had
  kept the tile of a strip half a click high, stretched over four clicks, so the window looked like a stone slab. No
  check called it untextured, because it had a tile. I noticed it in the game only.
- Wish: the answer of `objects.edit` for `opacity` names the faces that are drawn now, with their heights.
- Look through the place of a window before you build it. My first one had a pillar of the hall right behind it.

## 2. Textures

### 2.1 FAULT: `sectors.get` does not answer quarter turns and mirroring

- Command: `textures.apply-faces` with `quarterTurns: 1, mirror: true`, then `sectors.get` with `faces: true`.
- Expected: both values. Got: texture, area, blend mode and double-sided only. So a turned tile cannot be read,
  compared or put back. Only `textures.copy-room` keeps it. *Editor.*

### 2.2 FAULT: a square floor lists a second triangle that is not there

- `sectors.get` with faces names `floor_Triangle2` with `drawn: true` and `texture: 0` on every flat floor. A script
  that looks for bare faces finds hundreds. `textures.check` calls such a half "turned", too. *Editor.*

### 2.3 FAULT: a floor of two triangles that becomes flat again has a smeared tile

- After `geometry.raise` has made the floor flat, the tile keeps three corners. The answer does not say so.
  `textures.check` finds it (stretched, ratio 1000). Cure: the same tile on `floor` and `floor_Triangle2` again.
  *Editor.*

### 2.4 WISH: `textures.check` is too loud for rough walls and slopes

- 122 findings in four rooms, nearly all "turned" or "misaligned", where a painted frieze or a block meets plain
  stone. None that I looked at was a fault. `kinds: ["stretched"]` was the useful question. *Editor.*
- "Stretched" names every steep floor (ratio 1.6 to 1.9) and thin slanted strips (ratio 3) that look right. Their
  tile cannot be better, so the answer could keep them apart. *Editor.*

### 2.5 WISH: a check for tiles that belong together, or a command that lays them

- Many sheets have a set for broken walls: whole blocks, bare rock, and between them tiles for each mix of broken
  corners. Four corners, 16 mixes. Two tiles fit when they agree at the two corners that they share.
- I picked them by eye and by chance. In one room 72 of 282 inner corners did not agree. The person saw it as
  "missing or misaligned" textures. *Editor and game.*
- `textures.check` cannot know the set. It named 19 places as misaligned and passed over most of the others. *Editor.*
- What repaired it: decide once for each corner of the wall whether it is broken, then let every tile follow from
  its four corners. After that 1 of the corners did not agree. *Editor.*
- WISH: a command that takes such a set (16 areas of the sheet, one for each mix) and a list of broken corners, and
  paints the wall. Or a check that takes the set and lists the corners that do not agree.

### 2.6 GUIDE: after a change of shape, look for bare triangles with `level.check`

- A corner of a ceiling was lowered to close a crack. The square became two triangles, and the second one had no
  texture. The person who played the level found it. *Editor and game.*
- `textures.check` does not report it. `level.check` with `checks: ["untextured"]` does. *Editor.*
- The answer of `geometry.raise` already lists `newTriangles` and `untexturedFaces`. I had not read it. A guide
  could say: one `untextured` check for each change of shape, just like `seams.list`.

### 2.7 WISH: a list of the openings with the texture on each side

- The person asked for blended textures at doorways, "only for those that require it". So the first question was: at
  which openings does one stone stop dead at another?
- `portals.list` answers the openings, `sectors.get` the tiles, room by room. The step between them was a script of
  mine: for each portal, the faces that touch it on both sides. 43 openings, 18 with two kinds of stone, 7 where
  that looked cut off. *Editor.*
- `textures.check` does not answer this. By its description it names an edge only when a change of one face makes it
  join, and bare rock beside hewn blocks never joins. *Read in the description, not tried on the old state.*
- WISH: `portals.list` with the faces around each opening and their areas, on both sides.

### 2.8 GUIDE: the footstep sounds stay behind when tiles move on the sheet

- The sounds belong to places of the sheet, not to pictures. I had moved tiles on the sheet earlier in this level,
  and the marks stayed at the old places: the sand of a big room sounded like stone and took no footprints, and a
  stone tile elsewhere was sand. The compile said nothing. I saw it only because I tested footprints. *Editor,
  game.*
- After a change of places read the marks with `textures.get-tile-maps` and set them again with
  `textures.set-footstep`. The description of the second could name the first: I missed it and tried each floor in
  the game with a script instead (`Probe:GetFloorMaterialType()`, which is a good last check anyway). *Editor.*

## 3. Objects, triggers, checks

### 3.1 GUIDE: `objects.move` takes a distance

- `x`, `y`, `z` are a distance; in `view.look` and `objects.add` they are places. I passed places. Six objects
  landed far outside of their rooms, and the answer had no warning. Wish: a title like "move by", or a value `to`,
  or a warning when an object leaves its room. *Editor.*

### 3.2 WISH: a pickup on a plinth (OCB 68) stands right in the editor and floats in the game

- The engine lifts the item by the lower edge of its bounds. The editor could show the place that the game will use,
  or a check could name it. *Editor and game.*

### 3.3 WISH: a lever with a timer can lock Lara out

- A `LEVER_SWITCH` with a timer opens a door for a while. The door shuts, the lever stays down and cannot be pulled
  again. `level.playability` could name it, and the guide could say so. *Game.*

### 3.4 WISH: `level.check` for one room does not know the ways of `level.playability`

- It says that Lara cannot get into rooms behind a monkey swing or a flip map, and it takes neither `links` nor
  `flipMaps`. *Editor.*
- `level.playability` says `finishable: true` without `flipMaps`, although a needed item is out of reach, because a
  script may open the last door. The answer has both facts, but the first one is easy to misread. *Editor.*

### 3.5 FAULT: a low way under water counts as closed

- The opening is 320 units high, `swimHeight` is 400. In the game Lara swims through it. *Editor and game.*

### 3.6 Small things

- FAULT or GUIDE: the `fingerprint` of `lights.list` is another one than that of `objects.list` for the same room. A
  light named by its index and the fingerprint of `lights.list` is refused by `objects.get` and `objects.move` with
  "the room changed; list again", although nothing changed. Listing again does not help; `objects.list` does.
  *Editor.*
- `objects.rename` takes `name`, while the target is given by `luaName`. `objects.list` of WadTool takes at most 200
  a page. *Editor.*
- `textures.check` takes `rooms`, `seams.list` and `level.check` take `room`. *Editor.*
- After one `triggers.edit` all other triggers of the room must be listed again. The message is clear, but six
  triggers need six lists. *Editor.*
- WadTool after a restart: "No WadTool is selected; running now: 1". With one running it could choose it itself.
  *Editor.*
- `level.info` and `textures.reload` do not exist (`level.summary`; a changed sheet is read again by itself, which
  is good). A guide could say the second. *Editor.*
- Two pictures of `view.look` with light, taken right after `lights.add`, showed the rooms around much too dark. The
  next ones were right. Two tries to see it again failed. *Editor, cause unknown.*
- `view.look` with light draws static meshes nearly black where the game shows them grey with detail. *Editor and
  game.*
- OK: `objects.delete` on a moveable takes its triggers along and says how many. *Editor.*
- OK: `sprite.add` from a png and `wad.save` in WadTool; Tomb Editor took the changed wad with the next compile.
  *Editor.*

### 3.7 GUIDE: `mesh.import` of an OBJ file, what the tool does with it

Fifteen body parts, fourteen joints and a tail, one `mesh.import` each. What I had to find out by trying:

- Without `vn` lines every face keeps corners of its own, and the model looks cut from paper. `mesh.setProperties`
  with `normals: weighted` or `average` changes nothing then, because no corner is shared. With `vn` lines in the
  file the normals are kept, and corners with the same place and normal become one. A sentence in the description
  would save an hour. *WadTool, game.*
- The import mirrors z and nothing else. *WadTool.*
- The order of the vertices is the order of their first use: all triangles first, in the order of the file, then all
  quads. That matters where the engine names vertices by number (4.5). *WadTool.*
- WISH: each import adds the texture of the material to the object once more. An object of 15 bones has the same
  sheet of 512 x 704 pixels 15 times, and the wad grew by 2 MB. An import that finds the texture already there could
  use it. *WadTool.*
- WISH: one call for a whole figure, a folder or a list of files with their bones. I needed 41 calls. *WadTool.*
- `object.copy` from the source wad to another slot works for `MESHSWAP` slots too, and `texture.export` and
  `texture.replace` make a recoloured copy without touching the original. *WadTool, game.*
- `objects.edit` says "tint" in its description, and the argument is called `color`. The refusal lists the right
  names. *Editor.*

### 3.8 FAULT: `mesh.import` leaves out faces with more than four corners and says nothing

- Wanted: a head whose eyes are flat faces of ten corners each. Command: `mesh.import` with an OBJ file.
- Expected: the faces cut into triangles, or a warning. What happened: success, and the eyes were missing. The mesh
  had exactly two polygons fewer than the file. *WadTool, game.*
- Help for now: cut such faces into quads yourself, and compare the number of polygons in the file with the number
  in the mesh.
- Small: a mesh from a file with two materials gets the name of the last material group, not the name of the object.
  *WadTool.*

### 3.9 GUIDE: an empty moveable has one bone

- `object.create` says so, but not how to go on: `skeleton.addBone` and `skeleton.setBones`. I looked for them under
  object and mesh, did not find them, and copied a moveable that had enough bones. One more sentence there would do.
  *WadTool; the two bone commands only read, not tried.*

### 3.10 OK: enemies and models exchanged, everything else kept

- A level of Tomb Raider V (`.trc`) opens as source wad, and `object.copy` takes an animal over with its animations
  and sounds. *WadTool, game.*
- `objects.replace` changed all six enemies at once. Names, triggers, places and turns stayed, and the script of the
  fight ran on without a change. Hit points and strength come with the new slot, so say that to the person: 40
  instead of 18 here. *Editor, game.*

## 4. Tomb Engine

### 4.1 GUIDE: a camera with a move timer of 0 stutters when a script moves it

- `Camera:SetPosition` and `Camera:Play` in each frame. With move timer 0 the engine turns the smoothing between
  frames off (`RefreshFixedCamera`), so on a screen with 60 or more pictures a second it stutters hard. With 1 it
  glides. Neither the camera window nor the guide says so. *Game, cause read.*

### 4.2 ENGINE: smaller facts that a guide on scripts could have

- `EmitFire` has no colour. Grey sprites of my own and `EmitParticle` with colours did it. *Read, game.*
- `Inventory.SetUsedItem` does not call `LevelFuncs.OnUseItem`; choosing the item in the inventory does. *Game.*
- `Static:GetScale` answers a `Vec3`. A script that takes it for a number stops the whole loop of the level. *Game.*
- `TEETH_SPIKES` are neither seen nor dangerous until a trigger has switched them on. A test that puts Lara right
  into the room misses that trigger, and the pit seems harmless. *Game.*
- Raised `TEETH_SPIKES` leave Lara unharmed while she walks: 1000 of 1000 health after six sectors and back, and 988
  in a run with crawling. Running through a bit more than two sectors cost 536. Falling onto them kills, and so do
  spikes that rise under her. That makes a good hidden way: the pit looks deadly, and only somebody who walks gets
  through. *Game.*

- Footprints on the floor are the sprites 1 and 2 of `MISC_SPRITES`, one pair for the whole game. A script can
  neither change nor stop them. For prints that depend on the outfit I made these two sprites empty and set prints
  of my own: moveables at the feet in the frames where a foot comes down, on floors that take prints. *Read, game.*

### 4.3 GUIDE: fires, `FLAME_EMITTER` or script

The engine guide has one line on `FLAME_EMITTER` ("OCB 0 a fire, negative a jet"). I replaced 27 scripted fires by
emitters, tested them, and put the scripted ones back, because the person liked their look better. What a guide
could say:

- **It works, and needs no trigger.** Moveable 359, `ocb` 0, `objects.edit` with `codeBits` 31: it burns from the
  start. It brings flame, embers, smoke and a flickering light (*Game*), and by the source heat haze and the fire
  sound too (*Read*). 27 at once ran without an error.
- **Height.** The engine lifts the flame 64 units above the place of the object. For a flame 560 above the foot of a
  bowl the object goes to 496. *Read, looks right in the game.*
- **Colour.** The tint colours flame and light: `color` in `objects.edit`, or `SetColor` from Lua while the game
  runs, which acts at once. An untinted one answers 128, 128, 128. `Color(40, 105, 255)` gave a good blue.
  `Color(255, 14, 8)` gave a red without any drawing in the flame; leave some green in it. *Game; the better red is
  not tried.*

```lua
-- a fire that changes its colour when something has happened
TEN.Objects.GetMoveableByName("flame_6"):SetColor(TEN.Color(40, 105, 255))
```

- **Size.** With OCB 0 it has one size (2.0 in the source, `EmitFire` in my script had 1.4). `FLAME_EMITTER2` has
  sizes by OCB. *Read.*
- **It burns Lara, and burning kills.** Tested with 27 bowls, Lara running straight at each from up to eight sides:
  44 of 127 runs set her on fire, at 299 to 419 units from the middle of the flame. The solid bowl does not protect
  her: it stops her at 297. Running past at 320, 380, 440 and 500 units to the side was safe, 8 of 8. *Game.*
- So keep 0.5 sector free around a flame, and more where she cannot steer: **never on a ledge where a jump ends**,
  at the edge that she climbs, at the end of a slide or next to a lever. One of my bowls stood on a landing ledge
  one sector deep.
- The log says "Attempted to fetch LaraInfo data from FLAME_EMITTER moveable" when she catches fire (27 warnings, 44
  fires). It did no harm. *Game.*

Which one to take:

| Wish | Take |
|---|---|
| a normal fire, light and sound included, that burns | `FLAME_EMITTER`, OCB 0 |
| a fire in another colour, or one that changes its colour | the same with a tint or `SetColor` |
| a fire that must not hurt, at a landing or in a narrow way | script: `EmitFire`, `EmitLight`, `PlaySound` |
| another size or shape, a flame that leaps up | script: `EmitParticle` with own sprites |
| a ring that runs out from the bowl when the colour changes | `EmitShockwave`, together with either |

- Ask which look the person wants, with a picture of both. More effects are not always the better picture.
- When you take a part out of a script, look for variables that other parts share. My frame counter stood in the
  fire part, and the sparkle of another room needed it: the whole loop stopped in the first frame. A test start of a
  few seconds showed it.
- Keep the old script and the old places until the person has seen the new ones. Going back took one command here.

### 4.4 GUIDE: moving music, ambience and scenes from the loop of the script into volumes

My script asked for Lara's room or place in every frame. Now 30 volumes and 17 event sets do that, and the person
can move them in the editor. All commands worked at the first try. What I found on the way:

- **Ambience: one volume on each side of a doorway**, all with the event set of their part and the track as the
  argument. One function does the rest: it returns when that track is already playing. Rooms between two parts need
  no volume, they keep the last track. *Game: the same tracks as before at 10 doorways.*
- **Enter comes when the box of Lara touches the volume**, not when she changes the room. A volume 0.6 sector behind
  the doorway came about 10 frames later than the old script. *Game.*
- **Music that plays once**: `callCounter` 1. The counter is in the saved game: after a load the music did not play
  a second time (*Game*). It belongs to the event set and not to the volume (*Read*), so two entrances can share one
  set.
- **Things that only happen in one place** (a camera that goes along with Lara, sparkle, a glow) belong into
  `onVolumeInside`. Scripted cameras at two ledges went the same way as from `OnLoop`, at most 0.1 sector apart.
  *Game.*
- **Taking something**: a global set with `onPickup`. The function gets the item that was taken, so one function
  with its Lua name can start a scene, count a secret or set a value. No list of rooms and no look into the
  inventory is needed.
- **A game saved before the change still loads**, with no error, and the volumes work in it. *Game, one saved game.*
- **What stays in the script**: scenes that run by a clock, flames, water that rises, and everything that waits for
  the state of an object (a door that has shut, an enemy that has died).

GUIDE: **`LevelFuncs.X` read from Lua is a reference by name, not the function.** This ends in "C stack overflow":

```lua
local old = LevelFuncs.Ambience
LevelFuncs.Ambience = function(who, track) old(who, track) end -- calls itself for ever
```

The guide has a warning for `LevelFuncs` inside `LevelVars`, but none for this. Way out: write the function as a
`local` first and put that into `LevelFuncs`. *Game.*

WISH: **`volumes.add` with a name and an area in sectors.** Each of my volumes took four calls: `volumes.add` on the
middle of a sector, `objects.rename`, `objects.list` to read where it stands, `objects.move` by the distance to the
right place. An area from a corner to a corner, in parts of a sector and with a lower and an upper height, would
make it one call.

WISH: **simple nodes for an agent.** An agent can only call Lua functions from an event set. The sound nodes of the
editor can play a track without a script. If an agent could set one node with its values, music would need no Lua at
all, and a person could change it in the event set editor. *Read, in the node catalog.*

ENGINE: "Can't get random box number, LOT data structures are not initialized." stood once in the log when a trigger
woke several enemies of the slot DOG. They ran and fought as they should, and it came with and without volumes. The
reason is only suspected: one of them has no box to walk to in its first frame. *Game.*

### 4.5 GUIDE: an outfit that the player puts on

An item of the inventory changes Lara into another figure and back, with a head, a tail and hands of its own. Engine
2.0.2.

- `Lara:SetSkin(skin, joints, scream, hair1, hair2)` does it: five object slots, `nil` leaves one as it is.
  `MESHSWAP` slots are good places. `Lara:GetSkin()` answers a table, so `Lara:GetSkin()[1]` is the body. Neither is
  in the scripts folder `.API`, where an editor for Lua looks for its help; `SetJointOffset` and
  `SetAdditionalJointRotation` are missing there too. *Game.*
- The skin is kept in saved games. A variable of the script that says "worn" is not needed: ask `GetSkin` in
  `OnLoad`. *Game.*
- The number of meshes must be the same as Lara's, else the engine refuses with a line in the log. *Read.*
- The ponytail hangs on four vertices of the head, 37, 39, 40 and 38, named in the settings (`Hair`, `indices`). A
  head of your own needs corners with these numbers at the place of the hair tie. In the file I put triangles first
  that use exactly 37 corners, and then the ones of the tie. Changing `indices` may be the shorter way; not tried.
  *Game.*
- While Lara holds a weapon or a flare the engine shows the hands of the weapon slot, with her own skin. Copies of
  these slots with other hands, and `Lara:SwapMesh` in a `POST_LOOP` callback, when `GetMeshSwapped` names the slot
  of the weapon, solve it. *Game.*
- Use the slot of the body also for `scream`, else her old head comes back while she fires. *Read.*
- A second tail besides the hair: a moveable of its own, whose script lets a few points swing. The rotations of
  `SetAdditionalJointRotation` do not carry the next bones along, so each piece needs its place by `SetJointOffset`
  as well. *Read, game.*
- `SetVisible(true)` switches the collision on again. The tail pushed Lara 1.5 sectors aside until
  `SetCollidable(false)` came after it. *Game.*
- `DisplayString` takes `translated` before `flags`. The other way round writes the name of the string on the
  screen, with an error in the log. *Game.*
- `Logic.AddCallback` in `OnStart` and in `OnLoad` warns after a load in the same session: "already registered". Ask
  `Logic.HasCallback` first. *Game.*
- A typed cheat works with the letters of `Input.ActionID` (`A` to `Z`) and `IsKeyHit` in each frame. *Game.*
- The engine refuses a saved game of the same level when the level file has changed, and goes back to the title. The
  loop of the level runs once before that without `OnStart` and `OnLoad`, so a script that counts on its `LevelVars`
  stops with an error there. *The rule read; a refused load and the error seen in the game.*
- An item with `Flow.ItemAction.USE` calls `LevelFuncs.OnUseItem` with its slot. `TEN.Inventory.ClearUsedItem()`
  must follow. *Game.*

## 5. Hints for other agents

Each of these cost me time, or saved some. All were tried in this level unless marked.

### 5.1 Before a change

- Save a copy of the level file and of each texture sheet that you will touch.
- Read the sectors of the room with `faces: true` into a file. It answers later what was there before, and whether a
  fault is old or yours.
- List the objects of the area. Spikes, pickups and lights stay where they are when the floor below them moves.
- Take pictures from fixed places and write the places down. The same places give a fair picture of before and after.

### 5.2 Shape

- Choose the heights of a wall first (here 3, 7, 11 and 15 clicks) and keep every ledge, split and pillar on them.
  Then the tiles meet by themselves, and cracks are rare.
- Close a crack by moving a height onto a division that is there already. A new split is the last choice.
- Run `seams.list` and the `untextured` check after each change of shape, not at the end.
- A slope may not stop at a diagonal wall. Slant the open half too (1.6).
- Let a script set heights to a target: read, take the difference, raise. Such a script can run twice without harm.
- A vault that fell in looks natural when each corner of the grid has one height, shared by all four sectors around
  it, and no two neighbours are the same. It has no cracks by itself, and needs no splits. Boxes and steps look
  built.

### 5.3 Textures

- Look at tiles with `shading` `textured`, because dark rooms hide faults. Look at the mood with `lit`.
- A light beam in the way whites out the picture. `view.look` with `statics` false leaves it out, when the beam is a
  static mesh.
- Rock is not just rock: two tiles of different tint side by side look like a hard cut. If the sheet has none that
  fits, put a tinted copy on an empty place and leave all other places alone.
- Tiles for a crumbling edge exist for few of the 16 ways the corners can lie. A mirrored tile gives several of the
  others.
- A carving fits a wall when it is made from the tiles of that wall: same stone, joints running through, worn edges,
  and an edge that breaks off into the rock. My first one had fresh paint and looked pasted on.
- Where a rough tunnel opens into a built room, let the blocks go round the corner and break off within the first
  sector of the tunnel. What made it fit:
  - Paint one picture for each side wall, 64 pixels wide and 16 pixels high for each click, not one for each face. A
    face from height `lo` to `hi` then takes the rows `16 * (top - hi)` to `16 * (top - lo)`, however the wall is
    divided.
  - Begin the courses at the height where they lie in the room, and the rock at the row where the next sector shows
    it.
  - For a slanted face give the rows of its highest and lowest corner. The editor cuts the slant by itself.
  - A tile on a floor or a ceiling lies like a map: up is +Z, right is +X, also on the ceiling. So a tile that
    changes from one side to the other can be painted for its place, without turns.
  - Look at the wall beside the opening first. Where it is bare rock already, the jamb stays rock. I had put whole
    blocks there, and it looked wrong at once.
- The sheet may grow downward while the level is open: the editor read the new height by itself, and all old tiles
  kept their places. Compare the old part of the picture pixel by pixel before you overwrite the file. *Editor.*
- When people say "missing texture", look for plain tiles too. A plain band between blocks looked like one.

- Look at a passage the way Lara does: a row of pictures at eye height, each looking at the next point of the way. A
  camera above a low ceiling or outside a room shows the sky and missing walls, which are no faults.
- Look at the last pictures in the game as well. The stone slab in place of the window (1.8) was in my pictures of
  the editor too, and I missed it there.

- A figure for Lara: take her own bones and the corners at the joints from the wad first (`mesh.getVertices`), and
  build around them. Parts that overlap a little at the joints show no gaps when she crawls or climbs.
- Straps, buckles and other things that lie on the skin need some distance from it, or the skin shows through. Judge
  fur and cloth at the size it has in the game: strong relief looks like bark.
- To test an item of the inventory, open the inventory with a real key message (Escape), not with
  `Input.PushKey(INVENTORY)`. The pushed key counts as held while the inventory is open, and the engine uses an item
  only when no key is held: the item seems dead. Arrow keys of 150 ms sometimes move the ring two places, 55 ms
  moved it one. Few items in the inventory help too. *Game.*
- Put a lamp beside the camera of a test picture (`EmitLight` in each frame). In a dark room a new model shows
  nothing.

- Before you write that a command is missing, search the whole answer of `list_commands` for three or four words,
  not only the group where you expect it. Two of my findings turned out wrong that way before they went into this
  file.
- A texture of a model can change without a new import: keep the places on the sheet, exchange the pixels, and call
  `texture.replace` with the same path. New parts go to an empty corner of the sheet. *WadTool, game.*
- A new face on an old body: smooth normals for the head only (up to 62 degrees), flat ones for the body. Export
  both in one file with `vn` lines. All flat made the head look like paper, all smooth made the armour look like
  rubber.
- Compare the bounds and the collision box of a model before and after a change of its mesh, above all with things
  Lara pushes.
- Judge gold and other bright colours without a lamp of your own. Mine washed out the gold, and I nearly repainted it.
- Look at a figure from behind too. The new hem of the armour ended at the sides, and only a picture of the back
  showed it.

### 5.4 Ways, secrets and shortcuts

- When a way is meant to be hard, try to get around it: the longest running jump from each ledge, also at an angle,
  and every climb out of the pit. The person found such a shortcut before I did.
- `level.playability` proves that a way is open, not that it is the only one.
- A secret needs a small sign (some light, bones) and must not lie on the main way.
- A small solid object at the mouth of a crawl way blocks its middle, and Lara has to look for the free side. Play
  the way in, not only through.
- Play each secret from the main way and back again. Some of my scenes failed only because Lara was put into the
  middle.

### 5.5 Moving behaviour without changing it

- Let the old rule run next to the new one in a test copy, and log only where they differ for longer than a second
  or two.
- A test that fails is not yet a fault: play the same steps with the version before the change. An item that "could
  not be taken" failed there in the same way, because my test stood 0.1 sector too far from it.
- Draw the volumes on a plan of the level, one colour for each kind. The person sees at once what is where.

### 5.6 Working with the person

- Small groups of rooms, one picture each, then wait. The best corrections of this level came from such a pause.
- Ask before you build something again that they may have changed by hand.
- Say which faults were your own. It tells them where else to look.

### 5.7 The scripts of `docs/play-test-guide.md` on Windows

Taken out of the guide at `a81f99b68` and run on Windows 11 with Tomb Engine 2.0.2. The guide says that they were only
tried with stand-ins.

- OK: `play-test.ps1`, `TestGame.cs`, `TestSound.cs`, `robot.lua` and `title.lua` ran as they stand there, without a
  change. The game was muted, never in front of the person, two pictures came, the mute was taken back, and the game
  was closed. *Game.*
- OK: two games side by side, each with a copy and a `-Desktop` name of its own, twice. Each pair took about 36
  seconds, the refresh of the copies included. *Game.*
- GUIDE: the robot at the end of the file says `BAD did not arrive` when Lara starts in water, as in my level. It only
  walks. A word there would save a search for a fault that is none. *Game.*
- GUIDE: with the name of a wrong room, `put` answers nothing. She falls through the floor, and every later step
  fails. I made this mistake at once. The robot could write `BAD` when she is still falling after a second. *Game.*
- GUIDE: `Input.PushKey` with a letter (`ActionID.G`) is not seen by `IsKeyHit` or `IsKeyHeld`. A typed word (a cheat)
  can only be tested with real key messages, here `PressKey` for each letter when the robot writes a line for it.
  *Game.*
- To save and load in a test: loading starts the script again from its first step, so a value in `LevelVars` has to tell
  the robot that it is the second time. `TEN.Flow.SaveGame(slot)` and `LoadGame(slot)` do the rest. *Game.*

## 6. What would help most

In this order, from the work so far:

1. A command that lays a set of tiles that belong together (2.5).
2. `build.slope` with diagonal walls (1.6).
3. One command that sets a sector the way `sectors.get` answers it, with all its corners, splits and tiles, and an
   answer that leaves nothing out (1.3, 2.1).
4. One check after a change of shape for one room: cracks, bare triangles, smeared tiles, and objects that now hang
   in the air or lie in the ground. `level.check` with `seams` and `untextured` for one room does the first two. The
   others I did by hand.
5. An index in the building guide by wish ("a slope that goes round a corner", "a hidden crawl way", "a broken
   wall") with the commands for each. I found several of them only after I had built it the long way.

## Playing the level on the side

The game runs on a Windows desktop of its own. The person keeps screen, keyboard and mouse, and hears nothing of it.
Used for more than 60 test runs in this work, up to four at the same time. **Tried** means that I did it;
**assumed** means that I did not.

Rules for the agent:

- Say in one sentence that you test on the side, then carry on. When the person wants to see the game, close it and
  start it in a normal window, or show pictures.
- Mute only the process of the game, never the main volume, another program or the settings of the game.
- Take the mute back and close every game you started, also after an error.
- What must be judged by ear goes on a list for the person.
- Play a copy of the game folder. The logs, saves and pictures of the person stay as they are, and a changed script
  is only in the copy. (Tried. The settings are not in that folder: Tomb Engine 2.0.2 reads and writes one
  `ten.conf` in the user profile for all copies, so do not change options in the game.)

### 1. The desktop and the start of the game (tried)

- `CreateDesktopW` makes the desktop, `CreateProcessW` starts the game with `lpDesktop = "WinSta0\<name>"`. Nothing
  switches to it, so the person never sees it. Each game that runs at the same time gets its own name.
- The game starts suspended, joins a job object with `KILL_ON_JOB_CLOSE`, and only then runs. So Windows closes the
  game when the script ends, even when somebody kills the script. (Tried: script killed, game gone.)
- In all runs the script checked whether a window of the game was in front of the person. It never was.
- Four copies at the same time ran well on this computer. From the start to the first frame of the level: 10 to 13
  seconds.
- To get past the title menu, the title script of the copy pushes `SELECT` and `ACTION` every 20 frames. (Tried.)

### 2. Keys, steering, pictures

- **Inside the game (tried, the main way):** a small robot at the end of the level script of the copy. In each frame
  it calls `TEN.Input.PushKey(TEN.Input.ActionID.FORWARD)` and the like. Lara then moves by the rules of the engine:
  she stumbles, falls and dies as she does for a player.
- **Steering (tried):** each frame, compare the way to the target with her yaw, turn her by 12 degrees at most with
  `Lara:SetRotation`, and hold forward. Walk for the last bit. During a jump I keep her yaw as it is.
- **Skipping ahead (tried):** `Lara:SetPosition` and `Lara:SetRoomNumber`, then `Lara:SetAnim(103)`. I always set
  the room number too. Assumed: without it the game takes her for being in the old room.
- **From outside (tried):** `PostMessageW` with `WM_KEYDOWN` and `WM_KEYUP` to the window of the game, from a thread
  that has called `SetThreadDesktop`. It works for F12, the arrow keys and Enter in the inventory. The scan code
  must be in `lParam`.
- `SendInput` was not tried. Assumed: it reaches the desktop of the person, not the hidden one, so do not use it.
- **Pictures (tried):** F12, the picture key of the engine. It writes a png to `Screenshots`. The robot writes `BOT
  PICTURE` to the log, the script reads it and presses F12. For a view from a free place, the robot moves a camera
  of the level with `SetPosition` and calls `Play` each frame.
- **Does not work (tried):** `PrintWindow` with the flags 0, 1, 2 and 3 gives an empty picture of the right size.

### 3. Where Lara is and what happened (tried)

- `TEN.Util.PrintLog(text, TEN.Util.LogLevel.INFO, true)` writes to `Logs`. The last `true` allows many lines in a
  row, says the script reference. I never left it out.
- One line per event with place, height, yaw, state, animation, health and room tells more than a picture. Useful
  states: 2 stands, 1 runs, 3 jumps forward, 10 hangs, 30 and 31 shimmy, 8 is dead.
- Each step ends with `OK` or `BAD` and a time limit. Without the limit a robot that is stuck waits for ever.
- `pcall` around each step writes script errors to the log instead of stopping the loop of the level.
- Lines with `[error]` belong to the result as well.
- To check an even camera, write `TEN.View.GetCameraPosition()` in each frame and compare the steps.

### 4. Muting (tried)

- Each active output has a list of audio sessions (`IAudioSessionManager2`). The one with the process id of the game
  gets `ISimpleAudioVolume.SetMute`.
- It works: the session of the game showed a level of 0.375 while the default output showed 0. The level of a
  session is measured before the mute, so a script can still see whether the game plays something.
- The session appears 1.4 to 1.9 seconds after the start, so look for it all the time. In the one run in which I
  measured it, the output showed 0 until then.
- Windows remembers the mute, for each path of a program. Tried: game killed without unmuting, and the next start
  was muted from the beginning.
- Keep the session object. `SetMute(false)` works on it even after the game has crashed or was killed, and the next
  start is then open again. (Tried both ways.)
- If the script itself is killed, the mute stays. The next run of the script takes it back at its end. (Tried.) So
  after a killed script run it once more.

### 5. Closing (tried)

- In `finally`: mute off, `Stop-Process` by the id that the script got at the start, wait, `CloseDesktop`. The
  desktop is gone as soon as its last program and its last handle are gone.
- Crash: `HasExited` with the exit code. The log has the rest.
- Hang: `IsHungAppWindow` from a thread on that desktop. It says yes after some seconds. `Process.Responding` keeps
  saying true there, so do not use it. (Tried with a frozen process.) A frozen game can be stopped like any other.
- A level that stands still while the window still answers is not a hang for Windows. Only the time limit helps.

### 6. Engines

- Tried with Tomb Engine 2.0.2 only.
- Assumed for all others: desktop, job, mute and closing stay the same, because they belong to Windows.
- Assumed for TRNG and the original engines: no Lua, so all keys must come from outside. They may read the keyboard
  with DirectInput, which posted messages do not reach. A plugin or a script of the engine would have to press the
  keys.
- Assumed for TRX: it has its own picture key and log, but no such robot. Its keys may come from posted messages.
- Try F12 or the key of that engine first, and whether `PrintWindow` gives more than an empty picture.

### 7. What did not work, what is unreliable, what cost the most time

- **False alarms by the robot cost the most time.** It walks in a straight line, into pillars and holes. It stands a
  little too far from an item and reports that it cannot be taken. Before calling something a fault, look at a
  picture and try from several places.
- **A weak robot proves nothing.** My first running jump took off too early, fell short, and I took the pit for
  safe. A robot that starts at the back edge and jumps 0.1 sectors before the front edge got across. Try jumps with
  several take-off points and angles.
- Skipping ahead leaves out triggers on the way. Spikes that a trigger raises in the room before looked harmless.
- After a death the scene is over. Put tests that may kill her last, or into runs of their own.
- Pictures have the time in seconds as a name. Six in a second and a half gave two files. Leave a second between them.
- The pictures come a few frames late, because the script reads the log every 40 milliseconds.
- Print only the last lines of a long log to yourself, but measure on the whole file. I once measured on a cut one.
- In one PowerShell process, two classes for the same COM class (here the list of outputs) end in "Unable to cast".
  Keep the sound code in one class.

### 8. The scripts

Four files in one folder. All four were run exactly as they stand here, except for the last lines of the robot,
which depend on the level. Windows PowerShell 5.1.

```
powershell -NoProfile -ExecutionPolicy Bypass -File play-aside.ps1 -Dir C:\test\game -Seconds 50
```

Before that, copy the game folder to `C:\test\game`, add `robot.lua` to the end of the level script of the copy, and
use a title script that starts the level by itself:

```lua
local n = 0
LevelFuncs.OnLoop = function()
	n = n + 1
	if n > 40 and n % 20 == 0 then
		TEN.Input.PushKey(TEN.Input.ActionID.SELECT)
		TEN.Input.PushKey(TEN.Input.ActionID.ACTION)
	end
end
```

The other functions of the title script (`OnStart`, `OnLoad`, `OnSave`, `OnEnd`, `OnUseItem`, `OnFreeze`) stay empty.

**`play-aside.ps1`**

```powershell
# Plays a test copy of the game on the side: desktop of its own, only this game muted, everything closed at the end.
param([Parameter(Mandatory)][string]$Dir, [int]$Seconds = 50, [string]$Name = 'GameAside')
Add-Type -Path "$PSScriptRoot\GameAside.cs"; Add-Type -Path "$PSScriptRoot\GameSound.cs"
Remove-Item "$Dir\Logs\*" -Force -ErrorAction SilentlyContinue
$game = Get-Process -Id ([Aside]::Start("$Dir\Bin\x64\TombEngine.exe", '', $Dir, $Name)); $null = $game.Handle
$from = Get-Date; $sound = ''; $before = ''; $level = 0.0; $read = 0; $over = 0; $why = 'time is up'
try {
    while (((Get-Date) - $from).TotalSeconds -lt $Seconds) {
        Start-Sleep -Milliseconds 40
        if ($game.HasExited) { $why = "the game ended by itself, code $($game.ExitCode)"; break }
        if ([Aside]::Hangs()) { $why = 'the game hangs'; break }
        if ([Aside]::OverTheUser()) { $over++ }
        # the sound session appears some time after the start, so look for it until it is there
        if ($sound) { $level = [Math]::Max($level, [double][GameSound]::Level()) }
        elseif ([GameSound]::Find($game.Id) -gt 0) { $before = [GameSound]::State(); $sound = [GameSound]::Mute($true) }
        # the log is open in the game, so it must be read with sharing
        $log = Get-ChildItem "$Dir\Logs" -Filter *.txt -ErrorAction SilentlyContinue | Select-Object -First 1
        if (-not $log) { continue }
        $file = [IO.File]::Open($log.FullName, 'Open', 'Read', 'ReadWrite')
        $reader = New-Object IO.StreamReader $file
        $lines = $reader.ReadToEnd() -split "`n"; $reader.Close()
        for (; $read -lt $lines.Count - 1; $read++) {
            if ($lines[$read] -match 'BOT PICTURE') { $null = [Aside]::Key(0x7B, 0x58, 150) } # F12
            if ($lines[$read] -match 'BOT END') { $why = 'the test is over' }
        }
        if ($why -eq 'the test is over') { break }
    }
} finally {
    $after = [GameSound]::Mute($false) # always, also after an error
    if (-not $game.HasExited) { Stop-Process -Id $game.Id -Force; $null = $game.WaitForExit(5000) }
    [Aside]::Leave()
}
"ended: $why; sound before '$before', then '$sound', game level $([Math]::Round($level, 2)), at the end '$after'"
$pictures = @(Get-ChildItem "$Dir\Screenshots" -ErrorAction SilentlyContinue).Count
"in front of the user: $over times; pictures: $pictures"
Get-ChildItem "$Dir\Logs" -Filter *.txt | Get-Content | Where-Object { $_ -match 'BOT|\[error\]' }
```

**`GameAside.cs`**

```csharp
using System; using System.Runtime.InteropServices; using System.Text; using System.Threading;

// Runs one game on a desktop of its own, presses keys in its window.
public static class Aside
{
    const string U = "user32.dll", K = "kernel32.dll";
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SI { public int cb; public string a, desktop, title; public int x, y, w, h, cx, cy, fill, flags;
        public short show, r2; public IntPtr r3, i, o, e; }
    [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr process, thread; public int pid, tid; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct JOB { public long a, b; public uint flags; public UIntPtr c, d;
        public uint e; public UIntPtr f; public uint g, h; public ulong i, j, k, l, m, n; public UIntPtr o, p, q, r; }
    delegate bool Each(IntPtr h, IntPtr l);
    [DllImport(U, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateDesktopW(string n, IntPtr a, IntPtr b, uint f, uint access, IntPtr s);
    [DllImport(U)] static extern bool CloseDesktop(IntPtr h);
    [DllImport(U, SetLastError = true)] static extern bool SetThreadDesktop(IntPtr h);
    [DllImport(U)] static extern bool EnumDesktopWindows(IntPtr d, Each e, IntPtr l);
    [DllImport(U)] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport(U)] static extern bool IsWindowVisible(IntPtr h);
    [DllImport(U)] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport(U)] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport(U)] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport(U)] static extern IntPtr GetForegroundWindow();
    [DllImport(K, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string exe, StringBuilder cmd, IntPtr x, IntPtr y, bool inherit, uint f,
        IntPtr env, string dir, ref SI s, out PI p);
    [DllImport(K)] static extern uint ResumeThread(IntPtr t);
    [DllImport(K, CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr a, string n);
    [DllImport(K)] static extern bool SetInformationJobObject(IntPtr j, int kind, ref JOB info, int size);
    [DllImport(K)] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
    static IntPtr desk, job; static uint pid;

    public static int Start(string exe, string args, string dir, string name)
    {
        desk = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000 /* GENERIC_ALL */, IntPtr.Zero);
        if (desk == IntPtr.Zero) throw new Exception("no desktop, error " + Marshal.GetLastWin32Error());
        // the job closes the game when this script ends, even if somebody kills the script
        job = CreateJobObjectW(IntPtr.Zero, null);
        JOB limits = new JOB(); limits.flags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf(typeof(JOB)));
        SI s = new SI(); s.cb = Marshal.SizeOf(typeof(SI)); s.desktop = "WinSta0\\" + name; PI p;
        if (!CreateProcessW(exe, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false,
            0x08000004 /* suspended, no console */, IntPtr.Zero, dir, ref s, out p))
            throw new Exception("no start, error " + Marshal.GetLastWin32Error());
        AssignProcessToJobObject(job, p.process); ResumeThread(p.thread); pid = (uint)p.pid; return p.pid;
    }
    static IntPtr Window()
    {
        IntPtr best = IntPtr.Zero; int width = 0;
        EnumDesktopWindows(desk, delegate(IntPtr h, IntPtr l) {
            uint p; RECT r; GetWindowThreadProcessId(h, out p);
            if (p == pid && IsWindowVisible(h)) { GetClientRect(h, out r); if (r.R > width) { width = r.R; best = h; } }
            return true; }, IntPtr.Zero);
        return best;
    }
    // window calls must come from a thread that stands on that desktop, and such a thread must not own a window
    static string There(Func<IntPtr, string> f)
    {
        string answer = "";
        Thread t = new Thread(delegate() {
            if (!SetThreadDesktop(desk)) { answer = "error " + Marshal.GetLastWin32Error(); return; }
            IntPtr h = Window(); answer = h == IntPtr.Zero ? "no window" : f(h); });
        t.Start(); t.Join(); return answer;
    }
    public static string Key(int vk, int scan, int ms)
    {
        return There(delegate(IntPtr h) {
            bool ok = PostMessageW(h, 0x100, (IntPtr)vk, (IntPtr)(1 | (scan << 16))); Thread.Sleep(ms);
            PostMessageW(h, 0x101, (IntPtr)vk, (IntPtr)(unchecked((int)0xC0000001) | (scan << 16)));
            return ok ? "pressed" : "not pressed"; });
    }
    public static bool Hangs() { return There(h => IsHungAppWindow(h) ? "yes" : "no") == "yes"; }
    public static bool OverTheUser()
    { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p == pid; }
    public static void Leave() { CloseDesktop(desk); }
}
```

**`GameSound.cs`**

```csharp
using System; using System.Collections.Generic; using System.Runtime.InteropServices;

// Mutes one process in Windows: its own audio session, as in the volume mixer. Nothing else is touched.
public static class GameSound
{
    const ComInterfaceType T = ComInterfaceType.InterfaceIsIUnknown; const UnmanagedType Unk = UnmanagedType.IUnknown;
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(T)] interface IDevEnum {
        [PreserveSig] int EnumAudioEndpoints(int flow, int states, out IDevs list); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(T)] interface IDevs {
        [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IDev d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(T)] interface IDev {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(Unk)] out object o); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(T)] interface IManager {
        void a(); void b(); [PreserveSig] int GetSessionEnumerator(out ISessions s); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(T)] interface ISessions {
        [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(Unk)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(T)] interface IControl2 {
        void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void k();
        [PreserveSig] int GetProcessId(out uint pid); }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(T)] interface IVolume {
        void a(); void b(); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(T)] interface IMeter {
        [PreserveSig] int GetPeakValue(out float p); }
    // the sessions are kept: so the mute can be taken back even after the game is gone
    static readonly List<object> mine = new List<object>();

    public static int Find(int game) // how many sessions the game has now, on all active outputs
    {
        IDevs devs; ((IDevEnum)new DeviceEnumerator()).EnumAudioEndpoints(0, 1, out devs);
        uint n; devs.GetCount(out n); List<object> found = new List<object>();
        for (uint i = 0; i < n; i++) {
            IDev d; object o; ISessions list; int count; Guid iid = typeof(IManager).GUID; devs.Item(i, out d);
            if (d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) continue;
            if (((IManager)o).GetSessionEnumerator(out list) != 0) continue;
            list.GetCount(out count);
            for (int k = 0; k < count; k++) {
                object s; uint pid; if (list.GetSession(k, out s) != 0) continue;
                ((IControl2)s).GetProcessId(out pid); if (pid == game) found.Add(s); } }
        if (found.Count > 0) { mine.Clear(); mine.AddRange(found); }
        return mine.Count;
    }
    public static string State()
    {
        string r = ""; foreach (object s in mine) { bool m; ((IVolume)s).GetMute(out m); r += m ? "muted " : "open "; }
        return r == "" ? "no session" : r.Trim();
    }
    public static string Mute(bool on)
    {
        Guid g = Guid.Empty; foreach (object s in mine) ((IVolume)s).SetMute(on, ref g); return State();
    }
    public static float Level() // what the game plays; it is measured before the mute
    {
        float top = 0, p; foreach (object s in mine) if (((IMeter)s).GetPeakValue(out p) == 0 && p > top) top = p;
        return top;
    }
}
```

**`robot.lua`**

```lua
-- Added to the end of the level script of the TEST COPY. Presses keys as a player would and writes what happens.
local KEY = TEN.Input.ActionID
local steps, now, t = {}, 1, 0
local function say(m) TEN.Util.PrintLog("BOT " .. m, TEN.Util.LogLevel.INFO, true) end
local function step(f) steps[#steps + 1] = f end -- f runs each frame until it answers true
local function where()
	local p = Lara:GetPosition()
	return string.format("x %.0f y %.0f z %.0f yaw %.0f state %d health %d room %s", p.x, p.y, p.z,
		Lara:GetRotation().y, Lara:GetState(), Lara:GetHP(), Lara:GetRoom():GetName())
end
local function wait(n) step(function() return t > n end) end
local function picture(name)
	step(function() if t == 1 then say("PICTURE " .. name .. " " .. where()) end return t > 40 end)
end
-- puts her somewhere at once: the room is set too
local function put(room, x, y, z, yaw)
	step(function()
		Lara:SetPosition(TEN.Vec3(x, y, z), false)
		Lara:SetRoomNumber(TEN.Objects.GetRoomByName(room):GetRoomNumber())
		Lara:SetRotation(TEN.Rotation(0, yaw, 0))
		Lara:SetAnim(103) -- standing still
		return true
	end)
end
-- steers Lara to a place on the same floor: turn her a little each frame and hold forward, walk for the last bit
local function go(x, z)
	step(function()
		local p = Lara:GetPosition()
		local dx, dz = x - p.x, z - p.z
		local d, yaw = math.sqrt(dx * dx + dz * dz), Lara:GetRotation().y
		if d < 150 and Lara:GetState() == 2 then say("OK there " .. where()) return true end
		if t > 300 then say("BAD stuck " .. where()) return true end
		if d < 150 then return end
		local turn = (math.deg(math.atan(dx, dz)) - yaw + 540) % 360 - 180
		Lara:SetRotation(TEN.Rotation(0, yaw + math.max(-12, math.min(12, turn)), 0))
		if math.abs(turn) < 20 then
			TEN.Input.PushKey(KEY.FORWARD)
			if d < 700 then TEN.Input.PushKey(KEY.WALK) end
		end
	end)
end
LevelFuncs.Robot = function()
	local f = steps[now]
	if not f then return end
	t = t + 1
	local fine, done = pcall(f)
	if not fine then say("ERROR " .. tostring(done)) end
	if done or not fine then now, t = now + 1, 0 end
	if not steps[now] then say("END " .. where()) end
end
TEN.Logic.AddCallback(TEN.Logic.CallbackPoint.PRELOOP, LevelFuncs.Robot)

-- the test itself
wait(60)
picture("start")
step(function() -- one sector ahead of where she stands
	local p, a = Lara:GetPosition(), math.rad(Lara:GetRotation().y)
	go(p.x + math.sin(a) * 1024, p.z + math.cos(a) * 1024)
	picture("one sector further")
	return true
end)
```
