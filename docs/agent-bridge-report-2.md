# Agent bridge report 2: improvements found while building "Temple Beneath the Ice"

On 2026-12-22 an agent built a second, larger Tomb Engine level through the MCP bridges of TombIDE, Tomb Editor and
WadTool: 4 rooms, 2418 open sectors, 154 objects, 147 lights and 34 models of its own. The owner watched it. The first
report is [agent-bridge-report.md](agent-bridge-report.md); nothing in it is repeated here except where noted.

Build tested: the Debug x64 build of `3e728c2fc`. Nothing in the product code was changed. "Reproduced" means that it
happened in the tools or in the game; "read" means that it was only read in the code.

Since then most of it is fixed; what is left is in [open-work.md](open-work.md), "Agent commands", and in
[agent-bridge-review.md](agent-bridge-review.md).

## Summary

| # | What | Kind | State |
|---|---|---|---|
| 1 | Tomb Editor crashes when a texture and a wad change on disk together | Bug | Happened once, cause read |
| 2 | Different activation bits on one sector are accepted, only the first set counts | Bug or gap | Reproduced, cause read |
| 3 | Collision boxes set through the tools do not work in the game | Bug | Reproduced, workaround tested in the game |
| 4 | A level does not build after its project folder is moved | Bug | Reproduced up to the missing texture, rest read |
| 5 | Existing commands are hard to find from another tool | Usability | Seen |
| 6 | An agent cannot see or steer the running game | Gap | Checked |
| 7 | Seam warnings are too many to use | Usability | Known, one more example |
| 8 | A stretched ceiling texture comes out mirrored | Usability | Reproduced |
| 9 | One face that is not drawn stops a whole batch | Usability | Reproduced |
| 10 | Imported models come out inside out | Usability | Reproduced |
| 11 | A level stays "unsaved" after every step was undone | Small | Reproduced |

## Bugs

### 1. Tomb Editor crashes when a texture and a wad change on disk together

- **What happened:** new PNG files were copied and the wad was saved in WadTool, then `wads.remove` and `wads.add` ran.
  Tomb Editor closed with an unhandled `NullReferenceException`.
- **Cause, read:** `WatchedTexture.IsRepresentingSameObject` (`TombEditor/FileWatching/LevelSettingsWatcher.cs:71`) calls
  `Texture.Equals((other as WatchedTexture)?.Texture)`. When `other` is a watched wad the argument is null, and
  `LevelTexture.Equals` (`LevelTexture.cs:72`) reads `other.Path` without a null check.
- **Where it runs:** the watcher thread (`FileSystemWatcherManager.cs:370`), so nothing catches it.
- **Fix:** let `LevelTexture.Equals` return false for null. Lines 95, 137, 176 and 215 of the same watcher have the same
  pattern for wads, imported geometry, its textures and sound catalogs; check those `Equals` methods too.
- **Weight:** high. Changing models and textures together is normal work, with or without an agent.

### 2. Different activation bits on one sector are accepted, but only the first set counts

- **What happened:** each keyhole sector had one trigger for the keyhole (bits 31, the default) and four for the doors
  (bits 7 on one sector, 24 on the other). In the game one key opened the doors.
- **Cause, read:** the compiler writes one setup per sector, from one trigger
  (`Compilers/TombEngine/FloorData.cs`, around line 218). The bits, timer and one-shot of the others are dropped.
- **Nothing warned about it:** `triggers.add`, `level.check`, the compile and `level.playability` were all silent.
  `level.playability` listed both keyholes as openers of the doors.
- **Fix, smallest first:**
  1. Say in the text of `codeBits` that the whole sector shares one value.
  2. Warn in `level.check` when the triggers of a sector differ in bits, timer or one-shot.
  3. Let `level.playability` use the bits that the compiler will write.

### 3. Collision boxes set through the tools do not work in the game

- **What happened:** `static.setProperties` set a collision box on 18 statics, and Lara walked through the ones that were
  tested. After the two heights were swapped in the wad file, the two that were tested again stopped her.
- **Cause, read:** statics of the game wads keep the top as the minimum Y and the bottom as the maximum (FURNITURE2:
  `minY 2304, maxY 0`). `static.setProperties` takes only the other order and refuses this one. The compiler negates both
  without sorting them (`Compilers/TombEngine/Wad.cs:448`), so the box reaches the game upside down.
- **Not tested, only read:** `fitCollisionBoxToMesh`, "fit to mesh" in the static editor and the boxes of `static.import`
  have the same order. `Compilers/Wad.cs:526`, for the older engines, has the same code.
- **Fix:** sort the two heights in the compilers, so that both orders give a working box.
- **Weight:** high. Such a static looks right in both editors and is not solid in the game.

### 4. A level does not build after its project folder is moved

- **What happened:** the project folder was moved to another place. All paths of the level followed except one:
  texture 0, `default.png`, was missing.
- **Cause, read:** `Prj2Template.AddDefaultTexture` (`TombIDE.Core/LevelManager/Prj2Template.cs`) stores the full path of
  the picture, while the paths around it go through `MakeRelative`. Every level that TombIDE creates has this. The build
  is refused while a texture is missing (`LevelBuildServices.GetBuildRefusal`).
- **No way out through the tools:** no command changes the path of a level texture. `textures.replace` refuses a texture
  that is not loaded, and `textures.remove` would have taken the texture from 11183 faces. The way round was to put
  a copy of the picture at the old place, load it again from the new place, and move the faces over.
- **Fix:** store the path relative in the template. Also let an agent point a missing texture (or wad, or sound catalog)
  to another file.
- **Also:** the old place stays in `projects.list` as missing, and no command takes it out of the list.

## Missing or awkward

### 5. Existing commands are hard to find from another tool

This agent wrote its own way round for things that exist, because it was working in another tool:

- It removed and added the wad again to reload it. `resources.reload` does that in one step. The texts of `wads.add`,
  `wads.remove` and WadTool's `wad.save` could name it.
- It read the log file and ended the game process by hand. `game.readLog` and `game.stop` of `tombide-projects` do both,
  also for a game that Tomb Editor started (tested). The text of `level.play` says that the agent "cannot see, watch or
  control the game" and does not name them.
- `game.readLog` answers `startedUtc: null` for such a game, so `writtenSinceStart` is empty too.

### 6. An agent cannot see or steer the running game

A Lua test robot that played the level found numbers 2 and 3; no check had found them. It had to be written by hand and put
in place of the level script. Useful, in this order:

1. A picture of the running game.
2. A start that goes straight to a level, or to a sector in it, without the title screen.
3. A supported way to run a test script once, without changing the files of the project.

### 7. Seam warnings are too many to use

`level.check` gave 207 seam warnings for this level. No crack was seen in the game at the places that were looked at.
[open-work.md](open-work.md) already asks for an order by the size of the gap; this is one more example for it.

## Things that cost time

### 8. A stretched ceiling texture comes out mirrored

`textures.apply` with `alignment: stretch` shows the picture mirrored on ceilings, so one picture over a whole ceiling does
not line up until `mirror: true` is set. Turn it round for ceilings, or say so in the description.

### 9. One face that is not drawn stops a whole batch

`sectors.get` with `faces: true` lists textured faces that the room does not draw, and `textures.apply-faces` refuses a list
that names one of them. A flag per face ("drawn"), or an option to skip such faces, would help.

### 10. Imported models come out inside out

OBJ files with the usual winding came out inside out, so every face was turned round in the files. Some import presets turn
the faces, but the description names one preset as an example and no command lists them. List the presets with what
they do, or warn when most faces look inward.

### 11. A level stays "unsaved" after every step was undone

After `edit.undo-own` took back the only step, `level.open` still refused because of unsaved changes. The agent had to save a
level that had not changed.

## What worked well

- Building, lighting and texturing in batches is fast, and one failed command leaves nothing half done.
- `level.playability` and `lights.check` gave useful advice; the light advice made the rooms better.
- The compile takes 15 to 18 seconds and its warnings can be read through the tools.
- Pictures of the editor view, with light, are close to what the game shows.
- PNG textures with their own normal and glow maps work from the import to the game.
- The refusals say what is wrong and what to do next. `level.open` refused to drop unsaved work, as it should.
