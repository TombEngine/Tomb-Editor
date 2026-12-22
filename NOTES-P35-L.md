# P35-L: background work moves off Editor (slice L: statistics and autosave)

Item: docs/editor-state.md section 5 step 8, row L, following the checklist of section 5 and the pattern of P35-BC, P35-D,
P35-EF and P35-I. Branch `agents/P35-L`, cut from `b12bd16e5`. No agent command was added or changed, no command id or
schema changed and no agent-facing text changed, so the agent references were not regenerated.

## What was built

Statistics:
- `TombLib/TombLib.Data/LevelData/Analysis/Statistics/ObjectCounts.cs` (namespace `TombLib.LevelData.Analysis.Statistics`):
  an immutable record of the objects of a room that count against the engine limits, with `Of(Room, TRVersion.Game)`
  and `+`. The rules are the ones the editor used: AI objects are no moveables, lights that are off are not counted,
  dynamic lights are the enabled non-effect lights that light moveables, flyby cameras are not cameras, triggers are
  the trigger sector objects. Pure level analysis (docs/tomblib-architecture.md section 7), reusable by an agent query.
- `TombEditor.Core/Statistics/` (namespace `TombEditor.Statistics`, no WPF, no Editor):
  - `LevelStatistics`: immutable record (room count, `ObjectCounts` of the level and of the selected room, vertices and
    faces of the selected room, `CompiledLevelCounts?` of the last compile); `Empty`.
  - `CompiledLevelCounts(Boxes, Overlaps, TextureInfos)`.
  - `LevelStatisticsChangedMessage(Previous, Current)`.
  - `ILevelStatistics` (`Current`, `Recount`, `RecountRoom(Room)`, `CompilationCompleted(CompiledLevelCounts)`) and
    `LevelStatisticsService`: a request takes, on the UI thread, a snapshot of what the count reads (the array of the
    rooms of the level, the selected room, the game version, the last compile and the statistics before); the count
    runs on the pool (`Task.Run`) and the result is announced back on the thread of the request (the await returns to
    the UI thread's synchronization context). Requests made while a count runs are merged (whole level unless all were
    of the selected room; announced if any asked for it) and run once after it, with a new snapshot. A count that meets
    a concurrent change of the objects is logged and announces nothing, as before; the change asks for another count.
    It counts when its session starts and on `RoomSelectionChangedMessage`; it sends nothing once its session ended.
  - `AddTombEditorStatistics()` in `TombEditorCoreServiceCollectionExtensions` (`TryAddScoped`), called by
    `AddTombEditorState`, so the program's container and the editor's own small container both have it.
  - `TombEditor.Core` now references `TombLib.Compilers` for `RoomGeometryStatistics.GetGeometryStatistics` (the count
    of the vertices and faces of a room), which the editor already used. Core is part of the application, and the
    applications are the projects that reference the compilers (docs/tomblib.md); the TombLib project graph is
    unchanged.
- `TombEditor/Statistics.cs` (`StatisticSummary`, `Statistics`, mutable with public fields) is deleted; the statistics
  bar (`StatisticsBarViewModel`) reads `LevelStatistics` and `ObjectCounts` and builds the same runs and warnings.

Autosave:
- `TombEditor.Core/AutoSave/` (namespace `TombEditor.AutoSave`): `AutoSaveCompletedMessage(FileName, Time, Error)`,
  `AutoSaveOptions` (the naming and cleanup settings, read on the UI thread) and `AutoSaveBackups.Write` (the backup
  file name beside the level file or in the untitled folder, the write, and the deletion of the oldest backups of that
  level beyond the count: the code that was inside the old timer thread, unchanged).
- `TombEditor/LevelAutoSave.cs` is an app-wide service: `LevelAutoSave(ILevelSessionHost, ISettings, IMessenger)`,
  registered by `AddTombEditorAutoSave()` (`TryAddSingleton`, called by `AddTombEditor`). It saves the level of the
  current session. It follows its two settings (`GeneralSettings.AutoSaveEnabled` and `AutoSaveIntervalSeconds`)
  through `ISettings.Subscribe`, as `EditorUndoManager` follows the undo depth; the change notices of the settings run
  on the UI thread (the `post` hook of the settings host). `Attach(editor)` (the editor as `IEditorChanges` and
  `ILevelContext`) subscribes to the legacy hub for the unsaved-change notices only: `IEditorEventCausesUnsavedChanges`
  starts the timer, as the internal handler did; the unsaved flag is read through `ILevelContext.HasUnsavedChanges`. `Program` attaches it right
  after it makes the editor and detaches it before the editor is disposed. The finished backup is announced on the UI
  thread with `AutoSaveCompletedMessage` (the backup thread waits for it, as `RaiseEvent` made it wait).

Editor:
- `Editor.cs` loses `Stats`, the statistics task and its pending flags, `UpdateLevelStatistics` (about 150 lines),
  `AutoSaveCompleted`, the `_autoSave` field and its construction, settings, trigger and dispose. The internal handler
  calls `RecountStatistics(obj)` after the repair of the room selection.
- `Editor.Forwarding.cs`: `Stats` forwards to the session's `ILevelStatistics.Current` (`LevelStatistics.Empty` before
  the first level); `_statistics` is bound in `TakeSession`; `RecountStatistics` maps the legacy notices that the
  internal handler reacted to (objects, merged statics, imported geometries, wads, textures, game version,
  configuration, room list: whole level; room geometry, textures, properties: the selected room; compile completed:
  the compile counts); the bridge raises `StatisticsChangedEvent` on `LevelStatisticsChangedMessage` and
  `AutosaveEvent` on `AutoSaveCompletedMessage`.

## Lifetimes, and why

- Statistics: level session (scoped). They count one level, the counts of the last compile belong to that level (the
  `Level` setter reset them for every level), and a count that ends after its level was closed must be dropped. The
  session's scope disposes the service, which unregisters and drops late results.
- Autosave: app-wide singleton (section 4 of docs/editor-state.md). The timer and its phase outlive a level, and it
  saves whatever level is current when it fires. It is disposed with the root at exit; the editor is detached first.

## Behaviour to know

- Order: the statistics reactions to the legacy notices stay in the internal handler, which runs before the views. The
  reaction to a change of the selected rooms is now the service's own recipient of `RoomSelectionChangedMessage`; it
  is registered after the editor, so its request comes after the legacy views heard the room change instead of before.
  The count is asynchronous and reads the selection when it is asked for, so the counts and their announcement are the
  same. The autosave subscribes to the hub when the program attaches it, after the internal handler and before the
  views, where its calls in the internal handler were.
- A new level is counted when its session starts (inside the `Level` setter, before `LevelChangedEvent`), from the
  same state the old handler counted at `LevelChangedEvent`. Between `LevelChangedEvent` and the end of that first
  count, `Editor.Stats` reads the empty statistics of the new session; it used to read the numbers of the old level.
- A count of the selected room alone copies the statistics before and changes the vertices and faces; it used to
  change the published object in place on the pool thread while the bar could read it.
- Requests merged while a count runs keep the announce of a compile; the old pending flag kept only the "selected room
  alone" part.
- The autosave timer starts when the program attaches the editor, which it does right after the editor is made; it
  used to start from the change notices of the first level inside the editor's constructor. An editor made without the
  program (tests, Tools/ViewRender) has no autosave and makes no timer.
- The autosave applies its settings only when one of its two settings changes. It used to apply them at every
  `ConfigurationChangedEvent` (a layout or toolbar change, a view option, any setting), and applying them sets the
  interval of the timer, which starts its wait again: a user who kept changing view options could put the backup off
  for ever. Now only a change of the switch or of the interval starts the wait again.
- No golden changes: the characterization fixtures use `TestSettings.Quiet()` (statistics bar hidden, autosave off) and
  no golden holds `StatisticsChangedEvent` or `AutosaveEvent`.

## Tests

Ran on Linux:
- Full solution build: 0 errors; no warning in the touched files (the CS8632 of `Editor.cs` line 545 is older).
- `TombEditor.Core.Tests`: 309 passed, 49 skipped (Vulkan), 0 failed, ratchets included (no ambient-access or
  god-file count changed: `Command.cs` and `EditorActions.cs` are untouched, no `Editor.Instance` or `EditorAccessor`
  use was added or removed). New: `Statistics/LevelStatisticsServiceTests` (7 methods: counted at session start and
  announced on the requesting thread; nothing while the bar is hidden; equal counts not announced but a count of the
  selected room is; requests during a count merged into one with the level as it is then; compile counts kept and
  announced, a new level without them; a change of the selected rooms counts the new room; an ended session announces
  nothing) and `AutoSave/AutoSaveBackupsTests` (5 cases: names with the date last and first, the untitled folder is
  made, cleanup deletes only the oldest backups of the level). Ran three times, stable.
- `TombLib.Tests`: `LevelData/Analysis/Statistics/ObjectCountsTests` (2), RepositoryHygiene and Architecture: 23
  passed.
- `TombEditor.Tests` through `run-tests-linux.sh --new`: the only new failures are the 4 new `EditorForwardingTests`
  methods (WindowsBase does not load on Linux); they are added to `Tools/CloudSession/linux-test-baseline.txt`.

Need Windows: everything in `TombEditor.Tests` that loads WPF.

## Check on Windows

Tools: Git and the .NET 10 SDK x64; a GPU driver with Vulkan 1.1 to start the editor.

- Run `EditorForwardingTests` (all; the 4 new methods were written on Linux and never run).
- Run the characterization goldens without `TE_UPDATE_GOLDENS` (`Characterization/*`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`): no golden may change.
  A difference is a bug of this change: report it, do not regenerate.
- Run `Composition/*` (the Debug container validates `LevelAutoSave` and the scoped `ILevelStatistics`),
  `Surfaces/CommandStateRelayTests`, `Theming/StatusBarViewThemeTests` and `BatchBuild/*`.
- By hand: docs/windows-checks.md, "Statistics and autosave off the editor (P35-L)".

## Review fixes

- Review finding (should): the autosave heard `ConfigurationChangedEvent` on the legacy hub to apply its settings,
  which section 6 of docs/editor-state.md forbids for new code and which restarted the wait at every configuration
  notice. Fixed: it follows its two settings through `ISettings.Subscribe` (the per-setting form of the
  `SettingChanged` that `SectorColoringManager` filters; the one `EditorUndoManager` uses for the undo depth) and the
  `ConfigurationChangedEvent` branch is gone. The unsaved-change notice stays on the hub: its message belongs to the J
  lane (`agents/P35-J1` defines `UnsavedChangesChangedMessage` in `TombEditor.Documents`, sent by its
  `ILevelDocument`), and defining a second message for the same notice here would give two messages for one change
  once both lanes merge. When J is merged, the autosave registers for that message and `Attach` goes (see "What is
  left").
- Review nit: the test rig `TemporaryFolder` of `AutoSaveBackupsTests` is one more copy of a temporary-folder helper.
  Not unified here (it touches five test projects, outside this item); the copies, for a later cleanup that moves one
  helper into `Tests/Shared/` and links it: `Tests/TombLib.Theming.Wpf.Tests/Support/TempFolder.cs`, and private ones
  in `Tests/TombEditor.Core.Tests/AutoSave/AutoSaveBackupsTests.cs`, `Tests/TombIDE.Tests/Hosting/IdeSettingsThemeStoreTests.cs`,
  `Tests/WadTool.Tests/WadToolSettingsTests.cs`, `WadToolAgentSwitchTests.cs`, `WadToolUndoSafetyTests.cs`,
  `WadToolKeyBindingTests.cs` and `Tests/SoundTool.Tests/SoundToolSettingsTests.cs`.
- No test for the settings follow of `LevelAutoSave`: the class lives in the WPF project with a `DispatcherTimer` and
  shows no state, so it could only be checked on Windows through a pumped dispatcher and the user data folder; it is
  a hand check in docs/windows-checks.md (P35-L) instead.

## What is left

- The statistics and the autosave still hear the change notices of slice J on the legacy hub (the statistics through
  `RecountStatistics` in the internal handler, the autosave, for the unsaved-change notices only, through `Attach`),
  and the autosave reads the unsaved flag through `ILevelContext`. When J sends messages for the change notices and
  the unsaved flag (`UnsavedChangesChangedMessage` on `agents/P35-J1`), both subscribe to them, `RecountStatistics`
  goes, and the autosave needs no attach.
- `Editor.Stats` is a forwarder for the statistics bar, which still takes the editor (`new
  StatisticsBarViewModel(Editor.Instance)` in its view); it goes when the bar gets its view model from a session
  factory. `StatisticsChangedEvent` and `AutosaveEvent` stay as bridged legacy events for the status bars, the main
  window and `CommandStateRelayTests`.
- `LevelAutoSave.cs` stays at the root of `TombEditor` (a move is a commit of its own).

## Library candidates (IDEKit)

None: the messenger is CommunityToolkit.Mvvm, the registration is Microsoft.Extensions.DependencyInjection and the
marshalling is the platform's synchronization context and dispatcher.
