# Review of the agent interface

Status: review of 2026-12-22 of commit `a8cf9f188`, made on Linux. Findings 1 to 9, 14, 15, 17 and
18 are fixed ([change-list.md](change-list.md)); 10 to 13, 16, 19 and 20 are open. The task is
[agent-bridge-review-prompt.md](agent-bridge-review-prompt.md), the 11 known findings are in
[agent-bridge-report-2.md](agent-bridge-report-2.md).

## Summary

The interface is broad and mostly solid: all 310 commands can be found, wrong input is refused, and the modes and approvals work as
described. Its weak side is trust: some answers say that all is well when it is not. Fix first what can lose the work of the
user: a preview that really saves (1), a backup that covers only one level (2) and the file watcher that ends or freezes the
editor (3). Then fix what builds a broken level without a word: collision boxes (4), triggers (5, 6), missing objects (7) and
paths (8). Several of these also hit people who never use an agent.

## Findings

"Reproduced" means that the real code ran on Linux and showed it, without the windows and without the game. "Read" means only
read in the code. The effort is small, medium or large.

| # | What | Kind | Weight | Effort | Checked | Without an agent too |
|---|---|---|---|---|---|---|
| 1 | A preview or failed batch says "nothing changed", but files are saved | bug | high | small | reproduced | no |
| 2 | The backup covers only the first level of a session | bug | high | small | reproduced | no |
| 3 | Files that change on disk can end or freeze Tomb Editor | bug | high | small | reproduced, freeze not on Windows | yes |
| 4 | Collision boxes set by an agent do not work in the game | bug | high | small to medium | reproduced up to the level file | no |
| 5 | Triggers on one sector share their type, timer and bits | text, gap | high | medium | compile reproduced | yes |
| 6 | A trigger to a missing event set runs the data of another sector | bug | high | small | reproduced up to the level file | yes |
| 7 | Objects that no wad has pass every check | gap | high | small | reproduced | yes |
| 8 | Wads and textures go missing when a level changes its folder | bug | high | medium | reproduced | yes |
| 9 | The question for `level.play` does not name the program | gap | high | medium | read | no |
| 10 | A batch cannot move or delete two objects of one room | gap | high | medium | reproduced | no |
| 11 | WadTool imports with the preset that the user used last | bug | medium | small | read | no |
| 12 | `sectors.set-flag` can clear the flag it should set | bug | medium | small | reproduced | no |
| 13 | Edits that change nothing answer Completed | gap | medium | small | reproduced | no |
| 14 | Triggers that the compiler drops count as working | gap | medium | small | reproduced | yes |
| 15 | `levels.build` builds the saved file and does not say so | text | medium | small | read | no |
| 16 | Pictures are lost in a batch | bug | medium | small | reproduced | no |
| 17 | The question for a batch hides the command that needs it | gap | medium | small | reproduced | no |
| 18 | `level.save` replaces a file that something else changed | gap | medium | small | read | no |
| 19 | Some answers are far larger than what was asked | gap | medium | small to medium | measured | no |
| 20 | Refusals written for the window do not help an agent | text | medium | small | reproduced | no |

### 1. A preview or failed batch says "nothing changed", but files are saved

- **An agent** sends `run_batch` with `preview: true` and the commands `rooms.rename` and `level.save`, to try an edit safely.
- **What happens:** the answer says that every change was taken back. The level file on disk holds the trial name. `wad.save`
  does the same. `objects.rename` and the renumbering of flyby cameras stay changed as well, also after a batch that fails. By the
  code the same holds for `objects.assign-script-id`, the compiles, `resources.reload`, `sfx.build` and the exports.
- **Should:** a command that cannot be taken back is refused in a batch, before anything runs.
- **Cause:** the library refuses a command in a batch when the undo source of the program returns null. The suite does that only for
  undo and redo: `TombEditorUndoContributor.BeginRun`, `WadToolUndoContributor.cs:87`, `SoundToolUndoContributor.cs:63`.
- **Fix:** a list of such commands per tool, refused in every batch. Then give the rename, the script id and the
  renumbering a real undo step.
- **Test:** run every listed action in a preview and compare the level and the file before and after.

### 2. The backup covers only the first level of a session

- **An agent** connects, opens another level with `level.open`, edits it and saves.
- **What happens:** that level is written over without a backup, although [agents.md](agents.md) says that no agent session can lose
  the user's work. Each new connection also writes a backup, changed or not, and only five are kept, so five restarts of the
  client push out the last good copy (read).
- **Cause:** `TombEditor/Agent/TombEditorAgentSessionBackup.cs:33`, one flag for the session.
- **Fix:** remember the level that was backed up, not a flag. Write before the first action, not on connecting. Skip a copy that
  equals the newest one.
- **Test:** open a second level and run an action: a backup lies beside it. Connect six times: the old backup is still there.

### 3. Files that change on disk can end or freeze Tomb Editor

- **An agent** writes a texture and a wad in one go while the level is open (known finding 1).
- **What happens:** the editor ends. Two more results of the same mistake are new: the change of the texture can be lost
  silently, or a command that changes the list of files fails.
- **Cause:** `LevelTexture.Equals` (`LevelTexture.cs:70`) does not expect null. The other watched types do.
- **Freeze, new:** when an imported model changes while a command runs that changes the list of files, the watcher waits for the window
  and the window waits for the watcher (`LevelSettingsWatcher.cs:144`, `FileSystemWatcherManager.cs:104` and `:316`). It was shown
  with a stand-in for the window. Windows may behave differently and needs one try.
- **Fix:** the null check, `Post` in place of `Send`, and a catch around the watcher thread, so that it never ends the program.
- **Test:** a texture and a wad reload together in both orders; a model changes during a long command, with a time limit.

### 4. Collision boxes set by an agent do not work in the game

- **An agent** uses `static.setProperties`, `static.import` or `mesh.import`.
- **What happens:** the box lands upside down in the level, and by the code of the engines Lara walks through it. The object
  brush reads the same box and places such statics at a wrong height (read).
- **Correction of the known finding 3:** the static editor of WadTool is right. In a wad the *minimum* of Y holds the top. The agent
  commands write the usual order, and `RequireOrdered` even refuses the box of a game object given back unchanged.
- **Cause:** `WadObjectEdits.cs:232-256` and `:477`, `WadContentService.cs:251`.
- **Fix:** turn the height on the way in and out of the commands. Decided otherwise for wads that exist already (issue #867):
  the static editor of WadTool shows an upside-down box and puts it in order on request, and the compilers leave it as it is.
- **Test:** each command gives the same box as the static editor.

### 5. Triggers on one sector share their type, timer and bits

- **An agent** puts two key triggers with different bits on one sector (known finding 2).
- **What happens:** only the first trigger, the setup trigger, decides. New: the **type** is shared too, so an antitrigger became a normal trigger,
  and the timer and one-shot of the others are dropped. Nothing warns. `level.playability` adds up bits that the game ignores,
  so it can call a shut door open (read).
- **Cause:** this is the format of the engines, not a fault of the compiler (`Compilers/TombEngine/FloorData.cs:138`,
  `Compilers/FloorData.cs:455`). The fault is in `PlayabilityAnalysis.cs:212` and in the text of `TriggerArguments.cs:76`.
- **Fix:** playability follows the setup trigger; the texts say "one value per sector"; a level check warns about values that are
  dropped. Do not refuse such triggers: real levels have them.
- **Test:** two keyholes with different bits; a warning per dropped value; no warning for a normal key and door.

### 6. A trigger to a missing event set runs the data of another sector

- **An agent** (or a person) removes or renames an event set that a trigger still names, and compiles.
- **What happens:** the compiler warns and leaves the action out, but writes a trigger with no end. By the engine source the game then
  reads the triggers of the next sector as its actions. In the test that data was "finish level".
- **Cause:** `Compilers/TombEngine/FloorData.cs:289` and `:306`.
- **Fix:** write no trigger when no action is left, and report the missing set in `level.check`.
- **Test:** compile such a sector: it has no trigger data.

### 7. Objects that no wad has pass every check

- **An agent** swaps a wad, then runs `level.check` and `level.playability`.
- **What happens:** both are content. A missing static is left out of the level without any warning, even from the compiler. A
  missing door counts as opened, and its trigger points at object 0 instead.
- **Cause:** no check looks at the wads except the one for Lara; `Compilers/TombEngine/Rooms.cs:699`, `TriggerParameterEncoder.cs`.
- **Fix:** a check for missing objects with the rule of `ObjectList.IsMissing`, and a compile warning for statics.
- **Test:** a level with a missing static and a missing door gives two errors.

### 8. Wads and textures go missing when a level changes its folder

One subject with five places. Paths are stored relative to the level, and nobody rewrites them when the level moves.

| Place | What happens |
|---|---|
| `levels.import` and the Import Level page (`LevelImporter.cs:140`) | the copy does not find its wads and textures, and the answer reports no failure |
| `level.save` and Save as to another folder (`LevelFileServices.cs:165`) | all looks well until the level is opened again |
| Files added before the first save (`LevelSettings.cs:491`) | full paths of this computer are stored; [first-level-walkthrough.md](first-level-walkthrough.md) teaches this order |
| A new level of TombIDE (`Prj2Template.cs:62`, known finding 4) | full path of `default.png`; the moved project does not build |
| Convert to PNG (`LevelTextureFiles.cs:248`) | stores a full path |

- **New gap:** no agent command can point a missing texture to its new place, so an agent cannot repair the level.
- **Fix:** one helper that rewrites the paths from the old folder to the new one, used by the first three; relative paths in
  the other two. Fix the import before or together with the walkthrough: today the walkthrough works only because its paths are full.
- **Test:** import, save elsewhere and move a project, then load: every wad and texture is found.

### 9. The question for `level.play` does not name the program

- **An agent** changes `gameExecutableFilePath` with `levelSettings.edit`, which Auto allows without a question, and calls
  `level.play` later.
- **What happens:** the question shows the command, but not which program starts or which file is written. After "Allow for this session" the path
  can change again without a question. The program is started through the shell, so a script would start too.
- **Cause:** `TombEditorAgentRules.OffByDefault`, `TombLauncher.TryLaunch`.
- **Fix:** ask before an edit changes the paths of the game; show the program and the level file in the question.
- **Test:** the question holds the full path; an edit of the path asks in Auto.

### 10. A batch cannot move or delete two objects of one room

- **An agent** raises 20 lights in one batch.
- **What happens:** the second command is refused with "the room changed; list again", because the first one changed it. It needs 20
  calls and leaves 20 undo steps.
- **Cause:** the fingerprint covers the positions (`ObjectList.cs:99`) and is checked for each command.
- **Fix:** let `objects.move`, `objects.delete` and `lights.move` take a list of targets that is checked once. Keep the
  fingerprint required.
- **Test:** two moves and two deletes in one room are one undo step.

### 11. WadTool imports with the preset that the user used last

- **An agent** calls `static.import` or `mesh.import` without `preset`.
- **What happens:** the scale (1024, 1 or 1/1024) and the direction of the faces depend on what the user chose in the window last, and the
  answer does not say which preset it was. With the first preset a usual OBJ comes in inside out (known finding 10).
- **Cause:** `WadMeshFiles.cs:148`.
- **Fix:** always the first preset for agents, the name in the answer, and a list of the presets that names "Metasequoia OBJ" as the right one for a
  usual OBJ. Tomb Editor lists its presets already.
- **Test:** another last used preset gives the same result.

### 12. `sectors.set-flag` can clear the flag it should set

- **An agent** marks 2 by 2 sectors as deadly and then the wider 3 by 2.
- **What happens:** all six sectors lose the mark, because the command only toggles. Over a floor portal the room below changes, and the answer
  names the upper one.
- **Cause:** `SectorServices.cs:376-389`.
- **Fix:** an optional `value`, as `rooms.set-flag` has, and the changed rooms in the answer.
- **Test:** set twice with `value: true` keeps the flag.

### 13. Edits that change nothing answer Completed

- **An agent** opens a doorway with `sectors.set-kind` on the border wall of a room.
- **What happens:** Completed, but the wall is still there. `geometry.raise` on a missing split does the same.
- **Cause:** `SectorShapeEdits.cs:139`, `SectorServices.cs:648`.
- **Fix:** refuse a run without effect and name the command that does it (`geometry.add-portal`); otherwise answer how many
  sectors changed.
- **Test:** the border wall is refused and makes no undo step.

### 14. Triggers that the compiler drops count as working

- **An agent** changes the engine of a level that has triggers of the old engine.
- **What happens:** the compiler drops them without a word, and `level.playability` still counts them.
- **Cause:** `SectorTriggers.cs:26`, `PlayabilityAnalysis.AddSpot`.
- **Fix:** a warning per dropped trigger, and the same filter in the analysis.
- **Test:** a level with such a trigger warns.

### 15. `levels.build` builds the saved file and does not say so

- **An agent** fixes a room, builds with TombIDE and starts the game.
- **What happens:** the game shows the old level. After `levels.import` the walkthrough also leaves the *original* open in Tomb Editor, so later edits
  never reach the game.
- **Cause:** the text at `PlayCommands.cs:71`, and the page.
- **Fix:** say "save first" in the text; open the copy in the walkthrough; put the time of the level file in the answer.
- **Test:** the text names `level.save`.

### 16. Pictures are lost in a batch

- **An agent** ends a preview with `view.look`, to see the edit before it keeps it.
- **What happens:** the text comes back without the picture, and nothing says so.
- **Cause:** `CommandMcpToolResultFactory.CreateFromBatch` in IDEKit.
- **Fix:** add the pictures to the answer, or a note when they are too large.
- **Test:** a batch with a picture answers a picture.

### 17. The question for a batch hides the command that needs it

- **An agent** sends 20 harmless edits and one save.
- **What happens:** the question lists the 20 edits and "and 1 more". It also says that the change can be undone in one step, which is not true for a
  saved file.
- **Cause:** `AgentToolController.FormatBatchApproval`.
- **Fix:** the commands that need the question come first and are never cut.
- **Test:** the asking command at place 21 is shown.

### 18. `level.save` replaces a file that something else changed

- **An agent** saves a level that git or a second window changed after it was opened.
- **What happens:** the newer file is gone, without a word (the backup holds the opened version, not that one).
- **Cause:** `LevelFileServices.cs:165` looks only at the path.
- **Fix:** compare the time and size of the file; refuse unless told to replace it. The script editor of TombIDE does this already.
- **Test:** change the file from outside: the save is refused.

### 19. Some answers are far larger than what was asked

- **An agent** asks for the animations of Lara: 186 KB. Removing one sound in SoundTool answers the whole catalog, 88 KB. The description of
  `objects.edit` is 42 KB, mostly the form of its answer.
- **What happens:** nothing breaks, but the memory of the agent fills up.
- **Cause:** no pages in `animations.list` (`WadContentCommandContributor.cs:69`); `SoundToolCommandContributor.cs:271`.
- **Fix:** pages and a name filter; short answers for edits; the form of the answer only on request (IDEKit).
- **Test:** no default answer over 50 KB for the shipped wad and catalog.

### 20. Refusals written for the window do not help an agent

- **An agent** places a portal one sector off and reads "There are no possible room candidates for a portal", or moves a room and reads "Remove portals
  and try again".
- **What happens:** it is not told which room, why, or which command shows it. A wrong fingerprint is reported as "the room changed", so the agent can go round in
  circles.
- **Cause:** `SectorServices.cs:51-54` and `:330`, `ObjectServices.cs:98`.
- **Fix:** name the room and the command (`space.connection`); a text of its own for a wrong fingerprint.
- **Test:** each refusal names a room or a command.

### Small ones

- `project.rename` and `levels.rename` do not notice that Tomb Editor has the level open (read; the lock needs Windows).
- A reload that fails once is not tried again (`FileSystemWatcherManager.cs`, read). A texture reload can drop a footstep edit made at the same moment.
- The relay agrees to protocol versions that the window then refuses (reproduced). `select_instance` has no annotations.
- WadTool finds nothing for "rename" or "delete object"; the library has search aliases that are not used.
- A door with two keys needs its second keyhole by hand, and no text says which turn faces which wall.
- `placeables.list` calls sprites "for information only", although `objects.edit` can set them. `sample.delete` of SoundTool acts on the selection of the
  user and answers Completed when there is none. The description of a light shows its height with the opposite sign.
- About 17 things have different names in different commands (four names for the fingerprint of an object list, three for "unsaved"). A wrong name
  is refused, so it costs a call and no data. Change them only together with other breaking changes.

## The 11 known findings

| # | Result |
|---|---|
| 1 Crash of the watcher | confirmed, with two more results and a freeze: see 3 |
| 2 One set of bits per sector | confirmed, and wider: type, timer and one-shot too: see 5 |
| 3 Collision boxes | confirmed, **cause corrected**: the agent commands, not the static editor: see 4 |
| 4 Moved project | confirmed, and wider: see 8 |
| 5 Commands hard to find | confirmed. `wads.add` and `wad.save` do not name `resources.reload`; `startedUtc` is known only for a game that `game.start` started |
| 6 No view of the running game | confirmed, a gap. Smallest useful step: a picture of the game window, with a question each time. Large |
| 7 Seam warnings | confirmed. There is no size of the gap to sort by; sort by the jump of the light. Until then they push untextured faces and playability to page five: put the errors first and the seams last |
| 8 Stretched ceiling | **not a bug**: it reads right from below, as with the Group tool. Say it in the text, do not turn it in the code |
| 9 Undrawn face stops a batch | confirmed. Mark such faces in `sectors.get` and name all of them in one refusal |
| 10 Models inside out | confirmed, **corrected**: Tomb Editor lists the presets, WadTool does not: see 11 |
| 11 Level stays "unsaved" | confirmed, but held on purpose by a test, because some changes make no undo step. Say it in the text of `edit.undo-own`; do not weaken the refusal of `level.open` |

None was fixed already.

## The nine tasks

Counted from the command reference, not run in the programs. "Asks" are the questions to the user in Auto.

| # | Task | Calls | Asks | Where an agent gets stuck |
|---|---|---|---|---|
| 1 | Empty folder to a level that runs | about 50 | 9 | three programs to turn on; the copy after the import (15) |
| 2 | New model as a solid object | 12 | 5 | the box (4) and the preset (11) |
| 3 | Change a texture and a model on disk | 8 | 3 | the watcher (3) |
| 4 | Door that needs two keys | 21 | 4 | second keyhole by hand; the bits (5); only a person can play it |
| 5 | Light a large cave | 10 to 15 | 1 | nowhere |
| 6 | Build, start, fix, start again | 11 | 6 to 8 | the save before the build (15) |
| 7 | Rename a project, build again | 9 | 5 | the folder is in use; full paths (8) |
| 8 | Come back another day | 8, and 3 per room | 1 | nowhere |
| 9 | Work beside a user | open | open | nowhere |

None of them has a test from start to end; the first has one for its Tomb Editor half. The best first test needs no window and no game: import and
rename a level with relative files, load it, and expect every file to be found.

## Suggested order

1. **Safety of the user's work:** 1, 2, 3, 17, 18.
2. **Broken levels without a word:** 4, 6, 7, 14, 5.
3. **Paths:** 8, with 15.
4. **Question before a program starts:** 9.
5. **Comfort:** 10 to 13, 16, 19, 20 and the small ones.

16, and parts of 17 and 19, are changes of the IDEKit library.

## Not checked

- **Windows:** the freeze of 3, the folder lock, the real windows, the approval boxes, the pipe between the programs.
- **The game:** what happens with the boxes (4), the triggers (5, 6) and the missing objects (7) was followed to the level file and then read in the source
  of the engine.
- **Real wads:** none were at hand, so nobody counted which box orders exist in them.
- **Only partly:** the 310 descriptions against the code; the sizes of the answers of TombIDE; other agent clients.
- **Decisions of the owner:** whether an agent may see a picture of the running game (known 6), and whether `level.save` may be refused in
  every batch (1). That costs an agent one more call.
