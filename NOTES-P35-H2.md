# P35-H2: Tomb Editor settings part 2 (slice H, part 2 of 2)

Every reader of the old `Configuration` object now reads `ISettings`; the Options dialog keeps its look and is bound
to the settings; `Configuration`, `ConfigurationForwarder`, `ConfigurationSync`, `ConfigurationSettingsBridge`,
`IEditorConfiguration` and the copy of the recent files are deleted. Branch `agents/P35-H2`, from aeebe1902.

## What moved (one commit per group)

1. Window placement (d0474c802). `IWindowPlacementStore` and `StoredWindowPlacement` in TombLib.WPF;
   `TombEditor/Settings/SettingsWindowPlacementStore.cs` keeps the places in `UiStateSettings.WindowPlacements`
   (`Remember(window, settings, name)`). `WindowConfiguration`, `DialogPlacement` and `MaterialEditorDialog` take a
   store; 17 dialogs and the main window use it. WadTool keeps its own configuration through
   `ConfigurationWindowPlacementStore`.
2. 3D view (609d61be7). `SettingsSnapshot<T>` (TombLib.Workbench) rebuilds a value lazily after a change, so no
   frame calls `ISettings.Get`. `Panel3DSettings` and `ObjectBrushSettings` are the snapshots of the view and the
   brush; `ViewColorScheme` (Core) builds the `ColorScheme` from `ThemeSettings.ViewColors`. The gizmo, the object
   brush, `SectorColoringManager` (it subscribes to the view colors) and Panel3D read them.
3. 2D map and panels (6427af250). Map2D, DepthBar, Panel2DGrid (`SectorTileRenderer.PaintSectorTile` takes the
   `ColorScheme` and the portal probe flag), EditorItemPreview (cached), the texture map, palette, item browser,
   imported geometry browser, trigger list, sector options, content browser and texture panel.
4. Commands and actions (97dd5100c). Only the configuration reads and writes of `Command.cs` and `EditorActions.cs`
   changed (line counts unchanged). The view toggles write `ViewportSettings.*`; the toolbar flags are
   `SettingDescriptor<bool>` (`ToolbarButtonSpec.Flag`); the command services, `LegacyCommandStates`, undo and level
   settings read the settings.
5. Shell (d534fa458). The layouts of `MainWindow` work on `LayoutState` records (`CurrentLayout`, `SavedLayouts`,
   `ActiveLayoutName`); the toolbar, statistics bar, toolbar layout dialog and `Program` (theme store, custom colors,
   multiple instances, logging, open last project) read the settings.
6. Editor.cs (ec4d54d95). Undo depth: `EditorUndoManager` subscribes to `GeneralSettings.UndoDepth`. Autosave:
   `LevelAutoSave` owns the timer. Last tool per mode: `LastToolPerMode` (Core). The level-settings watcher stays in
   Editor and reads `ReloadFilesAutomaticallyWhenChanged` (it belongs to slice J, the level document).
7. Options dialog (771c2ca5c, keyed by descriptor in the review fixes). Same view, same schema. Each `OptionItem`
   names its `SettingDescriptor` (`OptionItem.Setting`); a color of the view is found by its descriptor in
   `ThemeSettings.ViewColors`, which also gives the field of `ColorScheme` that a preset is read from. A commit goes
   through `SettingsCommit.WriteAsync` (Core): changed values are written, values at their default are removed,
   refused values are skipped and logged, and a write that fails is shown to the user. Page defaults read the
   defaults of the descriptors; the color presets come from the static fields of `ColorScheme`.
8. Remaining readers (1ba873f07): event set editor, texture remap, sprite and wad previews, imported geometry list.
   Then the deletion (79af07129): `Editor` loses `Configuration` and its constructor parameter; `SettingsFileWatcher`
   reloads the settings files (`TombEditorSettingsHost.ReloadAsync`) and, when that changed a setting, raises
   `ConfigurationChange(true, true, true)` on the editor after the notices;
   `RecentLevelFiles` takes `ISettings` and writes `UiStateSettings.RecentLevelFiles` directly (at most 10, newest
   first); the old list of the application settings (`RecentProjects`) is passed to the import of the old XML, once.
   `Program` finds the settings folder itself (`SuiteDataMigration.EnsureMigrated`, `TombEditorSettingsFiles.ForUser`).

## Behaviour to know

- Same defaults and persisted values: `TombEditorSettingsCatalogTests.TheDefaults_AreTheDefaultsOfTheConfiguration`
  holds every descriptor default against the frozen shape of the old configuration (`LegacyConfigurationShape`),
  read by `ConfigurationShapeReader` (test infrastructure; it is the old forwarder's read side).
- `ConfigurationChangedEvent` is no longer raised for every settings write. It is raised where the legacy code raised
  it (toggles, Options commit, layout switch, texture tile size, the Map2D hint) and after a reload of the files from
  disk that changed a setting. The files change after every write of the editor itself (the write-behind store writes
  them a moment later); that reload changes nothing and raises nothing. Views that cache a setting refresh on that
  event or subscribe to the setting.
- The intermediate commits 2-7 are consistent only at the tip: until commit 8, the bridge applied settings to the old
  object, and writers still on the old object reached the settings only at a theme switch or at exit.
- Two tests were removed in group 6: `ARaiseCommandWithAStepHeightOfZeroDoesNothing_NoStepAndNoToast` and
  `TheCommandsThatTakeTheStepHeightOfTheEditorDoNothingForAStepHeightOfZero_NoStepNoToastAndNoException`. The step
  height setting has the range 1..1024, so a step height of zero cannot be set any more.
- The test `LayoutConfigurationTests` covered `NamedLayout` (deleted with `Configuration.cs`); the import of saved
  layouts is covered by the reader tests. `LegacyConfigurationShapeTests` compared the shape with `Configuration.cs`
  and was deleted with it; the shape is frozen now.
- Goldens touched: `Tests/TombEditor.Tests/Characterization/Goldens/CommandCatalog.txt` (mechanical rename: the
  toolbar flags `flag Rendering3D_X` became the setting ids `flag viewport.x`). The command goldens keep their text:
  `CommandRunner.SnapshotSettings` names the settings by the old property names.
- `Tools/ViewRender` resolves `ISettings` for a view model instead of `Configuration`.

## What is left

- `Editor.Settings` is a forwarding member for the legacy callers; new code takes `ISettings` by injection.
- `ConfigurationChange` and `ConfigurationChangedEvent` stay on Editor as the legacy notice of a change; they go with
  the event hub (slice M).
- The level-settings file watcher is still in Editor (slice J).
- The Options dialog keeps its own window and is not rebound to the workbench Options window
  (`TombLib.Workbench.Wpf/Options`). See "Review fixes".

## Tests

Ran on Linux:
- Full solution build: 0 errors, no new warnings in the touched files.
- `TombEditor.Core.Tests`: 234 passed, 49 skipped, 0 failed (the ratchets, the settings, `SettingsCommitTests`,
  `LastToolPerModeTests`, `ViewColorSchemeTests`, the XML import tests).
- `TombLib.Workbench.Tests`: no failure outside the Linux baseline (`SettingsSnapshotTests` passes).
- `TombLib.Tests` RepositoryHygiene and Architecture: 17 passed.
- `TombEditor.Tests`: no failure outside the Linux baseline except the WindowsBase load failures of data rows added
  after the baseline (DetachCeilingHalves, DetachFloorHalves, JoinCeilingHalves, JoinFloorHalves, WidenHalfSelection,
  geometry.detach-halves): WindowsBase does not load on Linux, as for the rest of the baseline.

Need Windows: everything in `TombEditor.Tests` that loads WPF (goldens, surfaces, Options, hotkeys, composition).

## Check on Windows

- `Characterization/CommandEffectsTests` without `TE_UPDATE_GOLDENS`: no golden may change.
- `Characterization/CommandCatalogTests` against `CommandCatalog.txt`.
- `Surfaces/*`, `Theming/OptionsThemePickerTests`, `KeyBindings/*`, `Characterization/HotkeyLoaderTests`,
  `Characterization/HotkeyMigrationTests`, `Composition/*`, `EditorForwardingTests`, `LevelViewportTests`,
  `EraserBrushUndoTests`.
- By hand: the old XML import with an old recent files list, the Options dialog on every page (Apply, OK, Page
  defaults, a color preset), window places, layouts, the 3D view toggles and object brush, autosave, undo depth, the
  last tool per mode, recent files (open, clear, missing file, open last project), the settings file watcher, the
  custom colors of the color picker. The steps are in docs/windows-checks.md, "slice H part 2".

## Library candidates (IDEKit)

- `SettingsSnapshot<T>`, `WriteBehindSettingsStore`, `CachedSettings` and `MemorySettingsStore` (TombLib.Workbench).
- `IWindowPlacementStore` and `StoredWindowPlacement` (TombLib.WPF).
- `SettingsCommit` (write a dialog's values: changed set, defaults removed, refused skipped) has nothing specific to
  Tomb Editor and could sit beside `ISettings`.

## Review fixes

- Settings file watcher reacted to the editor's own writes (blocking): confirmed. Every write ends with a background
  write of a settings file, the watcher reloaded it and always raised `ConfigurationChange(true, true, true)`, which
  rebuilt the toolbar and, through `Editor_EditorEventRaised`, put the last geometry or face edit tool back, so in
  object placement mode a brush slider switched the brush tool away. Fixed: `TombEditorSettingsHost.ReloadAsync`
  (Core) reloads and returns whether a setting changed, and the watcher raises the change only then. The host marks
  the flow of the reload (an `AsyncLocal` in its post hook, which the settings call on the flow that made the
  change), so a write of the editor made while the files are read is not counted as a change of the reload. Tests:
  `TombEditorSettingsHostTests.AReloadAfterAWriteOfTheEditor_ChangesNothingAndAnnouncesNothing` and
  `AReloadAfterAnEditOutsideTheEditor_ChangesTheSetting_AndAnnouncesItOnce`; the brush check is in
  docs/windows-checks.md. Known limit: when a write of the editor meets a file that another program changed, the store
  reloads that file inside the write; those changes get their notices but no `ConfigurationChange`, as the watcher's
  own reload then finds nothing new.
- Options dialog keyed by the old property names (should): confirmed. `OptionItem.ConfigName` is replaced by
  `OptionItem.Setting` (the descriptor), and the schema passes descriptors, so the dialog no longer reads
  `LegacyConfigurationMap`; that map serves only the one-time XML import and the test readers of the old shape. The
  HTML color paths that only the old string colors needed are gone, and so is the pass that dropped options with no
  setting (every option has one at compile time). `OptionsThemePickerTests` now compares the color rows with
  `ThemeSettings.ViewColors`; `NoTabHasTheBrightnessOrTheButtonHighlight` is deleted, as no setting of that name
  exists any more to be shown.
  The rebind to the workbench Options window that the part 1 notes planned is not done here. That window builds its
  rows from the descriptors (titles, categories), while this dialog's rows use the localized `Opt_*` texts and four
  rows whose models keep their own state (the theme picker with its live preview, the color presets, the file types,
  the agents), each of which would become a custom page. The rebind changes the look and every label of the dialog,
  which can only be checked on Windows, so it is a change of its own; the item only needed the dialog bound to the
  settings, which it now is, by descriptor.
- The Options commit dropped its result (nit): fixed. Skipped values are logged; a failed write is logged and shown
  with the agent failure in one message.
- `EditorUndoManager` kept its undo depth subscription forever (nit): fixed. The manager keeps the subscription and
  disposes it; `Editor.Dispose` disposes the manager.
- Ran on Linux after the fixes: full solution build (0 errors), `TombEditor.Core.Tests` (236 passed, 49 skipped, 0
  failed, ratchets included), `TombLib.Tests` RepositoryHygiene and Architecture (17 passed). Need Windows:
  `Theming/OptionsThemePickerTests` and the Options and watcher checks of docs/windows-checks.md.
