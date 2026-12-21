# P35-J1: the level document moves off Editor (slice J, part 1)

Item: docs/editor-state.md section 5 step 8 (row J, the couplings of the `Level` setter in section 1), following the
section 5 checklist and the pattern of P35-BC, P35-D, P35-EF and P35-I. Branch `agents/P35-J1`, cut from `b12bd16e5`.
No agent command was added or changed, no command id or schema changed and no agent-facing text changed, so there are
no command ids and the agent references were not regenerated. `Command.cs` and `EditorActions.cs` are untouched; their
callers stay on the editor's forwarders.

## What was built

- `TombEditor.Core/Documents/` (namespace `TombEditor.Documents`, no WPF, no Editor, no locator):
  - `ILevelOpener` / `LevelOpener` (app-wide singleton): the one path that replaces the level. It leaves the open
    level as it is, gives a level without rooms an empty room (with the default ambient light of the level that was
    open, as the setter did, or of the new level when there was none), ends the action while the old level is open,
    opens the level session (the editor takes the session then: the legacy events of the object, the picks and the
    undo history), sends `LevelOpenedMessage(PreviousLevel, PreviousRooms, Session)` after the old session ended, and
    marks the new document saved last.
  - `ILevelDocument` / `LevelDocument` (scoped, one per level session): `Level`, `HasUnsavedChanges` with `MarkChanged`
    and `MarkSaved` (`UnsavedChangesChangedMessage`, once per change of the flag), `UpdateLevelSettings` (compares,
    applies, sends `LevelSettingsAppliedMessage` with what changed and the objects that the apply changed, marks the
    level changed, then sends `LevelSettingsReplacedMessage` when the settings object is another one), and the step
    height (`IsPreciseGeometryAllowed`, `IncrementReference`). A document whose session ended sends and applies nothing.
  - `LevelSettingsChanges` (record, `Between(previous, next)`): the parts of the settings that differ, the comparison
    that `Editor.UpdateLevelSettings` made inline.
  - `LevelFileKind` and `LevelFileReloadedMessage`: a reload of a file of the level, sent on the UI thread.
  - Registration: `AddTombEditorDocuments()` (Core, TryAdd), called by `AddTombEditorState`.
- `TombEditor/FileWatching/LevelFileWatcher.cs` (scoped, `AddTombEditorLevelFileWatcher`, called by
  `AddTombEditorState`): the level-settings watcher of one session. It follows the setting
  `ReloadFilesAutomaticallyWhenChanged` through `ISettings.Subscribe`, watches the files of its level, follows the
  lists after `LevelSettingsAppliedMessage` and after `Watch()`, and sends `LevelFileReloadedMessage` for a reload. It
  passes reloads to the UI thread through the `IUiDispatcher` of the container (none in the editor's own small
  container: a reload runs on the watcher thread, as `LevelSettingsWatcher` did without a context). Disposing it with
  its session drops a reload that is still on its way. It lives in TombEditor because `FileSystemWatcherManager` and
  `LevelSettingsWatcher` live there (shared with `SettingsFileWatcher`, nullable-oblivious); moving them to Core is a
  move of its own.
- `ILevelDocument` and `LevelDocumentSlot` of slice I: `ILevelDocument` became this service (the Core interface; the
  old `TombEditor/Services/ILevelDocument.cs` is deleted, Editor no longer implements it). The slot is replaced by
  `TombEditor/Composition/EditorChangesSlot.cs`, which carries only what the editor still has: the change notices and
  the lighting (`IEditorChanges`).
- `EditorUndoManager` takes `ILevelDocument` (the apply of level settings), `EditorChangesSlot` (`Changes`: the notices
  and the lighting) and `IShellCommands`; its `SuspendRendering`/`ResumeRendering` raise the legacy event first and
  then reach the window, through `TombEditor/Shell/ShellRenderingRequests.cs`, which the editor's forwarders use too.
  The undo instances call `Parent.Changes.*` for the notices and `Parent.SuspendRendering()`; `ObjectDeletionRecord`
  and `RoomStructureUndoInstance` take `IEditorChanges`.
- `TombEditor/Editor.cs`: the `Level` setter, the unsaved field and property, `UpdateLevelSettings`, the level-settings
  watcher field and its creation in the internal handler, `IsPreciseGeometryAllowed`, `IncrementReference` and
  `ShouldRelight` are gone. The internal handler marks the document on a change notice (`_document?.MarkChanged()`,
  where `HasUnsavedChanges = true` was) and asks the session's watcher to follow the files on an
  `IUpdateLevelSettingsFileWatcher` event. `Dispose` ends the watcher of the current session, as it disposed its own.
- `TombEditor/Editor.Forwarding.cs`: forwarders `Level` (get: the session; set: the opener), `HasUnsavedChanges`
  (mark changed or saved), `UpdateLevelSettings`, `IsPreciseGeometryAllowed`, `IncrementReference`, `ShouldRelight`
  (mode service); bridges `LevelOpenedMessage` (the level event, raised at once as before, then the room, the room
  list, the camera, the four resource lists and the file name), `UnsavedChangesChangedMessage`,
  `LevelSettingsAppliedMessage` (the changed objects, the resource lists, the animated textures, the merged statics,
  the file name, the game version, and the relight of a light quality change), `LevelSettingsReplacedMessage` and
  `LevelFileReloadedMessage`. `TakeSession` binds the changes slot and resolves the document and the watcher.
- `EditorServices` gained `Opener`.

Commits: one for the slice (Core services, the watcher, the editor, the undo history, the tests), one for the notes
and docs.

## Lifetimes, and why

- Opener: app-wide. It is a path, not state; every caller that replaces the level (the editor's setter, so New, Open,
  Import, the batch build and the constructor) reaches the one in the program's container.
- Document (level, unsaved flag): session. The flag belongs to the level; a new level starts saved (section 4).
- Watcher of the level files: session (section 4). It watches the files of one level and ends with it; the setting
  switches it on and off within the session.

## Behaviour changes (intended or accepted)

- The object notices of an apply of level settings (imported geometry that lost its model) come right after the apply
  instead of during it, still before the resource notices, so their subscribers see the applied settings.
- Opening another level while the old one has unsaved changes (after "do not save", or an agent's discard) raises
  `HasUnsavedChangesChangedEvent` True on the room list event and False at the end, where the single flag raised only
  the False at the end: each document starts saved. The `NewLevel` golden (old level saved) is unchanged.
- Turning "Reload resources automatically when changed" on watches the files of the level at once; before, the watcher
  waited for the next change of the resource lists or the next level.
- A reload that was posted by the watcher of a level that has been replaced is dropped instead of being announced to
  the new level.
- Before the first level, setting `HasUnsavedChanges` or reading `IncrementReference` throws
  `InvalidOperationException` ("no level yet") instead of a null reference.
- Two editors on one session host (tests only) both raise the legacy events of a level opened through either.

## What is left

- The change notices (`Loaded*Change`, `Room*Change`, `ObjectChange`, the marker interfaces) and the unsaved reaction to
  them stay in the editor's internal handler, which marks the document (part 2). The lighting stays (K); statistics
  and autosave are slice L (`_autoSave.LevelChanged()` stays beside the mark).
- The previous-room index and the write of `LastSelectedRoom` stay in the editor's bridge (B).
- Callers stay on the forwarders: `LevelFileServices` (`For(Editor)` serves `Command.cs` and `EditorActions.cs`, so it
  replaces the level and marks it saved through the editor), `EditorLevelBuilder` (its tests build it over an editor),
  the import in `EditorActions.cs`, `ObjectClipboardData` and `RoomClipboardData` (`UpdateLevelSettings`), the readers
  of `IncrementReference`, `ShouldRelight` and `HasUnsavedChanges` (Panel3D, the gizmo, the dialogs, the command
  groups over `EditorAccessor`, `LevelAutoSave`, `MainWindow`). `ILevelContext` keeps its members over the forwarders.
- `LevelSettingsWatcher` and `FileSystemWatcherManager` stay in TombEditor (see above).
- Duplicates met: none new. The two legacy-event-then-window pairs of the rendering pause (editor forwarders and the
  undo history) are one helper now (`ShellRenderingRequests`).

## Tests run on Linux

- Full solution build: 0 errors; no new warnings in the touched files.
- `TombEditor.Core.Tests`: 308 passed, 49 skipped (Vulkan), 0 failed; the new `Documents/LevelDocumentTests` (5),
  `Documents/LevelOpenerTests` (4) and `Documents/LevelSettingsChangesTests` (2), over the registrations with scope
  and build validation and a real messenger (`Infrastructure/DocumentsRig.cs`); the ratchets pass with no ceiling
  change (no count dropped: no `Editor.Instance`, `EditorAccessor` or locator use was added or removed).
- `TombEditor.Tests` through `run-tests-linux.sh --new`: the 2 new `FileWatching/LevelFileWatcherTests` pass; the only
  new failures are the 5 new `EditorForwardingTests` methods (WindowsBase, as every method of that class), now in
  `Tools/CloudSession/linux-test-baseline.txt`.
- `TombLib.Tests` RepositoryHygiene and Architecture: 21 passed.

## Check on Windows

Tools: Git and the .NET 10 SDK x64; a GPU driver with Vulkan 1.1 to start the editor.

- Run `Tests/TombEditor.Tests` `EditorForwardingTests` (all; the 5 new methods were written on Linux and never run:
  the order of the legacy events of a new level, the unsaved flag through a notice and the forwarder, the events of an
  apply of level settings, the events of a reloaded file, the pause of the 3D view by an undo).
- Run the characterization goldens without `TE_UPDATE_GOLDENS` (`Characterization/*`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`): no golden may change,
  in particular `NewLevel`, the commands that change level settings or resources, and every undo round trip. A
  difference is a bug of this change: report it, do not regenerate.
- Run `Undo/*`, `RoomStructureUndo/*`, `Composition/*` (the Debug container validates the new scoped services;
  `LevelFileCommandTests`), `BatchBuild/*`, `Surfaces/*`, `Agent/*` and `FileWatching/*`.
- By hand: see docs/windows-checks.md, "Level document per level session".

## Library candidates (IDEKit)

- A `SynchronizationContext` over an `IUiDispatcher` (Post to `Post`, Send to `Invoke`), the reverse of the existing
  `SynchronizationContextDispatcher`: general purpose for any app that hands a dispatcher to code written against
  `SynchronizationContext`. `LevelFileWatcher` has a private five-line adapter (`UiDispatcherContext`) that would
  switch to it.
