# AG-GAPS: agent command gaps

Branch `agents/AG-GAPS`, cut from `7e48c1633`.

## Built

| Id | What it does | Shares code with |
| --- | --- | --- |
| `rooms.edit` | Room type (normal, water, quicksand, rain, snow) and type strength, light effect and effect strength, light interpolation, reverb, tags. Every value optional; the values are those of `rooms.get`. A value the game version lacks is refused with the version before anything changes. Ambient stays in `lights.set-room-ambient`, flags in `rooms.set-flag`. | Room options panel: `TombLib.Data/LevelData/RoomEnvironment` (`RoomEnvironmentSupport` for the types, strengths, effect and reverb per version, `RoomTags` for the tags box). |
| `objects.edit` | Moveable: OCB (TR4 on), code bits, invisible, clear body, tint. Static mesh: OCB (TRNG only), tint, scale (Tomb Engine only). Sound source: sound by id or by name, play mode. Room sprite (TR1, TR2): sequence and frame. Memo: text, always display. Portal: opacity (`none`, `solidFaces`, `traversableFaces`, this side only, as the Toggle opacity commands) and mirror (Tomb Engine). A value the kind lacks is refused with the values it has; lights, cameras, flybys, sinks, triggers, volumes and imported geometry point to their own edit commands. `objects.get` reads every value back (it already did). | `TombLib.Data/LevelData/ObjectProperties/ObjectPropertySupport`; undo through `ObjectStateUndoInstance` with new captures in `ObjectStateCaptures`, and `PushPortalPropertiesChanged` for portals. |
| `objects.duplicate` | Copies an object with all its properties (Lua properties deep-copied) into up to 64 sectors of rooms in one call, with a height above the floor; as Stamp, a copy gets a new script id (TR4, TRNG) or Lua name (TEN, TRX). Triggers are not copied (the description says so). | `ObjectServices.Place` (the path of Stamp and `objects.add`). |
| `objects.replace` | Replaces every moveable or static mesh of one id with another, in every room or the rooms given, optionally only those with one OCB; keeps position, rotation, OCB, flags, tint, Lua name and triggers. Answers the count, the rooms and the first 50 objects, with `more` for the rest (the answer stays bounded on a level-wide replace). | `ObjectServices.Replace`, which the Search and replace objects window now calls instead of its own loop. |
| `level.play` | Compiles (as `level.compile`, `preview` for the fast compile) and starts the game, as Build and play. Refused without Lara (`LaraStart.IsPlayable` in `TombLib.Data/LevelData/Analysis`, which `EditorActions.IsLaraInLevel` of the menu now forwards to) or without an existing game executable (names `levelSettings.edit gameExecutableFilePath`). The description says the agent cannot watch the game. Off by default in Auto (asks). | `LevelBuildServices.Compile`; `TombLauncher.TryLaunch` (the menu's `Launch` now wraps it) behind the `IGameLauncher` seam. |
| `textures.replace` | Moves every face whose texture lies inside one area (tile or rectangle) of a level texture to another area, scaled when sizes differ (same factor both ways), or takes the texture away; in every room or the rooms given; animated set frames too unless `animatedSets: false`. Answers faces changed per room, frames changed and the new `textures.list` fingerprint (the frames are part of it, and `animatedSets.edit`/`remove` check it). One undo step (geometry, and the level settings when frames move). | `TombLib.Data/LevelData/Texturing/TextureAreaRemap`, which the Remap texture window now uses instead of its own math. |

Every Action is one undo step of the run ("Agent: <title>"), and none when nothing changed. All six are on the
allow-list; `level.play` is in `OffByDefault`.

## Not verified here (Linux)

The composition tests of the commands need WPF and fail on Linux like the rest of their classes. They are written and
listed in `Tools/CloudSession/linux-test-baseline.txt`:

- `ObjectsCommandTests`: `TheEditOfAnObjectIsReadBackByGet_AndAKindOrVersionThatLacksAValueIsRefusedWithTheValuesItHas`,
  `ADuplicateCopiesEveryPropertyButTheTriggersAndTheNames_AndAnswersTheCopies`,
  `AReplaceKeepsThePlaceAndTheTriggersOfEachObject_AndCanBeLimitedToRoomsAndAnOcb`, and new rows in
  `EachCoreIsOneUndoStep_AndTheUndoAndTheRedoRestoreTheLevel` (edit of a moveable, static, sound source, memo, portal;
  duplicate; replace) and `StrictCases` (completing runs and refusals).
- `RoomGroupTests`: new rows in `Cores`, `UndoCores` and the refusal table for `rooms.edit`.
- `TexturingCommandTests.ReplaceMovesTheFacesOfATileToAnother_InTheRoomsGiven_AndOneUndoTakesItBack` (also checks the
  answered fingerprint against `textures.list`), and the row in `AgentRuns`.
- `LevelBuildCommandTests.PlayRefusesALevelWithoutLaraOrAGameExecutable_AndStartsNoGameWhenTheCompileDoesNotSucceed`.
- `PlayabilityQueryTests` (unchanged in what they check; they now place Lara through the shared helper).
- `TombEditorAgentRulesTests`: the run of `level.play` (`NoPlay`) and the other new ids through the selection and
  strict-dialog tests. The golden `AgentCommands.txt` was written on Linux from the catalog of the reference tool (the
  same schemas; the existing 140 entries came out unchanged), so `TheListOfTheCommandsOfAnAgentIsPinned...` should pass
  on Windows as is.

Run on Linux and passing: the new `TombLib.Tests` (`RoomEnvironmentSupportTests`, `ObjectPropertySupportTests`,
`TextureAreaRemapTests`, `LaraStartTests`) and `LevelChecksTests`, the ratchets of `TombEditor.Core.Tests` (no new
`Editor.Instance` or `EditorAccessor` mention; `Command.cs` untouched; `EditorActions.cs` 3 lines shorter, its line
ceiling lowered to 4291), `TombEditorAgentReferenceTests` (except the WPF one in the
baseline), the reference check (`dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`), and
`run-tests-linux.sh --new` on `TombEditor.Tests` and `TombEditor.Core.Tests` (only the five new WPF tests above).

## Check on Windows

1. Run the classes above; all must pass, and `TombEditorAgentRulesTests` with the committed golden.
2. Room options panel: the room type list per version (TR2: normal, water; TR3/TEN/TRX: plus quicksand; TRNG: plus
   rain 1-4 and snow 1-4), the reverb list (TR4 with extra reverb presets on shows the long list), the light effect and
   its strength greyed in TR1, and the tags box (typed words become lower-case tags). Nothing should look different.
3. Search and replace objects window: replace a moveable id in selected rooms and in all rooms, with and without the
   full search and full replace; the result text and one Ctrl+Z as before. Also a light color replace (the room relights).
4. Remap texture window: remap a tile to another tile, with scaling 2 and 0.5, with "untexture completely", with and
   without animated textures; the faces and the status text as before.
5. Build and play and Build and play preview from the menu: a missing executable shows the same message as before
   (now "Unable to find '...'." then the Game Paths hint on the next line).
6. `level.play` from an agent on a level with Lara and a game folder: the game starts; with `preview: true` the fast
   compile runs and the Fast mode of the level settings is back to what it was afterwards.
7. `objects.edit` on a portal with `opacity`: the room rebuilds and shows the faces; Ctrl+Z restores them. On a static
   mesh in TEN with `scale`: the mesh resizes; Ctrl+Z restores.
8. `objects.duplicate` of a light: the copies light their rooms.

## Review fixes

- The answer field `copies` of `objects.duplicate` said a copy has no script id or Lua name of its own; it does, as a
  stamped object (`AllocateScriptIds` in the place path). Reworded.
- `objects.replace` listed every replaced object. It now lists the first 50 (`ReplaceObjectsResult.MaxListedObjects`,
  cut with `AnswerPage.Take`) and answers `more`; `replaced` stays the total.
- `textures.replace` answers the new `textures.list` fingerprint, as its siblings that change the animated sets do.
- "The level has Lara" was written three times (`EditorActions.IsLaraInLevel`, a new `LevelBuildServices.HasLara`, and
  the placed-Lara part in `LaraStart.PlacedLaras`). It is now `LaraStart.IsPlayable` in `TombLib.Data`; `level.play`
  calls it and `IsLaraInLevel` forwards to it. The old menu check compared `ItemInstance.ItemType` with Lara's moveable
  id; `PlacedLaras` compares `MoveableInstance.WadObjectId`, which is the same set (only a moveable has that item type).
- `TombLauncher.TryLaunch` no longer passes a possibly null process with `!`: when `Process.Start` gives no process (the
  shell reused one), the quick-start helper of TR4 is skipped. It is not reported as an error, because the game may
  well be running then.
- `RoomServices.Edit` keeps change detection and apply; the checks of the type, the lighting, the reverb and the tags
  are private helpers.
- Test rig: the Lara setup that four test classes repeated is `FixtureLevel.PlaceLara` and `InMemoryWad.AddLara` in
  `Tests/Shared`. `CompileLevels.AddLara` stays: it places Lara on its own generated rooms, not the fixture hall.
- `ObjectPropertySupportTests` restated the version table; it now guards only the versions whose numbers do not
  follow their engine (TR1X/TR2X/TR3X through `Native()`, TRNGCE as NG), which a raw comparison would break silently.

## Audit of the property windows and panels

What each window or panel sets, and which agent command sets and reads it.

| Window or panel | Covered by | Gaps |
| --- | --- | --- |
| Room options panel | `rooms.edit`, `rooms.rename`, `rooms.set-flag`, `lights.set-room-ambient`, `flipMaps.*`, `rooms.get` | none |
| Sector options panel | `sectors.*`, `geometry.*` | none found |
| Moveable window | `objects.edit` | none |
| Static mesh window | `objects.edit` (`ocb` raw in TRNG) | the TRNG flags by name (see below) |
| Sound source window | `objects.edit` | none |
| Sprite window | `objects.edit` | none |
| Memo window | `objects.edit` | none |
| Portal window (reflection flags, TEN) | none | reflection of Lara, moveables, statics, sprites, lights |
| Camera window | `cameras.edit` | none |
| Flyby camera window | `flybys.edit` | none |
| Sink window | `sinks.edit` | none |
| Lighting panel | `lights.add`, `lights.edit`, `lights.move` | none |
| Volume and event set editor | `volumes.edit`, `eventSets.add`, `eventSets.edit`, `eventSets.remove` | node graphs are replaced whole (`replaceNodes`), not edited node by node |
| Trigger window | `triggers.add`, `triggers.edit`, `triggers.options` | none |
| Imported geometry window | `importedGeometry.edit` | none |
| Ghost block (3D handles) | `objects.add-ghost-blocks`, `objects.get` | the corner heights |
| Item properties panel (Lua properties) | read by `objects.get` | setting them |
| Level settings | `levelSettings.edit`, `wads.*`, `soundCatalogs.*`, `textures.load/remove`, `importedGeometry.load/remove`, `rules.*` | footstep sounds and bump maps of texture areas (their own windows) |
| Resize room window | `rooms.crop` (shrink) | growing a room on its sides |

### Gaps left

- **Portal reflection flags (TEN)**: `reflectLara`, `reflectMoveables`, `reflectStatics`, `reflectSprites`,
  `reflectLights` in `objects.edit` and `objects.get`, with a capture for `ObjectStateUndoInstance` (the window sets
  them without undo today). Size S.
- **Static mesh flags of TRNG by name** (collision off, glass, ice, shatter kinds, burn, damage, poison, heavy
  trigger, explode, huge collision, scale): today an agent passes the raw `ocb`. Extract the bit layout from the
  static window into `ObjectPropertySupport` and add named values to `objects.edit` and `objects.get`. Size S-M.
- **Lua properties of moveables and statics** (item properties panel): `objects.get` reads them, nothing sets them. An
  `objects.set-lua-properties` with the property catalog of the item and its value types. Size M.
- **Ghost block corner heights**: `ghostBlocks.edit` for the floor and ceiling corners. Size S.
- **Footstep sounds and bump maps of texture areas** (their windows from the level settings): `textures.set-footstep`
  and `textures.set-bump` per texture area, as undo steps of the level settings. Size M each.
- **Growing a room** (Resize room window): a `rooms.resize` that grows or shrinks each side. Size S-M (the window's
  apply code is to be moved out of the view model first).
- **Event set node graphs node by node**: `eventSets.edit` replaces chains whole. Size L; probably not worth it.

### Menu commands deliberately not exposed

- View toggles and the camera: `Draw*` (portals, horizon, room names, slopes, seam cracks, moveables, statics, imported
  geometry, ghost blocks, volumes, bounding boxes...), `ResetCamera`, `RelocateCamera`, `PreviewCamera`; an agent
  uses `view.focus` and `view.look` instead.
- Windows and panels: `Show*` (trigger list, room options, item browser, content browser, sector options, lighting,
  palette, texture panel, object list, tool palette, item properties, statistics), `PopOut2DMap`, `PopOut3DView`,
  `ShowFlybyTimeline`, `EditOptions`, `EditKeyboardLayout`, `StartWadTool`, `StartSoundTool`, `QuitEditor`.
- Modes and tools: `Switch2DMode`, `SwitchGeometryMode`, `SwitchFaceEditMode`, `SwitchLightingMode`,
  `SwitchObjectPlacementMode`, `SwitchTool1`-`SwitchTool14`, `CancelAnyAction`.
- Selection only: `SelectAll`, `WidenHalfSelection`, the room selection cores (`rooms.select-*`, withheld with a
  reason in the rules), bookmarks and locate.
- Dialogs with an agent equivalent: `EditLevelSettings` (`levelSettings.edit`), `SearchAndReplaceObjects`
  (`objects.replace`), `EditVolumeEventSets` and `EditGlobalEventSets` (`eventSets.*`), the property windows
  (`objects.edit` and the edit commands per kind), `Search` (`objects.list`, `rooms.list`, `triggers.list`),
  `BuildLevel` (`level.compile`), `BuildAndPlay` and `BuildAndPlayPreview` (`level.play`).
- Clipboard and files of the user: `Cut`, `Copy`, `Paste` (the agent has `objects.duplicate` and `rooms.duplicate`),
  `ImportPrj`, `ConvertLevelToTombEngine` (a one-way conversion with its own dialog), `SaveLevelAs` (`level.save` with
  a path), export and import of rooms.
- Destructive bulk commands: `DeleteAllObjects`, `DeleteAllTriggers`, `DeleteMissingObjects` (an agent deletes one
  object at a time with `objects.delete`).

## Left out

Nothing of items 1-6. The gaps of the audit above are listed with their sizes; none was small enough to fit after the
six commands except the portal mirror and the static scale, which `objects.edit` covers.

## Library candidates (IDEKit)

None.
