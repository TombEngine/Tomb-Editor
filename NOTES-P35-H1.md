# P35-H1: Tomb Editor settings on the workbench settings framework (slice H, part 1 of 2)

docs/editor-state.md section 5 step 4, first half: every setting of Tomb Editor is a descriptor, one app-wide
`ISettings` holds them, the old XML configuration is imported once, and a forwarder keeps today's `Configuration`
readers working unchanged. The readers themselves and the Options dialog move in part 2.

## What was built

TombLib.Workbench (shared):
- `Settings/RoutedSettingsStore.cs`: an `ISettingsStore` over several stores; an id goes to the first route that takes
  it (`SettingsStoreRoute.ForPrefix`), else to the main store. Reads ask the owning store only; a batch that touches a
  refused file writes nothing, and when a file fails its write (or the write is cancelled) after another file took its
  part, that part is written back as it was, so `ISettingsStore.SetValuesAsync` stays all-or-nothing; the result names a
  file that could not be put back. Lets one `SettingsService` keep the user settings and the UI state in two files.

TombEditor.Core/Settings (no WPF, namespace `TombEditor.Settings`):
- Descriptors (title, description, default, range or validation, editor hint), localized through
  `~TombEditor.Settings.<id>.Title/.Description` keys with English fallbacks:
  - user settings: `GeneralSettings` (editor, defaults of new levels, autosave, logging), `InterfaceSettings`,
    `ViewportSettings` (3D view), `GizmoSettings`, `ItemPreviewSettings`, `Map2DSettings`, `TextureMapSettings`,
    `NodeEditorSettings`;
  - theme: `ThemeSettings` (the theme id and the 27 view colours, stored as `#RRGGBB[AA]`);
  - UI state: `UiStateSettings`, ids `state.*`, category page `State` (hidden, like TombIDE's): window placements
    (typed `WindowPlacement` per window), current and saved layouts (`LayoutState`), active layout name, toolbar
    buttons, last tool per mode (`ToolState`), recent level files, geometry IO presets, colour picker custom colours,
    content browser tile width, texture map tile size, palette sampling, 2D map hint count, object brush options.
  - `TombEditorSettingsCatalog` lists them (`UserSettings`, `ThemeColors`, `UiState`, `All`).
- `TombEditorSettingsFiles`: `TombEditorSettings.json` (user settings and theme), `TombEditorState.json` (UI state),
  the old `TombEditorConfiguration.xml` and the import record `LegacyImport.txt`, all in the tool folder of the suite.
- `TombEditorSettingsHost`: loads both stores (off the calling thread), builds the `SettingsService` with a post action
  (notices on the UI thread), then runs the import. `AddTombEditorSettings` registers it with TryAdd
  (`TombEditorSettingsHost`, `ISettings`, `ISettingsRegistry`); `AddTombEditor` calls it, and the program registers the
  host that it started before the container, so nothing is started twice.
- Import (`LegacyConfigurationReader`, `LegacyConfigurationMap`, `LegacyConfigurationImporter`): reads the XML with
  XDocument and reproduces what XmlSerializer gave the earlier versions, value by value (XML booleans and numbers,
  white-space text read as empty, missing parts of a point at 0, colours with no alpha at their default, the last of a
  duplicated element, `xsi:nil`). Writes only the values that differ from the default and that the user has not set.
  Runs once: the record file marks it done; a file that is missing or not XML marks it done too; a write that fails
  leaves it for the next start. The XML file is only read, never written, moved or deleted.
- `ConfigurationForwarder`: binds every descriptor to a property of a configuration type by reflection (plain values,
  colours and custom colours of `UI_ColorScheme`, last tools, toolbar, layouts, `Window_Form*` parts); `Capture`,
  `Apply` (only what differs; gives a configuration that holds the shared `ColorScheme.Default` its own copy first) and
  `SaveAsync`/`SaveValuesAsync` (writes what differs from the file, removes values back at their default, skips values
  that fail validation).
- `ConfigurationSync`: keeps one configuration object and the settings in step. Notices of one batch are applied once
  through the post action, which is required and must run the call after the notices that are being raised now (the
  settings raise one notice per id with no end-of-batch marker); a notice whose value equals what the object and the
  settings last agreed on is ignored, so the echo of the program's own save never undoes a later change.

TombEditor (thin WPF side):
- `Settings/ConfigurationSettingsBridge.cs`: makes the `Configuration` that the editor holds for the whole run, fills
  it through `ConfigurationSync`, raises `ConfigurationChange(updateKeyboardShortcuts, updateLayout, toolbar?)` once
  per applied batch, saves when the program asks (theme switch, exit), copies the recent files of the application
  settings into `state.recentLevelFiles` on save, and watches both JSON files with the existing
  `FileSystemWatcherManager`, whose reload calls `ISettings.ReloadAsync`. The settings service gets
  `PostToApplication` (inline on the UI thread); the sync gets `DeferToApplication`, which always queues on the
  dispatcher at Background priority, so a reload that changes 27 colours raises one `ConfigurationChangedEvent`, as the
  old watcher did. The bridge does not subscribe to `EditorEventRaised`.
- `Settings/LegacyThemeChoice.cs`: the theme of an old file from `UI_ColorTheme` and the shipped
  `UI_FormColor_Brightness`, by the rule of `Configuration.MigrateLegacyBrightness`. `UI_WpfTheme` is not read: it was
  an intermediate key of the unshipped WPF builds, which get no migration. `Configuration.UI_WpfTheme`,
  `MigrateLegacyColorTheme` and `MigrateLegacyBrightness` predate this item and are now reached only by tests
  (`ColorThemeMigrationTests`, `ConfigurationSettingsTests`); they go when part 2 deletes `Configuration`.
- `Program.cs`: starts the host (the folder comes from `Configuration.GetDefaultPath()`, which still migrates an old
  install), builds the bridge, takes `configuration` from it, runs the key migration on the XML path, the theme picker
  saves through the bridge, the settings are saved after the main window closes. The start-time `SaveTry` is gone.
- `Editor.cs`: the XML watcher (`ConfigurationWatchedObj`, `_configurationWatcher`, `_configurationIsLoadedFromFile`)
  and the `SaveTry` in `Editor_EditorEventRaised` are removed. `MainWindow.OnClosed` no longer saves the XML.
  `Editor.Configuration` is get-only (the constructor sets it), and `IEditorConfiguration` has no setter: the one
  configuration object of the run is a rule the compiler enforces, so the bridge can never fill or save an object that
  the editor no longer reads. With the setter gone nothing raised `ConfigurationChangedEvent.Save` or passed
  `ConfigurationChange(save: true)`, so the flag and the parameter are removed too (Editor only loses members).
- Nothing in Tomb Editor writes the XML configuration any more.

Left out on purpose (dropped, not imported): `UI_Hotkeys` (the key bindings import it on their own,
`HotkeyMigrationStartup`), `ColorDialog_Position` and `GeometryIO_LastUsedAnimationPresetName` (no reader),
`NamedLayout.LegacyState` (WinForms docking state), `UI_WpfTheme` (unshipped key, ignored) and
`UI_FormColor_Brightness` (folded into the theme id). Renamed for the new ids: `Rendering3D_ShowFPS` is `viewport.showFps`, `Log_MinLevel` is the NLog level name
`log.minimumLevel`, and so on (`LegacyConfigurationMap`).

## Behaviour to know

- The default autosave name separator is one space. XmlSerializer writes it as a white-space element and reads it back
  as an empty text, so every earlier version ran with no separator from its second start on. The import keeps that
  (an empty separator); a new user starts with the space. The test that reads the defaults file says so.
- Colours are stored as hex bytes: every colour on the 1/255 grid (all that the old colour picker wrote) round-trips
  exactly; a hand-edited off-grid float is rounded to the nearest byte.
- The old program lost the whole file on one malformed value (InvalidOperationException, all defaults). The import
  skips only the malformed value, reports it in the log of the start, and keeps the rest.
- `ISettings.Get` deserializes the stored JSON on every call. Part 2 must not call it in hot paths (Panel3D per frame,
  map rendering): read once and keep the value through `Subscribe`.
- Saves happen where the XML was saved before: the theme switch and the end of the run (the `Configuration` setter,
  the third old save point, had no caller and is gone); the Options dialog still writes into `Configuration` and is
  saved at exit, as before.

## Tests (Linux)

- `Tests/TombLib.Workbench.Tests/Settings/RoutedSettingsStoreTests.cs`: routing, wrong-file ids, refused batch, a
  file that fails its write puts the other file back (changed value restored, new value removed), reload.
- `Tests/TombEditor.Core.Tests/Settings/`:
  - `Infrastructure/LegacyConfigurationShape.cs`: a copy of `TombEditor/Configuration.cs` (all properties with types
    and defaults, minus `UI_Hotkeys`) deriving from the real `ConfigurationBase`, so XmlSerializer reads the fixtures as
    the editor does; `LegacyConfigurationShapeTests` compares the two source files property by property.
  - Fixtures `Settings/Fixtures/`: `AllChanged.xml` (every property non-default, written by XmlSerializer, plus a
    `UI_Hotkeys` block), `Defaults.xml`, `Malformed.xml`, `Older.xml` (the old brightness, missing newer keys,
    a WinForms `State` layout), `NotXml.xml`. Written without a BOM (ASCII only); a test adds the BOM at run time.
  - `LegacyConfigurationReaderTests`: the oracle (reader == forwarder.Capture(XmlSerializer.Deserialize(file))) for
    every setting, every element accounted for, defaults, older file, malformed values, not XML, BOM, duplicates.
  - `LegacyConfigurationImporterTests`: full import equals the oracle and the XML is byte-identical afterwards; state in
    its own file; runs once even when the XML changes; no file; not XML; malformed; a value the user set is kept; a
    refused write is retried on the next start; restart reads back the same.
  - `TombEditorSettingsCatalogTests`: unique ids, State page, defaults valid, title and description keys, defaults equal
    the configuration defaults, forwarder covers every setting but the recent files, colour text round trip.
  - `ConfigurationForwarderTests`: save writes/removes, refused values skipped, the shared default scheme is never
    written, sync applies a file change once, own-save echo does not undo a later change, a write of three settings by
    other code reaches the configuration in one posted call and one `Applied`, DI registration and the program-started
    host.
- `Tests/TombEditor.Tests/Settings/ConfigurationSettingsTests.cs` (needs the WPF project; runs on Windows, and on Linux
  where TombEditor.Tests runs): the forwarder finds every property of the real `Configuration`, its defaults equal the
  descriptors, and `LegacyThemeChoice` gives what `MigrateLegacyBrightness` gave.
- `KeySwitchTests.TheProgramMigratesTheKeysAfterTheSettingsAndBeforeAnythingSaves_AndOnlyWhenItIsNoBatchRun` checks the
  new start order (renamed from the XML-rewrite test).

## Not verified

- The running editor: nothing was started on Linux. Start-up, the watcher reload, the theme switch and the save at
  exit are untested by hand.
- A real user's `TombEditorConfiguration.xml` (the fixtures are written by the same serializer, but a file from an old
  version in the wild was not available).

## Check on Windows

- Import of a real user's `TombEditorConfiguration.xml`: copy one (from an old install, with a changed layout, colours,
  window places and a non-default theme) into `%AppData%\TombEditor\TombEditor\`, delete `TombEditorSettings.json`,
  `TombEditorState.json` and `LegacyImport.txt`, start: every option in Options shows the old value, windows open where
  they were, the layout and toolboxes are restored, the theme is kept; the XML file is unchanged (compare its hash);
  `LegacyImport.txt` exists; the log of the start lists any skipped value. A second start does not import again.
- Start-up with no old file and no settings: defaults, no error, `LegacyImport.txt` written, no JSON written until a
  change is saved.
- Options dialog unchanged: open, change options on each page, OK; the editor applies them at once as before; close
  the editor; `TombEditorSettings.json` holds the changes; restart shows them.
- Watcher reload: with the editor open, edit `editor.undoDepth` or a `viewColors.*` value in `TombEditorSettings.json`
  and save; the editor applies it within a second or two (colours redraw); change several colours in one save and check
  (debugger or log) that one `ConfigurationChangedEvent` is raised; with two instances open, closing one makes
  the other pick up its changed values.
- Theme switch from the theme picker saves `theme.colorTheme`; restart keeps it.
- Recent files: open two levels, close the editor; `state.recentLevelFiles` in `TombEditorState.json` lists them.
- Run `Tests/TombEditor.Tests/Settings/ConfigurationSettingsTests`, `ColorThemeMigrationTests`, `KeyBindings/*`.

## Part 2 plan (move the readers, rebind Options)

84 files mention the configuration today (grep for `Configuration.<prefix>_`, `IEditorConfiguration` and
`WindowConfiguration`); grouped by kind, each group can move to `ISettings` + `Subscribe` on its own:
- Window placement (19 dialogs: BumpMaps, EventSetEditor + view model, FindTextures, FlybyCamera, FootStepSounds,
  ImportedGeometry, LevelSettings, Memo, Moveable, ReplaceObject, ResizeRoom, RoomProperties, Search, Sprite, Static,
  TextureRemap, Transform, Trigger, WadPreview): `WindowConfiguration` reads `Window_Form*` by
  reflection; replace with one helper over `UiStateSettings.WindowPlacements`.
- 3D view (Controls/Panel3D/*, 15 files, Features/Panel3D/*, Gizmo.cs, SectorColoringManager.cs): rendering, camera,
  mouse and colours; hot paths, so cache values and refresh through `Subscribe`.
- 2D map and sector panels (Features/Map2D/*, SectorOptionsPanel/*, PalettePanel/*, TexturePanel, WpfTextureMapView,
  EditorItemPreview, ItemBrowser, ImportedGeometryBrowser, ContentBrowser): view options and UI state.
- Commands and actions (Commands/*Services.cs, LegacyCommandStates, Command.cs, EditorActions.cs, Undo.cs,
  RoomUndoInstances.cs, Undo/LevelSettingsSnapshot.cs): behaviour flags (warnings, step height, autosave).
- Shell (MainWindow, Toolbar/*, ToolBarLayout, StatisticsBar, ToolboxViewModel, Program.cs): layouts, toolbar, last
  tools, theme.
- Editor.cs itself (undo depth, autosave timer, level-settings watcher, last tool per mode): move into the recipients of
  slice D and the autosave/watcher services.
- Options dialog: rebind to the workbench Options window over the registry (pages from the categories; the State page
  hidden), then delete `Configuration`, the forwarder, the sync and the bridge, and the copy of the recent files
  (`RecentLevelFiles` writes the setting directly).

## Library candidates (IDEKit)

None needed. `RoutedSettingsStore` went into TombLib.Workbench, where the settings framework lives.

## Review fixes

- Batching of the sync: confirmed (the inline post applied each id alone). Fixed with `DeferToApplication` and a
  required, documented `post`; the Core test now writes three settings in one batch and expects one call and one
  `Applied`.
- Replaceable configuration: confirmed (setter unused after construction, bridge saved its own object). Fixed by
  removing the setter, the save flag and the bridge's `EditorEventRaised` subscription.
- `UI_WpfTheme`: confirmed not on master; dropped from the import (resolver, fixture, data rows).
- Guards on non-nullable parameters removed (`ConfigurationSync`, the bridge).
- `RoutedSettingsStore` now rolls back; the unused `TombEditorSettingsHost.Store` is removed; stray blank line removed.
- The characterization runner printed `save=` for each `ConfigurationChangedEvent`; it no longer does. The 27 command
  goldens that held `ConfigurationChangedEvent keys=False layout=False save=False` lost the ` save=False` suffix by a
  mechanical replace, because `TE_UPDATE_GOLDENS=1` needs WPF and cannot run on Linux. On Windows, a run of
  `CommandEffectsTests` with `TE_UPDATE_GOLDENS=1` must leave the goldens unchanged.
- Run on Linux after the fixes: TombEditor.Core.Tests (128 passed, 49 skipped, 0 failed), TombLib.Workbench.Tests
  Settings (44 passed), TombEditor.Tests (no failure outside the baseline), TombLib.Tests RepositoryHygiene and
  Architecture (17 passed). Windows only: `ConfigurationSettingsTests` and the characterization tests.
