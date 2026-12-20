# AG-16: level data commands for Tomb Editor

Branch `agents/AG-16`, cut from `a0cdf22c`. Built and compiled on Linux only. The TombLib tests of the new pure
helpers ran on Linux (11 passed); the TombEditor tests need Windows and were not run.

## What was built

Six new command groups, each in its own folder under `TombEditor/Commands/`, in the order of the item. Every command
is addressed by id, takes rooms by slot and objects by the `ObjectTarget` of AG-11 (room, index and fingerprint, or
script id, or Lua name), opens no dialog, sends no message, leaves the selection of the user alone (one named fix-up,
below), is one undo step when it changes something (none when the values are already there), and answers what
changed with the entry shapes of AG-11 (`TriggerEntry`, `VolumeEntry`, `EventSetInfo`, `ObjectSummary`). Lists are
paged (`offset`, `limit` 50 by default, at most 200, with `total` and `remaining`) through a small shared helper,
`TombEditor/Commands/AnswerPage.cs`. Every argument and answer field has a `Description`.

| Id | Kind | Allow-list | What it does |
|---|---|---|---|
| `triggers.options` | Query | recommended | Trigger types of the game version, target types of a type, and for a target type what each parameter (target, timer, extra, TRNG plugin) takes; with `choices` a filtered page of the named numbers of one parameter. |
| `triggers.add` | Action | recommended | Adds a trigger to an area of a room. Parameters are a number, a text (event set name), an object address or a room slot, checked with the ranges of the trigger window (`NgParameterInfo`). Walls in the area are noted. |
| `triggers.edit` | Action | recommended | Changes the area, type, target type, parameters, one shot and code bits of a trigger. A moved area leaves the old sectors and joins the new ones. |
| `volumes.add` | Action | recommended | Tomb Engine only. Box (size 32 to 65535 per axis, rotation) or sphere (diameter 128 to 16384) at the middle of a sector, at a height above the floor (default: on the floor), with an event set and switches. |
| `volumes.edit` | Action | recommended | Tomb Engine only. Size, rotation, diameter, event set (or `clearEventSet`), enabled, detect in adjacent rooms. |
| `eventSets.add` | Action | recommended | Tomb Engine only. Volume or global set: unique name, folder, activators, events that call level script functions. |
| `eventSets.edit` | Action | recommended | Tomb Engine only. Name, folder, activators, events. A rename updates node chains (`EditorActions.ReplaceEventSetNames`) and lists the triggers that keep the old name. Replacing a node editor event needs `replaceNodes`. |
| `eventSets.remove` | Action | recommended | Tomb Engine only. Removes a set; volumes that ran it run none. Answers the triggers that still name it. |
| `flipMaps.list` | Query | recommended | Flip groups used by rooms or triggers: room pairs and the flipMap, flipOn and flipOff triggers of each group, the highest group of the game version and the free room slots. |
| `flipMaps.add-room` | Action | recommended | Gives a room a flip room in a group (`EditorActions.AlternateRoomEnable`). |
| `flipMaps.remove-room` | Action | recommended | Deletes the flip room of a pair (`EditorActions.AlternateRoomDisable`), with the count of triggers in other rooms it deleted. **Selection fix-up**: when the user has the flip room open, the editor opens its base room. |
| `flipMaps.set-group` | Action | recommended | Moves a pair to another group (`PushAlternateGroupChanged`, as the room options panel). |
| `cameras.edit` | Action | recommended | Mode, move timer (0 to 31), glide out; refused where the game version lacks them. |
| `flybys.list` | Query | recommended | Flyby sequences with their cameras in number order, duplicate and missing numbers, the triggers that start each sequence, whether the game version plays flybys and the meaning of the 16 flags. |
| `flybys.add` | Action | recommended | Adds a flyby camera last in a sequence, or at a number (the later cameras move up by one in the same undo step). Takes the view of the camera before it, as the editor does. |
| `flybys.edit` | Action | recommended | Sequence, number, timer, speed, field of view, rotation, flags (all, or bits to set and clear), depth of field (Tomb Engine only). |
| `sinks.edit` | Action | recommended | Strength 1 to 32 as the sink window shows it; stored minus one. The undo step is the editor's property step (`PushObjectPropertyChanged`), which already holds the strength. |
| `importedGeometry.list` | Query | recommended | Models with path, import scale, load state and error, triangles, number of placed objects; names of the import presets. Filtered by a text in the name or path (ignoring case) and paged; the fingerprint covers every model, so it is the same for each page and filter. |
| `importedGeometry.load` | Action | recommended | Loads a model file with a preset, scale and name, without a dialog (`EditorActions.AddImportedGeometryToLevel`, one resource-change step). Refuses a file already loaded or unreadable. |
| `importedGeometry.remove` | Action | recommended | Removes a model by index, checked with the fingerprint of `importedGeometry.list`, by applying a replacement of the settings (`Editor.UpdateLevelSettingsWithUndo`, as the settings window). The objects that placed it stay without a model (`Level.ApplyNewLevelSettings`) and get it back on undo. Answers the removed model, the number of objects that lost it and the first page of the list. |
| `importedGeometry.add` | Action | recommended | Places a model at the middle of a sector with height, scale and turn. |
| `importedGeometry.edit` | Action | recommended | Model, scale, tint, lighting model, sharp edges, hidden, alpha test. |
| `levelSettings.get` | Query | recommended | Game version, paths (stored and resolved), options with those the version does not use, wads and sound catalogs (at most 200 each), counts of selected sounds, textures and models. |
| `levelSettings.edit` | Action | recommended | Game version (the compiled file extension follows it, as in the settings window), paths, options and selected sounds, applied with `Editor.UpdateLevelSettingsWithUndo`. An option that the game version does not use (after a version change in the same call) is refused, as the settings window disables it. |
| `wads.add` | Action | **off by default** | Loads wad files without dialogs or messages, first in the list as the Add wad command puts them, with their companion catalogs (all sounds selected), and switches the game version when every wad has one other version. |
| `wads.remove` | Action | **off by default** | Removes a wad by index, checked with the fingerprint of `levelSettings.get`. Answers the number of missing objects. |
| `soundCatalogs.add` | Action | **off by default** | Loads a sound catalog, last in the list; `selectAllSounds` optional. |
| `soundCatalogs.remove` | Action | **off by default** | Removes a catalog by index, checked with the fingerprint. |

Level textures were already covered by AG-14 (`textures.load`, `textures.remove`); they were left as they are.

### Supporting code

- TombLib, pure and tested on Linux:
  - `LevelData/Triggers/TriggerSlot.cs`, `TriggerSlots.cs` (`TombLib.LevelData.Triggers`): what each trigger
    parameter takes, built from `NgParameterInfo` so the commands accept what the trigger window accepts.
  - `LevelData/Cameras/CameraEngineSupport.cs`: camera modes, move timer, glide out, flyby availability, depth of
    field and the flyby flag meanings per game version.
  - `LevelData/Analysis/Flybys/FlybySequences.cs`: sequences in play order with duplicate and missing numbers.
  - `LevelData/FlipMaps/FlipGroupLimits.cs`: the highest flip group per game version.
  - `LevelData/LevelOptions/LevelOptionSupport.cs`: which level settings options a game version uses.
- TombEditor:
  - `Undo/ObjectStateUndoInstance.cs` and `Undo/ObjectStateCaptures.cs`: one undo instance for the values of a trigger
    (area included), camera, flyby camera, volume and imported geometry, which the existing undo instances do not
    cover (the editor's own trigger and camera windows push no undo). A sink uses the existing property step.
  - Shared by the command groups, each a pure extraction with the same messages: `Commands/CommandResources.cs`
    (the full path of a file an agent names, and the refusal while a resource change is pending; used by the
    Texturing, ImportedGeometries and LevelSetup groups), `Commands/RoomSectors.cs` (the check that a sector lies in
    the room; used by the new groups and by the identical checks of `ObjectServices`, `ObjectsCommandContributor`
    and `LightServices`), and `Commands/EnumNames.cs` (an enum value in camel case for messages, with the naming
    policy of the command JSON, so a message spells a value as the arguments do; used by the Triggers, Volumes and
    Cameras groups).
  - `Commands/LevelInfo/VolumeActivatorFlags.cs`: the activator mapping moved out of `LevelInfoServices` so the event
    set commands share it; `LevelInfoServices` behavior is unchanged.
- Shared lists touched with only the needed lines: `TombEditorServiceCollectionExtensions` (registration),
  `TombEditorAgentRules` (ids, `OffByDefault`, the remarks on the queries and on what the actions change, the fix-up
  sentence), the English `TombEditor.json` (six new blocks), the golden `AgentCommands.txt` (28 new blocks), and
  `TombEditorAgentRulesTests` (queries, the fix-up, the runs).

## Numbers and where they come from

- Trigger target masked to 10 bits and timer to 8 bits (the extra parameter takes the timer limit): `TombLib/LevelData/Compilers/FloorData.cs`,
  `GetTriggerParameter` calls (`0x3ff`, `0xff`); `TriggerSlots.TargetLimit` and `TimerLimit`.
- Camera move timer 0 to 31: written as `camera.MoveTimer << 9` in the camera trigger (`FloorData.cs`), 5 bits.
  Not used in TR3, TR4 and TR5, glide out TRNG only, locked from TR4 (`SupportsLockedCameras`), sniper TR5 only:
  the rules of the camera window (`CameraWindowViewModel`).
- Flyby sequence and number 0 to 255, speed times 655 as 16 bits (`FlybyCameraInstance.MaxFlybySpeed`):
  `LevelCompilerClassicTR.BuildCamerasAndSinks`. Field of view 0 to 179.99: `FlybyConstants.MaxFlybyFieldOfViewDegrees`
  (the flyby window). Timer is a 16-bit signed value (the flyby window's range).
- Sink strength stored 0 to 31, shown 1 to 32: `SinkWindowViewModel`.
- Flip groups 0 to 254 in Tomb Engine, 0 to 14 otherwise: `RoomOptionsViewModel.RepopulateFlipMaps`; 0 to 9 with
  TRX flip groups: `Compilers/Trx.cs`, `GetRoomAlternateGroup`.
- Box volume size 32 to 65535 per axis: `BoxVolumeInstance.Size` clamp. Sphere diameter 128 to 16384:
  `SphereVolumeInstance` (`Scale` 1 to 128, `Size = Scale * 128`).
- Texture padding 0 to 128 and sample rates 11025, 22050, 44100, 48000: `LevelSettingsWindow.xaml` and
  `LevelSettingsWindowViewModel.SampleRates`. Option support per version: the `IsEnabled` and `Visibility` bindings of
  the same window (listed in `LevelOptionSupport`).

## Not verified (Linux only)

- None of the TombEditor tests pass on Linux: they need WPF. `LevelDataCommandTests`, `TexturingCommandTests`,
  `ObjectsCommandTests` and `LightsCommandTests` were started with `Tools/CloudSession/run-tests-linux.sh` and all
  stop at loading `WindowsBase`, as at the base commit. The new and changed test files compile.
- The golden blocks were generated on Linux with a scratch tool that calls `CommandDescriptor.Create` with the same
  argument and answer types; the tool reproduced the existing `lights.add` block exactly. Regenerate on Windows with
  `TE_UPDATE_GOLDENS=1` if `TheListOfTheCommandsOfAnAgentIsPinned` disagrees.
- Whether `flipMaps.add-room` and `flipMaps.remove-room` leave the tool action of the user alone (the selection tests
  start a placement action first): they go through `EditorActions.AlternateRoomEnable` / `AlternateRoomDisable`,
  which raise `RoomListChange`.
- Whether loading the textured quad (`importedGeometry.load`) and an empty wad (`wads.add`) work in the test fixture
  on Windows: the quad is the one `ImportedGeometryTests` loads on Linux; the empty wad is written by `Wad2Writer`.
- The undo of `flipMaps.remove-room` and `flipMaps.add-room` restoring the level dump exactly (they use the editor's
  `RoomStructureUndoInstance`).

## To check by hand on Windows

Tests to run:

- `Tests/TombEditor.Tests/Composition/LevelDataCommandTests.cs` (all).
- `Tests/TombEditor.Tests/Composition/TombEditorAgentRulesTests.cs` (golden, strict runs of every listed id, the
  selection tests with the new fix-up `flipMaps.remove-room`).
- `Tests/TombLib.Tests` filters `TriggerSlotsTests`, `CameraEngineSupportTests`, `FlipGroupLimitsTests`,
  `LevelOptionSupportTests`, `FlybySequencesTests` (passed on Linux).

UI to open after running the commands through an agent:

- The trigger window on a trigger made by `triggers.add` (it should open without a warning), and the sector
  highlight of a trigger moved by `triggers.edit`.
- The event set editor after `eventSets.add`, `eventSets.edit` (rename, events) and `eventSets.remove`, then undo.
- The room options panel's flip map combo after `flipMaps.add-room` / `set-group`, and the room list after
  `flipMaps.remove-room` with the flip room open.
- The flyby timeline after `flybys.add` with a number, and the flyby window after `flybys.edit`.
- The camera and sink windows after `cameras.edit` and `sinks.edit`.
- The imported geometry browser after `importedGeometry.load` and `importedGeometry.remove` (the placed crate shows
  as missing, then comes back on undo); the level settings window after `levelSettings.edit`,
  `wads.add` and `soundCatalogs.add`, then undo each.

## Left out, with the reason

- Adding plain cameras and sinks: `objects.add` (kind camera, sink) already does it; `cameras.edit` and `sinks.edit`
  set their values afterwards.
- Changing an imported geometry model's import settings in place (re-import), and the per-model texture list: the
  editor does it through the import window with a reload; not asked by the item.
- Wad sound paths (`WadSoundPaths`), the TR5 extra sprites as a separate resource, and the palette: rarely changed;
  the paths of `levelSettings.edit` cover the font, sky and TR5 extra sprite textures.
- `GameEnableExtraBlendingModes` has three states (unset, on, off); `levelSettings.edit` sets on or off, and the
  answer shows null for unset.
- A `wads.reload` command: the editor's reload has no undo (it reads the files again), so it would not fit the
  allow-list rules.

## Review fixes

- Added `importedGeometry.remove` (with a golden block, a strict run, an undo case, a stale-fingerprint refusal and a
  test of the objects that lose their model).
- Extracted the duplicated helpers (`CommandResources`, `RoomSectors`, `EnumNames`) and used them in the existing
  groups that had the same code. The imported geometry load now says "A path is empty." like the other groups.
- `triggers.add` no longer describes a text parameter as a Lua function: it is the name of an event set.
- The remarks of `TombEditorAgentRules` name the new queries and what the new actions change.
- `levelSettings.edit` refuses an option the game version does not use instead of storing it with a note, following
  the "Engine support stated" rule and the settings window, which disables such options.
- `sinks.edit` uses the editor's property step; `ObjectStateCaptures.Sink` is gone.
- `importedGeometry.list` takes a filter.

## Library candidates (IDEKit)

None.
