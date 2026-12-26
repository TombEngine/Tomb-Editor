# Agents and MCP: the roadmap

The goal: every tool of the suite (Tomb Editor, TombIDE, WadTool and SoundTool) is fully usable by an AI agent through
MCP, so a user can describe a level, by text or by voice, and an agent can build it from an empty project to a compiled,
play-tested level without the user touching the UI. This file is the plan of record for that work. Work items have ids
(`AG-nn`) so a session can be given one item and its dependencies.

Scope for now is **one agent at a time** per tool. Several agents editing one level at once comes later; what keeps that
door open is in [Several agents (later)](#several-agents-later).

## Where it stands

| Tool | Bridge | What an agent can do today |
|---|---|---|
| TombIDE (Scripting Studio) | starts from the options | read the active document and its context, list problems, find in files, go to a place, open files, build; edits are proposed and reviewed in a window, or written at once (each one undo step); create, rename, list and read files (`files.read`, with the unsaved text of an open tab) and send one to the recycle bin (`files.delete`; Auto asks first); check the script; read the TombEngine Lua API reference |
| TombIDE (projects) | starts from the options | a second bridge of TombIDE (`tombide-projects`, `TombIDE.exe --mcp-relay projects`), with or without an open project: list, open, close, create and rename projects (`projects.list`, `projects.listTemplates`, `project.get`, `projects.open`, `projects.close`, `projects.create`, `project.rename`); import a game folder as a project and change the script, levels or plugins folder of a project (`projects.getImportPlan`, `projects.import`, `project.setFolder`); read the state of the engine against the latest package and update it or apply it again, with the backup of the Update Engine page (`project.getEngineStatus`, `project.updateEngine`); plan and write the release archive (`project.getPublishPlan`, `project.publish`); list, create and import levels and add or remove their scripts (`levels.list`, `levels.getScript`, `levels.create`, `levels.import`, `levels.addScript`, `levels.removeScript`); rename, move and delete levels as the Level Manager does (`levels.rename`, `levels.move`, `levels.delete`, the folder of a deleted level goes to the recycle bin) and choose the `.prj2` file that a level opens and builds (`levels.setStartupFile`); open a level in Tomb Editor and name the window for the bridge of that editor (`levels.openInTombEditor`); list, install and uninstall plugins (`plugins.list`, `plugins.install`, `plugins.uninstall`); build the levels and the script (`levels.build`, `project.buildScript`); start and stop the game and read its log or send the logs to the recycle bin (`game.start`, `game.stop`, `game.readLog`, `game.deleteLogs`); rename the launcher, change its icon or add the sizes that it lacks, and set or remove its splash picture as the Game page does (`game.renameLauncher`, `game.changeIcon`, `game.changeSplash`); read and change the bars, colors, accent and time of the splash screen (`game.getSplash`, `game.setSplashSettings`); list the in-game pictures of the engine and set a picture with the fixes of the page, Use Blank or Reset to default, or set and remove the version of a picture for a shape of screen (`game.listImages`, `game.setImage`). Its files are written at once and are not undone |
| SoundTool | starts from the options | list the sounds of the catalog (`catalog.list`); create, select, read, edit and remove sounds by id (`sound.create`, `sound.select`, `sound.get`, `sound.edit`, `sound.setSamples`, `sound.assignId`, `sound.remove`, `sound.reset`), with a fingerprint in their answers; include sounds in MAIN.SFX or leave them out (`sound.setIncluded`, `sound.includeAll`, `sound.excludeAll`); delete the samples that the user selected (`sample.delete`); play and stop a sound; clear the recent files and unload the reference project; create, open and save catalogs by full path (`catalog.new`, `catalog.open`, `catalog.save`, `catalog.saveAs`), open a reference project (`reference.open`), build the MAIN.SFX of TR2 and TR3 (`sfx.build`) and unpack one into samples (`sfx.extract`); create a sound with its sample files and add sample files to a sound by full path, as Browse does (`sound.create` with `sampleFiles`, `sample.addFiles`) |
| WadTool | starts from the options | new, open and save wads; list, read, create, copy and remove objects; import statics and meshes, replace and export textures, the settings of an object; change the skeleton of a moveable with the rotations of its animations (`skeleton.setBones`, `skeleton.addBone`, `skeleton.removeBone`, `skeleton.moveBone`); page through the faces and vertices of a mesh and set their texture, attributes, shade, effects and weights (`mesh.getFaces`, `mesh.setFaces`, `mesh.getVertices`, `mesh.setVertices`), its hidden flag, sphere and normals (`mesh.setProperties`), and the lights of a static (`static.setLights`); list, add, edit and remove animated texture sets (`animatedSets.list`, `animatedSets.add`, `animatedSets.edit`, `animatedSets.remove`); convert the wad to Tomb Engine (`wad.convertToTombEngine`); load a reference level and list its sounds, which the animation commands are checked against (`reference.open`, `reference.sounds`); list, add, delete and edit animations, read and replace their state changes and animation commands (`animation.get`, `animation.setStateChanges`, `animation.setCommands`), import them from FBX, DAE, XML or TRW files (a file's animations listed first), and export them as XML files or import a folder of them (`animation.export`, `animation.importBatch`); read and edit key frames (`animation.getFrames`, `animation.setFrames`, `animation.insertFrames`, `animation.deleteFrames`, `animation.interpolateFrames`), run the tools of the animation editor (`animation.resample`, `animation.mirror`, `animation.reverse`, `animation.split`, `animation.fix`) and calculate bounding boxes (`animation.setBoundingBoxes`); list, add, replace and remove the sprites of a sprite sequence from image files, with the alignment of the sprite editor (`sprites.list`, `sprite.add`, `sprite.replace`, `sprite.remove`), and recalculate their alignment (`sprite.align`); two lighting and two UV conversions, consolidate textures; check a wad against its game version before it is saved (`wad.validate`) |
| Tomb Editor | starts from the options (same modes) | level files (new, open, save, with a backup of each level before the first action of an agent on it); level, room, sector and object queries; rooms, sectors, geometry and objects; spatial queries (what is at a point, headroom, room connections, routes, jumps, line of sight); text maps and sections of a room; what the wads offer to place; texturing (faces by rule, copy, level textures, animated sets) with tile pictures; lights, ambient, sun and relight; `view.focus`; `view.selection`, what the user has selected; `edit.undo-own` of its own newest steps (a `run_batch` is one step); `edit.session-summary`, the steps that agents made in this session, what each changed and whether it is still applied; `edit.undo` and `edit.redo` only in Full control. Level data: triggers (`triggers.options`, `triggers.add`, `triggers.edit`), volumes and event sets (`volumes.add`, `volumes.edit`, `eventSets.add`, `eventSets.edit`, `eventSets.remove`), flip maps (`flipMaps.list`, `flipMaps.add-room`, `flipMaps.remove-room`, `flipMaps.set-group`), cameras, flybys and sinks (`cameras.edit`, `flybys.list`, `flybys.add`, `flybys.edit`, `sinks.edit`), imported geometry (`importedGeometry.list`, `importedGeometry.load`, `importedGeometry.remove`, `importedGeometry.add`, `importedGeometry.edit`), level settings, wads and sound catalogs (`levelSettings.get`, `levelSettings.edit`, `wads.add`, `wads.remove`, `soundCatalogs.add`, `soundCatalogs.remove`, `sounds.list`, and `resources.reload`, which reads the wads, sound catalogs and textures again; Auto asks first). Compile and check: `level.compile`, `level.compile-log`, `level.check` (checks lara, portals, reachability, static meshes, sounds, seams, untextured faces and playability, among others), and `level.play` (compile and start the game, as Build and play; Auto asks first, and the agent cannot watch the game). The values of the property windows: `rooms.edit` (room type and strength, light effect and strength, light interpolation, reverb, tags), `objects.edit` (moveable, static mesh with its TRNG flags by name, sound source, room sprite, memo, portal values with the reflections of a TEN mirror, and the corners of a ghost block), `rooms.resize` (the Resize room window), the Lua properties of moveables and statics (`objects.get-lua-properties`, `objects.set-lua-properties`), and the footstep sounds and bump levels of texture squares (`textures.set-footstep`, `textures.set-bump`). Copies and bulk changes: `objects.duplicate` (an object with all its properties into several sectors), `objects.replace` (Search and replace objects by item id), `textures.replace` (Remap texture). The play-through from Lara's start through doors, switches, keys and puzzles, with secrets, the finish and what stays shut: `level.playability`. The proportions of the level beside those of the sample levels of a design guide, as a hint and no check: `level.style`. Movement and engine limits, the movement limits a level setting with a Gameplay page: `rules.get`, `rules.set-movement`, `rules.reset-movement`. Assistants: light estimates and dark or flat rooms (`lights.levels`, `lights.check`), texture tiles and texturing that breaks at edges (`textures.tiles`, `textures.check`), T-junctions (`seams.list`, and the Draw seam cracks toggle of the 3D view). Building: `build.corridor`, `build.connect-rooms`, `build.door`, `build.stairs`, `build.slope`, `build.pit`, `build.ledge`, and rooms from a text blueprint (`rooms.build`). Enemy pathfinding without a compile, from the generator of the compiler: where each kind of enemy can walk, its zones as a layer of the text map, and whether it reaches Lara or another place (`pathfinding.summary`, `pathfinding.map`, `pathfinding.sector`, `pathfinding.reach`). A look at the level as an image, from its own offscreen camera: `view.look`. The [level-building guide](level-building-guide.md) with the movement limits of the level filled in: `rules.guide` |

The bridge itself is shared: `TombLib/TombLib.Workbench/AgentBridge` serves the command catalog of a tool over a named pipe
of the current user (no network port), off by default, with an explicit allow-list and an approval prompt. Each running
window (each open project in TombIDE) serves a pipe of its own and enters itself in a list of the running instances beside
the suite settings file; the relay that an MCP client starts lists the running tools of the suite (`list_instances`) and
connects to the window the agent picks (`select_instance`), or by itself to the only one. In Tomb Editor, WadTool and
SoundTool the bridge also offers `run_batch` (IDEKit 1.0.0-preview.83.13): several listed commands run as one undo step
that is kept whole or taken back, with one approval question that lists them, and `preview` runs them, answers and takes
them back; a batch that holds a command that cannot be undone, such as a save, is refused before any of it runs. TombIDE
offers no batch, since its command hosts have no undo source.

[Connect an agent](connect-an-agent.md) tells a user how to turn a bridge on and set up an agent, and the command
references in [`agents`](agents), which `Tools/AgentReference` generates from the catalogs, list what each tool offers.
A test per tool drives its bridge end to end through the relay and the real pipe (list, query, edit, undo; the tool
tests need Windows), and the [first-level walkthrough](first-level-walkthrough.md) builds, lights, compiles and
play-tests a small level only through agent commands, with tests that check every call of the page.

## Design

### What other editors do, and what we take from them

- **Roblox Studio** ships its MCP server inside the editor and turns it on with one switch ("Enable Studio as MCP
  server" in the assistant panel). With several Studio windows open, the agent lists them and picks the active one.
  We take: one obvious switch per tool, and an instance list so an agent can tell two open Tomb Editors apart.
- **Blender MCP** works from three kinds of tool: a scene summary, running code in the editor, and a look at the
  viewport. We take: a cheap summary query that orients the agent first, and a scripting escape hatch (the sandboxed Lua
  tool of the Toolkit bridge) for batches, and a look tool (AG-05) on the new renderer.
- **Unity, Godot and Unreal MCP projects** group many small tools into families (assets, scenes, materials, scripts,
  editor) and expose the console and play mode. We take: commands grouped by family with consistent names
  (`rooms.*`, `sectors.*`, `textures.*`, `lights.*`, `project.*`), and the compile log and game log as readable data.

### Rules every agent command follows

- **No dialogs.** An agent command never opens a window, never needs the mouse and never depends on the current selection
  unless it says so. Interactive commands stay off the allow-list.
- **Addressed by id.** Rooms by slot, sectors by room and coordinates, objects by id, textures by name and index.
- **One undo step** per command, named after the command, so the user can undo an agent's work step by step.
- **Read back what changed.** An edit answers with the changed state (or its fingerprint), so the agent does not have to
  query again. Queries and edits carry a fingerprint of what they read, which is the foundation for conflict checks.
- **Units stated.** Every number says its unit (sectors, clicks of 256 units, world units, degrees).
- **Described for the model.** Every command, argument and answer field has a description, because the agent reads
  them to decide what to call.
- **Bounded answers.** A list that can grow with the level (sectors, faces, objects) is paged or capped, says how
  much is left, and has a filter, so one answer never floods the agent's context. In Tomb Editor a paged query takes
  `offset` and `limit` and answers `total`, `offset` and `remaining`. `triggers.list`, `lights.list`, `portals.list`,
  `volumes.list` and `sounds.list` are paged. `rooms.list`, `objects.list` of a room and `eventSets.list` are not: they answer
  everything they list, and an answer too large for the bridge fails with `TooLarge`.
- **Engine support stated.** A command or argument that the level's engine does not support (volumes before
  TombEngine, fog bulbs before TR4) refuses with an answer that says so, not a vague failure.

### What stays with the user

Commands of the menus that no agent command repeats, on purpose:

- the toggles of the 3D view and its camera (an agent has `view.focus` and `view.look`, and reads the view of the user with `view.current`), the windows and panels, the
  options and the keyboard layout, starting the other tools and closing the editor;
- modes, tools and everything that only changes the selection, bookmarks included;
- cut, copy and paste (an agent has `objects.duplicate` and `rooms.duplicate`), the conversion of a level to
  TombEngine, and the export and import of rooms;
- the bulk deletes (`DeleteAllObjects`, `DeleteAllTriggers`, `DeleteMissingObjects`): an agent deletes one object at a
  time.

A window that sets values has an edit command instead, which refuses what the window would clamp or not offer.

### Turning it on

- **One switch, then a mode.** Every tool shows the same settings control, with the same layout and words; each
  tool supplies only its name, its command list and its extras. Like Roblox Studio's one switch:
  - **Let agents work in <tool>**: off by default, since turning it on opens a connection. Off, the tool does not
    listen.
  - When on, one mode, and no other choice is needed:
    - **Auto** (recommended, the default once the switch is on): queries and the recommended edits run without a
      prompt: every edit that is one undo step, including file writes that are one undo step (TombIDE's scripts),
      and, in Tomb Editor, the agent undoing its own steps, except the edits that reload the wads or the sound catalogs
      of a level. Saving the user's work, opening or replacing a document, building, deleting files and exporting
      still ask. Undo and redo of the user's steps are out of reach.
    - **Ask before every edit**: queries run; every edit asks, with "Allow once", "Allow for this session" and
      "Allow all listed commands for this session". Undo and redo of the user's steps are out of reach.
    - **Full control**: nothing asks, saving and building included, and in Tomb Editor only here can an agent undo
      and redo the user's steps; WadTool and SoundTool offer no undo or redo to an agent in any mode. A tool lists
      such commands apart from its other commands; in the other modes an agent does not see them, and the Advanced
      list does not show them.
  - **Advanced**, collapsed: "Customize what Auto allows" (the per-command list, with the recommended choices and a
    reset) and any extras of one tool. Differences between the tools appear only here; most users never open it.
- The settings live in one suite settings file, so TombIDE's **Agents** page shows the same control once per tool,
  with one **Copy agent setup** that writes the MCP client entries for all tools at once.
- The same status indicator in every tool shows that an agent is working, with a Stop button; in Full control it
  says so in a stronger color.
- Approval prompts stay message boxes. A slim Allow/Deny bar in the tool is a later idea, not built now.
- Nothing here has shipped: setting keys and shapes change freely, with no migration of earlier settings.

## Work items

Single-agent coverage first. Each item names its main folders, what "done" means, and what it depends on.

### Enablers

- **AG-00. Compile check off Windows.** Cloud sessions run on Linux. Find out what builds there (WPF projects with
  `EnableWindowsTargeting`) and add the smallest switch that lets a Linux session compile everything. Done:
  `dotnet build` of the solution succeeds on Linux with the switch, and Windows builds are unchanged; the new renderer
  ships precompiled SPIR-V shaders, so no shader compiler is needed. Tests that start WPF still need Windows (CI).
  How to build and test there is in [linux-builds.md](linux-builds.md).
- **AG-01. Agent settings and auto mode** (`TombLib/TombLib.Workbench*`, `TombLib.WPF`, each tool's options). The suite
  settings file, master switch per tool, recommended permissions, auto mode, the status indicator with Stop, the
  allow-all choice in the prompt, the TombIDE Agents page, and one Copy agent setup for the suite.
- **AG-02. Instances.** A tool that runs twice gets two pipes; an agent can list the running tools of the suite (tool,
  open file or project, process) and pick one, like Roblox Studio's instance list.
- **AG-03. Batches and preview.** One command that runs a list of edits as one undo step, all or nothing: if one
  edit fails, none is applied and the answer names the failing edit. A preview flag on the batch runs it, answers
  what changed and undoes it, so no command needs a separate dry-run path. Batching is general to the command framework, so check first
  whether it belongs in the IDEKit command library (as a general-purpose feature) rather than in the suite. Done:
  `run_batch` of the IDEKit bridge (1.0.0-preview.83.13), wired in Tomb Editor, WadTool and SoundTool (AG-03W).

### Tomb Editor

- **AG-09. Level files.** New, open, save and save as for `.prj2` levels, through the editor's own paths (the same
  checks for unsaved work as WadTool's `file.*` commands: refuse to replace unsaved work unless told, and the
  description tells the agent to ask the user first). Before the first action of an agent on a level, the editor saves
  a backup copy of the level next to it, so no agent session can lose the user's work; each level that is opened in a
  session gets its own, connecting alone writes none, and a copy equal to the newest is skipped. If the backup cannot
  be written, the user gets a warning and the agent carries on: its edits stay undoable, so blocking it would only
  confuse (owner decision).
- **AG-04. Agent modes.** Turn AG-01's master switch, auto mode check box and the prompt's allow-all choice into
  exactly the control of "Turning it on" (the switch, then Auto, Ask before every edit or Full control, with
  Advanced folded), built once in `TombLib.Workbench.Wpf.Hosting` from AG-01's shared options view and hosted by every
  tool's options and by TombIDE's Agents page, which loses its old granular layout. No migration: rename or reshape
  the setting keys as the design needs.
- **AG-10. Start the bridge** (`TombEditor/Agent`). Controller, setting, approval prompt and relay, copied from WadTool
  and SoundTool; the existing allow-list goes live. Depends on AG-01. Two more commands come with it: an agent may undo its own newest steps,
  and only while no step of the user's came after them, using the author of each undo step that the Toolkit undo
  library records (`edit.undo` stays off the allow-list, so an agent never takes back the user's work, except in Full
  control, where it may undo and redo any step); and a focus command moves the editor's view and selection to a room, sector or object, so
  the user can follow what the agent is doing.
- **AG-11. Level queries.** `level.summary` (rooms, counts, settings, engine), `rooms.get` (one room with its portals,
  flip and alternate rooms, ambient light, flags), `portals.list`, `sectors.get` extended with diagonal and extra split
  heights and per-face texture ids, `triggers.list`, `lights.list`, `volumes.list`, `eventSets.list`, `textures.list`
  (level textures and animated sets), `objects.get` (one object in full: OCB, Lua name, color, flags).
- **AG-12. Spatial queries.** What is at a world point (room, sector, floor and ceiling height), headroom and step height
  at a sector, whether two rooms connect and through which portals, a walkable route between two sectors (Lara's step,
  jump and climb limits), and a line-of-sight check. The movement limits come from one movement profile (step,
  climb and crawl heights, headroom, the longest gap Lara clears landing on her feet and the longest she clears with a
  grab), with defaults from the engine and the builders' rules of thumb (a 2-sector gap lands, a 3-sector gap needs a
  grab); AG-23 makes it a level setting. A jump query answers, for a take-off sector and a target sector, whether
  Lara lands, needs a grab or cannot reach it, and by what margin.
- **AG-13. Text views.** A top-down text map of a room (heights, walls, portals, objects as characters) and a side
  section, so an agent sees the shape of a room without an image.
- **AG-14. Texturing commands.** Apply a texture to faces or an area, by rule (floors, walls, ceilings, slopes), with
  alignment, rotation, flipping and UV mode; copy texturing from one room to another; load and remove level textures;
  animated texture sets. A texture preview query answers texture tiles (one, or a contact
  sheet of a page with their indexes) as images in the MCP answer, cut from the texture pages without the renderer,
  so a model that can see knows stone from grass instead of guessing from file names.
- **AG-05. Look.** A query that renders a view of the level offscreen and answers it as an image (the image answers
  of AG-14): from a camera the agent gives (position and target, or framing a room, sector or object the way AG-10's
  focus command does), at a capped size, with the draw options it names. It draws on its own offscreen surface of the
  new renderer and reads it back, never through the user's viewport, so a look never moves the user's view and
  several looks (later, several agents) never share a camera. The framing logic is renderer-independent and tested;
  the render runs on Linux on software Vulkan (Lavapipe), as the renderer's own tests do. Depends on AG-10 and AG-14.
- **AG-15. Lighting commands.** Add, move and edit lights (type, color, intensity, radius, direction), room ambient and
  sun settings, and relight.
- **AG-16. Level data commands.** Triggers, volumes and event sets, flip maps, level settings (engine, wads, sounds,
  textures), imported geometry, sinks, cameras and flyby sequences.
- **AG-17. Compile and validate.** Run the level compile, answer the log, the warnings and the errors as data, and the
  existing level checks (unreachable rooms, bad portals, missing Lara) as a list with room and sector.
- **AG-18. Play test.** Through TombIDE (AG-31): start the game on the compiled level, collect its log, stop it.
- **AG-19. What can be placed.** A query of the moveables, statics and sprites the loaded wads offer (slot, name,
  category such as enemy, pickup, key item, puzzle item, switch, door, trap), so an agent knows what it can place and
  not only what is placed.

- **AG-GAPS. Command gaps.** Done: `rooms.edit` (the environment values of the room options panel, with its version
  checks), `objects.edit` (the values of the moveable, static mesh, sound source, sprite and memo windows and the
  opacity and mirror of a portal, read back by `objects.get`), `objects.duplicate`, `objects.replace` (the replace of
  Search and replace objects, shared with its window), `level.play` (Build and play, off by default in Auto) and
  `textures.replace` (Remap texture, its logic shared with its window). The audit of the property windows and
  panels found every value covered; what is not exposed on purpose is under
  [What stays with the user](#what-stays-with-the-user).
- **AG-GAPS-2. The command gaps of Tomb Editor that were left.** Done: the corner offsets of a ghost block, the
  reflection flags of a TEN portal (one undo step with the mirror) and the TRNG flags of a static mesh by name
  (`ngFlags`, beside the raw `ocb`) in `objects.edit`, read back by `objects.get`; `rooms.resize` (the Resize room
  window, its rules shared through `RoomResize` of TombLib.Data); `objects.get-lua-properties` and
  `objects.set-lua-properties` (the item properties panel, with the property catalog and its value types);
  `textures.set-footstep` and `textures.set-bump` (the Texture sounds and Bump maps windows, as undo steps of the level
  settings), read back by `textures.get-tile-maps`. Node-by-node editing of event sets stays out.
- **AG-GAPS-4. Sounds, reloads, the selection and the compile.** Done: `sounds.list` (the sounds of the loaded
  catalogs with their catalog, whether each is selected and its samples, and the selected sounds that no catalog
  holds; the rows of the sound list of the level settings window, shared through `LevelSounds` of TombLib.Data),
  `resources.reload` (Reload all wads, sound catalogs and textures without their dialogs, off by default in Auto; it
  lists the files that did not load), `view.selection` (the selected room, sectors, object or group of the user, in
  the shapes that the commands take). What `level.compile` and `level.play` fill in the level settings before the
  compile is now one undo step.
- **AG-GAPS-5. The agent gaps of WadTool and TombIDE.** Done: `wad.validate` (WadTool), which checks the destination
  or the source wad against its game version and lists each problem with its severity, object and place: slots that the
  catalog lacks, broken animation links, end frames and state changes (the rules of the Animation Fixer, now shared with
  it through `WadAnimationRules` of TombLib.Data), key frames for another skeleton, the classic frame size, TombEngine
  commands in a classic wad, mesh lighting that the compilers recalculate and textures and sprites that they leave out
  (`WadValidator`, each check citing the compiler rule it repeats); the strict names of the enum-like arguments of
  WadTool (`CommandNames`; `wad.new` no longer takes a number, a list or an engine variant as its game version);
  `files.read` (Scripting Studio), a page of a script file with the unsaved text of an open tab, without opening one;
  `levels.setStartupFile` (projects), the `.prj2` file that a level opens and builds, as the level details choose it,
  off by default in Auto.
- **AG-GAPS-6. The commands of TombIDE that were left.** Done (projects): `project.getPublishPlan` and `project.publish`,
  `project.getEngineStatus` and `project.updateEngine`, `game.deleteLogs`, `levels.removeScript`,
  `levels.openInTombEditor`, `projects.getImportPlan` and `projects.import`, `project.setFolder`; Scripting Studio:
  `files.delete`. Every action of them is off by default in Auto. They run the operations of the pages: the project is
  busy while one runs (it cannot be closed, and the pages refuse whatever writes into it), and an
  operation that a page would ask about is an argument or a refusal. A removed script entry is only what the
  integration of the engine is sure of; the answer reads the status back. Both bridges of TombIDE have a generated
  reference. `project.publish` takes the README and the path, which is all that the page offers: neither chooses files.
  Left out: starting Tomb Editor with its agents switched on, because that switch belongs to the user.

What is left of all these items is in [open-work.md](open-work.md#agent-commands).

### Helpers that make an agent good at levels

- **AG-20. Lighting assistant.** Read the light levels a room will have (an estimate per sector from the lights and
  ambient), and report rooms that are too dark or flat. It does not lay out lights itself: an agent places
  lights with AG-15. A room is flat when its faces get about the same light whatever way they
  face: lights but no directional light. A sun light is directional (its strength on a face depends on the face's
  normal, not on distance, `RoomGeometry.CalculateSunLight`), so a subtle sun gives the geometry depth, like light
  bouncing off the walls; the report flags flat rooms and suggests one, except in rooms meant to be dark.
- **AG-21. Texturing assistant.** Texturing itself is AG-14; this item makes it look right. A tile analysis of the
  level's texture pages finds the tiles (64, 128 or odd sizes), and by comparing their edge pixels, which tiles join
  each other seamlessly, which tile with themselves, and in which rotations and flips. A consistency check then flags
  stretched faces, misaligned tiling across sectors and rooms, and neighboring faces where a texture that should run on
  (grass along a path, a trim around a corner) is rotated, flipped or offset so it breaks at the edge. Seams can be part
  of the design, so the check reports and suggests; it never rewrites texturing on its own.
- **AG-22. Building blocks.** Higher-level commands an agent reaches for often: carve a corridor between two rooms, add
  a door with its trigger, add stairs or a slope of a given rise, add a pit or a ledge, connect two rooms with a portal.
  Each is one undo step built from the low-level commands.
- **AG-23. Level rules as data.** The movement limits (step, jump, climb, headroom) and the engine limits (room size,
  object counts) as a query, so the agent does not guess them. The movement profile of AG-12 becomes a level setting, saved with
  the project, with a Gameplay page in the level settings window (the Player movement group) and commands to read and change it, so a builder who wants
  shorter jumps (or the exact distance measured from Lara's animations) sets it once and every check, the route
  queries and the guide follow it.
- **AG-24. Level-building guide.** A guide for agents on building spaces the player can use: corridor, crawlspace and
  doorway heights, step, climb and jump limits, slopes that slide, ladders, monkey swings, water, doors with their
  triggers, and which building-block commands make each. Every number comes from AG-23 with the engine source it was
  read from (TombEngine for TEN, the TRX project for the classic engines). The server of Tomb Editor serves it as the
  query `rules.guide`, with the movement limits of the level filled in, so every MCP client gets it, not only one
  vendor's skill format; the text lives in [level-building-guide.md](level-building-guide.md). With it go the notes of
  the user (`TombLib.AgentNotes`): `AGENTS.md` beside the level and beside the project file, edited in the level
  settings and on the Game page of TombIDE, and written by no command. The Toolkit server
  answers tools only; serving the guide as an MCP resource or prompt as well waits for the library proposal in
  [open-work.md](open-work.md#commands-and-mcp). In front of both stands the way in by wish,
  `rules.toolbox` ([level-toolbox.md](level-toolbox.md)): what to take for which wish, the command, and the section of the
  guides that holds the rest. An entry can count for some engines only (`- [TRX] ...`), and the query answers what counts
  for the engine of the open level, with the notes of the user. What the single objects do stands in
  [level-objects.md](level-objects.md), an entry for each object or row of objects, with a chapter for each engine;
  the query `placeables.describe` hands out the entries for slots or for a wish. Correct an entry there after reading
  the source of that engine; a test checks the names of the slots and that none is forgotten. Beside the building
  guide stands one guide for each engine ([engine-guides](engine-guides), `TombLib.AgentGuides`) on what the engine
  can do and how a level creator reaches it: Tomb Editor serves the one of the open level as `rules.engine-guide`,
  TombIDE the one of a project as `project.getEngineGuide`; the argument `engine` asks for another one. The guide on
  TRNG has a second part, [trng-scripting.md](engine-guides/trng-scripting.md), on scripting in depth, which both
  commands answer only with `scripting` true. They hold facts read from TombEngine 2.0.2, TRX (develop,
  18 Dec 2026) and TRNG 1.3.1.0, each checked by a second reader (the second part on TRNG not yet) but not tried in
  a running game; only the last section of each, "Common practice", holds suggestions. The original games have none.
  The guides in [design-guides](design-guides) say how the levels of a game are designed (one so far, for Tomb Raider
  4); `rules.design-guide` lists them and hands one over, and an agent reads one only when the user wants that style.
  Longer tables lie in its folder `references` and are answered only with `reference` true. Beside a guide lies a json
  file with the ranges of its sample levels.
  `level.style` measures the open level with the same code (`LevelProportions`) and shows both; when the way of counting
  changes, measure the sample levels again, because a test only holds the table of the guide and that file together.
  [play-test-guide.md](play-test-guide.md) tells how to play a level on a desktop of its own while the user goes on working,
  with the scripts for it; `rules.play-guide` hands it over. [trigger-guide.md](trigger-guide.md) covers triggers
  and currents. It is written once for every engine: like the toolbox it names the engines of an entry in square
  brackets, `- [TR4, TRNG]`, also at a row of a table or a heading (`EngineMarkedText`). `rules.trigger-guide` hands
  over what counts for the open level, and a test checks that no trigger type of an engine is forgotten.
  `triggers.options` without a target type answers what every target type takes in the open level, and with `plugin`
  what one plugin of TRNG offers.
  The building guide covers lighting craft too: most rooms get a subtle sun light for
  depth, colored for the space (daylight outdoors, moonlight, the warm tone of a nearby lamp), and rooms meant to be
  dark get none; in TR1 and TR2 a sun light is baked into the rooms but lights no moveable (the compiler drops it from
  their lights). No engine limits sun lights per room (read in the TRX and TombEngine sources); the guide says to
  use one per room, since the engines differ in which suns a moveable takes.
- **AG-25. Rooms from a text blueprint.** The reverse of the text views (AG-13): the agent writes a room as a
  character grid with floor and ceiling heights, walls, portals and slopes, and one command builds or reshapes the
  room from it as one undo step. The blueprint format is the same one the text map answers, so an agent can read a
  room, edit the text and write it back.
- **AG-26. Playability check.** From Lara's start, which rooms, sectors, pickups, key items and secrets she can
  reach (AG-12's route rules), and whether every locked door, puzzle hole and switch-operated door has its key, puzzle
  item or switch reachable before it. Answered as a list with rooms and sectors, so an agent can fix a level that
  cannot be finished.
- **AG-27. Seam and crack check.** Find T-junctions in the room geometry the editor generates (the same geometry the
  compiler writes): a vertex that lies inside another face's edge instead of on one of its corners, within a room and
  across portals. With vertex lighting these show as a jump in the light and can show as a crack. Each finding names
  the room, sector and face and suggests a fix (match the neighbouring heights, add a subdivision); the check is pure
  geometry in `TombLib.Data` (`LevelData/Analysis/Seams`), tested, and its findings join the level checks of AG-17. In
  the editor, a "Draw seam cracks" toggle next to "Draw illegal slopes" tints the faces next to a T-junction with their
  own color of the color schemes (no warning icon), the same per-face coloring `SectorTextures` uses for illegal
  slopes, with the findings cached per room until its geometry changes.
- **AG-28. Enemy pathfinding preview.** Run the pathfinding data generator the level compiler already has (boxes,
  overlaps and zones, per engine: `LevelData/Compilers/Pathfinding*.cs` and its TombEngine version) on demand,
  without a full compile, cached until the level changes, and answer: where each enemy class (the zone types: skeleton,
  basic, water, human, flyer) can walk, as sectors and as a layer of the AG-13 text map, and whether an enemy at one
  place can reach Lara or another place. The generator's output must not change; reuse it as it is, and if it has to be
  separated from the compiler, compare the compiled boxes of a test level before and after on Windows. Compare the
  slope and step rules of the classic and TombEngine generators with the engine sources (TRX, TombEngine) and write
  down the differences (for example, which slopes enemies of each class cannot cross). A layer in the 3D view is
  not built (#884, [feature-proposals.md](feature-proposals.md)).
- **AG-29. One pathfinding generator.** The classic and TombEngine pathfinding generators
  (`LevelData/Compilers/Pathfinding*.cs` and `Compilers/TombEngine/Pathfinding*.cs`) are mostly copies of each other.
  The code is fragile and its output is right as far as anyone knows, so the order is strict. First, golden tests from
  the unchanged code: a set of small levels built in code (steps and slopes of each height and direction, diagonal
  splits, water, monkey swings, portals, flipped rooms, ghost blocks, the no-pathfinding flags) run through the
  generator of every game version, with the boxes, overlaps and zones written to golden files; these tests need no WPF
  and run on Linux. Then move the code that is the same for both into one shared class, keep each real difference as a
  named per-engine point, and leave the goldens byte for byte the same. Finally, compare the generators with the engine
  sources (TRX for the classic engines, TombEngine) and list every disagreement in `docs/pathfinding.md` with file and
  line on both sides; fix none of them in this item, because each fix changes enemy behavior and is the owner's call.
  Other copied code noticed in the compilers goes on the same list as follow-ups.

### TombIDE

- **AG-30. Project management.** Create a project from a template, open and close it, list and add levels, project
  settings, plugins, and the level's script entries.
- **AG-31. Build and play.** Build the project, start and stop the game, read the game log.
- **AG-32. Scripting coverage.** Write files directly in auto mode (each as one undo step), create and rename files,
  run the script checks. For TombEngine levels the server also offers the TombEngine Lua API
  reference that `LuaApiBuilder` generates, as the queries `api.list`, `api.read` and `api.search`, so an agent writes
  level scripts against the real API. Serving it as an MCP resource as well waits for the library proposal in
  [open-work.md](open-work.md#commands-and-mcp).

### WadTool and SoundTool

- **AG-40. WadTool coverage.** Open, save and create wads; import, export, copy and rename objects between wads;
  importing statics and bone meshes from model files, replacing and exporting textures, the per-object settings,
  animation listing (AG-23 can measure jump distances from Lara's animations) and the properties of animations. Key
  frames came later, with the tools of the animation editor that are plain calculations: every number of an animation is
  read and written exactly, and the edits are shared with the editor (`KeyFrameEdits`, `AnimationFrameLinks`,
  `AnimationSplit` and `WadAnimationFixer` of TombLib.Data). The skeleton, the faces and the vertex data of a mesh, the
  lights of a static, the animated textures, the conversion to Tomb Engine and the reference level followed, over the
  same shared classes as the editors (`SkeletonEdits`, `MeshFaceEdits`, `MeshVertexEdits`, `StaticLighting` and
  `AnimatedTextureLimits` of TombLib.Data). Posing by hand and moving vertices stay the job of the editor or of
  Blender, through its own MCP server.
- **AG-42. WadTool animation import.** Import an animation into a moveable from a model file (FBX, DAE and the other
  formats the editor reads, choosing the animation in the file by index or name instead of in a dialog), from the
  editor's XML or from TRW, as a new animation or in place of one, with the bone count checked. With AG-40 this covers
  bringing a Blender model in: copy a moveable with the right skeleton, import the meshes of its bones and its
  animations. Importing a whole rigged moveable (skeleton and all) is new editor work and not part of this item.
- **AG-41. SoundTool coverage.** Edit the properties of a sound (volume, range, chance, pitch, flags, sample order) and
  of the catalog; the rest is covered.

### Quality and documentation

- **AG-50. End-to-end tests** per tool over the real pipe: list the commands, run a query, run an edit, undo it.
- **AG-51. Generated reference.** A command reference per tool generated from the catalog (ids, descriptions,
  arguments, answers) and a "Connect an agent" guide in `docs/`. Tomb Editor, WadTool, SoundTool and both
  bridges of TombIDE have theirs; what remains:
  - The references of Tomb Editor (`rooms`, `room`, `triggersRemoved` and others) and of the Scripting Studio (mostly the
    `editor.*` commands of CodeKit) show answer fields with no description,
    against the "Described for the model" rule: describe them in the answer records of the commands and regenerate.
  - `ProjectAgentReference` passes no shell to the TombIDE project contributors, which take the concrete
    `ShellViewModel` and read it only when a command runs; a narrow interface of the shell would let a describe-only
    stand-in take its place.
- **AG-52. A first-level walkthrough.** A scripted run that builds, textures, lights, compiles and play-tests a small
  level only through the agent commands; it proves coverage and is the example in the guide
  ([first-level-walkthrough.md](first-level-walkthrough.md), run by a test).

### Several agents (later)

One agent working well comes first (owner, 2026-12-20); several agents, or several people, on one level come after that is proven. Two agents on two levels
work today: each level has a window of its own ([connect-an-agent.md](connect-an-agent.md)).

What is there: the fingerprints that queries and edits carry (see the rules above), edits named after their command, and a camera of its own for each look
(AG-05). The undo of the Toolkit (IDEKit) is being extended so that each author undoes only their own steps; it is under review, and no tool uses it yet.

What is needed, in this order:

1. **The new undo in the tools**, first with one user and one agent. Before that, a geometry step has to hold only the sectors that it changed
   ([open-work.md](open-work.md), "Code" of Tomb Editor): today it holds the whole room and would take the work of others back with it.
2. **Refuse an edit that rests on an old view of the level**, by the fingerprint that it carries.
3. **Claims:** an agent reserves the rooms that it works on, and others see it.
4. **A feed of what the others changed** since an agent looked last.
5. **A selection, tool and view for each author.** The services of the state exist once for each open level now ([editor-state.md](editor-state.md)), so each
   author needs a scope of their own beside the shared one.

**Later still, an idea: several people on one level over the network**, as in an online document. It needs all of the above. Open: whose computer keeps the
level, who may save, and what happens when that person leaves. A first thought was that one computer hosts the level and everybody may save a copy.

- **AG-62. Session summary.** A query that answers what the agent changed in this session, grouped by undo step,
  for the user to review. Tomb Editor has it (`edit.session-summary`; the id cannot start with `agent.`, which the
  bridge keeps for its own switches). `edit.history` lists and searches what anybody, the user included, did to the level
  since it was opened, with each save, also what no undo step records. WadTool and SoundTool wait for entry notifications of the Toolkit undo history
  (the library proposal in [open-work.md](open-work.md#undo)); the journal in `TombLib.Workbench` is ready for them.

## Not now

- **Several agents editing at once**: see [Several agents (later)](#several-agents-later).
- **Divided faces, sculpting, texture painting, brushes**: planned with their commands in [geometry-plan.md](geometry-plan.md).
- **A general design guide from good levels.** A guide exists for the style of Tomb Raider 4 ([design-guides](design-guides)). One for custom levels waits until
  there are enough good levels to learn from.
- **Pictures of the running game for an agent**, and the start of the game at a chosen place: [feature-proposals.md](feature-proposals.md).

## Order

AG-00 and AG-01 first, then in parallel by tool, because the tools touch separate folders: AG-10 to AG-19 (Tomb
Editor), AG-30 to AG-32 (TombIDE), AG-40 (WadTool), AG-41 (SoundTool). The helpers (AG-20 to AG-29) follow the Tomb
Editor queries and commands they build on: AG-24 needs AG-23, AG-25 needs AG-13, AG-26 needs AG-12 and AG-16, AG-28 needs AG-13 and AG-29. AG-50
to AG-52 close each tool's work, with AG-62.

The rules for cloud sessions are in [work-plan.md](work-plan.md).
