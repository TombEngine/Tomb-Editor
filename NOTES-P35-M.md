# P35-M: the event hub becomes a service, and Editor keeps no state (slice M)

Item: docs/editor-state.md section 5 (now step 9), row M, sections 2 and 5, following the checklist of section 5 and the
pattern of P35-BC, P35-D, P35-EF, P35-I, P35-J1, P35-J2, P35-K and P35-L. Branch `agents/P35-M`, cut from `09e98666c`.
No agent command was added or changed, no command id or schema changed and no agent-facing text changed, so there are no
command ids and the agent references were not regenerated. `Command.cs` and `EditorActions.cs` are untouched; their
callers stay on the editor's forwarders. `Editor` and `Editor.Instance` (slice N) stay.

Commits: the move of `IEditorEvent` to TombEditor.Core (move only); the hub as a service; the reactions of the internal
handler into the services; the notes and docs.

## What was built

1. The hub is a service.
   - `TombEditor.Core/IEditorEvent.cs`: the marker interface moved out of `Editor.cs` (namespace `TombEditor`
     unchanged, so no caller changed), so the hub can live in the core. The other marker interfaces
     (`IEditorPropertyChangedEvent`, `IEditorCameraEvent`, `IEditorRoomEvent`) and the 64 nested event classes stay in
     `Editor` as the payload types: moving them would rename `Editor.XxxEvent` in about 40 subscriber files.
   - `TombEditor.Core/Events/IEditorEvents.cs` and `EditorEventHub.cs` (namespace `TombEditor.Events`): the subscriber
     list (`event Raised`) and `Raise`, which delivers at once, on the calling thread, in the order of subscription; an
     event raised while one is heard reaches every subscriber before the first goes on (the old multicast). The hub
     logs a chain of nested events deeper than 4 (the debug log that the bridge of the editor had).
   - Registration: `AddTombEditorEvents()` (Core, `TryAddSingleton`), called by `AddTombEditorState`, so the program's
     container and the editor's own small container both have one. `EditorServices` carries it (`Events`).
   - `Editor.EditorEventRaised` is an add/remove forwarder to the hub; `Editor.RaiseEvent` raises on the hub on the
     editor's thread (`SynchronizationContext.Send`, as before); the direct raise of `LevelChangedEvent` on a new level
     goes to the hub directly, as it went to the event directly. Every subscriber and raiser works unchanged, in the
     same order. `IEditorChanges` no longer declares the event (nobody subscribed through it); it keeps `RaiseEvent`.
2. The reactions of the internal handler (`Editor_EditorEventRaised`, deleted) moved into the services that own the
   state, each still before the subscribers of the legacy event:
   - `TombEditor.Core/Selection/SelectionRepair.cs` (a service of the level session, `AddTombEditorSelectionRepair`):
     hears `RoomListChangedMessage` and `ObjectChangedMessage` on the channel of its session. Room list: keeps the
     selected rooms that are still in the level, in their order (none left: `SelectStartRoom`), asks the camera to frame
     the new selected room (`ICameraRequests.ResetCamera(true)`) when the selected room left, and deselects an object
     whose room left. Removal: forgets the object in the selection and then in the bookmark, in one method, so the order
     across the two services is explicit (two recipients of one channel have no order). The editor resolves it when it
     takes a session, beside the watcher of the level files.
   - `TombEditor.Core/Viewport/CameraResetMessage.cs`: `CameraRequests` (now taking the messenger) announces a reset
     after the attached view did it, also without a view; the bridge of the editor raises `ResetCameraEvent` from it,
     and `Editor.ResetCamera` only forwards. The reset of the repair is therefore raised where the goldens record it.
     The fly mode and the preview requests keep raising their legacy events from the editor's forwarders.
   - `TombEditor.Core/Settings/SettingsAppliedMessage.cs` and `TombEditor.Core/Statistics/LevelCompiledMessage.cs`:
     `Editor.RaiseEvent` sends them (`SendMessageOf`, the legacy-to-message table of section 2) from
     `ConfigurationChangedEvent` and `LevelCompilationCompletedEvent` before the hub delivers the event. The mode
     service hears `SettingsAppliedMessage` and selects the tool that the settings keep (geometry mode: the geometry
     tool; every other mode: the texturing tool, as the handler did); it is `IDisposable` now and unregisters. The
     statistics count again on `SettingsAppliedMessage` and take the counts of a compile from `LevelCompiledMessage`.
     The editor's constructor sends `SettingsAppliedMessage(UpdateKeyboardShortcuts: true, ...)` where it called the
     handler with that event.
   - `ISelectionService.PreviousRoom` and the write of `Level.Settings.LastSelectedRoom` (on every change of the rooms
     and when the session's selection starts) moved from the bridge into `SelectionService`; the room selected before
     is kept by its place in the level, in the immutable state.
3. Audit of `Editor.cs` and `Editor.Forwarding.cs` (below): every field is a service that the editor was given or a
   service of the session that it took. Removed: `_previousRoom` (to the selection service), `_bridgeDepth` (debug, to
   the hub), the field-like event `EditorEventRaised` (to the hub), the static `logger` (unused after the move) and
   three unused usings. `Editor.cs` went from 707 to 660 lines, `Editor.Forwarding.cs` from 778 to 764.
4. Subscribers: no file this change touched subscribes to the hub, so no subscriber moved to messages. The forwarders
   keep their callers.

## The fields of Editor, and why each stays

Given to the editor (constructor, `EditorServices` or the program):

- `Settings` (`ISettings`): the legacy callers that read settings through the editor.
- `SynchronizationContext`: the UI thread; `RaiseEvent` and the forwarders that may be called from other threads
  marshal to it, and `LevelSettingsWatcher` and `EditorActions` post to it.
- `_sessions` (`ILevelSessionHost`): `Level` reads the current session; the editor takes a session that exists already.
- `_opener` (`ILevelOpener`): the `Level` setter.
- `_messenger` (`IMessenger`): the message-to-event bridge and the event-to-message table.
- `_events` (`IEditorEvents`): `EditorEventRaised` and `RaiseEvent`.
- `_notifications`, `_modes`, `_viewport`, `_camera`, `_shell`, `_coloring`: the forwarders of slices G, D, E and F.
- `Instance` (static): the singleton, slice N.

Resolved from the session that the editor took (`TakeSession`), read by the forwarders on every call, which is why they
are kept rather than resolved per call (`SelectedRoom` and the selection are read in the drawing loops):

- `_document` (`ILevelDocument`), `_selection` (`ISelectionService`), `_picks` (`IPickService`), `_undo`
  (`EditorUndoManager`), `_statistics` (`ILevelStatistics`), `_lighting` (`ILevelLighting`).
- `_files` (`LevelFileWatcher`): held so the editor's `Dispose` ends it (the small container of an editor made without
  services never ends its session).

## Lifetimes, and why

- Hub: app-wide (one for the program). The subscribers are views and services that outlive a level; the events are
  not level state. An editor made without services has a hub in its own small container.
- `SelectionRepair`: level session (scoped). It repairs the selection of one level and hears only the changes of that
  level (the channel of its session); it ends with the session.
- Messages: `CameraResetMessage` and `SettingsAppliedMessage` are app-wide notices; `LevelCompiledMessage` is heard by
  the statistics of the current session (the old statistics are unregistered when their session ends).

## Order (pinned)

- Room list: document marks the level (`HasUnsavedChangesChangedEvent`), then on the channel the repair (selected room
  event, `ResetCameraEvent`) and the statistics, then the bridge raises `RoomListChangedEvent` for the views. Same as
  the old handler, which ran first inside the legacy delivery after the mark
  (`ARoomThatLeftTheLevelLeavesTheSelection_...`, `SelectionRepairTests`).
- Removal: selection, then bookmark, then `ObjectChangedEvent` (the existing
  `ARemovedObjectIsDeselectedAndLosesItsBookmark_BeforeTheOtherSubscribersHearOfTheRemoval`, `SelectionRepairTests`).
- Configuration: `ToolChangedEvent` (the restore), then `ConfigurationChangedEvent`, then the follow of the light
  preview quality (`AChangeOfTheConfigurationSelectsTheToolThatTheSettingsKeep_...`).
- Compile: the statistics take the counts before the subscribers hear `LevelCompilationCompletedEvent` (the existing
  `ACompileIsKeptWithTheStatistics_AndANewLevelHasStatisticsOfItsOwn`).

## Behaviour to know

- The repair and the count of the statistics both hear the room list on the channel of the session, with no order
  between them (P35-J2 had the count first). A count asked before the repair reads the old selected room; the repair's
  change of the rooms asks for another count, merged into one that runs after it, so the counts announced are the same.
- `LastSelectedRoom` is written right after the selection changes, before its message, instead of after the legacy
  event; and when the selection of a session starts, instead of when the events of the new level are raised. Nothing
  reads it in between (only the start room and the save read it; the undo of the level settings keeps its live value).
- Every reset through `CameraRequests` raises `ResetCameraEvent`. Before, only resets through the editor did, and the
  editor was the only caller, so the events are the same.
- The deep-chain debug log counts every nested event, not only the bridged ones.
- Two editors on one container (tests only) share one hub, so each bridged event reaches the shared subscribers once
  per editor. The program and the rigs make one editor per container.

## What is left

- The editor starts the session's own services (the selection repair, the file watcher, the statistics) when it takes
  a session (`TakeSession`). Slice N moves that start to whatever takes a session next, such as the session host.
- The subscribers of the legacy events (about 40 files: Panel3D, the dock panels, the dialogs, the main window, the
  command state relay) move to the messages one file at a time; a view that moves registers for the message instead.
  The legacy event classes stay nested in `Editor` until their last subscriber moved.
- The forwarders stay for `Command.cs`, `EditorActions.cs` (through `Editor.Instance`), the command groups (through
  `EditorAccessor`), the undo instances and the views, and go with their last callers.
- `ConfigurationChangedEvent` and `LevelCompilationCompletedEvent` are still raised by `ConfigurationChange` and
  `LevelBuildServices.RaiseCompleted` through the editor; the table in `RaiseEvent` sends their messages. When those
  raisers take the messenger, they send the messages themselves and the rows of the table go.
- The relight of a switch to the lighting mode (before the legacy mode event) and the follow of the light preview
  quality (after the legacy configuration event) stay in the editor's bridge and `ConfigurationChange` (P35-K), where
  their order relative to the views is kept.
- Slice N (`Editor.Instance`, 85 uses in TombEditor) is design.
- Ratchets: no count changed (no `Editor.Instance`, `EditorAccessor`, locator or mutable static use was added or
  removed). `GodFileRatchetTests` measures `Command.cs` and `EditorActions.cs` only; `Editor.cs` has no ceiling to
  lower. A measure for `Editor.cs` was not added here, as the lane that moves the `Command.cs` families edits that
  ratchet at the same time.
- Duplicates met: none.

## Tests

Ran on Linux:
- Full solution build: 0 errors; no warning in the touched files (the CS8632 of `Editor.cs` at the `Room?` of
  `ResetCameraEvent` is older).
- `TombEditor.Core.Tests`: 338 passed, 49 skipped (Vulkan), 0 failed, ratchets included. New:
  `Events/EditorEventHubTests` (order of subscription, and a nested event reaches every subscriber before the outer one
  goes on), `Selection/SelectionRepairTests` (3 methods: rooms that left, with the camera and before other recipients;
  the camera stays and the start room; removal order selection, bookmark, then other recipients),
  `Selection/SelectionServiceTests.TheRoomSelectedBeforeIsKeptByItsPlaceInTheLevel_...`,
  `Modes/ModeServiceTests.AppliedSettingsSelectTheToolThatTheyKeep_...`,
  `Statistics/LevelStatisticsServiceTests.AppliedSettingsCountTheLevelAgain_AndACompileOfTheLevelIsKeptWithTheStatistics`,
  `Viewport/CameraRequestsTests.AResetIsAnnouncedAfterTheViewDidIt_AndAlsoWithoutAView`.
- `TombLib.Tests` RepositoryHygiene and Architecture: 21 passed.
- `TombEditor.Tests` through `run-tests-linux.sh --new`: the only new failures are the 3 new `EditorForwardingTests`
  methods (WindowsBase does not load on Linux, as for every method of that class); they are added to
  `Tools/CloudSession/linux-test-baseline.txt`.

Need Windows: everything in `TombEditor.Tests` that builds an editor, among them the characterization goldens.

## Check on Windows

Tools: Git and the .NET 10 SDK x64; a GPU driver with Vulkan 1.1 to start the editor.

- Run `EditorForwardingTests` (all; new and never run: `TheEventsOfTheEditorAreTheEventsOfTheHub_InBothDirections`,
  `ARoomThatLeftTheLevelLeavesTheSelection_AndTheSubscribersHearTheNewRoomAndTheCameraBeforeTheRoomList`,
  `AChangeOfTheConfigurationSelectsTheToolThatTheSettingsKeep_BeforeTheSubscribersHearOfTheConfiguration`; existing
  methods that now run through the moved reactions: `ARemovedObjectIsDeselectedAndLosesItsBookmark_...`,
  `RoomsSetOnTheEditorAreTheRoomsOfTheSession_...` (previous room and `LastSelectedRoom`),
  `ACameraRequestThroughTheEditorReachesTheViewFirst_...`, `ACompileIsKeptWithTheStatistics_...` and the statistics
  methods).
- Run the characterization goldens without `TE_UPDATE_GOLDENS` (`Characterization/*`, among them `DeleteRooms*`,
  `Delete.rooms`, `RotateRooms*`, `MirrorRooms*`, `AddNewRoom`, `SelectPreviousRoom`, `SplitSectorObjectOnSelection*`,
  `BookmarkObject`; `CommandEffectsTests`, `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`,
  `UndoRoundTripThroughTheHostTests`): no golden may change. A difference is a bug of this change: report it, do not
  regenerate.
- Run `Composition/*` (the Debug container validates the hub and the scoped `SelectionRepair` with
  `ValidateOnBuild`), `Surfaces/*`, `Undo/*`, `RoomStructureUndo/*`, `Agent/*` (`TombEditorAgentRulesTests` reads
  `ResetCameraEvent`), `Composition/LookCommandTests` (camera events) and `EditorLightingGatewayTests`.
- By hand: docs/windows-checks.md, "Event hub off the editor (P35-M)".

## Library candidates (IDEKit)

None: the hub is a plain multicast list, the messages use the CommunityToolkit messenger and its token channels, and the
registration is Microsoft.Extensions.DependencyInjection.
