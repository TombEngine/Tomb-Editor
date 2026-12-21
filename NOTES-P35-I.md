# P35-I: the undo history moves off Editor (slice I)

Item: docs/editor-state.md section 5 step 7 (slice I), following the section 5 checklist and the pattern of P35-BC,
P35-G and P35-D. Branch `agents/P35-I`, cut from `ed1821231`. No agent command was added or changed, no command id or
schema changed and no agent-facing text changed, so the agent references were not regenerated.

## What was built

- `TombEditor.Core/Undo/` (namespace `TombEditor.Undo`, no WPF, no Editor):
  - `UndoStackChangedMessage(UndoPossible, RedoPossible, UndoReversible, RedoReversible)`: one message per change of
    the history (also when the values stay the same, as the legacy manager raised its event at each push), none from
    a history whose session ended.
  - `UndoBlocks`: the reasons that block undo and redo (the newest is shown), with a token per block that releases
    only itself and can be disposed twice; `Changed` per block and per release. It was the `UndoBlock` class inside
    the manager.
- `EditorUndoManager` (`TombEditor/Undo.cs`) is a scoped service of the level session. It takes services, not the
  editor: `LevelSession` (the level), `LevelDocumentSlot` (see below), `ISelectionService`, `IModeService` (whether
  rooms are relit: the lighting mode), `ISettings` (undo depth, and the settings that the instances read),
  `INotificationService` (warnings of the history and the resource guard), `IMessenger` and `LegacyUndoTexts`. Its
  Toolkit bridge (`LegacyUndoBridge`) is its own, so the history, the open command run and the agent batch belong to
  the session. The public `Editor` field is gone; instances read `Parent.Level`, `Parent.Selection`,
  `Parent.Document`, `Parent.ShouldRelight` and `Parent.Settings`.
  - Moved in from Editor: `UpdateLevelSettingsWithUndo`, `EnsureNoResourceChangePending`,
    `BeginResourceChange` (with the count of background resource changes) and `EndBackgroundResourceChange`.
  - It stays `IDisposable` (the base class is): disposing it (when its session ends) clears its history, ends the
    undo depth subscription, drops later pushes and sends nothing more.
  - Undo instances that restored the selection through the editor's setters (`AddAdjoiningRoomUndoInstance`,
    `AddRemoveObjectUndoInstance`, the object deletion steps, the room structure steps) now restore it through the
    session's `ISelectionService`, which sends the selection messages that the editor bridges to its legacy events.
- `TombEditor/Services/ILevelDocument.cs`: what the history restores through and only Editor has. It extends the
  existing seam of the change notices and the room relight, `IEditorChanges`, and adds only `UpdateLevelSettings` (the
  apply of level settings, which is no change notice). `IEditorChanges` gained the two notice raisers it lacked,
  `EventSetsChange` and `AnimatedTexturesChange`, as it holds every `*Change` raiser. Editor implements both with its
  existing members. `ObjectDeletionRecord`, `LevelSettingsSnapshot`, `ResourceChangeScope` and
  `RoomStructureUndoInstance` take it (or the manager) instead of Editor.
- `TombEditor.Core/Notifications/NotificationServiceExtensions.NotifyOrClear` (an empty text clears, any other text is
  posted) and `TombEditor.Core/Modes/ModeServiceExtensions.ShouldRelight` (the lighting mode relights): one place for
  rules that the manager and Editor both had (`ShowWarning` and `SendMessage`; the two `ShouldRelight`).
- `TombEditor/Composition/LevelDocumentSlot.cs` (scoped): holds the session's `ILevelDocument`. The editor binds itself
  when it takes a session, before it resolves the history. It is a slot and not a factory registration, because the
  scope would dispose an Editor that a factory returned.
- `AddTombEditorUndo()` (`TombEditor/Composition/TombEditorUndoServiceCollectionExtensions.cs`): `LegacyUndoTexts`
  (singleton), `LevelDocumentSlot` and `EditorUndoManager` (scoped), all `TryAdd`. Called by `AddTombEditor` and by
  the editor's own small container.
- `TombEditor/Editor.Forwarding.cs`: forwarders `UndoManager` (the session's history, null before the first level),
  `UpdateLevelSettingsWithUndo`, `EnsureNoResourceChangePending` (true before the first level) and
  `BeginResourceChange` (throws before the first level, as it did on a null level); the bridge raises
  `UndoStackChangedEvent` on `UndoStackChangedMessage`, and once more for the new history when the editor takes the
  session of a new level, after the legacy events of the object and the picks.
- `TombEditor/Editor.cs`: implements `ILevelDocument`; the `UndoManager` property, `UndoStackChanged()`, the resource
  guard and `UpdateLevelSettingsWithUndo` are gone; the `Level` setter no longer clears the history (the old
  session's history ends with its scope); the constructor and `Dispose` no longer make or dispose a manager.
- `TombEditorUndoContributor` (IDEKit/Toolkit bridge of edit.undo, edit.redo, edit.undo-own): rebinds to the bridge of
  the current history when it asks for it (it already did, through `GetBridge`), and takes the shared
  `LegacyUndoTexts`, so a new history names its steps in the interface language from its first step.
- `ObjectServices`: `LuaNamesUndoInstance.GenerateMissing` takes the manager.
- Tests (Linux, real messenger): `Tests/TombEditor.Core.Tests/Undo/UndoBlocksTests.cs` (3 methods),
  `NotificationServiceTests.NotifyOrClear_PostsAText_AndClearsForAnEmptyOne`,
  `ModeServiceTests.RoomsAreRelitAtOnce_OnlyInTheLightingMode`.
- Tests (Windows parity, `Tests/TombEditor.Tests/EditorForwardingTests.cs`, 4 new): the editor's history is the
  session's and each change is announced once and raises the legacy event once; a block and its end are announced; a
  new level has a history of its own, the old one ends and sends nothing, and the legacy event follows the ones of the
  picks; an undo restores the selection through the session, so the selection is announced. They load WindowsBase and
  are added to `Tools/CloudSession/linux-test-baseline.txt`.

## Lifetimes, and why

- Undo history: level session (scoped). Section 4 puts it in the session column: the steps hold rooms and objects of
  one level, and the `Level` setter cleared them for every new level. Now the history dies with its session; the old
  manager is disposed when the old scope ends (after the new session is current and announced).
- Undo blocks and the count of background resource changes: with the history (session). Both guard the steps of the
  history they belong to.
- `LegacyUndoTexts`: app-wide singleton. It is the localized texts of the step names, which outlive a level.
- `LevelDocumentSlot`: session; it only carries the document for the services of that session.
- At exit the level session host is disposed after the command host and the contributor (it was made before them),
  so the clear of the last history reaches no live listener.

## Behaviour changes (intended or accepted)

- The legacy `UndoStackChangedEvent` of a level change now comes after the events of the object and the picks (it came
  before them). This is the order that the `NewLevel` golden holds (`SelectedTexturesChangedEvent`,
  `UndoStackChangedEvent`, `LevelChangedEvent`).
- An agent `run_batch` that runs `level.new` or `level.open` and then more commands records the later commands as
  steps of their own ("Agent: <title>" per run): the batch belonged to the history of the old level, which ended.
  Pushes after a level change within one command go to the new history as steps of their own (no command does this).
- Undo blocks (an open event set editor, a background texture reload) and the resource guard no longer carry across a
  level change: they belonged to the old level's history. A block released later releases only the old history.
- A push into a history whose session ended is dropped (it named rooms of a level that is gone).
- An object restored by undo is selected through the selection service, which skips the editor's check that the
  object is in the level (it always is after the restore).
- Two editors on one session host share one history (only tests do this). An editor with its own small container
  does not dispose its session's history; the undo depth subscription stays until the container ends.

## Tests run on Linux

- Full solution build: 0 errors. No new warnings in the touched files (the remaining nullable warnings of
  `RoomUndoInstances.cs` and the CS8632 of `Editor.cs` are on lines this change did not touch).
- `TombEditor.Core.Tests`: 292 passed, 49 skipped (Vulkan), 0 failed, ratchets included (no ceiling changed: the
  ambient-access and god-file counts did not drop below their ceilings).
- `TombEditor.Tests` through `run-tests-linux.sh --new`: only the 4 new `EditorForwardingTests` methods were new
  failures (WindowsBase), now in the baseline.
- `TombLib.Tests` RepositoryHygiene and Architecture: 21 passed.
- After the review fixes (ILevelDocument over IEditorChanges, the two shared helpers): full build 0 errors again and
  `TombEditor.Core.Tests` 292 passed, 49 skipped, 0 failed (the two new helper tests included).

## Check on Windows

Tools: Git and the .NET 10 SDK x64; a GPU driver with Vulkan 1.1 to start the editor.

- Run `Tests/TombEditor.Tests` `EditorForwardingTests` (all; the 4 new methods were written on Linux and never run).
- Run the characterization goldens without `TE_UPDATE_GOLDENS` (`Characterization/*`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`): no golden may change,
  in particular `NewLevel` and every undo round trip. A difference is a bug of this change: report it, do not
  regenerate.
- Run `Undo/*` (`AgentUndoTests`, `LegacyUndoBridgeTests`, `LegacyUndoBridgeBatchTests`, `UndoBridgeHostTests`,
  `UndoStackEventTests`, `ResourceUndoTests`, `LevelSettingsUndoTests`, `EventSetUndoTests` and the rest),
  `RoomStructureUndo/*`, `Composition/*` (the Debug container validates `EditorUndoManager` as a scoped service;
  `AgentSessionQueryTests`), `Surfaces/*` and `Agent/*`.
- By hand: see docs/windows-checks.md, "Undo history per level session".

## Left out, and why

- `ILevelDocument` and `LevelDocumentSlot` are left for slice J: Editor implements the interface with the change notices
  and the relight that only it has (through `IEditorChanges`) and the apply of level settings. When those move to
  services, the manager takes them and the slot goes.
- Callers stay on the Editor forwarders: `UndoManager` (about 130 uses in 35 files, 41 in `EditorActions.cs`),
  `UpdateLevelSettingsWithUndo` (17 in 7 files), `EnsureNoResourceChangePending` (15 in 5) and `BeginResourceChange`
  (7 in 3). Most are in `Command.cs`, `EditorActions.cs` and command groups over `EditorAccessor`; they move with the
  GF lanes and with the rigs that build editors over the container's services (as for slice D).
- The undo instances still call static `EditorActions` (delete, move, relight of rooms and objects), which reach
  `Editor.Instance`; they move with `EditorActions`.
- The background reload of the level settings watcher still ends through the editor (`StopReloading` in the `Level`
  setter).

## Library candidates (IDEKit)

None: the history is the Toolkit undo that IDEKit already provides; the messenger is CommunityToolkit.Mvvm and the
registration is Microsoft.Extensions.DependencyInjection.
