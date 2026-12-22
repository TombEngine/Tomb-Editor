# SoundTool and the shared UI (DarkUI.WPF, TombLib.WPF, TombLib.Theming.Wpf, TombLib.Icons)

## Verdict

Can ship after findings 1 and 2 are fixed (both small). Debt: **light** in SoundTool, Theming.Wpf and Icons, **light to medium** in DarkUI.WPF and TombLib.WPF.
The code is modern (Toolkit MVVM, DI, commands with ids, snapshots for undo) and well explained. What weighs is not old code but *parallel* code:
two message boxes, two settings stores that are copies, four ways to write a file safely, own versions of things that .NET 10 or a package in Libs/Nickelony has.
One error matters: the shared number box rounds data that the user only tabbed through.
Everything below comes from reading; nothing was built or run. "Proven" means the path was traced in the code.

## Findings

### Errors

**1. NumericUpDown rounds a value that nobody edited** - error, **serious**, proven, before the merge, risk low, effort S
- `DarkUI/DarkUI.WPF/CustomControls/NumericUpDown.cs:426` (`CommitText`), called by LostFocus (:423), Enter (:288 and again :398), arrow keys (:301-332), the wheel (:345) and the buttons (:383, :389).
- `CommitText` always parses the *displayed* text and assigns it to `Value`. If the format shows fewer digits than the value has, leaving the box writes the rounded number.
- Failing inputs:
  - Geometry import/export, preset "Metasequoia MQO Scale 1/1024" (`TombLib/TombLib.Data/GeometryIO/IOSettingsPresets.cs:59-61`, 0.0009765625) in a box with `F4` (`TombLib/TombLib.WPF/Views/GeometryIOSettingsWindow.xaml:57`): tab through Scale, it becomes 0.0010 (2.4 % too large) and the preset no longer matches.
  - A Lua float property of 0.125 with `F2` (`TombLib/TombLib.WPF/Views/LuaPropertyGridControl.xaml:48`; vectors :72,78,98,104,110; rotations with `F1` :130,136,142): click in, click out, the level or wad holds 0.13. A third decimal can never be entered: Enter commits 0.125, shows 0.13 and the second commit stores 0.13.
  - Fields with `DecimalPlaces="2"` (LightingView.xaml:154-231, FlybyCameraWindow.xaml:96-198, TransformWindow.xaml:57-113): the coerced display value goes to the source on focus loss. By the documented behaviour of two-way bindings; not run.
- Fix: the guard that the toolkit's own control has, `IDEKit/.../NumericUpDown.cs:760`: commit only when `TextBox.Text != FormatValue(Value)`. Add a test: value 1/1024 with F4, focus, leave, value unchanged. Consider `F3`/`F4` for Lua floats as well.

**2. A second start loses the file while an agent relay runs, or when the path has certain characters** - error, **serious**, proven (which process comes first depends on the start order), before the merge, risk low, effort S (M for the package)
- `TombLib/TombLib/Utils/SingleInstanceManagement.cs:18-62` (`Send`), :82 (`Catch`); callers `TombEditor/Program.cs:151`, `SoundTool/Program.cs:62`.
- `Send` picks the *first other process of the same name*, sends to its `MainWindowHandle` and returns true. `TombEditor.exe --mcp-relay` and `SoundTool.exe --mcp-relay` are such processes: they have no window (handle 0) and live as long as the agent. Input: an agent client is open and started its relay before the editor; double-click a .prj2. The message goes to window 0, the second process ends, nothing opens, no message.
- Also: the name is sent as ANSI (:45). A path with characters outside the system code page arrives with "?", `File.Exists` fails, nothing opens. On a multi-byte code page (Japanese, Chinese) even valid names are cut, because `ByteCount = filename.Length` (:46) counts characters.
- Also: the loop over `supportedExtensions` returns after the first entry (:31-36).
- Fix now: skip processes whose `MainWindowHandle` is 0, send UTF-16 with the byte count. Later: `Nickelony.Toolkit.SingleInstance`, which TombIDE uses already (docs/tomblib-architecture.md:220 leaves that to the owner).

**3. Saving a sound catalog can destroy the only copy** - error, **serious** but rare, proven, after, risk low, effort S
- `TombLib/TombLib.Data/Wad/WadSounds.cs:58` -> `TombLib/TombLib.Data/Utils/XmlUtils.cs:65-68` (`FileMode.Create`, then serialize into the file); reached from `SoundTool/ViewModels/MainViewModel.cs:185`.
- Input: disk full, a crash, or a sound name with a character that XML forbids (possible through the agent command that edits a sound). The old file is truncated before the first byte is safe.
- The same helper writes `BatchCompileList.cs:29`, `MaterialData.cs:130`, `Configuration.cs:116` and the geometry presets.
- Fix: serialize to memory in `WriteXmlFile(string, ...)`, then write with `AtomicFileWriter`. One place, the bytes stay the same.

**4. Custom geometry presets vanish without a word** - error, **serious** but rare, proven, after, risk low, effort S
- `TombLib/TombLib.WPF/Services/CustomGeometrySettingsPresetIOService.cs:22-29` (bare catch, empty list) and :44-47 (bare catch, false); `ViewModels/GeometryIOSettingsWindowViewModel.cs:231` (load), :403 and :424 (save), :498 (the false is ignored).
- Input: a preset file that is damaged or locked. The window shows only the built-in presets; saving one new preset then overwrites the file with that one. A failed save (folder read only) says nothing.
- Fix: log, set the unreadable file aside (as the settings stores do), show an error when a save fails.

**5. WadTreeView edits wads that should be read only** - error, minor, proven, after, risk low, effort S
- `TombLib/TombLib.WPF/CustomControls/WadTreeView.xaml.cs:52,83`: `ReadOnly` locks only the notes, not `comboGameVersion` (:358-363). The Tomb Editor preview does not set it at all (`TombEditor/Features/Dialogs/WadPreview/WadPreviewWindow.xaml:29-32`), and WadTool sets it to false for the source wad (`WadTool/MainWindow.xaml.cs:114`), which is never saved.
- Input: Level Settings, preview a wad, change its game version: the wad object *of the level* changes, also when Level Settings is then cancelled (the clone of the row shares the wad, `ReferencedWad.cs:87`). Object names, `WadValidator.cs:58` and the version warning of the settings (`LevelSettingsRows.cs:134`) use the wrong version until the wad is reloaded.
- Fix: `ReadOnly` also disables the combo box; set it in the preview and for the source tree.

**6. Undo overwrites a sound in a catalog with duplicate ids** - error, minor, proven, after, risk low, effort S
- `SoundTool/ViewModels/MainViewModel.Undo.cs:153`: snapshots are matched by the first sound with the id. `WadSounds.ReadFromXml` keeps duplicates. Sounds [5a, 5b]: any undo writes 5b into 5a's object, and one of the two is lost at the next save.
- The shipped catalogs have no duplicates (checked with a script), so only hand-made files are hit. Fix: match by position among equal ids, or tell the user about duplicates on load.

**7. A sound file that cannot be read opens silently as nothing** - error, minor, proven, after, risk low, effort S
- `SoundTool/ViewModels/MainViewModel.cs:143` drops the `false` of `TryLoad`; `WadSounds.cs:336` catches everything for .txt, and :228 opens with `FileShare.None`, so a file open in an editor fails. The agent path reports it (:158). Fix: the same check in `Open`.
- Same family: `FindNext` (:420) says nothing when no sound matches; `SoundTool/Program.cs:159` accepts .xml and .txt on the command line but not .sfx, which Open does.

**8. The sample folders are searched again on every keystroke** - error (speed), minor, proven, after, risk low, effort S
- `SoundTool/ViewModels/MainViewModel.cs:762-765` -> :792 `GetRecursiveListOfSoundPaths()` (`LevelSettings.cs:319`). With a reference project, every letter in Name and every step of a number box walks all sound folders on the UI thread. On a network drive or a large folder the window stutters.
- Fix: resolve only when the samples, the selection or the reference change; keep the folder list with the reference level.

**9. Stop does not stop a rewound sound** - error, minor, suspected (needs one run; it rests on NAudio posting `PlaybackStopped` later), after, risk low, effort S
- `TombLib/TombLib/Wad/WadSoundPlayer.cs:262-268`: the handler clears `_channels[channel]` without looking whose event it is. "One shot rewound" stops channel n (:76) and starts a new player in the same slot; the late event of the old player then clears the slot of the new one, so Stop has nothing to stop.
- Fix: `if (ReferenceEquals(_channels[channel], s))` around the two resets.

**10. The window place is forgotten on a monitor left of or above the main one** - error, minor, proven, after, risk low, effort S
- `SoundTool/MainWindow.xaml.cs:121-150` (only `Left >= 0`, `Top >= 0`), `SoundTool/Settings/SoundToolSettingsMigration.cs:59`. The other programs use `WindowConfiguration` with an `IWindowPlacementStore`; SoundTool has its own code. Fix: use the shared one and delete these 30 lines. The size 1050x700 in `MainWindow.xaml:9` never applies (the settings default is 810x520, `SoundToolSettings.cs:66`): decide which one is meant.

**11. Unpack MAIN.SFX overwrites samples without asking** - error, minor, proven, after, risk low, effort S
- `SoundTool/ViewModels/MainViewModel.Sfx.cs:78-99`, `Sfx/MainSfxFile.cs:109`. The agent command refuses when files exist (`SoundToolCommandContributor.cs:479-482`), the menu does not ask. Fix: use `GetSfxTargets` in the menu path too.
- Same family: Add Sample (`MainViewModel.cs:490-502`) takes any text, while the agent path checks it with `ToSampleFileName` (:751).

**12. A Yes/No box closed without an answer may throw** - error, minor, **suspected**, after
- `TombLib/TombLib.WPF/Services/MessageBoxService.cs:42`: a result other than Yes or No throws `InvalidOperationException` when there is no cancel value. Escape is handled; Alt+F4 or the X are open. Missing: what CustomMessageBox.WPF returns then (binary only). Finding 13 removes the question.

### Structure and duplicates

**13. Two message boxes in one suite** - inconsistent, severity none, proven, after, risk medium, effort M. **Best cleanup.**
- TombIDE draws with `Nickelony.Toolkit.MessageBox.Wpf`; the other three with CustomMessageBox.WPF: `Services/MessageBoxService.cs`, `UserDialogs.cs:15-37` (maps enums through `Enum.Parse(x.ToString())` while it already uses the *enums* of the Nickelony package), `MessageBoxEscapeHandler.cs` (finds the window by its type name and the button by the English text "Cancel"/"No", so a translation breaks it), `WPFInitializer.cs:66-77,113-124`, and a PackageReference in both `TombLib.WPF.csproj:15` and `DarkUI.WPF.csproj:17` (DarkUI has no use of it).
- Suggestion: one implementation of `IMessageService` on the Nickelony presenter; let `UserDialogs` call it. This drops a package, the Escape handler and the static overrides. The reference in DarkUI.WPF can go now.

**14. The settings store exists twice** - structure, none, proven, after, risk low to medium, effort M. **Second best cleanup.**
- `SoundTool/Settings/SoundToolSettingsStore.cs` (368 lines) and `WadTool/Settings/WadToolSettingsStore.cs` (447) are one class with another record: open, read-only for a newer version, set aside, migrate, commit with merge, startup log. Comments are copied too. `ConfigurationThemeStore` (SoundTool/Services, WadTool/Settings) is copied the same way, and sits in a different folder in each.
- Suggestion: `MergedSettingsStore<T>(file, options, normalize, upgrades)` in a shared library; each tool keeps its record, `Normalize` and upgrades.

**15. Four own ways to write a file safely** - inconsistent, none, proven, after, risk low, effort S
- `TombLib.WPF/Services/MaterialEditorStorage.cs:47-57` and `TombLib.Theming.Wpf/Catalog/SuiteThemeFile.cs:146` (temp file and move by hand), `SuiteThemeFile.cs:124` (own lock file), and `XmlUtils` (not safe). `Nickelony.Toolkit.AtomicFiles` has the write, the retry and `ExclusiveFileLock`, and TombIDE uses it throughout. Way to keep: the package.

**16. BrowseFolderDialog: 254 lines of COM for a class that .NET has** - remains, none, proven, after, risk low, effort S. **Third best cleanup.**
- `TombLib/TombLib.WPF/Services/BrowseFolderDialog.cs`; callers `LevelFileDialog.cs:52`, `SoundTool/Services/SoundToolDialogs.cs:56`. `Microsoft.Win32.OpenFolderDialog` (since .NET 8) does this. `DefaultFolder` is never set and `Dispose` is empty.
- `SoundToolDialogs.OpenFile/SaveFile/SetPath` (:33-52, :97) repeat `LevelFileDialog` (:23-94): share one set of helpers.

**17. MainViewModel of SoundTool has several jobs** - structure, none, proven, after, risk medium, effort M
- `SoundTool/ViewModels/MainViewModel*.cs` (about 1,215 lines in three files): the catalog and its rules, undo, dialogs, reference project, MAIN.SFX, recent files, and answers for agents (`CatalogSummary`, `SoundSummary` at the end, :839-866).
- Suggestion: a `SoundCatalog` class (sounds, load, save, add, remove, undo, dirty) without dialogs; the view model and the commands both call it. The pairs "asks the user" / "does not ask" (Open/OpenFile, New/CreateNew, Unpack/ExtractSfx) then lie in two classes. Worth it only if SoundTool is touched again; the code is readable as it is. Move the two records to `SoundTool/Commands` in any case.

**18. One sound, five mappings** - structure, none, proven, after, risk low, effort S
- `SoundInfoViewModel.cs:34` (from WadSoundInfo), :57 (to WadSoundInfo), :75 (to state), :92 (from state), `Undo/SoundState.cs:65` (to WadSoundInfo), each listing about 14 properties. A forgotten property loses data. Suggestion: `SoundState.From(WadSoundInfo)` once; the constructor is `Apply(SoundState.From(sound))`, `ToSound()` is `ToState().ToSoundInfo()`.

**19. View models that hold views** - structure, none, proven, after, risk low, effort S-M
- `TombLib.WPF/Features/AnimatedTextures/AnimatedTexturesWindowViewModel.cs:30,40,56` takes and exposes the `TextureMapBase` control; :54,265 uses its own `InputRequested` event with `TextInputRequest` for a text prompt, although `IDialogService` with `InputBoxWindowViewModel` does this next door in GeometryIO.
- `TombLib.WPF/ViewModels/MaterialMapViewModel.cs:77-79` opens an `OpenFileDialog` itself.
- Way to keep: `IDialogService` (and a small "current texture area" interface instead of the control). `TextInputRequest` can then go.

**20. WadTreeView is a control with everything in code-behind** - structure, none, proven, after, risk medium, effort M
- `TombLib.WPF/CustomControls/WadTreeView.xaml.cs` (491 lines): node data, multi-selection, metadata and search. Suggestion: nodes, search and metadata into a view model, only the selection stays. Not urgent. Small error in it: `_searchIndex` (:383) is not reset when the wad changes, so after opening a smaller wad the first Next can flash "not found" (:438-462) although there is a match.
- `tbNotes_TextChanged` (:370) also fires when the *program* sets the text. In WadTool this marks the new destination unsaved for a moment; harmless today because `WadFileService.Install` marks it saved after the tree is filled (checked). Guard it like the combo box (`_updatingVersionCombo`).

**21. `WithKeysFor` changes the object it is called on** - structure, none, proven, after, risk low, effort S
- `TombLib.WPF/Services/LocalizationService.cs:32-40`: reads like "give me a scoped one" but changes the shared instance and returns it. Two places document the trap (`ThemePickerViewModel.cs:66`, `FileTypesViewModel.cs:42`) and `SoundToolDialogs.cs:69` works around it. Fix: return a new instance; the calls already use the return value, except `TombEditor/Features/Dialogs/Transform/TransformWindowViewModel.cs:53`, a line that does nothing useful and can be deleted.

**22. Shared code that one program uses** - structure, none, proven by search, after, risk low, effort M
- Only WadTool: `DarkUI.WPF/AvalonDock/DockLayoutHelper.cs` (162), `TombLib.WPF`: `AnimationTrackBar` (643), `RangeObservableCollection`, `ConfigurationWindowPlacementStore`.
- Only Tomb Editor: `FloatingToolbox` (225), `ComboSearch`, `CursorWarpHelper`, `DataGridSelection`, `DrawingContextExtensions`, `ResourceLoadHint`, `TriggerParameterView` (264), `DispatcherEvents`, `OffscreenItemRenderer`.
- Only TombIDE: `DropDownButton`, `BoundToggleButton`, `Badge`, `DataGridColumnPriority`, `ColorContrast`.
- Suggestion: move what knows a program's data (AnimationTrackBar, TriggerParameterView, ConfigurationWindowPlacementStore); leave general controls in DarkUI. Tomb Editor saves its dock layout with its own serializer code (`TombEditor/MainWindow.xaml.cs:815-826`): use `DockLayoutHelper` there or move it to WadTool.
- `ConfigurationWindowPlacementStore.cs:42-45` finds its properties by built names through reflection. WadTool has a settings record now, so a dictionary of placements by window key (as `TombEditor/Settings/SettingsWindowPlacementStore.cs`) is the way to keep.

### Over-engineered

**23. ControlChrome can fade, and nothing fades** - over-engineered, none, proven, after, risk low, effort S
- `DarkUI.WPF/CustomControls/ControlChrome.cs:131-145, 242-256, 343, 586, 612-652`: `TransitionDuration`, `TransitionProgress` and a timer; set only in `Tests/DarkUI.WPF.Tests/ControlChromeLayerTests.cs:278-315`. `OutlineStyle` Dashed/Dotted (:116-121, 225, 688) is also set only by that test. Delete both with their tests (about 100 lines). The rest of the class is good.

**24. Tools for tests live in the shipped library** - over-engineered, none, proven, after, risk low, effort S
- `DarkUI.WPF/Theming/VsCodeThemeWriter.cs` (226), `VsCodeCodeColors.cs`, `VsCodeThemeExport.cs`, `DesignTimeDictionaryWriter.cs`: called only by `Tests/DarkUI.WPF.Tests`, which regenerate files with them. Move them to the test project. The same for `ThemeDefinition.BaseThemeTokens` (:62) and `IconSources.LoadInverted` (:110).

**25. Two owners of every size** - over-engineered, none, proven, after, risk low, effort S-M
- `DarkUI.WPF/Defaults.cs` (84 members) repeats `Dictionaries/Metrics.xaml`; `MetricParityTests`, `DefaultsMetricsTests` and `HostDefaultsStaticTests` keep the two equal. Only 7 members are read outside the file (LargeFontSize, TreeView_Indentation, ScrollBar_Width, ScrollBar_Height, TitleBar_Height, TitleBar_ButtonsWidth, ToolBar_GripperSize). Keep these 7 as constants, delete 77 and the ratchet.
- `Defaults.CurrentTheme` is a public writable field with a second owner in `ThemeManager.cs:56,96`; make it private there.

**26. ThemeManager is built for several dictionaries and has two events** - over-engineered, none, proven, after, risk low, effort S
- `DarkUI.WPF/ThemeManager.cs:18, 114-161`: lists, two iterators and a swap loop for what is always exactly one dictionary. `ThemeChanged` (:59,99) has no subscriber outside tests; every caller uses `ThemeDefinitionChanged`. Keep one dictionary field and one event. `ThemeDictionaryBuilder.Define(..., bool replace)` (:158): no caller sets `replace`.

**27. ResourceLease and CompositeLease without a user** - remains, none, proven, after, risk none, effort S
- `TombLib.WPF/Theming/ResourceLease.cs`: used only by `Tests/TombLib.Workbench.Tests/Theming/ResourceLeaseTests.cs`. Delete both.

### Remains

**28. Dead code not in the scout lists** - remains, none, proven, after, risk none, effort S
- `DarkUI.WPF/Converters/AddValueConverter.cs`, `HtmlToUIColorConverter.cs`, `VectorToUIColorConverter.cs`.
- `LuaPropertyGridViewModel.SaveTo` / `ToContainer` (`TombLib.WPF/ViewModels/LuaPropertyGridViewModel.cs:136-156`; `SaveTo` clears the container first, a trap).
- `RenderingPanel.RectangleToScreen` (`Controls/Rendering/RenderingPanel.Compatibility.cs:59`).
- The aliases `DarkUIAutoHideTab*` (9) and `Dock_Gap/HeaderDark/HeaderLight/TabStrip` in `DarkUI.WPF/Theming/darkui-tokens.json` are named in no source file; check user themes before removing them.

**29. RenderingPanel.Compatibility keeps the shape of a WinForms control** - remains, none, proven, after, risk low, effort S
- :59-71 `Update()`, `Invalidate(bool)` (two callers, Panel3D), `BeginInvoke(Delegate, params object[])`; :117 `CreateDragArgs` repeats `Input/DragEventArgsExtensions.cs:12`. Call `RenderFrame`, `Invalidate()` and `Dispatcher` directly and drop the file.

**30. Own RelayCommand and Levenshtein in DarkUI** - remains, none, proven, after, risk low, effort S
- `DarkUI.WPF/RelayCommand.cs` has one user, `AutoCompleteBox.cs:40,76,110-114,162`, where the command is a public dependency property that the control overwrites itself: a private method does it. `DarkUI.WPF/Levenshtein.cs` is a copy of the one in TombLib for one call (`SearchableComboBox.cs:175`); `Nickelony.Toolkit.FuzzyMatching` could serve both.
- `SearchableComboBox.cs:199`: `Replace("System.Windows.Controls.ComboBoxItem: ", "") // TODO`: use `(item as ComboBoxItem)?.Content` or `TextSearch.TextPath`. `PerformedSpecialAction` (:31) is a public flag for internal use.
- `Items.Filter` (:163) filters the shared default view of the list; two boxes on one list would filter each other (suspected, no such window found).

**31. Two watermark mechanisms** - inconsistent, none, proven, after, risk low, effort S-M
- `WatermarkService.cs` + `WatermarkAdorner.cs` (355 lines, users: FindInFilesView, TitleBarView, SearchableComboBox) beside the watermark in the template of `SearchBox`. Use `SearchBox` or an attached text property that the TextBox template draws, and delete the adorner.

**32. IconPipeline is half a finished migration** - remains, none, proven, after, risk low, effort S
- `TombLib.Icons/Tools/IconPipeline/Program.cs` (850 lines): `inventory`, `rasterize-legacy`, `verify-legacy`, `compare-sheet`, `legacy-sources` compare with the old bitmaps of `origin/develop`; that work is done. Keep `validate-svg-bounds`, `validate-png`, `rasterize` and `contact-sheet` without the legacy column. `Export-LegacyIcons.ps1` and the two CSV files go too. Comment :213 contains a literal `` `r`n ``.
- `TombLib.Icons/Png` (4.1 MB) is loaded by no program, only by tests (`Tests/TombLib.Tests/Infrastructure/IconBitmaps.cs:9`). Owner's choice: tests could render the SVG instead, and the folder could go.

**33. Comments that tell a past** - remains, none, proven, after, risk none, effort S
- Examples: `AnimationTrackBar.cs:118-122` ("was #..."), `TextureMapBase.cs:627`, `AnimatedTexturesWindowViewModel.Procedural.cs:53` ("ports FormAnimatedTextures"), `IAnimatedTexturesContext.cs:10`, `WadTreeView.xaml.cs:32` ("WPF rewrite of"), `SoundTool/MainWindow.xaml.cs:47`. About 20 in this area. Say what the code does now; keep a WinForms mention only where it explains a clipboard format or a wheel setting.

### Inconsistent

**34. English texts in code beside a full translation catalog** - inconsistent, minor (only in other languages), proven, after, risk low, effort M
- docs/open-work.md lists only WadTool. Also: SoundTool messages and dialog titles (`MainViewModel.cs:139,178,240-254,424,442,495,518,671`, all of `MainViewModel.Sfx.cs`, `LoopBehaviourOption.cs:14-17`); shared: `MessageBoxService.cs` default captions, `UserDialogs.cs:44-50`, `GraphicalDialogHandler.cs:34-67`, `WadTreeView.xaml:30,58,75,86`, `TriggerParameterView.xaml:66,76` and `.cs:154`, `AnimationTrackBar.cs:463-464`, `LuaPropertyGridViewModel.cs:63`, AboutWindow. In one method of SoundTool the title is translated (:376), in the next it is not (:495).

**35. Loggers have four names** - inconsistent, none, proven, after, risk none, effort S
- The rule is `s_logger`. `Logger`: MaterialMapViewModel:22, MaterialEditorWindowViewModel:24, LevelFileDialog:20, GraphicalDialogHandler:16, RenderingPanel.DragDrop:70, RenderingPanel.Errors:16, SoundTool MainViewModel:43. `_logger`: TriggerParameterView:24. SoundTool's MainViewModel has two loggers for one class (`Logger` and `s_undoLogger`, MainViewModel.Undo.cs:42).

**36. Small things in SoundTool's XAML** - inconsistent, none, proven, after, risk low, effort S
- `"[not found]"` is a value that `MainViewModel.cs:794` writes and `MainWindow.xaml:148` compares: make it a bool on `SampleViewModel`. The option pages hang on numbers (`OptionsViewModel.cs:21` `AgentsPageIndex = 2`, `OptionsWindow.xaml:35,53,66,69,91`): use a tab control of DarkUI with one page per item. `SelectedItems` goes through code-behind (`MainWindow.xaml.cs:79-83`) although `DataGridSelection` exists.

### Readability

**37. Geometry settings are listed four times by hand** - readability, none, proven, after, risk low, effort S
- `GeometryIOSettingsWindowViewModel.cs:261-, 301-, 333-, 449-`: 17 properties for "get", "changed", "apply" and "find the matching preset". A record with value equality for the settings turns the last one into `==`.

**38. DebouncedFolderWatcher beside Nickelony.Toolkit.FileWatching** - remains, none, suspected, after, risk medium, effort M
- `TombLib.Theming.Wpf/Catalog/DebouncedFolderWatcher.cs` (174 lines) is clean and tested, and the package is in Libs. I did not compare the behaviour in detail (folder that does not exist yet, lost events). Leave it unless the class needs a change.

## What is good

- SoundTool: commands by id for menu and agent alike, undo by snapshots, fakes for every dialog and player, a settings store that survives a damaged or newer file.
- TombLib.Theming.Wpf: one service, one place that applies a theme; files, archives and the shared file are read defensively, with limits on what is unpacked. Large (AppThemeService 733 lines) but in order; no error found.
- DarkUI theme engine (ThemeResolver, TokenTable): complex because VS Code themes are; the reasons are written down. No simpler form that keeps the features.
- IconSources: cache, live images and frozen images are handled with care. Rendering panel input code likewise.
- DarkUI SearchBox, InfoBar, EmptyState, DialogFooter, behaviors: small, detach correctly.
- `ITextRenderingStore`/`IThemeSelectionStore` have two implementations and tests; keep them. No package replaces the DarkUI theme or the dock flyout helpers (`Nickelony.Toolkit.Theming.Wpf` only tracks resources).

The scout reports: nothing in this area was found wrong.

## Not looked at

- Nothing was started; no screen, focus, DPI or screen reader check. Findings 9 and 12 need a run.
- XAML styles of DarkUI.WPF only by search, not line by line. `VsCode/*` (color expressions, 876 lines) only by its size and callers. DarkUI.WPF.Demo only in passing.
- How `Nickelony.Toolkit.Docking.AvalonDock.Wpf` and `Windowing.Wpf` compare in detail with the dock and placement helpers.
- The tests of the area only where they are the sole user of something. Localization files only for missing keys that came up.
