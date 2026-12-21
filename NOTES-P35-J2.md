# P35-J2: the change notices of the level become messages (slice J, part 2)

Item: docs/editor-state.md section 5 step 8 (row J, section 2 rules 4 and 7), following the section 5 checklist and the
pattern of P35-BC, P35-D, P35-EF, P35-I, P35-J1 and P35-L. Branch `agents/P35-J2`, cut from `0664345e2`. No agent command
was added or changed, no command id or schema changed and no agent-facing text changed, so there are no command ids and
the agent references were not regenerated. `Command.cs` and `EditorActions.cs` are untouched; their callers stay on the
editor's forwarders (`Editor.RoomGeometryChange(...)` and the others), which now send the messages. The lighting
(`UpdateRoomLighting`, `UpdateRoomsLighting`, `RelightRooms`, `RoomLightingChange`) is untouched.

## What was built

- `TombEditor.Core/ObjectChangeType.cs`: the enum moved out of `Editor.cs` (own commit), same namespace `TombEditor`, so
  no caller changed; the object message carries it.
- `TombEditor.Core/Documents/`, one sealed record per change notice, with what the notice carried:
  `RoomGeometryChangedMessage(Room)`, `RoomTextureChangedMessage(Room)`, `RoomPositionChangedMessage(Room)`,
  `RoomPropertiesChangedMessage(Room)`, `RoomSectorPropertiesChangedMessage(Room)`, `RoomListChangedMessage`,
  `ObjectChangedMessage(Room, Object, ChangeType)`, `LoadedWadsChangedMessage(WatchFiles)`,
  `LoadedSoundCatalogsChangedMessage(WatchFiles)`, `LoadedTexturesChangedMessage(TextureToSelect, WatchFiles)`,
  `LoadedImportedGeometriesChangedMessage(WatchFiles)`, `LoadedScriptsChangedMessage`, `AnimatedTexturesChangedMessage`,
  `EventSetsChangedMessage`, `MergedStaticsChangedMessage`, `TextureSoundsChangedMessage`, `BumpmapsChangedMessage`,
  `GameVersionChangedMessage`. These are exactly the notices that implemented `IEditorEventCausesUnsavedChanges`.
- `ILevelDocument.Announce<TChange>(change)` (`LevelDocument`): the document of the session is the sender. It marks the
  level as changed first (so `HasUnsavedChangesChangedEvent` still comes before the first notice), then sends the
  message on the channel of the session, then to every recipient. A document whose session ended announces nothing.
- `TombEditor.Core/Sessions/LevelSessionChannel.cs`: the channel of a session on the messenger, whose token is the
  session id (the messenger's own token channels). `RegisterInSession` registers a service of a session for a change
  of its level; `SendThroughSession` (internal, used by the document) sends on the channel and then without one. This
  is what keeps the order of the old internal handler without depending on the order in which the messenger delivers
  the recipients of one send (rule 4): the services of the session follow a change before any view hears it, and the
  services of another session (an old one during a replace) never hear it.
- `LevelStatisticsService` hears the change messages on the channel of its session: objects, rooms, merged statics,
  imported geometry, wads, textures and game version count the whole level; the geometry, the textures and the
  properties of a room count the selected room when it is that room (the mapping that `Editor.RecountStatistics` had).
- `LevelFileWatcher` hears the four `Loaded*ChangedMessage` on the channel of its session and watches the files of the
  new list when `WatchFiles` is set (the `IUpdateLevelSettingsFileWatcher` reaction of the internal handler); its
  `Watch` is private now.
- `LevelAutoSave` registers for `UnsavedChangesChangedMessage` (a level that gets unsaved changes starts the timer) and
  reads the flag from the `ILevelDocument` of the current session (`ILevelSessionHost.Current`, resolved at the
  entry point). `Attach(editor)`, its handle and `ILevelContext` are gone; the program calls `Start()` (apply the
  settings, start the timer as a change does) where it attached the editor, and the root disposes it at exit.
- `Editor.cs`: the marker interfaces `IEditorEventCausesUnsavedChanges`, `IEditorRoomChangedEvent`,
  `IEditorObjectChangedEvent` and `Editor.IUpdateLevelSettingsFileWatcher` are deleted; the legacy event classes stay
  for the subscribers not yet moved (`IEditorRoomEvent` stays: it only says that an event has a room, and the lighting
  event uses it). The `UpdateLevelSettingsFileWatcher` property left the `Loaded*ChangedEvent` classes (only the
  internal handler read it). The `*Change` forwarders keep their place and signatures and announce their message
  through the document. The internal handler no longer marks the document nor asks the watcher; it keeps the restore
  of the tool, the repair of the room selection on `RoomListChangedEvent`, the deselection of a removed object on
  `ObjectChangedEvent` and `RecountStatistics` for the two legacy events that are no message of the level (a compile
  and a change of the configuration).
- `Editor.Forwarding.cs`: `AnnounceChange` (the forwarders' one path: on the thread of the editor, through the document
  of the current session, nothing before the first level) and `RegisterChangeMessages`, the bridge that raises each
  legacy event from its message. `RecountStatistics` lost the mapping of the J notices.
- Readers of the deleted interfaces: `Panel3D`, `SearchWindowViewModel` and the test `CommandRunner` match
  `Editor.ObjectChangedEvent` (the only class that implemented `IEditorObjectChangedEvent`); `IsSelectedRoomEvent`
  takes `IEditorRoomEvent`.

Commits: the move of `ObjectChangeType`; the slice (Core messages and channel, document, statistics, watcher, autosave,
editor, tests); the notes and docs.

## Order, and why it is the old one

Old: `RaiseEvent` -> internal handler (repair the room selection, ask the statistics, mark the document, deselect a
removed object, follow the files) -> autosave subscriber -> views.
New: forwarder -> document marks the level (`UnsavedChangesChangedMessage`: the bridge raises
`HasUnsavedChangesChangedEvent`, the autosave starts) -> session channel (statistics ask, watcher follows) -> bridge
raises the legacy event -> internal handler (repair the room selection, deselect a removed object) -> views.

Every reaction keeps its place before the views. Two reactions changed places among themselves, which no golden and
no view sees: the mark and the count now come before the repair of the room selection. A count asked before the repair
reads the old selected room (it may be a deleted room, which is still a valid object); the repair changes the selected
rooms, which asks for another count, merged into one that runs after it, so the counts that end up announced are the
same. The goldens were checked by hand on Linux: no golden has an event of the repair before the first
`HasUnsavedChangesChangedEvent True` (in `DeleteRooms`, `RotateRooms*` and `MirrorRooms*` the selection events before
it are the command's own), and `SplitSectorObjectOnSelection*` (mark, deselect, removal) keeps its order.

## Lifetimes

No new service. The document, the statistics and the watcher stay session-scoped (their registrations on the channel
end with `UnregisterAll` when the scope disposes them); the autosave stays app-wide.

## Behaviour changes (intended or accepted)

- The autosave timer starts when the level gets unsaved changes (the flag goes from false to true) instead of at every
  change notice. A notice could only start a stopped timer while the flag was already true if the settings had
  stopped it, and a change of the settings applies `enabled && unsaved` itself, so the backups come at the same times.
  The timer still keeps its phase when the level is saved and edited again.
- The autosave no longer stops its timer before the editor is disposed at exit; it is disposed with the root right
  after, while no dispatcher runs, so no tick can come in between.
- A change notice made before the first level is dropped (it used to be raised with no level to change); the editor
  opens its first level in its constructor, so none is made.

## What is left

- The callers stay on the forwarders: `Command.cs`, `EditorActions.cs`, the undo instances (`Parent.Changes.*` through
  `IEditorChanges`, which the lighting lane also touches), the dialogs and view models, the clipboard data and the
  command groups. New code calls `ILevelDocument.Announce` of its session.
- The legacy events stay bridged for their subscribers (about 40 files listen on `EditorEventRaised`); a view that
  moves registers for the message instead.
- The apply of level settings still announces its parts through the bridge of `LevelSettingsAppliedMessage`, which
  calls the forwarders (so the parts go through the document as changes); having the document announce them itself
  would put the file name notice (not a change of the level, no message) out of its place between the merged statics
  and the game version.
- The repair of the room selection and the deselection of a removed object stay in the internal handler, on the legacy
  events: the repair resets the camera through the editor's forwarder, whose legacy `ResetCameraEvent` the goldens
  record, and the deselection must deselect before it drops the bookmark (one order across two services), which two
  recipients of one channel would not promise.
- `RecountStatistics` stays for `LevelCompilationCompletedEvent` and `ConfigurationChangedEvent` (no messages yet).
- `LevelFileNameChange` and `RoomLightingChange` stay legacy events (the file name is no change of the level; the
  lighting is slice K).
- Duplicates met: none.

## Tests

Ran on Linux:
- Full solution build: 0 errors; no new warning in the touched files (the CS8632 of `Editor.cs` at the `Room?` of
  `ResetCameraEvent` is older).
- `TombEditor.Core.Tests`: 323 passed, 49 skipped (Vulkan), 0 failed, ratchets included (no count changed: no
  `Editor.Instance`, `EditorAccessor` or locator use was added or removed). New: `Documents/LevelDocumentTests`
  `AChangeMarksTheLevelFirst_ThenReachesTheServicesOfTheSession_ThenTheOtherRecipients` (the view recipient is
  registered first, so the order is the channel's, not the registration's) and
  `AChangeReachesOnlyTheServicesOfItsOwnSession`; the ended-document test also announces a change;
  `Statistics/LevelStatisticsServiceTests` `AChangeAnnouncedByTheDocumentCountsAgain_AndAChangeOfARoomCountsItOnlyWhenItIsTheSelectedRoom`.
- `TombEditor.Tests` through `run-tests-linux.sh --new`: the only new failures are the 3 new `EditorForwardingTests`
  methods (WindowsBase does not load on Linux), added to `Tools/CloudSession/linux-test-baseline.txt`;
  `FileWatching/LevelFileWatcherTests` pass.
- `TombLib.Tests` RepositoryHygiene and Architecture: 21 passed.

Need Windows: everything in `TombEditor.Tests` that loads WPF, among them the characterization goldens.

## Check on Windows

Tools: Git and the .NET 10 SDK x64; a GPU driver with Vulkan 1.1 to start the editor.

- Run `EditorForwardingTests` (all; new and never run: `AChangeNoticeThroughTheEditorReachesTheServicesOfTheSessionBeforeTheLegacySubscribers_AndRaisesItsLegacyEventOnce`,
  `AChangeAnnouncedOnTheDocumentReachesTheLegacySubscribers_WithWhatItCarries`,
  `AChangeOfAGroupThroughTheEditorAnnouncesEachOfItsObjects`; changed: `LevelSettingsAppliedThroughTheEditor_...` and
  `AReloadedFileOfTheLevelRaisesTheLegacyEventOfItsList_...`, which now read `WatchFiles` from the messages).
- Run the characterization goldens without `TE_UPDATE_GOLDENS` (`Characterization/*`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`): no golden may change.
  A difference is a bug of this change: report it, do not regenerate.
- Run `Undo/*`, `RoomStructureUndo/*`, `Composition/*`, `Surfaces/*`, `FileWatching/*`, `BatchBuild/*` and `Agent/*`.
- By hand: docs/windows-checks.md, "Change notices of the level as messages (P35-J2)".

## Library candidates (IDEKit)

None: the channel is the token feature of the CommunityToolkit messenger.
