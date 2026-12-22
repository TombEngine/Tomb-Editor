# A first level, built by an agent

This page builds a small Tomb Engine level from an empty editor, using nothing but the agent commands of Tomb Editor:
two rooms joined by a passage, texturing, lighting, Lara and a pickup, the checks, the save and the compile, and at
the end a play test through TombIDE. It is the worked example of the level-building guide, and it shows what an agent
does at each step and why.

The level: Lara starts in a hall. A passage leads east into a vault, where a ramp climbs to a dais with a small
medipack on it.

The page is also a test. `Tests/TombEditor.Tests/Agent/FirstLevelWalkthroughTests.cs` reads the calls below in order,
runs each one through the command host of Tomb Editor as an agent would, and compares the answers and the undo steps
with what this page says. A second test checks every call and every answer against the command list of the agent
(`Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt`), and
`Tests/TombIDE.Tests/Agent/PlayTestWalkthroughTests.cs` checks the calls of the play test against the commands of
TombIDE. If a command changes, this page fails its tests until it is brought up to date.

## How to read the calls

- Each call is what an agent sends to a tool of the Tomb Editor MCP server: the id of the command and its arguments.
  A call that reads the level goes to `query_command`, which runs only commands of kind query and so can never change
  anything; the server tells agents to prefer it for reading. A call that changes the level goes to `run_command`. In
  the source of this page, the fence of each call names its tool. The tool `describe_command` gives the full
  description of a command and of every argument.
- Under a call, the answer shows only the fields that matter for the step; the real answer has more. A list in an
  answer shows some of its items, in their order; an empty list means that the answer's list is empty.
- Positions: `x` and `z` count sectors (1024 world units each) from the corner of a room, the border wall included, so
  the open floor of an 8 by 8 room is x 1 to 6 and z 1 to 6. North is +z and east is +x. Heights are world units, 256
  to a click, with up positive; the blueprints and maps write heights in clicks.
- Paths in angle brackets stand for files of your machine, written as full paths:
  - `<wad file>`: a wad with Lara, such as the `TombEngine.wad2` that Tomb Editor has in its `Assets/Wads` folder.
  - `<texture file>`: a texture, such as `Assets/Textures/default.png` of Tomb Editor (one tile of 64 pixels).
  - `<level folder>`: the folder to save the level in.
  - `<game folder>`: the folder of a Tomb Engine game; the compile writes the level into its `Data` folder, which
    must exist.

In Auto mode, the mode most users run agents in, four calls of Tomb Editor ask the user first because they replace the
level or load or write files: `level.new`, `wads.add`, `level.save` and `level.compile`. In the play test, TombIDE asks
before `levels.import`, `levels.openInTombEditor`, `levels.build`, `game.start` and `game.stop`, which
write files, open the level in the editor or start and stop the game. Every other call runs without a prompt.

Every call of Tomb Editor that edits the level, `wads.add` among them, is one undo step named after its command
("Agent: " and the title of the command), so the user can take the work back step by step. `level.new` starts a new
undo history. A query only reads, so it makes no step, and neither do `lights.relight` and `level.save`: the baked
lighting is not part of the undo history, and a save writes a file and leaves the level as it was. `level.compile`
makes a step only when it fills in what the level settings lack (a sound catalog, the sounds, the stock samples or
the TombEngine executable path, as Build level does); the game files that it writes are not part of the undo history.

## Start a level

`level.new` replaces the level of the editor with a new one of one room. When the editor holds unsaved work, it refuses
and says so: the agent asks the user whether to save it (`level.save`) or to lose it, and passes
`discardUnsavedChanges` only after the user agreed to lose it.

```json run_command asks
{"id": "level.new", "arguments": {"gameVersion": "tombEngine"}}
```

```json answer
{"level": {"engine": "tombEngine", "rooms": 1, "laraRoom": null}}
```

The level gets its file before anything is loaded into it, so the wad and the texture are stored relative to the folder
of the level, and the user finds the work in a file from the start.

```json run_command asks
{"id": "level.save", "arguments": {"path": "<level folder>/FirstLevel.prj2"}}
```

```json answer
{"level": {"unsavedChanges": false, "rooms": 1, "laraRoom": null}}
```

## Load the wad and find what to place

A level needs a wad with Lara before it can be compiled, and the objects to place come from its wads.

```json run_command asks
{"id": "wads.add", "arguments": {"paths": ["<wad file>"]}}
```

```json answer
{"engine": "tombEngine", "wads": [{"index": 0, "loaded": true, "gameVersion": "tombEngine"}], "missingObjects": 0}
```

`placeables.list` answers what the wads offer, by category, so the agent finds the ids of Lara and of a pickup instead
of guessing slot names.

```json query_command
{"id": "placeables.list", "arguments": {"category": "lara"}}
```

```json answer
{"objects": [{"kind": "moveable", "itemId": 0, "name": "LARA", "category": "lara"}]}
```

```json query_command
{"id": "placeables.list", "arguments": {"category": "pickup", "name": "medi"}}
```

```json answer
{"objects": [{"kind": "moveable", "itemId": 979, "name": "SMALLMEDI_ITEM", "category": "pickup"}]}
```

## The hall

The new level has one room of 20 by 20 sectors with its floor at 0 and its ceiling at 12 clicks. `rooms.crop` cuts it
to 8 by 8 sectors (6 by 6 of open floor inside the border walls), and `rooms.rename` names it.

```json run_command
{"id": "rooms.crop", "arguments": {"room": 0, "area": {"x0": 0, "z0": 0, "x1": 7, "z1": 7}}}
```

```json run_command
{"id": "rooms.rename", "arguments": {"room": 0, "name": "Hall"}}
```

Edits answer briefly; a query reads the room back.

```json query_command
{"id": "rooms.get", "arguments": {"room": 0}}
```

```json answer
{"room": {"slot": 0, "name": "Hall", "x": 0, "z": 0, "sizeX": 8, "sizeZ": 8}, "lowestFloor": 0, "highestCeiling": 3072}
```

## The vault, from a blueprint

`rooms.build` builds a room from text: the plan grid (`#` wall, `.` floor) and the floor grid (heights in clicks), each
row starting with its z, north at the top. This is the same text that `rooms.map` answers, so an agent can read a room,
edit the rows and write them back. The vault stands two sectors east of the hall, at x 10, with a dais 3 clicks high
along its north wall (row 6).

```json run_command
{"id": "rooms.build", "arguments": {"name": "Vault", "x": 10, "z": 0, "blueprint": "plan\nz\\x 0 1 2 3 4 5 6 7\n7 # # # # # # # #\n6 # . . . . . . #\n5 # . . . . . . #\n4 # . . . . . . #\n3 # . . . . . . #\n2 # . . . . . . #\n1 # . . . . . . #\n0 # # # # # # # #\nfloor\nz\\x 0 1 2 3 4 5 6 7\n7 # # # # # # # #\n6 # 3 3 3 3 3 3 #\n5 # 0 0 0 0 0 0 #\n4 # 0 0 0 0 0 0 #\n3 # 0 0 0 0 0 0 #\n2 # 0 0 0 0 0 0 #\n1 # 0 0 0 0 0 0 #\n0 # # # # # # # #"}}
```

```json answer
{"room": 1, "name": "Vault", "built": true, "sizeX": 8, "sizeZ": 8, "x": 10, "y": 0, "z": 0}
```

Three clicks is a climb, not a step. `build.slope` lays a walkable ramp up to the dais over rows 3 to 5, across the
whole width of the room. The building blocks check Lara's movement limits before they change anything (`rules.get`
answers them); a ramp steeper than two clicks per sector would be refused unless `slide` asks for one.

```json run_command
{"id": "build.slope", "arguments": {"room": 1, "area": {"x0": 1, "z0": 3, "x1": 6, "z1": 5}, "up": "north", "rise": 768, "slide": false}}
```

```json answer
{"kind": "slope", "up": "north", "rows": 3, "risePerRow": 256, "base": 0, "top": 768, "exitFloor": 768}
```

The ramp spans the room from wall to wall on purpose: a narrower ramp would leave its sides as faces whose corners
fall inside the faces next to them, the T-junctions that the seams check reports under Check the shape.

## The passage

`build.corridor` digs a room between two rooms that face each other across a gap and opens a portal at each end. The
passage is two sectors wide on rows 1 and 2 (`at` counts in the sectors of the first room), and as high as the rooms,
12 clicks: a doorway lower than the rooms would leave T-junctions at its sides.

```json run_command
{"id": "build.corridor", "arguments": {"from": 0, "to": 1, "width": 2, "height": 3072, "at": 1}}
```

```json answer
{"corridor": {"room": {"slot": 2, "x": 6, "z": 0, "sizeX": 6, "sizeZ": 4}}, "along": "east", "length": 4, "width": 2, "floor": 0, "ceiling": 3072, "crawl": false, "fromPortal": {"portal": {"direction": "wallPositiveX", "destination": 2}}, "toPortal": {"portal": {"direction": "wallNegativeX", "destination": 2}}}
```

```json run_command
{"id": "rooms.rename", "arguments": {"room": 2, "name": "Passage"}}
```

## Check the shape

The seams check finds T-junctions: a corner of a face that lies inside the edge of another face. With vertex lighting
the light jumps along such an edge, and it can show a crack. The level has none.

```json query_command
{"id": "level.check", "arguments": {"checks": ["seams"]}}
```

```json answer
{"checks": [{"id": "seams", "errors": 0, "warnings": 0}], "findings": []}
```

The walls are 12 clicks high and one sector wide, so one square tile on a wall face would be stretched to three times
its width. `geometry.grid-walls` divides the walls of each room in three, into faces of one sector by four clicks, as
the editor's Grid walls does. Every room is 12 clicks high, so the divisions meet across the portals and make no new
T-junctions.

```json run_command
{"id": "geometry.grid-walls", "arguments": {"room": 0, "area": {"x0": 0, "z0": 0, "x1": 7, "z1": 7}}}
```

```json run_command
{"id": "geometry.grid-walls", "arguments": {"room": 1, "area": {"x0": 0, "z0": 0, "x1": 7, "z1": 7}}}
```

```json run_command
{"id": "geometry.grid-walls", "arguments": {"room": 2, "area": {"x0": 0, "z0": 0, "x1": 5, "z1": 3}}}
```

`rooms.map` draws a room as text. The vault now has its portal (`A`) in the west wall on rows 1 and 2, and the ramp
rises from 0 to 3 clicks over rows 3 to 5 (`a^b` is a floor that rises from a to b toward north).

```json query_command
{"id": "rooms.map", "arguments": {"room": 1, "layers": ["plan", "floor"]}}
```

```json answer
{"layers": [{"name": "plan", "rows": ["z\\x  0 1 2 3 4 5 6 7", "  7  # # # # # # # #", "  6  # . . . . . . #", "  5  # . . . . . . #", "  4  # . . . . . . #", "  3  # . . . . . . #", "  2  A . . . . . . #", "  1  A . . . . . . #", "  0  # # # # # # # #"]}, {"name": "floor", "rows": ["z\\x    0   1   2   3   4   5   6   7", "  7    #   #   #   #   #   #   #   #", "  6    #   3   3   3   3   3   3   #", "  5    # 2^3 2^3 2^3 2^3 2^3 2^3   #", "  4    # 1^2 1^2 1^2 1^2 1^2 1^2   #", "  3    # 0^1 0^1 0^1 0^1 0^1 0^1   #", "  2    A   0   0   0   0   0   0   #", "  1    A   0   0   0   0   0   0   #", "  0    #   #   #   #   #   #   #   #"]}], "portals": [{"letter": "A", "direction": "wallNegativeX", "room": 2}]}
```

## Texture

`textures.load` adds the texture to the level; it gets index 0. `textures.sheet` would show its tiles with their
numbers as an image, for a model that can see them.

```json run_command
{"id": "textures.load", "arguments": {"paths": ["<texture file>"]}}
```

```json answer
{"loaded": [{"index": 0, "name": "default", "loaded": true, "width": 64, "height": 64}]}
```

`textures.apply` textures the faces of a room by rule: here every floor, wall and ceiling face of each room (`area`
null takes the whole room) with tile 0, the whole tile on each face.

```json run_command
{"id": "textures.apply", "arguments": {"room": 0, "area": null, "faces": {"surfaces": ["all"]}, "texture": {"texture": 0, "tile": 0}}}
```

```json run_command
{"id": "textures.apply", "arguments": {"room": 1, "area": null, "faces": {"surfaces": ["all"]}, "texture": {"texture": 0, "tile": 0}}}
```

```json run_command
{"id": "textures.apply", "arguments": {"room": 2, "area": null, "faces": {"surfaces": ["all"]}, "texture": {"texture": 0, "tile": 0}}}
```

`textures.check` looks for faces that squeeze their texture, faces whose texture is much larger or smaller than on the
faces around them, and texturing that is turned or shifted where it should run on. It finds nothing: the gridded walls
show the tile square.

```json query_command
{"id": "textures.check"}
```

```json answer
{"counts": {"stretched": 0, "scale": 0, "turned": 0, "misaligned": 0}, "findings": []}
```

## Light

A dim, slightly cool ambient light for all three rooms, a warm lamp in the hall and one over the dais, and a subtle sun
that shines steeply down toward the north (`directionY` is the heading it shines toward, 0 for north and 90 for east;
`directionX` tilts it down). The sun lights every face turned toward it wherever it is, so it gives the geometry depth,
the way light bouncing off the walls would; a room meant to be dark gets no sun.

```json run_command
{"id": "lights.set-room-ambient", "arguments": {"rooms": [0, 1, 2], "color": {"r": 0.15, "g": 0.15, "b": 0.18}}}
```

```json run_command
{"id": "lights.add", "arguments": {"room": 0, "x": 3, "z": 4, "type": "point", "height": 1536, "settings": {"color": {"r": 1.0, "g": 0.8, "b": 0.55}, "intensity": 0.8, "outerRange": 6}}}
```

```json answer
{"light": {"object": {"room": 0, "kind": "light"}, "light": {"type": "point", "intensity": 0.8, "outerRange": 6}}, "support": {"bakedIntoRooms": true, "lightsMoveables": true}}
```

```json run_command
{"id": "lights.add", "arguments": {"room": 1, "x": 3, "z": 5, "type": "point", "height": 1536, "settings": {"color": {"r": 1.0, "g": 0.8, "b": 0.55}, "intensity": 0.8, "outerRange": 6}}}
```

```json run_command
{"id": "lights.set-room-sun", "arguments": {"rooms": [0, 1, 2], "settings": {"color": {"r": 0.6, "g": 0.65, "b": 0.8}, "intensity": 0.25, "directionY": 30, "directionX": -55}}}
```

```json answer
{"rooms": [{"room": 0, "added": true}, {"room": 1, "added": true}, {"room": 2, "added": true}]}
```

The light edits leave the baked lighting to be rebuilt (`lightingPending` in their answers); `lights.relight` bakes it
for every room. `lights.check` then estimates the light of each room and reports rooms that are too dark or flat (lit
the same whatever way a face turns). It reports none.

```json run_command
{"id": "lights.relight"}
```

```json answer
{"rooms": [0, 1, 2]}
```

```json query_command
{"id": "lights.check"}
```

```json answer
{"checked": 3, "tooDark": 0, "flat": 0, "rooms": []}
```

## Lara and the pickup

Lara starts in the hall; the small medipack lies on the dais. Objects are placed at the middle of a sector, on its
floor.

```json run_command
{"id": "objects.add", "arguments": {"room": 0, "x": 2, "z": 2, "kind": "moveable", "itemId": 0}}
```

```json answer
{"object": {"room": 0, "kind": "moveable", "luaName": "lara_0", "missing": false}}
```

```json run_command
{"id": "objects.add", "arguments": {"room": 1, "x": 3, "z": 6, "kind": "moveable", "itemId": 979}}
```

```json answer
{"object": {"room": 1, "kind": "moveable", "position": {"x": 3584, "y": 768, "z": 6656}, "missing": false}}
```

## Check that the level plays

`space.route` finds a way that Lara can walk, climb and jump from one sector to another, with the movement limits of
the level. She walks from her start through the passage and up the ramp to the medipack.

```json query_command
{"id": "space.route", "arguments": {"from": {"room": 0, "x": 2, "z": 2}, "to": {"room": 1, "x": 3, "z": 6}}}
```

```json answer
{"found": true, "from": {"room": 0, "floor": 0}, "to": {"room": 1, "floor": 768}}
```

`level.check` runs every level check: one Lara that a wad has, portals that lead somewhere and back, every room joined
to Lara's start, no object that every wad lacks, no trigger that the game leaves out or whose values it ignores, no face without a texture, the
play-through from her start (doors, keys and puzzles, secrets, the finish), and the seams. It finds nothing.

```json query_command
{"id": "level.check"}
```

```json answer
{"checks": [{"id": "lara", "errors": 0, "warnings": 0}, {"id": "portals", "errors": 0, "warnings": 0}, {"id": "reachability", "errors": 0, "warnings": 0}, {"id": "missing", "errors": 0, "warnings": 0}, {"id": "triggers", "errors": 0, "warnings": 0}, {"id": "untextured", "errors": 0, "warnings": 0}, {"id": "playability", "errors": 0, "warnings": 0}, {"id": "seams", "errors": 0, "warnings": 0}], "findings": []}
```

`level.playability` answers the play-through as a list: where Lara gets to, step by step, as doors open. This level has
no door, so she reaches the medipack at step 0, and with no finish trigger `finishable` is null and `finishHint` says how a level gets an end.

```json query_command
{"id": "level.playability", "arguments": {"kinds": ["pickup"]}}
```

```json answer
{"allOpen": true, "finishable": null, "steps": 0, "entries": [{"kind": "pickup", "room": 1, "x": 3, "z": 6, "reached": true, "step": 0, "problem": "none"}], "total": 1}
```

## Save and compile

The compile writes the level file that the level settings name. `levelSettings.edit` points the game folder at the
game and the level file into its `Data` folder (`$(GameDirectory)` is the variable of the level settings window). The
user is asked about it first, since it decides which file a compile overwrites.

```json run_command
{"id": "levelSettings.edit", "arguments": {"gameDirectory": "<game folder>", "gameLevelFilePath": "$(GameDirectory)/Data/FirstLevel.ten"}}
```

```json answer
{"changed": ["gameDirectory", "gameLevelFilePath"]}
```

`level.save` without a path writes the file of the level. When something else wrote that file since the level was opened
or saved, it refuses and says so, and the agent asks the user what to do.

```json run_command asks
{"id": "level.save"}
```

```json answer
{"level": {"unsavedChanges": false, "rooms": 3, "laraRoom": 0}}
```

`level.compile` compiles the level as Build level of the menu does, without its window, and answers the outcome, the
errors and the first warnings; `level.compile-log` pages through the whole log. A game folder without the engine gives
a warning that the executable was not found, which does not stop the compile.

```json run_command asks
{"id": "level.compile"}
```

```json answer
{"outcome": "succeeded", "errors": []}
```

```json query_command
{"id": "level.compile-log", "arguments": {"kinds": ["error"]}}
```

```json answer
{"lines": []}
```

The level had no sounds of its own, so the compile filled in the default sound catalog and the sounds, as one undo step.
The agent saves the level again to keep them.

The editor has no samples for Tomb Engine levels. A sound whose samples are not found is left out, and the compile warns how
many are; without any samples the game is silent but for its music. The compile looks in the sound sample folders of the
level settings: `levelSettings.get` lists them, `sounds.list` tells how many samples of each sound are found, and
`levelSettings.edit` with `addSampleFolders` adds a folder that the user names.

```json run_command asks
{"id": "level.save"}
```

```json answer
{"level": {"unsavedChanges": false, "rooms": 3, "laraRoom": 0}}
```

## Report

`level.summary` is the cheap overview an agent reads first in any session, and the report at the end of this one:
three rooms with Lara in room 0, five lights (the two lamps and a sun in each room), two moveables, the four sides of
the two portals and one texture, all saved.

```json query_command
{"id": "level.summary"}
```

```json answer
{"engine": "tombEngine", "unsavedChanges": false, "rooms": 3, "laraRoom": 0, "objects": [{"kind": "light", "count": 5}, {"kind": "moveable", "count": 2}, {"kind": "portal", "count": 4}], "textures": 1}
```

## Play test, through TombIDE

TombIDE builds and starts the game of a project, through its own MCP server for projects (`TombIDE.exe --mcp-relay
projects`), with a TombIDE project of the Tomb Engine open. These calls go to that server, not to Tomb Editor; it has
the same tools, so `game.readLog`, a query, goes to `query_command` and the others to `run_command`. No test runs
them, since they need TombIDE, the engine and a project, but a test checks that each is a command of that server with
arguments it takes and that the calls that Auto mode asks about are the ones marked in the source of this page.

`levels.import` copies the level into the levels folder of the project, sets its game settings to those of the
project and adds it to the scripts. The project has a copy now, and Tomb Editor still has the original open: a change
of the original is not in the game. So the agent opens the copy with `levels.openInTombEditor` before it goes on, gives
the id that the answer names (`instance`) to the tool `select_instance` of the Tomb Editor server, and edits the copy.

```json run_command projects asks
{"id": "levels.import", "arguments": {"prj2File": "<level folder>/FirstLevel.prj2", "name": "First Level"}}
```

```json run_command projects asks
{"id": "levels.openInTombEditor", "arguments": {"level": "First Level"}}
```

`levels.build` compiles the saved file of the level into the game: after every change of the level, `level.save` of the
Tomb Editor server comes first. `game.start` starts the game, and `game.readLog` reads the end of the log the engine
writes, where a script error or a crash shows. `game.stop` ends the play test.

```json run_command projects asks
{"id": "levels.build", "arguments": {"level": "First Level"}}
```

```json run_command projects asks
{"id": "game.start"}
```

```json query_command projects
{"id": "game.readLog", "arguments": {"maxLines": 50}}
```

```json run_command projects asks
{"id": "game.stop"}
```

Starting the game shows it to the user, who plays it: no command reads what happens on the screen. What an agent can
check without the game, it checks in Tomb Editor: the route to every pickup (`space.route`), the play-through
(`level.playability`), the level checks and the compile log.
