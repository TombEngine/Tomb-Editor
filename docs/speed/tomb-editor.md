# Tomb Editor (without drawing and level files): speed and memory

Read in the code on 2026-12-23, nothing was built or measured. **Every time and size is an estimate and can be off by two or three times. Measure before
you start and before you tell anybody a number** (see [the plan](../speed-and-memory.md)). The code has moved since, so look up a place by its name when the line is wrong.

"Large level" = about 1000 rooms, 200 sectors per room (200,000 sectors), some thousand objects.
Sorted by the time that a user would really save.

## The common cause

`Room.Portals`, `Room.Triggers` and `Room.GhostBlocks` (`TombLib/TombLib.Data/LevelData/Room.cs` l.429-470) have no store of their own: each call makes a new
HashSet and walks every sector of the room. One question to the whole level ("which triggers point at this object?") costs an estimated 1-5 ms in a large
level. That is fine once. Findings 2, 3, 5, 8 and 14 ask it once per object, per room or per event.
There are two cures: ask once for all objects (small, safe, proposed below), or keep a list per room (larger; every writer of the sector lists must
update it, and the order of the entries must stay the order of the sectors). I recommend the first.

## Speed, best first

### 1. Paste or drag-copy rooms in the 2D map
- Where: `TombEditor/RoomClipboardData.cs` l.129-137 (`CreateLevel`) and l.139-160 (`MergeInto`); `TombLib/TombLib.Data/LevelData/IO/Prj2Loader.cs` l.777-794.
- Why slow: the copy holds all level settings, and the paste loads them with `IgnoreWads` only. So **every paste reads and decodes every texture file and every
  sound catalog of the level again, and every imported geometry model one after the other**. They are then compared with the loaded ones and thrown away
  (`Room.CopyDependentLevelSettings`, Room.cs l.1697). In TombEngine levels each pasted object then collects all names of the level again (l.157).
- Now: 1-5 s with 20 textures of 4096x4096 or many models; about 0.2 s more for 500 pasted objects in a TombEngine level. After: under 0.1 s.
- Change: load the copy without files. Match textures and models by path and flags, and read a file only when the level does not have it yet.
  Count the names once and keep the count up to date. The unused `Settings.Clone()` in l.150 goes away. Size: medium.
- Risk: the match also compares the footstep and bump grids, which a load resizes to the picture; a copy without a picture must compare the same way.
  A file that changed on disk behaves differently only when the level does not hold it. The new names must stay the same: today the old name of the object
  leaves the set before the new one is chosen, so names need a counter, not a plain set.
- Held by: `ClipboardDataTests`, `RoomStructureUndoTests`. A test with textures, footsteps and models that really load is missing and must come first.
- Confidence: high. Benchmark: 10 rooms, 0/5/20 textures of 4096x4096, `CreateLevel` + `MergeInto`; compare the saved level byte for byte.

### 2. Delete many objects, and undo or redo of groups that were pasted, brushed or deleted
- Where: `TombEditor/EditorActions.cs` l.891-940 and l.955-998; `TombEditor/Undo.cs` l.150-198 (`AddRemoveObjectUndoInstance`);
  `TombEditor/Undo/ObjectsDeletionUndoInstance.cs` (`Restore`).
- Why slow: for each moveable, static, camera, sink or sound source the whole level is searched for triggers. For **each light the room is lit again in full** when the lighting is shown.
  The undo of a paste or of an object brush stroke does the same per object, and its redo step searches again (to record the triggers). Undo of a delete
  lights a room once per restored light.
- Now: 1000 statics in a large level 1-5 s for the delete; undo of a brush stroke with 500 objects about three searches per object, 1.5-7 s; 50 lights in one
  large room = 50 full light runs (only when the lighting is shown). After: 20-50 ms and one light run per room.
- Change: the good version exists. `ObjectDeletionRecord.Delete` removes all, searches once and lights each room once, but only the redo uses it.
  Use it for the first delete too, and record pasted and brushed objects as one step instance instead of one per object. Size: medium.
- Risk: order and number of the events (Remove, sector change) and what is selected afterwards; today a trigger list is told once per object.
- Held by: `ObjectDeleteUndoTests`, `DeletionNoticeTests`, `RedoOfRemovedObjectsTests`, `EraserBrushUndoTests`, `UndoRoundTripTests`, the goldens in `Characterization`.
- Confidence: high. Benchmark: delete, undo, redo of 100/1000 statics and 50 lights in 1000 rooms; compare level bytes and the event log.

### 3. Delete or merge rooms
- Where: `EditorActions.cs` l.1483-1555 (`DeleteRooms`); `Room.cs` l.366-391 (`Room.Delete`); `Level.cs` l.175, 326. The merge deletes its rooms the same way.
- Why slow: one search of the whole level **per object in the deleted rooms** and one per room, lists that are copied again for each object, and the neighbour rooms
  are rebuilt one after the other.
- Now: 50 rooms with 40 objects each in a large level = 2000 searches = 2-10 s. After: 50-100 ms.
- Change: collect all objects and rooms first and search once with `Level.FindTriggersPointingAt`, which exists. Rebuild the neighbours in parallel. Size: medium.
- Risk: today a room can be named twice in the events; the order of removed triggers matters for undo.
- Held by: `RoomStructureUndoTests`, `RoomStructureStepUndoTests`, `DeletionNoticeTests`, `Characterization` goldens.
- Confidence: high. Benchmark: delete 1/10/50 rooms with 40 objects of 1000; compare level bytes and event log.

### 4. TRNG plugin triggers: trigger window, check of triggers, script text, and the level build
- Where: `TombLib/TombLib.Data/NG/NgParameterInfo.cs` l.40, 129, 189, 240, 284, 484, 566; `LevelSettings.cs` l.545, 582.
- Why slow: nothing is kept. Each question about a trigger of a plugin lists the plugin folder with all sub folders, and reads the whole `.trg` file again. When only the
  number of the plugin is known, it reads the script file too. A check of one trigger does this about three times; the window runs its update
  about six times when it opens.
- Now: a few ms per question; the window 50-200 ms to open; a build with 500 plugin triggers 2-6 s. After: a few ms, all together.
- Change: keep the parsed file by path, size and write time; list the folder once per window or per build. Size: small to medium.
- Risk: a plugin file that changes while the program runs (the write time handles it); the parsed object must not be changed by a caller.
- Held by: `EngineTriggerGoldenTests`, `EngineTriggerWindowTests`, `TriggerWindowFieldsTests`. No test with a real plugin was found; one is needed.
- Confidence: high for the reading, medium for the times. Only levels with plugins win. Benchmark: `TriggerIsValid` and `EncodeNGRealTimer` for 500 triggers.

### 5. Build of a level with more rooms than the vertical room limit
- Where: `Level.cs` l.479-505 (`GetRearrangedRooms`), called by `LevelCompilerClassicTR.cs` l.97, the pathfinding preview and `NgParameterInfo.cs` l.404.
- Why slow: `Rooms.OrderBy(r => !VerticallyConnectedRooms.Contains(r))` makes the **whole list of vertically connected rooms again for each of the 1024 entries**.
- Now: 1-5 s per call in a large level, only when the option is on and rooms lie beyond the limit. After: 1-5 ms.
- Change: make the list once and put it in a HashSet. Two lines. Size: small. The sort is stable, so the order is the same.
- Risk: practically none. Held by: `EngineRulesGoldenTests.Rooms` / `.Triggers` in TombLib.Data.Tests (the first one checks the limit and the warning through this method).
- Confidence: high. **Best gain for the least work.** Benchmark: 300 and 1024 rooms, compare the arrays.

### 6. Drag a large group of objects while the object list is open
- Where: `TombEditor/Features/DockableViews/ObjectList/ObjectListViewModel.cs` l.115-215.
- Why slow: `Editor.ObjectChange` (`TombEditor/Editor.cs` l.368-378) sends one message **per member** of a group, for every mouse move. For each message the list is searched, the text of
  the row is made again, and `SyncSelection` makes a dictionary of **all rows of the room** and sets the selection of the list. So one mouse move costs members x rows. The code in the list
  that handles a group as one never runs, because the group is split before. `LightingViewModel.RefreshLightState` also runs for each message, of any kind of object.
- Now: 200 members in a room with 1000 objects: 20-60 ms per mouse move, so the drag stutters; the same for paste and undo. After: about 1 ms.
- Change: a dictionary from object to row that lives with the list; update the selection only when a row came or went. Size: small to medium.
- Risk: the selection must still be right when an object is selected before its row exists (a comment in the code says so).
- Held by: `ObjectListViewModelTests`, `ObjectListViewTests`. Confidence: high for the pattern, medium for the times.
- Benchmark: view model with 1000 rows, 200 change events.

### 7. Remove one level texture (also undo or a settings change that removes one)
- Where: `Level.cs` l.508-529 (`RemoveTextures`), called from `ApplyNewLevelSettings` l.633.
- Why slow: **every room of the level is rebuilt and lit in high quality**, also rooms that never used the texture, and also when no lighting is shown.
- Now: a full light run of the level: 1 s to many seconds, by size and lights. After: only the rooms that used the texture; for an unused texture almost nothing.
- Change: note if a face of the room changed, and rebuild only then. Size: small.
- Risk: today all rooms come out freshly lit. A room that waits for new light (`PendingRelight`) must stay marked, and the lighting service must handle it later.
- Held by: `LevelSettingsUndoTests`, `ResourceUndoTests`, `ClearAllTexturesUndoTests`; new test: light of all rooms before and after.
- Confidence: high. Benchmark: remove an unused and a used texture in 1000 rooms.

### 8. Undo of steps over several rooms, and undo of moved rooms
- Where: `Undo.cs` l.494-540 (`GeometryUndoInstance`) and l.133-137 (`MoveRoomsUndoInstance`); `EditorActions.cs` l.3720-3757 (`MoveRooms`).
- Why slow: (a) each room of a step rebuilds itself **and all its neighbours**, so 100 connected rooms with 5 neighbours give 600 rebuilds instead of 100.
  (b) the check before undoing a move walks all connected rooms of the level once **per moved room**; the same walk for all together is enough.
- Now: (a) 100 rooms 1-3 s, more with lighting on; "clear all textures" is the worst case. (b) 300 connected rooms = 90,000 room walks = 0.5-2 s, for undo and
  again for redo. After: (a) a fifth to a tenth, (b) 1-5 ms.
- Change: (a) put back all sectors of the step first, collect the rooms, rebuild each once in parallel. (b) call `GetConnectedRooms(Rooms)` once. Size: (a) medium, (b) small.
- Risk: (a) fewer `RoomGeometryChange` events, or the same events sent after the rebuild; portals must be in place before the first rebuild. (b) none.
- Held by: `ClearAllTexturesUndoTests`, `LegacyUndoBridgeBatchTests`, `UndoGroupNestedLoopTests`, `UndoRoundTripTests`.
- Confidence: high. Benchmark: undo of one step over 1/20/200 connected rooms; compare geometry and event log.

### 9. Group texture tool on walls with one height, and the agent command that stretches textures
- Where: `TombEditor/Texturing/FaceTexturing.cs` l.770-805 and l.631-650.
- Why slow: the highest and lowest point of the selection is worked out again **for each sector of the selection**: 30x30 sectors = 810,000 looks at a wall, each with a
  new Dictionary and arrays.
- Now: 1-2 s for one click in a 32x32 room, up to four times that for the agent command over all directions. After: 5-10 ms.
- Change: work it out once before the loop. The heights do not change while texturing. Size: small (three lines).
- Risk: none seen; the selection in the picture tool "Grid paint" is 2x2 to 4x4 and wins little.
- Held by: `EngineAnswersTests.Textures`; new test: all faces of a stepped room before and after.
- Confidence: high. Benchmark: `TexturizeGroup` for 4x4, 16x16, 30x30, each direction.

### 10. Search window: every key builds the whole list again
- Where: `TombEditor/Features/Dialogs/Search/SearchWindowViewModel.cs` l.201-230; `TombLib/TombLib.Data/Utils/Levenshtein.cs` l.7.
- Why slow: per key, for every room, object, item type and trigger: make the text, make it lower case, fill a new two-dimensional table, then clear the list and add
  the rows one by one, each with an event for the table on the screen.
- Now: 10,000 rows 50-200 ms per key, felt as stutter. After: 5-15 ms.
- Change: keep the lower case text per row while the window is open; two reused rows instead of the table; swap the list at once. Size: medium.
- Risk: an object that was renamed (its change event drops the text; a renamed room or a changed target must drop it too); equal rates must keep today's order; the selected row.
- Held by: `SearchWindowTests`; new test: same distance and end index for thousands of random pairs.
- Confidence: medium. Benchmark: type six letters over 1000/10,000/30,000 rows.

### 11. Rotate or mirror rooms
- Where: `EditorActions.cs` l.3202-3240; `Level.cs` l.386-466.
- Why slow: rooms are rebuilt one after the other, and all sectors are copied twice (the code says itself "This is a waste of computing power").
- Now: 100 rooms 0.5-2 s, more with lighting. After: a quarter to an eighth, by the number of cores.
- Change: rebuild in parallel as the other room commands do; make the new room empty in the right size. Size: small for the first, medium for the second.
- Risk: a rebuild reads neighbour rooms; all sectors and portals must be finished first (they are). Events stay in order after the loop.
- Held by: `TransformedRoomsFloorDataTests`, `RoomStructureUndoTests`. Confidence: medium. Benchmark: rotate 1/20/200 rooms.

### 12. Find textures in the whole level
- Where: `EditorActions.cs` l.1144-1230.
- Why slow: for every sector it asks the runtime for the list of all faces (about 90), looks each up in a sorted list, and after each face counts a
  `ConcurrentBag`, which **takes the locks of all threads**, so the cores wait for each other.
- Now: 200,000 sectors x 90 faces = 18 million steps: 1-3 s. After: 50-150 ms.
- Change: one static list of faces; go through the drawn faces of the room instead of asking for each; an own counter. Size: small.
- Risk: the order of the hits already depends on the threads today. Which hits are shown when there are too many also does.
- Held by: nothing found; new test that compares the hits as a set for each search type. Confidence: high. Benchmark: 1000 rooms, each type.

### 13. Select all objects in an area
- Where: `EditorActions.cs` l.1367-1440. Each object copies the group so far and sets the selection again: all panels hear it once per object.
- Now: 500 objects = 125,000 copies and 500 selection messages, 0.3-1 s. After: a few ms.
- Change: make the group once and select it once. Size: small. Risk: **one event instead of 500** (see "Needs another output"); objects that are already selected are
  taken out again today, which must stay.
- Held by: `EngineAnswersTests.Objects`. Confidence: medium. Benchmark: 50/500 objects with and without the object list.

### 14. Statistics bar after each stroke
- Where: `TombEditor/Features/StatisticsBar/StatisticsBarViewModel.cs` l.127-152. The numbers come from a background thread, but the bar then walks all sectors of the level on the
  UI thread to count the vertically connected rooms, and makes all its texts again.
- Now: 2-8 ms per change in a large level, during each texture or geometry stroke. After: under 0.3 ms.
- Change: count it with the other statistics in the background. Size: small. Risk: the warning must belong to the same state as the numbers.
- Held by: tests in `Features/StatisticsBar`. Confidence: high. Benchmark: `Rebuild` with 100/1000 rooms.

## Memory, sorted by what a user would feel

### M1. Room paste: a peak as large as all textures of the level
- Finding 1 seen from memory. 20 textures of 4096x4096 are 64 MB each when decoded: **about 1.3 GB more for each paste**, all in arrays on the large object heap that go only
  with a full collection. Two pastes shortly after each other can hold both. Cure: as in finding 1.
- Measure: allocated bytes and the highest total during a paste; total after a full collection.

### M2. Old wads and textures stay alive in undo steps
- Where: `TombEditor/Undo/LevelSettingsSnapshot.cs` l.89-165; `ReferencedWad.Clone` ("Don't copy the data pointer"), `LevelTexture.Clone`; `WadAndCatalogFiles.ReloadWads` l.25;
  `LevelTextureFiles.ReloadAll` l.197; `TombEditor/FileWatching/LevelSettingsWatcher.cs` l.97, 126.
- Why: a step about level settings holds two copies of the settings. The copies share the wads and pictures **of that moment**. A reload, also the automatic one when a file
  changes on disk, makes new ones. From then on the old ones live only for the undo step.
- Cost: one more generation of wads (often 100-500 MB) and changed pictures (64 MB each) for each reload that lies between two such steps, up to 20 steps by default (the setting allows 1000).
  Someone who paints a texture in another program while editing settings feels this most. Undo also puts the **old picture** back until the next reload.
- Cure: the snapshot keeps id, path and options; the content comes from the live object when the level still has it. Only removed ones keep their content. Size: medium.
- Risk: behaviour of undo after a reload changes, see below. Held by: `LevelSettingsUndoTests`, `ResourceUndoTests`.
- Measure: settings step, reload, settings step, reload ...; `WeakReference` on the first wad, total after a full collection.

### M3. A geometry or texture step copies whole rooms for one changed face
- Where: `Undo.cs` l.499-508; `Panel3DMouseMove.cs` l.60-67 (a drag also copies the neighbour rooms of the area); `Sector.Clone`, `TombLib/TombLib.Data/LevelData/Sector.cs` l.61.
- Cost: about 0.5-0.9 KB per sector (object, two lists, a dictionary that grows step by step). One click in a 32x32 room holds 0.5-0.9 MB, 20 steps 10-20 MB, but at depth 1000
  up to 0.9 GB. "Clear all textures" in a large level: 100-200 MB in one step. The array is also one row and one column too large.
- Cure: keep only sectors that differ when the step is finished, or only the area of the command; give the dictionary its size at once. Size: medium for the first, small for the second (saves
  copying and a part of the garbage only).
- Risk: a step must also put back what the command changed outside its area (neighbour floors, portals). Held by: `SectorPasteUndoTests`, `UndoStepChangesTests`, `UndoRoundTripTests`.
- Measure: total after a full collection for 1000 one-face steps.

### M4. Garbage that comes with each mouse move, key or stroke
- Whole-level HashSets in the statistics bar (finding 14: one set per room, about 100 KB and more per stroke), dictionary of all rows per event in the object list (finding 6: 1000 rows about
  30-50 KB, times 200 members = 6-10 MB per mouse move), a table per row in the search window (finding 10: 10,000 rows x about 1 KB = 10 MB per key), a Dictionary and arrays per wall
  in the group tool (finding 9: about 200 MB for one click). All go away with the speed fixes; no pool is needed.
- Measure: allocated bytes per call before and after.

### M5. Saving holds the level file three times
- Where: `TombLib/TombLib.Data/LevelData/IO/Prj2Writer.cs` l.30-46, used by save and by the automatic save every few minutes. Belongs to the area "level files", named here only once.
- Why: the file is made in a `MemoryStream` that grows by doubling, then `ToArray` copies it only to write it. Cost: 2-3 times the file size on the large object heap:
  a 50 MB level gives 150 MB for each automatic save.
- Cure: `stream.CopyTo(file)` or `WriteTo` in place of `ToArray` (one line). Same bytes. The memory stream itself should stay: it keeps a half made file off the disk.
- Measure: allocated bytes of one save; compare the files.

### M6. Smaller
- Room structure steps (`RoomStructureSnapshot`) record a changed room in full: about 1.3 KB per sector (the number is in `RoomStructureMemoryTests`). 1000 rooms rotated at once: about 260 MB, and
  redo needs the same again. Seldom done. Cure: store sectors typed instead of boxed fields; large change, little win. I would leave it.

### No leak found
Checked and in order: every `EditorEventRaised +=` in the view models has its `-=`; all dialogs dispose their view model when closed; messenger recipients unregister in
`Dispose`; the undo history is cleared when the level is closed; settings copies share wads and textures, no double data. Not proved: if caches of the renderer keep old rooms (area "view"). In the measurement I would open and close 5 levels and ask a `WeakReference<Level>` for each.

## Smaller ones

| What | Where | Now -> after (estimate) | Size |
|---|---|---|---|
| Paste a group in TombEngine levels: names of the whole level read per object, though a batch version exists (l.1251); it must give the same numbers | `EditorActions.cs` l.1336; `ObjectClipboardData.cs` l.126 | 500 objects: 0.2-0.5 s -> 5 ms | small |
| Undo of changed properties of many lights: one light run per light; the batch of l.55 is not used on this way | `Undo.cs` | 50 lights in one room, lighting shown: 50 runs -> 1 | small |
| Trigger window: list of all moveables made again for each changed field | `TriggerParameterView.UpdateVisibleControls` | 30-80 ms -> 10 ms on opening | medium |
| Lists in Item browser, Rooms, Content browser: clear, then add one by one | view models of the panels | 5000 rows: 20-50 ms -> 5-10 ms | small |
| Content browser search: distance and lower case text per item and key; a disk question per geometry | `ContentBrowser` filter | 20-60 ms per key -> 5 ms | small |
| Start of the program: catalogs (one XML of 671 KB, about 100 small ones) are read one after the other on the UI thread | `TombEditor/Program.cs` l.146, 306-322 | 100-300 ms -> 50-100 ms | medium |
| Agent command "replace texture": counts each room, then rebuilds one after the other | `Commands/Texturing` | 2x-6x by cores | small |

## Needs another output (the maintainers decide)

- **Fewer events**: findings 2, 8 and 13 can send one event instead of one per object. The level stays the same, but the event logs of some goldens change. Without this, 2 and 8 still give most of
  the gain; 13 does not.
- **Undo after a reload (M2)**: today undo of a settings step shows the old picture or wad from before the reload. After the cure it shows the file as it was read last. I think this is what a user expects,
  but it is a change.

## Looked at and fine

Counting of statistics (background, joined), state of commands and buttons, selection service, lighting service, smart build, notice before a delete, item and texture panels, status bar, main window
events, flyby timeline (cheap filter), queries of the agent (one pass per call), event set snapshots, placing with the object brush, moving rooms in the 2D map (no rebuild when all connected
rooms move together), session and level change.

## Not looked at

Sector clipboard, sound lists in the level settings window, replace-object window in detail, node editor and event set view models in detail, flyby sequence cache, texture remap window, allocation of script ids
(`ScriptIdTable`). Drawing, level files and the compiler belong to the other areas; findings 4, 5 and M5 touch them.

## Order that I propose

1. Few lines, little risk, large gain: 5, 9, 7, 8b, 12, M5. 2. Then 1 with M1 (needs tests first). 3. Then 2, 3 and 8a together, because they share the batch delete and the event order.
4. Then 6, 4, 14, 10, 11, M2, M3.
