# P35-K: the lighting of the rooms moves off Editor (slice K)

Item: docs/editor-state.md section 5 step 8, row K, following the checklist of section 5 and the pattern of P35-I,
P35-J1 and P35-L. Branch `agents/P35-K`, cut from `0664345e2`. No agent command was added or changed, no command id or
schema changed and no agent-facing text changed, so there are no command ids and the agent references were not
regenerated. `Command.cs` and `EditorActions.cs` are untouched; their callers stay on the editor's forwarders. The
change notices, their marker interfaces and their bridge are untouched (slice J part 2).

## What was built

- `TombEditor.Core/Lighting/` (namespace `TombEditor.Lighting`, no WPF, no Editor, no locator):
  - `ILevelLighting` / `LevelLightingService` (scoped, one per level session): `UpdateRoom(Room)` and
    `UpdateRooms(rooms)` light at once in the lighting mode and mark the rooms as outdated (`Room.PendingRelight`)
    otherwise, each room once; `Relight(rooms)` lights whatever the mode; `RelightPending()` lights the rooms of the
    level that wait for the lighting mode; `FollowPreviewQuality()` updates every room of the level when the quality
    of the light preview in the settings differs from the one the rooms were last lit at (it starts as the setting
    when the session starts). Several rooms are lit in parallel, then announced together. The lighting mode decision
    is `ModeServiceExtensions.ShouldRelight` (unchanged). Once its session ended it changes no room and sends nothing.
  - `RoomsRelitMessage(IReadOnlyList<Room> Rooms)`: the rooms that one request lit, each once, in their order; none
    for a request that lit nothing or only marked rooms.
  - Registration: `AddTombEditorLighting()` (Core, `TryAddScoped`), called by `AddTombEditorState`, so the program's
    container and the editor's own small container both have it.
- `EditorUndoManager` (`TombEditor/Undo.cs`) takes `ILevelLighting` by constructor (`Lighting`); its lighting batch,
  the transform, light property and room property steps, and the object deletion record
  (`ObjectDeletionRecord.Delete(level, changes, lighting)`) light through it. `IEditorChanges` no longer carries the
  three lighting members, and `EditorChangesSlot` carries only the change notices.
- `TombEditor/Editor.cs`: `UpdateRoomLighting`, `UpdateRoomsLighting`, `RelightRooms`, `RelightRoomsCore`,
  `UpdateRoomLightingCore`, `UpdateLightingForPreviewQualityChange` and the field `_lastHighQualityLightPreview` are
  gone. `ConfigurationChange` raises its event, then asks the lighting to follow the preview quality, as before.
- `TombEditor/Editor.Forwarding.cs`: forwarders `UpdateRoomLighting` (null check kept), `UpdateRoomsLighting` (null
  list check and null rooms skipped, as before) and `RelightRooms`, each marshalled to the editor's thread with
  `SynchronizationContext.Send` as before; `_lighting` is bound in `TakeSession`; the bridge raises one
  `RoomLightingChangedEvent` per room of `RoomsRelitMessage` (through the existing notice raiser
  `RoomLightingChange`); a switch to the lighting mode calls `RelightPending()` before the legacy `ModeChangedEvent`.
  The relight of an apply of level settings that changed the light quality stays where J1 put it, through the
  forwarder.

## Lifetimes, and why

- Lighting: level session (scoped), as section 4 places it. It lights the rooms of one level, and the preview quality
  that the rooms were lit at belongs to that level (a new level is lit by its loader at the quality of the settings).
  A call on the lighting of a session that ended (an old reference) changes nothing.

## Order (pinned)

- A change through the editor or the undo history: the rooms are lit, then the legacy `RoomLightingChangedEvent` is
  raised for each, in their order, synchronously; the notices that the caller raises after the call come after them,
  as before (`AnUndoLightsTheRoomsThatItRestoredThroughTheLightingOfTheSession`: the lighting event before the room
  properties event).
- A switch to the lighting mode: the waiting rooms are lit and their events raised before the legacy mode event, so
  the views that hear the switch draw the light (`ASwitchToTheLightingModeRelightsTheRoomsThatWaitForIt_...`).
- `ConfigurationChange`: the legacy configuration event first, then the follow of the preview quality, as before.

## Behaviour to know

- The preview quality that the rooms were lit at is held per level session, starting as the setting when the session
  starts; the editor held one value from its creation, updated only on `ConfigurationChange`. They differ only when the
  setting changed without a `ConfigurationChange` and another level was opened before the next one: the old editor
  then updated every room of the new level at that next call, the session does not (its rooms were lit at the setting
  by the loader). Every path that changes the setting calls `ConfigurationChange` (the options, the settings file
  watcher).
- The undo history and the object deletion record light through the service directly, not through the editor's
  `SynchronizationContext.Send`; they run on the UI thread, where the send ran inline.
- Before the first level the forwarders throw `InvalidOperationException` ("no level yet"); an editor has a level from
  its constructor on.
- Two editors on one session host (tests only) both raise the legacy lighting events of a request through either.

## Tests

Ran on Linux:
- Full solution build: 0 errors; no warning in the touched files (the CS8632 of `Editor.cs` line 430 is older). After
  the last test edit only `TombEditor.Tests` was rebuilt (0 errors).
- `TombEditor.Core.Tests`: 326 passed, 49 skipped (Vulkan), 0 failed, ratchets included (no ambient-access or god-file
  count changed: no `Editor.Instance`, `EditorAccessor` or locator use was added or removed). New:
  `Lighting/LevelLightingServiceTests` (6 methods, real messenger, scope and build validation: marked and silent
  outside the lighting mode; lit once per room and announced in order in it; a relight lights in every mode and a
  relight of nothing announces nothing; only waiting rooms are lit on entering the lighting mode; the preview quality
  is followed only when it differs; a lighting whose session ended does nothing).
- `TombLib.Tests` RepositoryHygiene and Architecture: 21 passed.
- `TombEditor.Tests` through `run-tests-linux.sh --new`: the only new failures are the 3 new `EditorForwardingTests`
  methods (WindowsBase does not load on Linux, as for every method of that class); they are added to
  `Tools/CloudSession/linux-test-baseline.txt`. `EditorLightingGatewayTests` and `WpfLightingRegressionTests`, which
  pin the lighting through the editor, need WPF and are in the baseline already.

Need Windows: everything in `TombEditor.Tests` that builds an editor.

## Check on Windows

Tools: Git and the .NET 10 SDK x64; a GPU driver with Vulkan 1.1 to start the editor.

- Run `EditorForwardingTests` (all; the 3 new methods were written on Linux and never run:
  `TheLightingOfTheEditorIsTheOneOfTheSession_AndEachRoomThatItLightsRaisesTheLegacyEventOnce_InItsOrder`,
  `ANewLevelHasALightingOfItsOwn_AndTheOldOneLightsNothing`,
  `AnUndoLightsTheRoomsThatItRestoredThroughTheLightingOfTheSession`).
- Run `EditorLightingGatewayTests` (all 24: the deferral, the relight, the preview quality and the level light
  quality, the undo of light moves, groups and deletions), `WpfLightingRegressionTests`, `Undo/ObjectDeleteUndoTests`,
  `Undo/*`, `RoomStructureUndo/*` and `Agent/*` (the `lights.*` commands relight through the forwarders).
- Run the characterization goldens without `TE_UPDATE_GOLDENS` (`Characterization/*`, the room geometry goldens
  among them, `CommandEffectsTests`, `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`,
  `UndoRoundTripThroughTheHostTests`): no golden may change. A difference is a bug of this change: report it, do not
  regenerate.
- Run `Composition/*` (the Debug container validates the scoped `ILevelLighting` with `ValidateOnBuild`).
- By hand: docs/windows-checks.md, "Lighting of the rooms off the editor (P35-K)".

## What is left

- Callers that still light through the editor's forwarders (16 calls in 5 files): `EditorActions.cs` (6),
  `Commands/Lights/LightServices.cs` (6), `Commands/Objects/ObjectServices.cs` (2),
  `Features/ColorEditing/AmbientLightEditor.cs` and `Features/Dialogs/RoomProperties/RoomPropertiesWindowViewModel.cs`.
  They reach the editor through `Editor.Instance`, `EditorAccessor` or a view model that takes the editor; resolving the
  session's lighting from the session host in those app-wide entry points would read another session in the tests that
  pair an editor that has its own small container with a container (section 4 of docs/editor-state.md). They move
  with their command groups, the rigs that build editors over the container's services, and the view models made per
  session. The forwarders go with the last of them.
- The rebuild of a room's geometry that also lights it in the lighting mode, `room.Rebuild(ShouldRelight,
  Settings.Get(HighQualityLightPreview))`, repeats in about 30 places (most in `EditorActions.cs` and the undo
  steps). It is a geometry rebuild, not one of this slice's members; a `Rebuild(room)` on the lighting would fold the
  two reads into one place when those callers move.
- `RoomLightingChange` and `RoomLightingChangedEvent` stay as the legacy notice (slice J part 2); the bridge is their
  only raiser now. The relight of an apply of level settings that changed the light quality stays in the J1 bridge
  (`RaiseLevelSettingsAppliedEvents`), through the forwarder.
- `ShouldRelight` stays on the mode service (`ModeServiceExtensions`) and is forwarded by the editor and
  `ILevelContext`.

## Library candidates (IDEKit)

None: the messenger is CommunityToolkit.Mvvm, the registration is Microsoft.Extensions.DependencyInjection and the
marshalling is the platform's synchronization context.
