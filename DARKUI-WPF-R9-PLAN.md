# DarkUI.WPF rework, phase R9: executable plan

Written 2026-12-06 by Opus on `Nickelony/DarkUI-rework-r9-plan` (from `cec722601`). R9 is "user VS Code themes in every app: picker UI and
the user themes folder" (`DARKUI-WPF-REWORK-PLAN.md`, phases table), with the design of review 1 item 1 (not the first design in "One theme
for the chrome and the code editors"), the open items of "Open items by phase" that name R9, and the two R8 slices that wait for the
Toolkit 10.9 preview (T6, U7). Every path and member below was checked against the code at `cec722601`; nothing here is built yet.

Abbreviations: DUI `DarkUI/DarkUI.WPF`, TTW `TombLib/TombLib.Theming.Wpf` (new), TLW `TombLib/TombLib.WPF`, TSW `TombLib/TombLib.Scripting.Wpf`,
WB `TombLib/TombLib.Workbench.Wpf`, SS `TombIDE/TombIDE.ScriptingStudio`, TIW `TombIDE/TombIDE.Wpf`, TI `TombIDE/TombIDE` (WinForms shell),
TE `TombEditor`, WT `WadTool`, ST `SoundTool`, LS8 `C:\ls8\src` (read-only).

Excluded (another lane): the `HostCSharpColour` per-file allow-list and the two search boxes (Keyboard Layout, Mesh Editor).

## Status

| Slice | State |
|---|---|
| All | Planned 2026-12-06 |
| A2 | Done (lane L, `f9b6a2fa8`). `ThemeManager.SetContributor`, called in `Apply(Theme)`, `Apply(ThemeDefinition)` (and so `Reapply`) after the build and before the swap; `ThemeContributorTests` (key resolves after each path, one `Replace` per apply counted through `INotifyCollectionChanged` of `MergedDictionaries`, `null` removes it, a throwing contributor leaves the previous theme applied). |
| A3 | Done (lane L, `df0a0cefd`). Five files embedded (`LogicalName DarkUI.WPF.Themes.<file>`), `BuiltInTheme`, `BuiltInThemes`, `ThemeManager.Apply(BuiltInTheme)`, `DarkUiSectionReader.ReadWorkbenchColors`, `Themes/README.txt` note; `BuiltInThemesTests`, `BuiltInThemeStartupTests` gained an `Apply(BuiltInThemes.Dark)` case (`VsCodeColorDefaults.AccessCount` unchanged). Deviation: `ReadWorkbenchColors` returns an empty dictionary (no throw, no issues) for bad JSON, a non-object or a file without `colors`, and skips non-literal expressions. `FromLegacyName` trims, ignores case and rejects numbers. |
| A1 | Done (lane L, `2034977a7`). `ThemeDefinition.IsBuiltIn`; `s_isBuiltIn` deleted; `Reapply` is `Apply(Current)`; `Apply(ThemeDefinition)` of a built-in definition runs `Apply(BaseTheme)`; `ThemeManager.DarkBrightness` (double over `Config.Colors.Brightness`, clamped by it) reapplies only when it changed, a theme was applied before, an `Application` exists and the current definition is built-in Dark. `ThemeManagerReapplyTests`. Review 4 nit closed. |
| A4 | Done (lane L, `d662915ae`). Demo `App.xaml.cs` uses `BuiltInThemes.Light` and `Dark`; `host-ratchets.json` regenerated (Demo `HostThemeIdentity` 0, file entry removed). |
| B1 | Done 2026-12-06 (lane N, commit `6d87446e9`): `TTW` project, solution entries, `Tests/TombLib.Theming.Wpf.Tests` (references TTW and TLW, links `DarkUiTestApplication` and `StaUiThread`), the nine public types with complete XML docs, 11 tests. Deviations: `ThemeCatalogEntry.BuiltIn` is left out until `BuiltInTheme` exists (B3 or B4 adds `internal BuiltInTheme? BuiltIn { get; init; }`); `ThemeCatalog` has a public constructor (it only holds what it is given, and the picker tests need to make one) and does not itself put the built-in themes first, `ThemeCatalogWatcher` does that from the entries that B4 passes in; `ThemeCatalogEntry.UserOrigin` (`"Custom"`) is kept from `ScriptTheme`; `ThemeContribution` has a public constructor taking the definition, the dictionary, the entry and two lazy delegates for `CodeTheme` and `EditorColors` (B4 supplies them through `CodeKitThemeSeam`; the TSW contributor tests need to build one). |
| B2 | Done 2026-12-06 (lane N, commit `e2071bc9b`): `Catalog/ThemeFileLoader.cs`, `ThemeCatalogWatcher.cs`, `ThemeKinds.cs` (spaces, no `IScriptResourceLocator`), `LoadedTheme.cs`; `git mv` of `TSW/Themes` to `TTW/Themes` (25 files, output `Resources\Themes`); the TSW csproj copies `..\TombLib.Theming.Wpf\Themes` to `Configs\Themes` until I4; `ThemeFileLoaderTests` (40 test cases, includes R7-1) and `ThemeCatalogWatcherTests` (9 tests); the TSW originals stay. Deviations: the loader and the watcher are instances (`new ThemeFileLoader(logger, readAllText)`, `new ThemeCatalogWatcher(AppThemeOptions, logger, builtInEntries, loader)`) so that the read delegate and the built-in entries can be injected; the loader returns `ThemeCatalogEntry` with an `internal LoadedTheme? Loaded` (CodeKit theme, the text it parsed, the file stamp), so `LoadedTheme.cs` exists already and B3 extends it with the `darkui` section and the workbench colours instead of creating it; `ColorThemeReader.Read(text, directory, kind)` parses the text that `File.ReadAllText` read once (one read per top file, counted by the delegate; included files are read by CodeKit); the manifest `defaults` and `GetDefault` are gone; the catalog is read on the first use of `Catalog` or `Reload` (no read at construction, so a built-in stored theme needs none), the bundled themes once; a theme id that two sources share is an issue (first wins); R7-1: a `themes.json` in the user folder, and every top-level file it lists, is skipped without an issue and without a read. Outside the lane files: `Tests/DarkUI.WPF.Tests/Theming/ThemeResolverTests.cs` and `VsCodeThemeWriterTests.cs` (one path each, to the moved folder) and `ExternalResources.md` (the path). `DarkUI/DarkUI.WPF/Themes/README.txt` still names the old folder (lane L territory, left). The adapted include test does not read `ColorTheme.Colors` (B3 adds that assertion through the seam), so nothing here breaks at the 10.9 rename. |
| B3 | Done 2026-12-06 (lane N part 2, commit `de8211e52`): `CodeKit/CodeKitThemeSeam.cs` (`EditorColors` returns `theme.Colors`, `WorkbenchColors` returns `DarkUiSectionReader.ReadWorkbenchColors` of the top file; the exact 10.9 replacement is in a comment), `Catalog/LoadedTheme.cs` (now a sealed class with the same four members plus lazy `Section`, `WorkbenchColors` and `HasSameStampAs`), `Catalog/ThemeLoad.cs` (`Resolve(name, LoadedTheme)` through `ThemeResolver` with `ThemeKinds.ToVsCode(theme.Kind)`; `ReadBuiltIn` parses an embedded file for `CodeTheme`), `ThemeCatalogEntry.BuiltIn`, `ForBuiltIn` and `BuiltInOrigin`; `ThemeLoadTests` (colours, `darkui` override and `textRendering: aliased`; hc and hcLight with the HC defaults; no `type` takes CodeKit's kind; the manifest `uiTheme` wins; every bundled theme resolves without an issue; the guard that scans the TTW sources for `.Colors` outside the seam; three `[Ignore("Waits for CodeKit ColorTheme.WorkbenchColors (I554), slice X1")]` tests: user include, bundled Dark Modern, `.vsix` include) and the include assertion through the seam in `ThemeFileLoaderTests`. Deviations: the issues of the `darkui` section are added to the loader's `ThemeFileIssue` list at the catalog read (the theme stays listed; the picker shows them without an apply) and are logged by the service once per file stamp at apply; `ThemeLoad` returns the `ThemeDefinition` only (CodeKit's own faults stay catalog issues and make no entry). One test pins the 82.1 limit (a theme whose `colors` are in an included file resolves from the defaults of its kind) and must be deleted by X1. `DarkUI/DarkUI.WPF/Themes/README.txt` names the new licence path. |
| B4 | Done 2026-12-06 (lane N part 2, commit `b289e6438`): `AppThemeService` as section 2.3 (public constructor takes `ILogger<AppThemeService>?`; an internal one adds the `ThemeFileLoader`, so tests inject the read delegate; the store and the debounce come from `AppThemeOptions`, no clock is needed), `AppThemeServiceTests` (27 tests: section 8.1 except the TE migration test, which is C1). Behaviour fixed by the tests: the service owns the slot from construction to `Dispose` (a second live service takes it over with a warning; the first one's disposal leaves it alone); contributors by `Order`, ties by registration; a throwing one is logged and skipped; `AddContributor` and its disposal reapply only when a theme was applied; `Preview` never saves and `SelectAsync` saves once (apply first, then save; a failing save propagates and leaves `StoredId`); a missing stored id applies built-in Dark, keeps `StoredId`, sets `IsStoredMissing` and is applied when a later read finds it (not over a preview in progress; `ApplyStored` is also the way back from a preview); `ApplyStored` of a built-in id reads no catalog and does not touch `VsCodeColorDefaults` or CodeKit; a file theme is resolved once per file stamp from the text the catalog read (no file read at apply); the edit of the applied file reapplies once after the debounce (`CatalogChanged` follows the service's own handling); a theme applied past the service gets `Entry` (matched by the name of its built-in definition, because the host ratchet counts `.BaseTheme` reads, so no `BuiltInThemes.FromPalette`), or none for a resolved definition. Deviations: `Preview` and `SelectAsync` throw `ArgumentException` for an id that the catalog does not have (the plan's signatures return nothing); `Current` is what the service applied last and does not follow a theme applied past it; a file removed while its theme is applied stays applied until restart. |
| C1 | Done 2026-12-06 (lane T, commit `020dca7af`): `WPFInitializer.InitializeWPF(AppThemeOptions? theming = null, registerDialogs = null)` creates the `AppThemeService` (NLog through `new NLogLoggerFactory().CreateLogger<AppThemeService>()`, the TLW csproj gained `NLog.Extensions.Logging` and `Microsoft.Extensions.Logging`, same package line as SS), adds `DialogsThemeBridge` (a contributor, Order 100, merges the package files and the mapping into the detached palette, no subscription), calls `ApplyStored` and registers the service as a singleton; `null` options mean an in-memory store and `AppThemeOptions.ProgramUserFolder`, so WT, ST, TI and TIW start on Dark until their lanes pass a store (they compile unchanged: `InitializeWPF()` and `registerDialogs:`). TE: `Configuration.UI_ColorTheme` (`string?`), `UI_WpfTheme` a legacy `string?`, `MigrateLegacyColorTheme()` (`??=` of `BuiltInThemes.FromLegacyName`, then cleared) called in `Program.cs` before the store (`FromDelegates`, save sets the id and `SaveTry()`), brightness through `ThemeManager.DarkBrightness`. `Tests/Shared/ThemingTestHost.cs` (`CreateOptions`, `Create`) linked into the TLW-based test projects; the three `WpfTestHost`s pass `ThemingTestHost.CreateOptions()`. `ColorThemeMigrationTests` (12 cases from 8 test methods). `host-ratchets.json` regenerated: `HostThemeIdentity` TLW 0 and TE 0, file entries gone. TE, TIW, SS, WB, TTW and DarkUI Host tests pass. Deviations: no test host called `DialogsThemeBridge.Install` directly (they went through `InitializeWPF`), so only the `Theme.Dark` argument changed; the Workbench bridge still re-merges the Modal and Dialogs files itself on `ThemeDefinitionChanged` (it skipped them only when the application had them merged; now it merges them as before, lane I removes that); `StartWatching` is not called anywhere yet (the app lanes call it after the main window shows). |
| P1 | Done 2026-12-06 (lane T, commit `cad863834`): `TLW/Theming/ThemePickerViewModel.cs`, `ThemePickerItem.cs`, `ThemePickerView.xaml(.cs)`, section `ThemePicker` of `TombLib.json`. Built-in labels are localized by `BuiltIn_<id>` keys (the entry keeps its built-in name), user group "Your themes", a missing stored id is a "<id> (missing)" line in that group, selected at open, with an issue and shown as Dark. Preview delay is the init property `PreviewDelay` (150 ms; `TimeSpan.Zero` previews at once). `CommitAsync` stores only when the selection differs from the stored id (otherwise it is a revert); `Revert` calls `ApplyStored` only when something was previewed. A selection whose file went away (the catalog no longer has it) is dropped on the next catalog change with an issue and the stored theme is shown again; `Preview` and `SelectAsync` refusals (stale list) are caught the same way. Issues: catalog issues as `file (line:col): message`, the missing line, the vanished line, an open-folder failure, then the resolver issues of `ThemeManager.Current` not already named by the catalog. `ThemePickerViewModelTests` (22) and a load test in `TombLibWpfViewTests` (the view on all five built-in themes). Deviation: the app must call `ApplyStored` (the service has the stored id only after it) before it creates the picker. Polish 2026-12-07 (commit `248dad1c8`): the buttons are the normal Button style (no ButtonLink); `ThemePickerView.ControlIndent` indents the combo and the buttons past a host's label column while the issues InfoBar keeps the whole width; the combo items have `AutomationProperties.Name` = `Label` through `ItemContainerStyle`; tests in `TombLibWpfViewTests` (buttons, item name, indent). DarkUI.WPF: `ButtonLink` showed its text in the plain text colour on every theme (the template did not set `TextBlockForeground.Inherit`, so the implicit TextBlock style beat the link foreground; only the hover underline used the link brush); the template now sets it, and Classic's `textLink.foreground` is `#000080` (it was `#333333`, no cue), with a `ButtonVariantStateTests` case on all four themes; pixel goldens unchanged. |
| G1 | Done 2026-12-06 (lane T, commit `bf255a959`): `AppThemeRuntimeSwitchTests` (Dark, a user theme with `darkui` and `textRendering: aliased`, Light, Dark; button template, old alias, contributor key, Modal key, window style, ElementHost root with `Brush_Surface`, the contributor key resolved from the root, `Text_RenderingMode`; exactly one `Replace` and one `ThemeDefinitionChanged` per switch) and a test that direct `ThemeManager.Apply`, `Reapply` and `ApplyStored` run the contributors. The `hc` part is I1's. |
| G3 | Done 2026-12-06 (lane T, commit `6ecf4893f`): `ThemingArchitectureTests` (csproj references of TTW, the referenced assemblies of TTW and TLW, the project closure of `WadTool.csproj` and `SoundTool.csproj` by their `ProjectReference` elements and direct `PackageReference` names, and the restored `project.assets.json` when it exists). |
| I1 | Done 2026-12-07 (lane I, commit `3985b0037`): `NickelonyThemeBridge` is a sealed `IThemeContributor` (Order 200, `ContributorOrder`) with the idempotent `EnsureRegistered(AppThemeService)` (a `ConditionalWeakTable` per service); `Install`, `Uninstall`, `Current`, `GetPackageThemeUris(Theme)`, `IsDark(Theme)` and the `ThemeDefinitionChanged` subscription are gone (`GetPackageThemeUris(ThemeDefinition)` stays public, the tests use it). `Contribute` merges, fresh on every apply and into the palette dictionary that is about to be swapped in, the package theme files (D8; a file that the dialogs bridge already merged into that dictionary is not merged twice), `NickelonyThemeBridge.xaml` (D7) with the find bar styles, and `DialogsThemeBridge.xaml` again with the modal window style, so the bridge still wins over the message box keys. Nothing merges into the application resources after the swap. TIW: `IdeSettings.ColorTheme` (`string?`), `Hosting/IdeSettingsThemeStore.cs` (`ReadStoredId` reads the file once through `Task.Run` before `InitializeWPF`; `SaveAsync` is `UpdateAsync(s => s with { ColorTheme = id })`), `Program.cs` builds `AppThemeOptions` (user folder `<configDir>Themes`), registers its `IdeSettingsStore` instance as `IIdeSettingsStore` (`Replace`) so the process has one reader and writer of the file, registers the bridge with the service, calls `StartWatching` in `OnFirstRender` and disposes the service after the container; `AddTombIdeStudio` forwards `AppThemeService` into every studio container; `WorkbenchFactory` takes it as a required constructor parameter and calls `EnsureRegistered`. Tests: `NickelonyThemeBridgeTests` rewritten (fresh dictionary maps every key to a brush, find bar styles, modal window style, token following on the four palettes, idempotent registration with the bridge in the application once, one `Replace` per switch through the service and nothing merged before or after the `ThemeDefinitionChanged` event, `QuickPickBoxBackground` follows Dark, Light, a user theme and Dark, the hc file: chrome tokens equal `ThemeResolver`'s `HighContrastDark` result in the definition and in the palette, five popup and find bar keys keep the bridge value, the Dark package files are used), `ThemeBridgeCoverageTests`, `TextContrastTests`, `ThemeRenderTests`, `QuickPickBoxLookTests` lose `Install`/`Uninstall`; `IdeSettingsThemeStoreTests` (3). The three WPF test hosts: the Workbench host registers the bridge once at start and exposes `Themes`, `WriteUserTheme` and `DeleteUserTheme` (a folder of user themes of its own); the TIW host registers it at start; the SS host exposes `Themes` and the SS composition tests (`StudioHarness`, `CompositionRootTests`, `ScriptRequestRouterTests`, `TwoStudiosTests`, `TwoRunningStudiosTests`, `WpfMountTests`, `RootExitTests`) register it as the host does. Deviations: the hc test checks the popup keys against the bridge only (the editor colours contributor is I3a, which brings the case of a file that describes some popup keys); a startup applies the theme twice (`ApplyStored` inside `InitializeWPF`, then the registration of the bridge reapplies once), which `AddContributor` does by design. |
| I2 | Done 2026-12-07 (lane I, commit `c38d2f7dd`): `IDEConfiguration.ColorTheme` (`string`, empty means Dark; the file gained `#nullable enable` and `RememberedProject` is `string?`), `TombIDE/Program.cs` loads the configuration once before `InitializeWPF` and hands the same instance to `RunApplication` (so the `Save()` at exit keeps the theme), builds `AppThemeOptions` with `ThemeSelectionStore.FromDelegates` (save sets the property and calls `Save()`), the program user folder and `ShellFollowsTheme = false`, calls `StartWatching` on `FormStart.Shown` and disposes the service after the container. `IdeConfigurationThemeTests` (3: default, round trip, a file of an older version). The scope note itself belongs to the SS page (I3b), which reads `AppThemeService.ShellFollowsTheme`. |
| S1 | Done 2026-12-07 (lane S, commit `d8af39dde`): `Configuration.UI_ColorTheme` (`string?`, a `#nullable enable` file now), `Services/ConfigurationThemeStore.Create(configuration, save)` (`FromDelegates`; save sets the id and calls `SaveTry` or the injected action, so tests count the write), `Program.cs` (`ThemeManager.DarkBrightness`, `InitializeWPF(new AppThemeOptions(store, ProgramUserFolder), ...)`, `StartWatching` in the `ContentRendered` handler), `SoundToolDialogs` takes `AppThemeService` and `ILocalizationService` through its constructor and builds the picker, `ApplyOptions` uses `DarkBrightness`; `OptionsViewModel(Configuration, ThemePickerViewModel)` with async Apply and Accept (commit first, then `Applied`), `OnClosed` reverts and disposes the picker, `ResetPage` calls `SelectDefault`; `OptionsWindow.xaml` has the brightness row (enabled by `ThemePicker.IsBrightnessApplicable`), the hint and the picker below it; `SoundTool.json` gained `BrightnessHint` and `ColorTheme`. `OptionsThemeTests` (9 tests: section 8.4 load, commit, revert, brightness, plus the configuration round trip, the store, the start on the stored theme, the view order and Set page to default). Real run from a copy of the output (stored `darkui.light`): starts Light, Options shows the picker with brightness disabled, selecting Black previews the main window too, Cancel (the window's `IsCancel`) shows Light again; the configuration file kept `darkui.light`; no `user.config` was created. Deviations: the window height is no longer fixed (`WindowHeight` removed, so the window follows the picker and its issues list); "(requires restart)" left the brightness label (ST applied it live already); the hint line is always visible, not only off Dark. Polish (`248dad1c8`): the separate hint line and `BrightnessHint` removed, the brightness label is "UI brightness (Dark theme only):"; the problems box fills the page width. |
| E1 | Done 2026-12-07 (lane E, commit `8422ac51a`): `OptionKind.ThemePicker` (no configuration property; the read, write and placeholder-filter loops skip it), `OptionItem.IsEnabled`, `ThemePickerTemplate` in `OptionTemplateSelector` and `OptionsWindow.xaml` (label and `ThemePickerView`, bound to the window's `ThemePicker`), `OptionsWindowViewModel` (ctor parameter `AppThemeService? themes = null`; `ThemePicker`; group "Theme" first on "User interface"; `Apply` and `Ok` are `ApplyAsync` and `OkAsync` and commit the theme first, then write the options, set `ThemeManager.DarkBrightness` and raise the configuration change; `Cancel` and `Dispose` call `ThemePicker.Revert`; `PageDefaults` of the tab with the picker calls `SelectDefault`; the brightness row follows `IsBrightnessApplicable`), `TombEditor.json` (`Group_Theme`, `Opt_ColorTheme`, brightness label), `Program.cs` calls `AppThemeService.StartWatching` in `ContentRendered`; `OptionsThemePickerTests` (9: group order, view, preview stores nothing, Apply, OK and closing, Cancel, closing, brightness row and live `DarkBrightness`, page defaults). Checked in the real exe (copy in the scratch folder, a startup hook that opens the Options view in a plain window and takes `PrintWindow` images, config stored on `darkui.light`, a broken and a sparse user file in `Configs\Themes`): the picker is the first group, the broken file is listed with `1:40`, the brightness row is greyed on Light and Black, a preview of Black recolours the page and Cancel gives Light back; no `user.config` was created. Deviations: the brightness hint is the label "UI brightness (Dark theme only):" (no tooltip, no second text); the picker gets its own `ILocalizationService` instance, because `LocalizationService.WithKeysFor` re-keys the instance it is given and the window and the picker would otherwise fight over the keys (one instance shared by both made `Group_Theme` resolve to `TombLib.ThemePicker.*`). Not covered: the exe was not driven through the menu (the Options view was opened by the hook), and the dropdown popup is a separate window that `PrintWindow` of the dialog does not include. Polish (`248dad1c8`): the picker row is a Grid with the 260 px label over `ThemePickerView ControlIndent=260`, so the problems box spans label and value columns. |
| W1 | Done 2026-12-07 (lane W, commit `e7ab6da73`): `Configuration.UI_ColorTheme` (`string?`; the file now has `#nullable enable` and the three `GeometryIO_*` strings are `string?`), `Program.cs` (store through `ThemeSelectionStore.FromDelegates` as TE's, `InitializeWPF(new AppThemeOptions(store, ProgramUserFolder), ...)`, `ThemeManager.DarkBrightness` in place of `Colors.Brightness`, `StartWatching` in `ContentRendered` of the main window), `OptionKind.ThemePicker` with its template, `OptionItem.IsEnabled`, `Hint` and `Picker`, `OptionsWindowViewModel` (ctor parameter `AppThemeService? themes`; public `ThemePicker`; `ApplyCommand` and `OkCommand` are async and commit after setting `DarkBrightness`; `OnClosed` reverts and disposes the picker, so Cancel and the close button restore the stored theme; `PageDefaults` of the General tab selects Dark; the brightness row is enabled only while the picker shows Dark and its tooltip is "Brightness changes the Dark theme only."), `WadTool.json` (`Opt_UI_ColorTheme`, `Hint_BrightnessDarkOnly`, "(requires restart)" dropped from the brightness label), `OptionsThemePickerTests` (13 tests: row above the brightness, preview stores nothing, Apply and OK store the id, Cancel and close revert, brightness row, brightness applied live, page defaults, missing stored theme, the template loads the view) and the localization test adapted. Deviations: the reflection read and write skip the picker row, which also keeps it out of the "option not on the configuration" pruning (`UI_ColorTheme` is `null` until a choice is made); the picker row has its label above the picker, because beside a 260-pixel label the picker had 150 pixels and clipped its links; the picker gets its own `ILocalizationService` (`ThemePickerViewModel` calls `WithKeysFor` on the instance it is given, which scopes the caller's instance to the `ThemePicker` section); the test harness mirrors the store of `Program.cs` (WadTool has no `InternalsVisibleTo`). Real exe (copy of the output folder, scratch): started on a stored `darkui.light`, the picker listed a broken file with line and column, a user theme previewed live, the brightness row was disabled on both, Cancel restored Light and left the configuration unchanged; no `user.config` was created. Polish (`248dad1c8`): the label stays above the picker (the combo already had the page width and the InfoBar the full width); `OptionItem.Hint`, the tooltip and `Hint_BrightnessDarkOnly` removed, the brightness label is "UI brightness (Dark theme only):". |
| InfoBar polish | Done 2026-12-07 (lane r9-infobar, commits `6f17b75e8` and `88ebb3422`): owner finding on the issues box (the i not centred, paddings too large). `Styles/InfoBar.xaml`: ring 14 px at Canvas 1,1 (whole pixels 1 to 14), marks as 2 px flat strokes (i: dot 4..6, stem 7..12; !: stem 4..9, dot 10..12; x 5..11 and tick 5,8 7,10 11,6 at 1.5 px with round caps), the glyph canvas has `SnapsToDevicePixels=False` (snapping moved the ring half a pixel and the marks a third at 125 and 150 percent; centroids now 8.0 at 100, 125 and 150 percent), `Padding` 8,4,8,4 (8 px to the glyph on every side), content (2 px under the band) and footer 24 px in (the text column), 4 px more under content or footer, close button `Margin` 8,0,-4,0. Pixel goldens changed only in the cells InfoBar and InfoBar.Band, Normal and the three Status columns, in all four themes; `primitive-sizes.json` InfoBar/Empty only. TombIDE.Wpf.Tests: InfoBarTests and ImportProjectViewTests adapted, three tests added. No host XAML changed. |
| I3a | Done 2026-12-07 (lane SS, commit `25d5922ca`): `TSW/Theming/EditorColorsContributor.cs` (Order 300; `new EditorColorsContributor(AppThemeService, Func<ThemeCatalogEntry?> getOverride)`; writes the editor colours of the override entry, or of `contribution.EditorColors`, with `EditorThemeColorApplier` into `contribution.Resources`, and keeps `CodeTheme` of the last theme it saw), the TSW csproj references TTW, `EditorHostArchitectureTests` allows `TombLib.Theming.Wpf` beside the core with the reason (D22; `ScriptingAssemblies.Theming`), `SS/Documents/EditorTabSurface` is an `IThemeContributor` (Order 310, reads `EditorSurfaceBackground` and `Foreground` from `contribution.Resources`), `EditorThemeService` rewritten (no resource write, no `RequestRefresh`, no `ScriptThemeService`; `CodeTheme`, `ChoosableThemes`, `Changed` after every swap; a change of `editor.theme` or of the catalog calls `AppThemeService.Reapply`), `StudioDocumentsServiceCollectionExtensions` drops the `ScriptThemeService` registration. Tests: `EditorColorsContributorTests` (13: the editor colours of the five built-in themes equal those of VS15 or Light Modern except a listed set of chrome keys, the token rules and semantic styles equal for all five, the contributor writes into the dictionary only, the override wins, Order 300), `EditorThemeServiceTests` (one `Replace` per switch with the colours in it, nothing in the application resources, override and a missing choice, one swap when the studio stops), `OptionsTests`, `ThemePreviewTests`, `StringTableRowTintTests`, `TextContrastTests` moved to catalog entries (helpers `UserThemeFiles`, `ChooseCodeColoursAsync`). Deviations: `EditorThemeService` adds ONE registration (a private composite of the two contributors, Order 300) instead of two, so a studio costs one swap on start and one on stop (two registrations cost two each); the keys that differ between a built-in file and the old default are chrome keys (popup surface, links, scroll bar thumbs, current line, diagnostics, breadcrumb; Black also the editor surface, the breadcrumb and the sticky strip), listed in the test, and the code colours (rules, styles, surface and text of Dark, Light, Dark (Original), Classic) are equal; `StudioSettingsOptions.ThemesFolder` and `UserThemesFolder` are unused now and left in place. |
| I3b | Done 2026-12-07 (lane SS, commit `a86507b74`): `ThemeOptionsPage` (Order 15) owns the window theme and `editor.theme`: `ThemePageViewModel` hosts a `ThemePickerViewModel` (`WindowTheme`, built from `new LocalizationService()` because the picker re-keys the instance it gets) and the code colours list (automatic line "Same as the window theme" first, then the bundled and user themes, not the five DarkUI themes); the automatic line shows the code colours of the window theme that the picker selects, so the previews show the effective colours; `HasChanges` is either; `ApplyAsync` commits the window theme first (a store failure comes back as the reason) then writes `editor.theme`; `Cancel` calls `Revert` and puts the code colours back; `ResetToDefaultsAsync` resets `editor.theme` and commits Dark; `Dispose` disposes the picker. `ThemeOptionsView.xaml`: scrolling page, the picker above the list so its issues box has the full page width (the picker view is hosted unchanged), list and previews below in a 300 pixel row. `TombIDE.json` keys `WindowTheme`, `WindowThemeDescription`, `CodeColours`; "Automatic" reads "Same as the window theme". `ThemeOptionsPageTests` (6: both lists and the picker spans the page, previews follow window theme and override, Apply writes both and either alone is a change, Cancel shows the stored window theme and puts the code colours back, Reset takes both to the defaults, the code colours of the window theme reach the open editors). Deviations: the page no longer lists the issues of the catalog itself (the picker's box does); the WinForms scope note (`ShellFollowsTheme = false`) comes from the picker view and was not driven in the real WinForms TombIDE (no unit test: a second `AppThemeService` would take the contributor slot of the shared host). Real run (copy of the output in the scratch folder, `--config-dir`, a copy of a Tomb Engine project): Options > Colour theme on Dark and Light, a preview of Light and of a user file recolours the window and the page, a broken user file is listed with `2:1` over the whole width, Monokai as code colours on Light, OK stores `colorTheme` in `IdeSettings.json` and `editor.theme` in the settings file, Cancel shows Light again, a restart keeps both, a start on `vscode.dark-high-contrast` shows the selected tab on the editor surface. |
| I4 | Done 2026-12-07 (lane SS, commit `17da6ceaa`): the six `TSW/Theming/ScriptTheme*.cs` files, the TSW content item group (the output has `Resources\Themes` and no `Configs\Themes`), `ScriptThemeCatalogTests.cs` and `ScriptUserThemeTests.cs` are deleted; `ThemeProbe` reads the bundled themes through an `AppThemeService` that it disposes at once (it applies no theme); `ScriptTokenResolutionTests` use `ThemeProbe.Themes` and `Issues`; the TTW `Themes/README.md` names the new catalog. Left: the class name `ScriptThemeGoldenTests` (a test of script code colours; no type reference) and `IScriptResourceLocator` (not a theme type). An old build folder keeps a stale `Configs\Themes` until it is cleaned. |
| G2 | Done 2026-12-07 (final pass, `032418cb5`). `HostThemeIdentityTests` asserts 0 in every project and file (it lists the files with a read and no ratchet is involved); the `HostThemeIdentity` section is gone from `host-ratchets.json` (both the project ceilings and the `Files` entry). No read remained. |
| Finding 8 | Done 2026-12-07 (final pass, `6c55cd823`). A startup of the shell applied the theme twice: `ApplyStored` inside `InitializeWPF`, then `NickelonyThemeBridge.EnsureRegistered` reapplied by design of `AddContributor`. `WPFInitializer.InitializeWPF` takes a third parameter `registerThemeContributors` (an `Action<AppThemeService>`), called after the dialogs bridge and before `ApplyStored`; `TombIDE.Wpf` starts through the new `Hosting/ShellApplication.Initialize`, which passes `NickelonyThemeBridge.EnsureRegistered`, and `Program.cs` no longer registers it afterwards (the registration of a studio stays: it is idempotent). `AddContributor` still reapplies for later registrations. `ShellApplicationThemeTests` (3, in `Tests/TombIDE.Wpf.Tests`): the host counts `ThemeManager.ThemeDefinitionChanged` from before `InitializeWPF` to the moment it is ready (1; with the old order the same test sees 2, checked by hand), a second registration of the bridge applies nothing, and a contributor added later applies once and once more at its removal. The Workbench test host registers the bridge through the new parameter as well. TE, WT, ST and the WinForms TombIDE add only the dialogs bridge before `ApplyStored`, so they were one swap already; the WinForms TombIDE adds the contributors of a studio when the studio is made, which is a later registration. Deviation: the count is on `ThemeDefinitionChanged` (one per apply, one `Replace` per apply by A2's tests), because the application, and so its `MergedDictionaries`, is created inside the call and cannot be observed from before it. |
| Finding 9 | Not changed: it is not new in R9. The preview of Options > Colour theme builds a `ScriptEditorView` in `EditorPreviewFactory` and sets the text directly; the view has no saved text because it is not opened through the store, and `ChangeMarkerFeature` counts every line as changed then (its own remark says so). `EditorPreviewFactory` and `SettingsPreview` differ from `cec722601` only in the theme type (`ScriptTheme?` to `ColorTheme?`), and `ChangeMarkerFeature`, `ScriptEditorView` and the document view are unchanged since then, so the page showed the bar and the dashes before R9 as well (reproduced in the real TombIDE.Wpf on Dark, Light and the HC theme). A small fix belongs to the Scripting Studio: give the preview a saved text equal to its sample, or leave the change marker margin out of the preview view. |
| Finding 4 | Checked, nothing to fix: the real Options windows of Tomb Editor, Wad Tool, Sound Tool and the Scripting Studio use `CustomWindowStyle`, and the title bar follows the theme on Black, Dark, Dark (Original), Classic, Light, a user theme and the HC theme (the `*-options.png` images of the V1 folder). The plain host window of lane E was not a real window of the apps. |
| V1 | Done 2026-12-07 (final pass; images in `scratchpad\r9-final\v1`, named `<app>-<theme or step>-<main or options>.png`). A copy of `BuildRelease (x64)\net10.0-windows` was driven with UI Automation and `PrintWindow` (`TombIDE.Wpf.exe` with `--config-dir` in the scratch folder; no `user.config` was left). **Per app** (TE, WT, ST, TIW; the stored id set in the settings of the app before the start): the main window on `darkui.light`, `darkui.classic`, `darkui.black`, `darkui.dark-original` (TIW the start page); a sparse user theme with `textRendering: aliased` (aliased text; VS Code defaults for every key it leaves out, so the status bar is VS Code's blue), a `.vsix` (Plum Night) and `vscode.dark-high-contrast` previewed live from Options (the main window and the Options window recolour at once); the broken file listed in the issues box with `3:46`; Cancel puts the stored theme back (the settings file unchanged), OK stores it, a restart keeps it; the applied file removed gives Dark at the next start with the `<id> (missing)` line, and put back while the app runs it applies again; editing the applied file while the app runs recolours it; brightness changes Dark live and the row is disabled on Light, Black, Classic, Dark (Original), the HC theme and the user themes. TIW (a copy of a Tomb Engine project): the Colour theme page on Dark, Light, a user file, the `.vsix` and HC; Enter in Options stores `colorTheme` in `IdeSettings.json`; the context menu and the find bar of the editor on the HC theme match the chrome (black surface, the HC border). TI (WinForms): started with a stored `darkui.light`; its start window stays on the WinForms dark colours, as decided. **Fixed:** the Tomb Editor Options picker row clipped the Reload link (`3330bd783`: the label sits above the picker, as in Wad Tool; the ST and WT layouts needed nothing). **Left open:** (a) the change markers of the preview editor (finding 9); (b) the HC window title: the title bar is filled with `window.activeBorder`, which is the contrast border (`#6FC3DF`) on `vscode.dark-high-contrast`, and the title text is white on it (about 1.9:1); the `Window` template of DarkUI fills the title bar from `Color_Window_Frame` for every theme, so a fix is a title bar text token for HC (R10); (c) the Tomb Editor window has Windows Forms panels (the Items list and the like) that keep the WinForms colours under every theme, as documented; (d) TI could not open the copied project (".trproj file is invalid", an older project format), so the studio inside the WinForms TombIDE was not driven; (e) not driven: the dropdown popup of the picker as part of the window image (it is a separate window, captured on its own for ST), "Open themes folder" (not clicked, to avoid opening Explorer) and TIW with the code colour override (lane SS did it). |
| D1 | Done 2026-12-07 (final pass, `22a4f140b`). `TombLib.Theming.Wpf/Themes/README.md` is a user document now: where each picker is, the user folder of each app (`Configs\Themes` beside the program for TE, WT, ST and the WinForms TombIDE; `Themes` in the configuration folder of `TombIDE.Wpf`), the `.json` and `.vsix` files that are read and their ids, what the colours do (VS Code keys, the defaults of the kind, the kind rule), the `darkui` object and `textRendering`, the issues (listed or not, `(missing)`), brightness for Dark only, and the WinForms scope; the notes on the bundled folder moved under "For maintainers". The status of `DARKUI-WPF-REWORK-PLAN.md` has the R9 row. |
| X1 | Done 2026-12-07 (lane X, commit `038360b28`): `CodeKitThemeSeam.WorkbenchColors(ColorTheme)` returns `theme.WorkbenchColors` converted to `Color` (alpha kept, ordinal keys); the `topFileText` parameter is gone (`LoadedTheme` was its only caller); the class doc and section 3 of this plan no longer speak of 82.1; `DarkUiSectionReader.ReadWorkbenchColors` stays for `BuiltInTheme` and the tests. The three `[Ignore]` tests run and pass; the test that pinned the 82.1 limit is deleted. Deviations: the Dark Modern test asserted more than 50 `ThemeKey` tokens, which the chain does not give (39 resolve from keys, 152 colours are in the map), so it now compares the resolve of the whole chain with a resolve from the top file alone (the chain gives more colours and more keyed tokens); `Themes/README.md` (user document) no longer says that included window colours are ignored. |
| X2 | Done 2026-12-07 (lane X, commit `906d478e8`, plus the regenerated token consumers in the status commit): `NickelonyThemeBridge.xaml` maps `TreeListRowElementBackgroundHover`, `CompletionPresenterRowBackgroundHover` and `ChangeReviewPanelListRowBackgroundHover` to `Color_List_Overlay_Hover`, `ChangeReviewPanelButtonBackgroundPressed` to `Color_Button_Overlay_Pressed` and `ChangeReviewPanelButtonForegroundPressed` to `Color_Button_Text`; `Contribute` writes `EditorSurfaceScrollBarThumbCornerRadius` (from `Metric_CornerRadius_ScrollThumb`), `ChangeReviewPanelButtonCornerRadius` (from `Metric_CornerRadius_Control`) and `EditorAvalonDockPresenterMenuButtonStyle` (based on `ToolBar.ToggleButtonStyleKey`) into the fresh bridge dictionary of each apply, so a theme switch rewrites them. `ChangeReviewPanelButtonStyle` and `ChangeReviewPanelListRowStyle` are left to the package (its styles read the mapped keys); the two Avalonia style classes have no WPF key. `ThemeBridgeCoverageTests`: the lists `s_newBrushKeys`, `s_newRadiusKeys`, `s_newKeysLeftToThePackage` (with the reason) and the test `EveryNewKeyOfToolkit10_IsMappedToATokenOnEveryTheme_OrLeftToThePackageWithAReason`; the hover keys join the hover-overlay test and the pressed and hovered pairs join the contrast pairs. `Color_Button_Text` and `Color_Button_Overlay_Pressed` gained the bridge as a consumer in `darkui-tokens.json` and `DARKUI-WPF-TOKEN-TABLE.md` (regenerated). |
| X3 | Done (lane Y, commits `0b1956b5f` golden, `8b7cb2757` host, `ec499099b` dialog layout, `88212a8b5` ColorField, `c9983074d` deletion). Size golden first (`TombEditor.Tests/ColorPickerWindowTests.cs`, the view laid out at the 376 px content width of the 390 px window: 507 px high with the DarkUI picker, in Dark and Light). `TombLib.WPF` references `Nickelony.Toolkit.ColorPicker.Wpf`. `Theming/ToolkitColorPickerStyle.xaml` maps 24 of the 31 keys to tokens; 7 stay with the package (thumb of the square and the sliders, 4 keys; checkerboard, 2 keys and its size), each with its reason in `TombLib.Theming.Wpf.Tests/ToolkitColorPickerStyleTests.cs` (coverage, a switch over the five built-in themes, the left-out keys take the Dark or Light file of the package). `DialogsThemeBridge.Contribute` merges the package Dark/Light file and the style (`ColorPickerDictionaryUri`), so every host follows a theme switch with no new registration. `ColorPickerWindow` hosts the picker (`IsExpanded` True, `IsAlphaEnabled` False, `UpdateColorLive` True, `Color` two-way, labels from 18 new `ColorPicker.*` keys of `TombLib.json`); the picker's own OK and Cancel end the dialog (`ColorCommitted`, `ColorCanceled` call the view model commands), Escape on the view cancels, the window close button cancels; `ColorPickerViewModel` holds `ArgbColor SelectedColor`, an editable `ColorPalette CustomColors` and `SaveCustomCommand` (`SetSlot` on the slot last chosen, else the first empty one, else slot 0); `ColorPickerService` maps `ColorScheme.CustomColors` (W above 0 is a colour, otherwise an empty slot, stored as zero) and writes the palette back only when the dialog is accepted, as before; the 26 `PickColor(` call sites are untouched. P5: `ArgbColor.TryParse("FF8800")` alone FAILS (it wants the `#`); the picker's hex field prepends it (`TryApplyHex`), and the test drives the field with Enter: `FF8800` gives orange, no error border (nothing worked around upstream). Size after: 381.92 px. The first Toolkit version was 435.92 px (71 px shorter than the old 507: the picker carries its own OK and Cancel and its custom colours, so the group box, the swatch list and the button row go, and the square is 140 px high where the old surface was 190); the layout fix (`ec499099b`) draws the picker without its box (`BorderThickness` 0, `Background` Transparent, `Padding` 16 as the one distance to the window edge) and puts the Save button in the same Grid cell as the picker, bottom left on the line of OK and Cancel with their padding (margin from the same `PickerPadding` resource), which removes the row below: 54 px less. Test `TheSaveButton_SharesTheRowOfOkAndCancel...` checks the bottom line, the height, the left edge and no overlap. **ColorField migrated** (`88212a8b5`, TombIDE.Wpf): the popup is the Toolkit picker (`IsExpanded` True, `IsAlphaEnabled` False, `UpdateColorLive` True, `Padding` 8, `BorderThickness` 0, `Background` Transparent, 272 px wide), the recent colours (seeded from the field's `Recent` on open, 8) and the standard colours (a `ColorPalette`) are palettes of the picker, labels from new keys under `TombIDE.Shell.Game.View.Color` in `TombIDE.json`; OK or Enter in the picker keeps the colour and closes, Cancel or Esc puts back the opening colour; a key outside an edit ends the popup as before; public API unchanged (`SelectedColor`, `AutomationName`, `Recent`, `Standard`, the converters, plus `ArgbConverter`); `GamePageViewTests` colour-field test adapted to the Toolkit picker type and one test added. `DialogsThemeBridge` is registered through `WPFInitializer` in TombIDE and in `WpfTestHost`. **Deletion done** (`c9983074d`): `ColorPicker.xaml(.cs)` removed, nothing else was used only by them, consumers regenerated. Guards: `darkui-tokens.json` consumers and `DARKUI-WPF-TOKEN-TABLE.md` regenerated (the new XAML file reads the tokens), the stale `ColorPickerService.cs` entry removed from `host-allowlists.json` (the service no longer reads a WPF colour); no ceiling changed, no DarkUI pixel golden changed. Screenshots: in-process `RenderTargetBitmap` of the dialog (Dark, Light) and of the opened ColorField popup (Dark), no app launched. |

## Review 7 decisions (Opus, before the lanes; these override the sections below)

- **R7-1. Stale bundled copies in the shared user folder.** Old installs, and every TI build until I4, have the 17 bundled files, their
  licences and `themes.json` in `<program>\Configs\Themes`, which D6 makes the shared user folder. Skipping only `themes.json` would list
  each bundled file a second time as `user.<file>`. Rule: when the user folder holds a `themes.json`, the loader skips that file and every
  file it lists, without an issue. B2 adds this to its done-when, with a test of a user folder that holds the bundled set plus one real user
  file (only the real one is listed).
- **R7-2. The `HostCSharpColour` allow-list replaced the ceilings** (lane r9-misc, merged as `2c6ddde1d`): `Goldens/host-allowlists.json`
  lists files with reasons, and `Colors.Brightness` is no longer counted. Wherever this plan says that a slice lowers a `HostCSharpColour`
  ceiling (section 6 brightness row, C1, G2, section 8.3), read instead: the allow-list must still pass; a file that loses all its reads
  loses its entry (the stale-entry check fails until it does).
- **R7-3. Lanes branch from the current `Nickelony/DarkUI-rework` head**, not from `cec722601`; it carries this plan and the r9-misc lane.
- **R7-4. Decisions D1 to D22 are accepted as written**, and listed for the owner's veto in `DARKUI-WPF-OVERNIGHT-DECISIONS.md` by
  reference to section 9.
- **R7-5. Opus review after B4**, as section 7 recommends, before lane T starts.

## Review 8 (Opus, after B4)

`AppThemeService` is accepted as built (`b289e6438`, `0e27fa08f`): one swap per apply, `Preview` never saves, `SelectAsync` saves once after the apply, the missing-theme fallback returns only while the fallback is shown, the live edit compares file stamps, a failing contributor is logged and skipped, and a second service takes the slot with a warning. One rule for the later lanes: a theme applied past the service is matched to its built-in entry by `ThemeCatalogEntry.Label` against `ThemeDefinition.Name` (the host scan forbids the palette enum read), so the `Label` of a built-in entry stays the built-in name; the picker localizes what it shows, never the entry. `Preview` and `SelectAsync` throw `ArgumentException` for an unknown id, so the picker catches it for a file that went away while the list was open, and `ApplyStored` is the revert.

## 1. What the code has today (the facts the plan builds on)

- **Theme choice.** No app has a theme picker. TE persists `Configuration.UI_WpfTheme` (`Theme`, default `Theme.Dark`,
  `TombEditor/Configuration.cs:206`) and passes it to `WPFInitializer.InitializeWPF` (`TombEditor/Program.cs:57`); the TE Options window
  cannot show it (its reflection reader has no enum case). WT, ST, TIW and TI always start on Dark (`InitializeWPF()` default,
  `TLW/WPFInitializer.cs:26`). The only theme UI is the code colour theme of SS: setting `editor.theme` (`SS/Settings/StudioSettings.cs:59`,
  empty = the default of the palette), page `SS/Settings/ThemeOptionsPage.cs` with `ThemePageViewModel` and `ThemeOptionsView`.
- **Applier.** `DUI/ThemeManager.cs`: `Apply(Theme)` builds from the token table (Dark brightness applied there), `Apply(ThemeDefinition)`
  builds a resolved theme, both swap one detached dictionary (`Swap`). `Reapply()` decides by the private flag `s_isBuiltIn`, set by
  whichever overload ran last (the review 4 nit). Events: `ThemeChanged` (`Action<Theme>`), `ThemeDefinitionChanged`.
- **Built-in theme files.** The five files of `DUI/Themes` (Dark, Dark (Original), Light, Black, Classic; no `include`, 73 KB) are **not
  embedded**: `DUI/DarkUI.WPF.csproj` embeds only `darkui-tokens.json` and `vscode-color-defaults.json`. At run time the built-in themes come
  from the token table; the files serve the tests and the VS Code package.
- **Script themes.** `TSW/Theming`: `ScriptThemeService` (watcher, debounce 400 ms, one read at a time, events on the captured context),
  `ScriptThemeCatalog`, `ScriptThemeLoader` (bundled manifest `themes.json`, user `.json`, `.vsix` with extraction to `Cache\ThemeExtensions`,
  ids `user.<file>` and `user.<vsix>.<slug>`), `ScriptTheme`, `ScriptThemeIssue`, `ScriptThemeKinds`. The loader and the catalog use only
  `Nickelony.CodeKit.ColorThemes` and logging; the service and `ScriptThemeCatalog.LoadBundled` take `IScriptResourceLocator` only to find
  `Configs/Themes`. Only `ScriptSemanticTokenStyleResolver` uses `CodeKit.Editor.Wpf`. The bundled themes (17, 400 KB, with licences) are
  content of TSW copied to `Configs\Themes`.
- **Editor colours.** `SS/Documents/EditorThemeService.cs` (scoped per project) writes `EditorThemeColorApplier.Apply(application.Resources,
  theme.Colors)` and `EditorTabSurface.Apply` into the application resources after the palette swap, then calls
  `HostedThemeRoots.RequestRefresh()`: a second and third invalidation walk.
- **Bridges.** `WB/Theming/NickelonyThemeBridge.cs` re-merges 9 package theme files, `NickelonyThemeBridge.xaml` (106 keys, brushes with
  `DynamicResource` colours) and a copy of `TLW/Theming/DialogsThemeBridge.xaml` on every `ThemeDefinitionChanged`; `DialogsThemeBridge`
  (TLW) does the same for Dialogs and Modal. Installed by `TIW/Program.cs:192`, `SS/Workbench/WorkbenchFactory.cs:72` and
  `TLW/WPFInitializer.cs:46`.
- **Theme identity ratchet** (`Tests/DarkUI.WPF.Tests/Goldens/host-ratchets.json`, `HostThemeIdentity`): TLW 1
  (`WPFInitializer.cs`, `Theme theme = Theme.Dark`), TE 1 (`Configuration.cs`), Demo 3 (`DarkUI.WPF.Demo/App.xaml.cs:12,18`).
- **Brightness.** `DarkUI.WPF.Config.Colors.Brightness` is set by TE (`Program.cs:55`), WT (`Program.cs:33`), ST (`Program.cs:65`,
  `SoundToolDialogs.cs:73`); TE and WT label it "requires restart", ST applies it live through `ThemeManager.Reapply()`. No product code sets
  the WinForms `DarkUI.Config.Colors.Brightness`.
- **Options windows.** TE `Features/Dialogs/Options/OptionsWindow.xaml` and `OptionsWindowViewModel.cs` (tabs, groups, `OptionKind`,
  Apply/OK/Cancel, `ILocalizationService`); WT the same pattern under `WadTool/Features/Dialogs/Options`; ST `Views/OptionsWindow.xaml` and
  `ViewModels/OptionsViewModel.cs` (one hard-coded "General" page, `Localizer.Instance`); SS the Workbench Options window with custom pages
  (`IOptionsResettablePage`, drafts, Apply/OK/Cancel); TIW and TI have no options window of their own.
- **Settings files.** TE, WT, ST: `ConfigurationBase` XML in `<program>\Configs\*.xml`. TIW: `TombIDE.Core/Settings/IdeSettings.cs` (JSON
  record in `%APPDATA%\TombIDE\WpfPreview` or `--config-dir`). TI: `TombIDE.Shared/IDEConfiguration.cs` (XML in `<program>\Configs`).
- **CodeKit.** The locked 10.9 source (`LS8/CodeKit/ColorThemes/Nickelony.CodeKit.ColorThemes`) has `ColorTheme(Name, Kind, TokenTheme,
  SemanticTokenStyles, EditorColors)` plus the init property `WorkbenchColors` (raw `colors` after includes, alpha kept), and
  `ColorThemeReader.Read(json, baseDirectory, kind)` / `ReadFile`. It depends on CodeKit.TextMate, Toolkit.ColorSpaces and
  Logging.Abstractions only: no WPF, no AvalonEdit. The repository builds against `1.0.0-preview.82.1` (`Directory.Build.props`), which has
  `ColorTheme.Colors` and no `WorkbenchColors`. BREAKS-10.9: CV-N4 renames `Colors` to `EditorColors`; I262 makes `Read` throw for a relative
  `baseDirectory` when the text names an include.

## 2. Target design

### 2.1 Layers and references

```
DarkUI.WPF                    built-in theme files (embedded), BuiltInThemes, ThemeResolver, ThemeManager (+ contributor slot)
  ^
TombLib.Theming.Wpf (new)     catalog, selection, persistence, watching, the one Apply; IThemeContributor
  refs: DarkUI.WPF, Nickelony.CodeKit.ColorThemes, Microsoft.Extensions.Logging.Abstractions
  ^                    ^                          ^
TombLib.WPF            TombLib.Scripting.Wpf      (TombLib.Workbench.Wpf through TombLib.WPF)
  WPFInitializer,        EditorColorsContributor    NickelonyThemeBridge becomes a contributor
  DialogsThemeBridge     (CodeKit.Editor.Wpf)
  as contributor,
  ThemePicker view/VM
  ^
TE, WT, ST, TIW, TI, SS
```

WT and ST reach TTW through TLW and get CodeKit.ColorThemes, CodeKit.TextMate (engine-neutral rule engine) and Toolkit.ColorSpaces: no
AvalonEdit, no scripting stack. A guard test (slice G3) keeps it that way. TTW is a non-scripting project, so it uses four spaces
(`.editorconfig`); code moved from TSW (tabs) is re-indented.

`TombLib.Theming.Wpf.csproj`: `UseWPF`, `Nullable` enable, `ImplicitUsings` disable, `GenerateDocumentationFile`, `WarningsAsErrors CS1591`,
`EnforceCodeStyleInBuild` (as TSW); `PackageReference` `Microsoft.Extensions.Logging.Abstractions` and `Nickelony.CodeKit.ColorThemes`
(`$(NickelonyVersion)`); `ProjectReference` DUI; `InternalsVisibleTo TombLib.Theming.Wpf.Tests`; `Content Include="Themes\**\*"
Exclude="Themes\README.md"` with `TargetPath Resources\Themes\%(RecursiveDir)%(Filename)%(Extension)`.

### 2.2 DarkUI.WPF additions (no new dependency)

```csharp
// DUI/Theming/BuiltInTheme.cs
public sealed record BuiltInTheme(string Id, string Name, VsCodeThemeKind Kind, Theme? Palette, string FileName)
{
    public string ReadText();                  // the embedded file
    public ThemeDefinition GetDefinition();    // Palette set: ThemeDefinition.FromBuiltIn(Palette); else the file resolved once (cached)
}

// DUI/Theming/BuiltInThemes.cs
public static class BuiltInThemes
{
    public static BuiltInTheme Dark { get; }           // "darkui.dark", Palette Dark
    public static BuiltInTheme Light { get; }          // "darkui.light"
    public static BuiltInTheme Black { get; }          // "darkui.black"
    public static BuiltInTheme Classic { get; }        // "darkui.classic", Palette WinRoomEdit
    public static BuiltInTheme DarkOriginal { get; }   // "darkui.dark-original", Palette null (resolved from its file)
    public static IReadOnlyList<BuiltInTheme> All { get; }   // Dark, Light, Black, Classic, Dark (Original)
    public static BuiltInTheme? Find(string? id);            // ordinal ignore case
    public static BuiltInTheme? FromPalette(Theme palette);
    public static BuiltInTheme? FromLegacyName(string? name); // "Dark", "Black", "Light", "WinRoomEdit" as TE's XML wrote them
}

// DUI/ThemeManager.cs
public static void Apply(BuiltInTheme theme);                 // Palette set: Apply(Palette); else Apply(GetDefinition())
public static void SetContributor(Action<ThemeDefinition, ResourceDictionary>? contributor);
public static double DarkBrightness { get; set; }             // sets Config.Colors.Brightness; Reapply when Current is built-in Dark

// DUI/Theming/ThemeDefinition.cs
public bool IsBuiltIn => Sources.Count > 0 && Sources.Values.All(static source => source == TokenSource.BuiltIn);

// DUI/Theming/DarkUiSectionReader.cs
public static IReadOnlyDictionary<string, Color> ReadWorkbenchColors(string themeText);  // the top-level "colors" literals; no includes
```

- The contributor is called in every `Apply` path (`Apply(Theme)`, `Apply(ThemeDefinition)`, `Reapply`) after `ThemeDictionaryBuilder.Build`
  and before `Swap`, with the definition that is applied (for `Apply(Theme)`: `ThemeDefinition.FromBuiltIn(theme)`). One slot, one owner
  (`AppThemeService`), which orders its contributors; ThemeManager lets an exception of the slot propagate (DarkUI has no logging), the
  owner catches per contributor.
- `Reapply()` reads `Current.IsBuiltIn` instead of `s_isBuiltIn` (the flag is deleted); `Apply(ThemeDefinition)` of a definition with
  `IsBuiltIn` takes the `Apply(Theme)` path, so the brightness option applies however a built-in theme is applied.
- The five files become `<EmbeddedResource Include="Themes\*.json" LogicalName="DarkUI.WPF.Themes.%(Filename)%(Extension)" />`; the files on
  disk stay the sources (one file, two uses). `FromLegacyName` uses `Enum.TryParse<Theme>` inside DUI, which the host scans exclude.

### 2.3 TombLib.Theming.Wpf types

```csharp
namespace TombLib.Theming.Wpf;

public enum ThemeSource { BuiltIn, Bundled, User }

/// One theme the user can pick. Id is what the settings store.
public sealed record ThemeCatalogEntry(string Id, string Label, string Origin, ThemeSource Source, VsCodeThemeKind Kind, string? FilePath)
{
    public bool IsDark { get; }                              // Kind Dark or HighContrastDark
    internal BuiltInTheme? BuiltIn { get; init; }
    internal LoadedTheme? Loaded { get; init; }              // the read file: CodeKit theme, darkui section, workbench colours, stamp
}

public sealed record ThemeFileIssue(string File, string Message, int Line = 0, int Column = 0);   // from ScriptThemeIssue

public sealed class ThemeCatalog                             // from ScriptThemeCatalog; immutable
{
    public static ThemeCatalog Empty { get; }
    public IReadOnlyList<ThemeCatalogEntry> Entries { get; } // built-ins, bundled (manifest order), user (origin, label)
    public IReadOnlyList<ThemeFileIssue> Issues { get; }
    public ThemeCatalogEntry? Find(string? id);
}

public interface IThemeSelectionStore
{
    string? Load();
    ValueTask SaveAsync(string id, CancellationToken cancellationToken = default);
}

public static class ThemeSelectionStore
{
    public static IThemeSelectionStore FromDelegates(Func<string?> load, Func<string, CancellationToken, ValueTask> save);
    public static IThemeSelectionStore InMemory(string? initialId = null);
}

public sealed record AppThemeOptions(IThemeSelectionStore Store, string UserFolder)
{
    public static string ProgramUserFolder { get; }          // <program>\Configs\Themes
    public static string DefaultBundledFolder { get; }       // <program>\Resources\Themes
    public string BundledFolder { get; init; } = DefaultBundledFolder;
    public string? ExtractionFolder { get; init; }           // null: Cache\ThemeExtensions beside UserFolder (as today)
    public TimeSpan Debounce { get; init; } = TimeSpan.FromMilliseconds(400);
    public bool ShellFollowsTheme { get; init; } = true;     // false in TI: the WinForms frame stays dark (picker note)
}

public interface IThemeContributor
{
    int Order { get; }                                       // lower first; a later write of the same key wins
    void Contribute(ThemeContribution contribution);
}

public sealed class ThemeContribution
{
    public ThemeDefinition Definition { get; }
    public ResourceDictionary Resources { get; }             // the detached dictionary that ThemeManager swaps in next
    public ThemeCatalogEntry? Entry { get; }                 // null when someone applied a theme past the service
    public ColorTheme? CodeTheme { get; }                    // lazy: the CodeKit theme of Entry (built-ins parsed on first ask)
    public IReadOnlyDictionary<string, ArgbColor>? EditorColors { get; }   // through CodeKitThemeSeam
}

public sealed class AppThemeService : IDisposable
{
    public AppThemeService(AppThemeOptions options, ILogger<AppThemeService>? logger = null);
    public ThemeCatalog Catalog { get; }
    public ThemeCatalogEntry Current { get; }                // never null; the fallback when the stored id is missing
    public string StoredId { get; }                          // what the store holds ("" before any choice)
    public bool IsStoredMissing { get; }
    public string UserFolder { get; }
    public bool ShellFollowsTheme { get; }
    public event EventHandler? CatalogChanged;               // on the context of StartWatching
    public event EventHandler? CurrentChanged;
    public void ApplyStored();                               // startup: one swap
    public void Preview(string id);                          // apply, do not persist (picker selection)
    public Task SelectAsync(string id, CancellationToken cancellationToken = default);   // apply and persist
    public void Reapply();
    public IDisposable AddContributor(IThemeContributor contributor);   // reapplies; dispose removes and reapplies
    public ColorTheme? GetCodeTheme(ThemeCatalogEntry entry);
    public IReadOnlyDictionary<string, ArgbColor>? GetEditorColors(ThemeCatalogEntry entry);
    public void StartWatching();
    public void Reload();
}
```

Internal types: `ThemeFileLoader` (from `ScriptThemeLoader`: manifest, user `.json`, `.vsix`, extraction, issues), `ThemeCatalogWatcher` (from
`ScriptThemeService`: watcher, debounce, serialized reads, events on the captured context, no throw from the pool), `ThemeKinds` (from
`ScriptThemeKinds`, plus `ColorThemeKind` to `VsCodeThemeKind`: `HighContrast` to `HighContrastDark`), `LoadedTheme`, `ThemeLoad` (one
file to a `ThemeDefinition`) and `CodeKitThemeSeam` (section 3).

**One catalog.**
1. The five `BuiltInThemes.All` first (origin "DarkUI"; no file is parsed for the list).
2. The bundled themes of `BundledFolder/themes.json` (the 17 of today, moved from TSW, ids unchanged).
3. The user folder: every top-level `.json` (except a leftover `themes.json`, see decision D6) and every `.vsix`, ids unchanged
   (`user.<file>`, `user.<vsix>.<slug>`), so a stored `editor.theme` of SS stays valid.
A duplicate id is an issue, as today.

**One Apply.**
1. `AppThemeService` owns `ThemeManager.SetContributor` from its constructor until `Dispose`.
2. `Preview(id)` or `SelectAsync(id)` finds the entry. A built-in with a palette goes through `ThemeManager.Apply(BuiltInTheme)`: the token table,
   no CodeKit, no `VsCodeColorDefaults`, the brightness option. Any other entry is resolved once per file stamp and cached:
   - the text was read once by the catalog read (`File.ReadAllText`);
   - CodeKit read that text (`ColorThemeReader.Read(text, fullDirectory, kindOfManifest)`) and `DarkUiSectionReader.Read(text)` read the
     `darkui` object;
   - `ThemeResolver.Resolve(entry.Label, ThemeKinds.ToVsCode(codeTheme.Kind), CodeKitThemeSeam.WorkbenchColors(codeTheme, text), section)`
     makes the definition, and `ThemeManager.Apply(definition)` applies it.
3. ThemeManager builds the palette and calls the slot. The service runs its contributors by `Order`; each writes into the same detached
   dictionary (keys, or merged dictionaries), and a failing contributor is logged and skipped.
4. ThemeManager swaps once and raises `ThemeDefinitionChanged`. Nothing writes application resources after the swap.

Contributor orders:
- 100: `DialogsThemeBridge` (TLW). It merges the Dialogs and Modal package files and `DialogsThemeBridge.xaml`, and sets
  `ModalWindowStyle`.
- 200: `NickelonyThemeBridge` (WB). It merges the other package files, a fresh `NickelonyThemeBridge.xaml`, the dialogs XAML again (so it
  wins over the message box keys, as today) and the find bar styles.
- 300: `EditorColorsContributor` (TSW). It writes the editor colours as own keys of the dictionary, so they outrank both bridges, as the
  bridge documentation requires.
- 310: `EditorTabSurface` (SS). It writes the two selected-tab colours from the editor surface.

Own keys of a `ResourceDictionary` win over its merged dictionaries, and a later merged dictionary wins over an earlier one, which gives
exactly today's precedence.

**Startup.** `ApplyStored` needs no catalog read when the stored id is a built-in (all of today's users). Otherwise it reads the catalog
synchronously (tens of ms, `.vsix` extraction cached) before the first window. `StartWatching` runs after the main window shows.

**Missing stored theme.** Apply `BuiltInThemes.Dark`, keep the stored id, log a warning (NLog through the logger), set `IsStoredMissing`, show
the id as a "missing" line in the picker, and apply it automatically when a later catalog read finds it.

**Live edit.** When the watcher reads a changed file of the applied entry (new stamp), the service resolves and applies it again; a theme
author sees the edit without reopening the picker.

### 2.4 What moves, what stays

| Today | R9 |
|---|---|
| `TSW/Theming/ScriptThemeLoader.cs`, `ScriptThemeCatalog.cs`, `ScriptThemeService.cs`, `ScriptTheme.cs`, `ScriptThemeIssue.cs`, `ScriptThemeKinds.cs` | Copied into TTW as `ThemeFileLoader`, `ThemeCatalog`, `ThemeCatalogWatcher`, `ThemeCatalogEntry`, `ThemeFileIssue`, `ThemeKinds` (B2); the TSW originals and `Tests/TombLib.Scripting.Wpf.Tests/ScriptThemeCatalogTests.cs`, `ScriptUserThemeTests.cs` deleted in I4 when SS no longer uses them. `IScriptResourceLocator` leaves the theme code (the bundled folder is an option). The manifest `defaults` (dark VS15, light Light Modern) is no longer read: "same as the window theme" replaces it. |
| `TSW/Themes/**` (bundled, with `README.md` and licences) | `git mv` to `TTW/Themes/**` in B2, output `Resources\Themes`. Until I4 the TSW csproj includes `..\TombLib.Theming.Wpf\Themes\**` with the old `Configs\Themes` target, so SS keeps working between the lanes. |
| `TSW/Theming/ScriptSemanticTokenStyleResolver.cs` | Stays (editor-specific). |
| `SS/Documents/EditorThemeService.cs` | Rewritten (I3a): no resource writes; it registers `EditorColorsContributor` with the code-colour override, gives views `ScriptEditorView.Theme`, reapplies on a setting change. |
| `SS/Documents/EditorTabSurface.cs` | Becomes an `IThemeContributor` (Order 310) reading the surface keys from `contribution.Resources`. |
| `WB/Theming/NickelonyThemeBridge.cs` | Becomes `sealed class NickelonyThemeBridge : IThemeContributor` with `static void EnsureRegistered(AppThemeService themes)` (idempotent per service); `Install`, `Uninstall`, `Current`, `GetPackageThemeUris(Theme)`, `IsDark(Theme)` and the subscription go. `NickelonyThemeBridge.xaml` stays as the mapping, merged fresh into the detached dictionary (decision D7). |
| `TLW/Theming/DialogsThemeBridge.cs` | Becomes `sealed class DialogsThemeBridge : IThemeContributor`; `MapModalWindowStyle(Application, ResourceDictionary)` and `DictionaryUri` stay public (WB uses them). |
| `TLW/Theming/HostedThemeRoots.cs` | Unchanged (stays on `ThemeDefinitionChanged`); `EditorThemeService` stops calling `RequestRefresh`, the swap is the only change. |

## 3. The 10.9 seam

All the code that reads what the CodeKit package version offers about the colours of a theme is in one internal file, `TTW/CodeKit/CodeKitThemeSeam.cs`
(the build is on Toolkit 1.0.0-preview.83.3 since the merge of `Nickelony/TombIDE-Rewrite`; slice X1 is done, so this section is history for the
82.1 limit that it had):

```csharp
internal static class CodeKitThemeSeam
{
    // theme.EditorColors (CV-N4; it was theme.Colors on 82.1).
    public static IReadOnlyDictionary<string, ArgbColor> EditorColors(ColorTheme theme);

    // theme.WorkbenchColors (I554), each ArgbColor converted to a System.Windows.Media.Color; CodeKit resolves the includes.
    public static IReadOnlyDictionary<string, Color> WorkbenchColors(ColorTheme theme);
}
```

Every other R9 file reads editor colours through `ThemeContribution.EditorColors` or `AppThemeService.GetEditorColors`, never `ColorTheme.EditorColors`,
so a change of the CodeKit shape touches only this file. A theme whose `colors` sit in an included file (bundled Dark+ and Dark Modern, many `.vsix`
themes) now resolves its chrome from the included colours. `DarkUiSectionReader.ReadWorkbenchColors` stays for the built-in embedded files
(`BuiltInTheme`), which have no `include`.

**When the preview lands** (the coordinator merges `Nickelony/TombIDE-Rewrite`, which carries the package bump and the CV-N4 rename of every
host file, into `Nickelony/DarkUI-rework` first):
1. The merge itself: `CodeKitThemeSeam.EditorColors` becomes `theme.EditorColors` (one word; the merge must compile).
   - Files that R9 rewrote or deleted and that the host lane renamed: `SS/Documents/EditorThemeService.cs:179` (rewritten),
     `SS/Settings/ThemeOptionsView.xaml.cs:69` (rewritten), `TSW/Theming/ScriptThemeLoader.cs` (deleted by I4), the tests
     `ThemePreviewTests.cs:28` (rewritten), `ScriptThemeCatalogTests.cs:163` (deleted). Take R9's side.
   - `Tests/TombLib.Scripting.Wpf.Tests/Theming/ThemeProbe.cs:40,43` stays and takes the rename.
2. Slice X1: `CodeKitThemeSeam.WorkbenchColors` returns `theme.WorkbenchColors`; `DarkUiSectionReader.ReadWorkbenchColors` stays for the
   built-in files; the `[Ignore]` tests run.
3. Slices X2 (U7 and D13 host side) and X3 (T6), section 7.

## 4. Persistence and migration

One theme id string per app, written through `IThemeSelectionStore`; absent or empty means `darkui.dark`.

| App | Setting | File | Migration | Store adapter (slice) |
|---|---|---|---|---|
| TE | `Configuration.UI_ColorTheme` (`string?`) | `<program>\Configs\TombEditorConfiguration.xml` | `UI_WpfTheme` becomes `string? UI_WpfTheme` (legacy, read only): `XmlSerializer` reads the old `<UI_WpfTheme>Light</UI_WpfTheme>` as text. `Program.cs`: `UI_ColorTheme ??= BuiltInThemes.FromLegacyName(UI_WpfTheme)?.Id; UI_WpfTheme = null;` (a null string is not written back). `WinRoomEdit` maps to `darkui.classic`. | `ThemeSelectionStore.FromDelegates` in `TE/Program.cs`, save = set and `SaveTry()` (C1) |
| WT | `Configuration.UI_ColorTheme` | `<program>\Configs\WadToolConfiguration.xml` | none (always Dark before) | `WT/Program.cs` (W1) |
| ST | `Configuration.UI_ColorTheme` | `<program>\Configs\SoundToolConfiguration.xml` | none | `ST/Program.cs` (S1) |
| TIW | `IdeSettings.ColorTheme` (`string?` init) | `<configDir>\IdeSettings.json` | none | `TIW/Hosting/IdeSettingsThemeStore.cs`; `Program.cs` reads `IdeSettings` once before `InitializeWPF` (no synchronization context exists yet, one small file), save = `UpdateAsync(s => s with { ColorTheme = id })` (I1) |
| TI | `IDEConfiguration.ColorTheme` (`string`) | `<program>\Configs\TombIDEConfiguration.xml` | none | `TI/Program.cs`, save = `Save()` (I2) |
| SS | `editor.theme` stays, new meaning: code colours override, empty = the code colours of the window theme | `ScriptingStudioSettings.json` | none needed: an empty value gave VS15 on Dark and Black and Light Modern on Light and Classic, and the built-in files carry exactly those code colours (test in I3a); a stored id keeps its bundled or user id | (I3a) |

User folders: TE, WT, ST and TI use `AppThemeOptions.ProgramUserFolder` (`<program>\Configs\Themes`, already the TI user folder through
`StudioSettingsOptions.Default.ThemesFolder`), so one dropped file shows in every tool of the folder; TIW keeps `<configDir>\Themes`
(`TIW/Hosting/StudioServiceCollectionExtensions.cs` builds `StudioSettingsOptions` from `configDir`).

Fallback: section 2.3, "Missing stored theme". A selection is persisted only by `SelectAsync` (Apply or OK of a picker), never by a fallback.

## 5. The picker

One shared compact picker in TLW, embedded in each app's existing options UI.

`TLW/Theming/ThemePickerViewModel.cs` (CommunityToolkit `ObservableObject`, `ILocalizationService` with `WithKeysFor(this)`):

```csharp
public sealed partial class ThemePickerViewModel : ObservableObject, IDisposable
{
    public ThemePickerViewModel(AppThemeService themes, ILocalizationService localization, Action<string>? openFolder = null);
    public ObservableCollection<ThemePickerItem> Items { get; }         // grouped by Group in the view
    [ObservableProperty] private ThemePickerItem? _selectedItem;        // selecting previews it (150 ms debounce)
    public ObservableCollection<string> Issues { get; }                  // catalog issues, then the resolver issues of the selection
    public bool HasIssues { get; }
    public bool HasChanges { get; }
    public bool IsBrightnessApplicable { get; }                          // the selection is darkui.dark
    public string? ScopeNote { get; }                                    // TI only (ShellFollowsTheme false)
    public IRelayCommand OpenFolderCommand { get; }                      // creates the folder, opens Explorer
    public IRelayCommand ReloadCommand { get; }
    public Task CommitAsync(CancellationToken cancellationToken = default);   // SelectAsync(selected)
    public void Revert();                                                // Preview(StoredId) when not committed
    public void SelectDefault();
}

public sealed record ThemePickerItem(string Id, string Label, string Group, bool IsMissing);
```

`TLW/Theming/ThemePickerView.xaml` (+ `.cs`, `InitializeComponent` only) contains:
- a grouped `ComboBox` (groups "DarkUI", the bundled origins, "Your themes"; a missing stored id as "<id> (missing)");
- a `ButtonLink` "Open themes folder" and a `ButtonLink` "Reload";
- an `InfoBar` (`Status.Severity` Warning) listing `Issues` in `MutedText`, collapsed when there are none;
- the scope note as `CaptionText`.

All texts use `{tomb:Localize ...}`. Built-in labels are localized (keys `BuiltIn_darkui_dark` and the others), file themes show their own
label. The strings go in `TLW/Resources/Localization/EN/TombLib.json`, section `ThemePicker`.

Behaviour:
- Selecting previews live: one swap after a 150 ms debounce, so arrow keys do not swap on every step.
- Apply and OK commit, Cancel and closing revert. This is VS Code's behaviour.
- Brightness is an existing option; its row is enabled only while `IsBrightnessApplicable`, with the hint "Brightness changes the Dark theme
  only".
- Brightness applies live through `ThemeManager.DarkBrightness`, so TE and WT drop "(requires restart)" from the label.

Placement, file by file:

| App | Where | Files |
|---|---|---|
| TE | "User interface" tab: a new first group "Theme" with one `OptionKind.ThemePicker` row; the "Color scheme" group stays below it | `TE/Features/Dialogs/Options/OptionsModels.cs` (`OptionKind.ThemePicker`), `OptionTemplateSelector.cs` (template), `OptionsWindow.xaml` (`DataTemplate` hosting `ThemePickerView` bound to the window's `ThemePicker`), `OptionsWindowViewModel.cs` (ctor parameter `AppThemeService? themes = null` through `ServiceLocator.ResolveService`, as its other services; `ThemePicker`; `Apply` and `Ok` become async and commit; `Cancel` and `Dispose` revert; `PageDefaults` selects the default; brightness `IsEnabled`; brightness write goes through `ThemeManager.DarkBrightness`), `TLW/Resources/Localization/EN/TombEditor.json` (`Group_Theme`, `Opt_ColorTheme`, the brightness label) |
| WT | General tab, "User interface" group: the picker row above brightness | `WT/Features/Dialogs/Options/OptionsModels.cs`, `OptionTemplateSelector.cs`, `OptionsWindow.xaml`, `OptionsWindowViewModel.cs` (same changes), `WadTool.json` |
| ST | General page, below Brightness | `ST/Views/OptionsWindow.xaml`, `ST/ViewModels/OptionsViewModel.cs` (takes a `ThemePickerViewModel`; Apply and Accept commit; the window's Cancel reverts through the dialog result), `ST/Services/SoundToolDialogs.cs` (`ShowOptions` creates the picker VM from the injected `AppThemeService` and `ILocalizationService`; `ApplyOptions` uses `ThemeManager.DarkBrightness` instead of `Colors.Brightness` and `Reapply`), `ST/Localization/SoundTool.json` |
| TIW and TI | The SS Options page "Colour theme" (`ThemeOptionsPage`, Order 15): "Window theme" (the shared picker) on top, "Code colours" (the existing list; its automatic line reads "Same as the window theme") below, the editor previews show the effective code colours. The page owns `editor.theme` and the window theme; `HasChanges` is either; `ApplyAsync` commits both, `Cancel` reverts both, `ResetToDefaultsAsync` resets both | `SS/Settings/ThemeOptionsPage.cs`, `ThemePageViewModel.cs`, `ThemeOptionsView.xaml(.cs)`, `EditorPreviewFactory.cs`, `SettingsPreview.cs`, `OptionsService.cs`, `TLW/Resources/Localization/EN/TombIDE.json` (`~TombIDE.Settings.Theme.*`) |

The documentation of the picker (`TTW/Themes/README.md`, moved from TSW and rewritten for users in D1) states the scope:
- where the user folder is in each app, which `.json` and `.vsix` files are read, and what an issue means;
- the `darkui` object and `textRendering`;
- brightness changes the Dark theme only;
- the WinForms frame of TI and the WinForms dialogs of `TombLib.Forms` stay on the WinForms DarkUI colours and do not follow a theme.

## 6. The R9 open items

| Item | Resolution | Slice |
|---|---|---|
| `ThemeManager.Reapply` decides built-in by the last overload (review 4 nit) | `ThemeDefinition.IsBuiltIn` (all sources `BuiltIn`); `s_isBuiltIn` deleted; `Apply(ThemeDefinition)` of a built-in definition takes the `Apply(Theme)` path | A1 |
| `HostThemeIdentity` to 0 | TLW: `InitializeWPF(AppThemeOptions? theming = null, Action<DialogCatalog>? registerDialogs = null)` has no `Theme` parameter (C1). TE: the legacy string property and `BuiltInThemes.FromLegacyName` (C1). Demo: `ThemeManager.Apply(ThemeManager.Current.IsDark ? BuiltInThemes.Light : BuiltInThemes.Dark)` and `ThemeManager.Apply(BuiltInThemes.Dark)` (A4). G2 deletes the `HostThemeIdentity` entries of `host-ratchets.json` and makes `HostThemeIdentityTests` assert 0 in every project and file (no ratchet, the end state). `NickelonyThemeBridge.GetPackageThemeUris(Theme)` and `IsDark(Theme)` (type uses the scan does not count) are deleted in I1. | A4, C1, I1, G2 |
| WinForms scope (review 1 item 9) | Do not feed the 21 (17 brightness-driven) WinForms colours from the resolved definition (decision D16). Documented in the picker README; TI shows the scope note under its picker (`ShellFollowsTheme = false`) | I2, D1 |
| Dark brightness option for user themes | Built-in Dark only (decision D15). `ThemeManager.DarkBrightness` (DUI) replaces the four `Colors.Brightness` writes (TE, WT, ST `Program.cs`, `SoundToolDialogs.cs`), applies live, and lowers the `HostCSharpColour` ceilings of those four files (regenerate) | A1, C1, E1, W1, S1 |
| One HC kind rule (review 3 decision on item 7) | The kind is read once, from CodeKit's `ColorTheme.Kind` (the manifest `uiTheme` wins, then `type`, then luminance) and mapped by `ThemeKinds.ToVsCode`. The chrome resolves an `hc`/`hcLight` file with VS Code's HC defaults (`ThemeResolver`, unchanged). The editor takes CodeKit's `EditorColors` (CodeKit fills the missing editor keys of an HC file from its dark or light kind). The editor chrome keys that the file leaves out (popups, menus, breadcrumb, sticky scroll: CodeKit writes them only when the file describes them) keep the bridge's DarkUI values, because the bridge (Order 200) sits under the editor colours (Order 300) in the same dictionary. `DarkUiSection.Kind` (the file `type`) is not used for user files. | B3, I3a; test in G1 |
| Text rendering of user themes | Honoured: `darkui.textRendering` of the top file (`DarkUiSectionReader`), passed by `ThemeResolver`; absent is `auto`; an invalid value is a `ThemeIssue` that the picker lists and the service logs. No font family for user themes (`Text_FontFamily` stays Tahoma only on the Classic palette). WPF in an `ElementHost` follows through `HostedThemeRoots` (unchanged); AvalonEdit follows its root. A `darkui` object in an included file is not read (documented limit). | B3; test in G1 |

## 7. Slices

Pace: R8 took about 8 Sonnet worker-hours for about 40 slices (12 min per slice on average). R9 slices are fewer but carry new design, so
they are sized individually. Lanes are separate worktrees on disjoint files, merged by the orchestrator; a lane starts when the slices it
depends on are merged.

| Slice | Lane | Content | Files | Done when | Needs | Worker-h |
|---|---|---|---|---|---|---|
| A2 | L | Contributor slot | `DUI/ThemeManager.cs`; `Tests/DarkUI.WPF.Tests/ThemeContributorTests.cs` (new) | The slot runs in `Apply(Theme)`, `Apply(ThemeDefinition)` and `Reapply` before the swap with the applied definition; a contributed key resolves after each; exactly one `MergedDictionaries` replace per apply; `SetContributor(null)` removes it | - | 0.25 |
| A3 | L | Embedded built-in files, `BuiltInTheme`, `BuiltInThemes`, `ThemeManager.Apply(BuiltInTheme)`, `DarkUiSectionReader.ReadWorkbenchColors` | `DUI/DarkUI.WPF.csproj`, `DUI/Theming/BuiltInTheme.cs`, `BuiltInThemes.cs` (new), `DarkUiSectionReader.cs`, `DUI/ThemeManager.cs`, `DUI/Themes/README.txt`; tests `BuiltInThemesTests.cs` | Five entries, unique ids, embedded text equals the file on disk; `GetDefinition` of Dark, Light, Black, Classic equals `FromBuiltIn`; Dark (Original) resolves with no `BaseTheme` token; `FromLegacyName` maps the four enum names and rejects others; `ReadWorkbenchColors` equals the test helper `BuiltInThemeSources.ReadColors` for all five; `BuiltInThemeStartupTests` still shows `Apply(BuiltInThemes.Dark)` leaves `VsCodeColorDefaults.AccessCount` alone | - | 0.4 |
| A1 | L | `IsBuiltIn`, `Reapply` from the definition, `DarkBrightness` | `DUI/Theming/ThemeDefinition.cs`, `DUI/ThemeManager.cs`; tests | Review 4 nit closed: a built-in applied as a definition keeps the brightness on `Reapply`; a user definition stays itself; `DarkBrightness` reapplies only on built-in Dark | A2 (same file, same lane) | 0.2 |
| A4 | L | Demo off the enum | `DarkUI/DarkUI.WPF.Demo/App.xaml.cs` | Demo `HostThemeIdentity` 0 (ratchet regenerated) | A3 | 0.1 |
| B1 | N | Project, solution entry, test project, public types | `TTW/TombLib.Theming.Wpf.csproj`, `ThemeSource.cs`, `ThemeCatalogEntry.cs`, `ThemeFileIssue.cs`, `ThemeCatalog.cs`, `IThemeSelectionStore.cs`, `ThemeSelectionStore.cs`, `AppThemeOptions.cs`, `IThemeContributor.cs`, `ThemeContribution.cs`; `Tomb Editor.sln`; `Tests/TombLib.Theming.Wpf.Tests/*.csproj` (references TTW, TLW, WinForms for `ElementHost`; uses `Tests/Shared/DarkUiTestApplication.cs`) | The solution builds; XML docs complete | - | 0.25 |
| B2 | N | Loader and watcher into TTW (copies), bundled folder moved | `TTW/Catalog/ThemeFileLoader.cs`, `ThemeCatalogWatcher.cs`, `ThemeKinds.cs`; `git mv TSW/Themes TTW/Themes`; `TSW/TombLib.Scripting.Wpf.csproj` (content now from `..\TombLib.Theming.Wpf\Themes`, target unchanged); tests `ThemeFileLoaderTests.cs`, `ThemeCatalogWatcherTests.cs` (adapted from the two TSW test files) | The adapted tests pass on the new types; the user folder skips `themes.json`; one `File.ReadAllText` per top file per read (counted through an internal reader delegate); SS still lists its bundled themes | - | 0.35 |
| B3 | N | The 10.9 seam and `ThemeLoad` | `TTW/CodeKit/CodeKitThemeSeam.cs`, `TTW/Catalog/LoadedTheme.cs`, `ThemeLoad.cs` | A user `.json` with `colors`, a `darkui` override and `textRendering: aliased` resolves with them; an `hc` file resolves with HC defaults and `IsDark`; a file without `type` takes CodeKit's kind; issues of CodeKit and of the section are listed; include tests marked `[Ignore]` (X1) | A3 | 0.35 |
| B4 | N | `AppThemeService` | `TTW/AppThemeService.cs` | Unit tests of section 8.1 pass | A1, A2, B3 | 0.6 |
| C1 | T | TLW wiring, TE migration | `TLW/TombLib.WPF.csproj` (TTW, `NLog.Extensions.Logging`), `TLW/WPFInitializer.cs` (creates `AppThemeService`, registers it as a singleton, adds `DialogsThemeBridge`, `ApplyStored`), `TLW/Theming/DialogsThemeBridge.cs` (contributor), `TE/Configuration.cs`, `TE/Program.cs` (migration, store, `ThemeManager.DarkBrightness`; its `HostCSharpColour` ceiling lowered), `Tests/Shared/ThemingTestHost.cs` (new: service with an in-memory store for test hosts), the test hosts that called `DialogsThemeBridge.Install` | TLW and TE `HostThemeIdentity` 0; TE starts on a migrated `Light` config; the TE, TIW, SS, Workbench test suites pass | B4 | 0.45 |
| P1 | T | Shared picker | `TLW/Theming/ThemePickerViewModel.cs`, `ThemePickerItem.cs`, `ThemePickerView.xaml(.cs)`, `TLW/Resources/Localization/EN/TombLib.json`; tests in `Tests/TombLib.Theming.Wpf.Tests/ThemePickerViewModelTests.cs` and a load check in `TombEditor.Tests/TombLibWpfViewTests.cs` | Grouping, missing line, preview debounce, commit persists, revert restores, issues listed, brightness flag; the view loads on all built-in themes | C1 | 0.5 |
| G1 | T | Runtime switch test | `Tests/TombLib.Theming.Wpf.Tests/AppThemeRuntimeSwitchTests.cs` | Section 8.2 passes | C1 | 0.35 |
| G3 | T | Dependency guard | `Tests/TombLib.Theming.Wpf.Tests/ThemingArchitectureTests.cs` | TTW references only DUI, CodeKit.ColorThemes, CodeKit.TextMate, Toolkit.ColorSpaces, Logging.Abstractions and the framework; the project closure of `WadTool.csproj` and `SoundTool.csproj` contains no `TombLib.Scripting*`, no `Nickelony.CodeKit.Editor*` and no AvalonEdit package; TLW's assembly references none of them | C1 | 0.15 |
| E1 | E | TE picker | section 5, TE row | Section 8.4 for TE | P1 | 0.35 |
| W1 | W | WT setting and picker | `WT/Configuration.cs`, `WT/Program.cs`, section 5 WT row | Section 8.4 for WT | P1 | 0.25 |
| S1 | S | ST setting and picker | `ST/Configuration.cs`, `ST/Program.cs`, section 5 ST row | Section 8.4 for ST | P1 | 0.25 |
| I1 | I | Workbench bridge as contributor, TIW wiring | `WB/Theming/NickelonyThemeBridge.cs`, `TIW/Program.cs`, `TIW/Hosting/IdeSettingsThemeStore.cs` (new), `TIW/Hosting/StudioServiceCollectionExtensions.cs` (forward `AppThemeService` into the studio containers), `TombIDE.Core/Settings/IdeSettings.cs`, `SS/Workbench/WorkbenchFactory.cs` (`EnsureRegistered`), `Tests/TombLib.Workbench.Tests/Theming/NickelonyThemeBridgeTests.cs`, `ThemeBridgeCoverageTests.cs`, `ThemeRenderTests.cs`, `TextContrastTests.cs`, `Palette/QuickPickBoxLookTests.cs`, `Tests/TombIDE.Wpf.Tests/Infrastructure/WpfTestHost.cs`, the SS tests that install the bridge (`CommandCenterBoxChromeTests.cs`, `HoverFillTests.cs`) | No re-merge on `ThemeDefinitionChanged`; one swap per switch (counted); a bridge key (`QuickPickBoxBackground`) follows Dark, Light, a user theme and Dark | C1 | 0.4 |
| I2 | I | TI wiring | `TombIDE.Shared/IDEConfiguration.cs`, `TI/Program.cs` | TI starts on a stored theme, the SS page shows the scope note | I1 | 0.2 |
| I3a | SS | Editor colours contributor | `TSW/Theming/EditorColorsContributor.cs` (new), `TSW/TombLib.Scripting.Wpf.csproj` (TTW reference), `Tests/TombLib.Scripting.Tests/Architecture/EditorHostArchitectureTests.cs` (allow `TombLib.Theming.Wpf` beside the core, with the reason), `SS/Documents/EditorThemeService.cs`, `EditorTabSurface.cs`, `SS/Composition/StudioDocumentsServiceCollectionExtensions.cs` (no `ScriptThemeService`), tests `StringTableRowTintTests.cs`, `TextContrastTests.cs` (SS) | The editor keys come from the window theme's file when `editor.theme` is empty and from the override otherwise; the built-in Dark, Black, Light and Classic files give the same `EditorColors` as VS15 or Light Modern did before, except the keys the chrome defines (Black `editor.background`), listed in the test; no write to `Application.Resources` outside the swap | I1 | 0.45 |
| I3b | SS | SS options page | section 5, TIW and TI row; tests `OptionsTests.cs`, `ThemePreviewTests.cs` | Section 8.4 for TIW | I3a, P1 | 0.45 |
| I4 | SS | Delete the TSW theme catalog | the six `TSW/Theming/ScriptTheme*.cs` (not `ScriptSemanticTokenStyleResolver.cs`), the TSW content item group, `Tests/TombLib.Scripting.Wpf.Tests/ScriptThemeCatalogTests.cs`, `ScriptUserThemeTests.cs` | No reference to `ScriptTheme*` left; output has `Resources\Themes` and no `Configs\Themes` content | I3b | 0.2 |
| G2 | final | Ratchet end | `Tests/DarkUI.WPF.Tests/HostThemeIdentityTests.cs`, `Goldens/host-ratchets.json` (regenerated: `HostThemeIdentity` and the lowered `HostCSharpColour` files) | `HostThemeIdentity` is 0 everywhere and the test asserts 0 without a ratchet | all lanes merged | 0.1 |
| V1 | final | Real apps | none (scratch only) | Section 8.5 done, screenshots in the scratch folder, findings listed in the status | G2 | 0.6 |
| D1 | final | Documentation | `TTW/Themes/README.md`, the status rows of this file and of `DARKUI-WPF-REWORK-PLAN.md` | Scope, folders, file rules, `darkui`, brightness, WinForms note written | V1 | 0.15 |
| X1 | X | **Waits for the 10.9 preview** (after the merge of `Nickelony/TombIDE-Rewrite`): `WorkbenchColors` | `TTW/CodeKit/CodeKitThemeSeam.cs`, the `[Ignore]` tests | Dark Modern (include chain to Dark+ and Dark VS) resolves the included `colors`; a `.vsix` theme with an include does too | 10.9 merge | 0.25 |
| X2 | X | **Waits for the 10.9 preview**: U7 and D13 host side | `WB/Theming/NickelonyThemeBridge.xaml` (hover keys `TreeListRowElementBackgroundHover`, `CompletionPresenterRowBackgroundHover`, `ChangeReviewPanelListRowBackgroundHover` to `Color_List_Overlay_Hover`; `ChangeReviewPanelButtonBackgroundPressed` and `ForegroundPressed` to the button pressed tokens), `WB/Theming/NickelonyThemeBridge.cs` (in `Contribute`: `EditorSurfaceScrollBarThumbCornerRadius` from `Metric_CornerRadius_ScrollThumb`, `ChangeReviewPanelButtonCornerRadius` from `Metric_CornerRadius_Control`, `EditorAvalonDockPresenterMenuButtonStyle` based on `ToolBar.ToggleButtonStyleKey`), `ThemeBridgeCoverageTests.cs` | Every new key of BREAKS-10.9 "New theme keys" is mapped or listed as left out with a reason | 10.9 merge, I1 | 0.3 |
| X3 | Y | **Waits for the 10.9 preview**: T6 colour picker host migration, as the R8 plan section C11 describes (`TLW/Theming/ToolkitColorPickerStyle.xaml`, the picker window, `ColorScheme.CustomColors`, the swatch converters, the size golden first, then `DUI/CustomControls/ColorPicker.xaml(.cs)` deleted) | R8 plan T6 row | R8 plan T6 done-when | 10.9 merge | 0.75 |

Order and parallel groups:
1. Lane L (A2, A3, A1, A4) and lane N's B1 and B2 run in parallel.
2. After L is merged: B3, B4.
3. After N is merged: lane T (C1, then P1, G1 and G3 in any order).
4. After T is merged: lanes E (E1), W (W1), S (S1), I (I1, I2) and SS (I3a after I1 is merged, then I3b, I4) run in parallel. E, W, S, I and
   SS touch disjoint files. The only shared files are the localization JSONs, one per app: `TombEditor.json`, `WadTool.json`,
   `SoundTool.json`, `TombIDE.json`, and `TombLib.json` for P1 only.
5. G2, V1, D1.
6. After the 10.9 merge: X1, X2 (lane X) and X3 (lane Y) in parallel.

Totals:
- Before 10.9: about 7.3 Sonnet worker-hours, about 4.5 hours elapsed. The critical path is L, then B3 and B4, then C1, then SS, then the
  final slices.
- After the preview: about 1.3 worker-hours, about 0.8 hours elapsed.

An Opus review is worth one pass after B4 (the service is the one piece every app builds on); everything after it is wiring.

## 8. Tests and checks

### 8.1 Unit tests (`Tests/TombLib.Theming.Wpf.Tests`, B2 to B4)

- **Catalog:**
  - built-ins first in `BuiltInThemes.All` order, then bundled in manifest order, then user files ordered by origin and label;
  - ids are unchanged against the old loader for the bundled ids, a user `.json` and a `.vsix`;
  - a duplicate id is an issue;
  - a broken file is an issue with file, line and column and the read goes on;
  - `themes.json` in the user folder is skipped;
  - the `.vsix` limits and the stale-extraction cleanup (adapted from `ScriptUserThemeTests`).
- **Persistence:**
  - `SelectAsync` saves once and `Preview` never saves;
  - a missing stored id applies Dark, keeps `StoredId`, sets `IsStoredMissing`, and applies the theme when a later read finds it;
  - an empty store means `darkui.dark`.
- **Migration:** a TE XML with `<UI_WpfTheme>Light</UI_WpfTheme>` (and `Black`, `WinRoomEdit`, `Dark`, an unknown value) loads to the
  matching id or the default, and saving drops the element. This test goes in `TombEditor.Tests` (C1).
- **Apply once:**
  - selecting a user theme raises one `MergedDictionaries` Replace and one `ThemeDefinitionChanged`;
  - no file is read at apply time (the reader delegate counts 0 after the catalog read);
  - a built-in selection does not touch `VsCodeColorDefaults.AccessCount` and does not parse the file with CodeKit unless a contributor asks
    for `CodeTheme`.
- **Contributors:**
  - order is honoured (a key written by 100 and 300 ends with 300's value);
  - a contributor that throws is logged and the others still run;
  - `AddContributor` and its disposal reapply;
  - a theme applied past the service (`ThemeManager.Apply(BuiltInThemes.Light)`) still runs the contributors with `Entry` mapped through
    `BuiltInThemes.FromPalette`;
  - no contributor overwrites a palette key: every `Color_`, `Brush_` and alias value is the builder's instance after the contributions.
- **Live edit:** rewriting the applied user file reapplies once after the debounce.

### 8.2 Runtime switch test (G1, the R3a remainder)

On a live window (`DarkUiTestApplication`, `AppThemeService` with an in-memory store, one test contributor that writes a
`ComponentResourceKey` brush, `DialogsThemeBridge` registered):
1. Switch Dark, a user theme (from a temp file: sparse `colors`, a `darkui` override, `textRendering: aliased`), Light, Dark.
2. After each switch, check:
   - a primitive (`Button` background from its template);
   - an old alias key;
   - the contributor key;
   - a Modal key of `DialogsThemeBridge.xaml`;
   - an `ElementHost` root registered with `HostedThemeRoots` inside a WinForms `Form`: its `Brush_Surface` background, the contributor
     key resolved from the root, and its `Text_RenderingMode` (`Aliased` on the user theme, `Auto` otherwise).
3. Count exactly one dictionary replace per switch.
4. Repeat with an `hc` user file: the chrome tokens equal `ThemeResolver`'s HC result, and a popup key that the file does not describe keeps
   the bridge value. That part goes in the Workbench tests (I1), which have the bridge.

### 8.3 Guard tests

- `HostThemeIdentityTests` asserts 0 (G2).
- `ThemingArchitectureTests` (G3).
- `EditorHostArchitectureTests` allows TTW (I3a).
- `ThemeBridgeCoverageTests` covers the 10.9 keys (X2).
- `BuiltInThemeStartupTests` covers `Apply(BuiltInThemes.Dark)` (A3).
- The `HostCSharpColour` ceilings of TE, WT and ST `Program.cs` and `SoundToolDialogs.cs` go down by regeneration (E1, W1, S1, G2); they may
  not rise.

### 8.4 Picker checks per app (unit level, in each app's test project)

- **Load:** the options view model gets a picker; selecting previews (`ThemeManager.Current` changes) and does not save.
- **Commit:** Apply saves the id through the store (TE and WT: the config property; ST: the config; TIW: `IdeSettings`).
- **Revert:** Cancel and closing restore the stored theme.
- **Brightness:** the brightness row is disabled off Dark.
- **SS (I3b):**
  - the page shows both lists;
  - the previews follow the code colours;
  - Apply writes both settings;
  - Reset resets both.

### 8.5 Real apps (V1)

Follow the smoke-test harness memory: copy each built output folder to the scratch folder, run the copied exe (TE, WT and ST read
`Configs` beside the exe), run TIW with `--config-dir <scratch>`. Take window images with `PrintWindow` only, never `CopyFromScreen`.
Delete the per-exe `user.config` files the runs create.

Per app (TE, WT, ST, TIW, and TI briefly):
1. Start with the stored id on each of `darkui.light`, `darkui.classic`, `darkui.black` and `darkui.dark-original`, and take an image of the
   main window.
2. Drop into the user folder:
   - a sparse user `.json` with `textRendering: aliased`;
   - `hc_black.json` (bundled, as `vscode.dark-high-contrast`);
   - a broken `.json`;
   - a small `.vsix` built in the scratch folder.
3. In Options:
   - select each and see the live preview;
   - Cancel reverts;
   - OK persists;
   - restart keeps it;
   - the broken file is listed with its line;
   - "Open themes folder" opens Explorer.
4. Delete the applied user file: the next start falls back to Dark and shows the missing line. Put the file back: it applies again.
5. Edit the applied user file while the app runs: the app recolours.
6. TE and WT: brightness changes Dark live and is disabled on Light.
7. TIW: open a project, check the editor colours with the window theme and with a code colour override, and that the editor popups match the
   chrome on the HC theme.
8. TI: the WinForms frame stays dark, the studio follows, and the note is shown.

Record each finding in the status table.

## 9. Decisions for the owner's veto

| # | Decision | Chosen | Alternative | Why |
|---|---|---|---|---|
| D1 | Service split | `AppThemeService` (selection, persistence, apply, contributors) plus an internal `ThemeCatalogWatcher` and `ThemeFileLoader` | One service class as `ScriptThemeService` is today | Watching and file reading are separate responsibilities, already proven code; the public surface stays one class |
| D2 | Hook between build and swap | One contributor slot `ThemeManager.SetContributor`, owned by `AppThemeService`, called by every `Apply` and `Reapply` | A multicast event `DictionaryBuilding`; or an `Apply` overload with a callback | One owner orders the contributors (no reliance on subscription order, which the bridges depend on today); `Reapply` and direct `Apply` calls (ST, tests, Demo) keep the contributions |
| D3 | Built-in themes | Embedded in DUI, listed by `BuiltInThemes` with stable ids, applied through the token table; CodeKit parses a built-in file only when a contributor asks for code colours | Resolve the built-in files at run time like user files | Keeps the startup guard (`VsCodeColorDefaults` untouched), the brightness path and today's exact pixels; the files are still the single source |
| D4 | Ids | `darkui.dark`, `darkui.light`, `darkui.black`, `darkui.classic`, `darkui.dark-original`; bundled and user ids unchanged | A new id scheme for every theme | A stored `editor.theme` of SS keeps working, nothing to migrate |
| D5 | Bundled script themes | In every app's catalog, moved to TTW content `Resources\Themes` | Only in TombIDE | "A theme is a theme"; 400 KB; Tokyo Night or Monokai chrome in Tomb Editor costs nothing extra |
| D6 | User folder | `<program>\Configs\Themes` shared by TE, WT, ST and TI (TI's folder today); TIW `<configDir>\Themes`; the loader skips a `themes.json` there | A folder per app | Drop once, every tool sees it. Today TI's user folder is the bundled folder, and old installs keep the bundled copy there, hence the skip |
| D7 | Package bridge | `NickelonyThemeBridge.xaml` stays and is merged fresh into the detached dictionary by the contributor | Rewrite its 106 entries as a C# table of frozen brushes | No transcription risk, the comments that explain each mapping stay, and it is still one swap; the runtime switch test checks the values |
| D8 | Package theme files | Loaded fresh on each apply into the detached dictionary | Cache one instance per kind and share it | A `ResourceDictionary` shared between two parents during the swap is fragile; the cost is today's |
| D9 | SS `editor.theme` | Kept as an optional code-colour override; empty means the code colours of the window theme | Drop it and migrate a stored value into the window theme | A user who picked Monokai code colours on Dark keeps exactly that; the default gives the same colours as before  **Superseded 2026-12-07 (F43, owner decisions 32 to 37):** the override is gone; one theme colors the window and the code, and a stored value is ignored. |
| D10 | Picker placement | TE "User interface" tab, first group; WT General, "User interface" group; ST General page; TIW and TI the SS Options "Colour theme" page | A new tab or page per app; a shell-level quick pick | Each app's existing options UI, no new navigation; TIW and TI have no options window but the studio's |
| D11 | Selection behaviour | Live preview on select (150 ms debounce), commit on Apply or OK, revert on Cancel | Apply only on OK | VS Code's behaviour; the user sees the theme before committing |
| D12 | Picker form | Compact: grouped combo, open folder, reload, issues bar | A list with previews in every app | Fits the row-based TE and WT options; SS keeps its list with editor previews for code colours  **Superseded in part 2026-12-07 (F43):** the picker also has a List layout, which TombIDE's Theme page uses with the code previews beside it; the other apps keep Compact. |
| D13 | Persistence | One id per app in the app's own settings file through `IThemeSelectionStore` | One shared theme file for all tools | Each app owns its settings and save timing; the user folder is shared anyway (D6) |
| D14 | TE migration | `UI_WpfTheme` becomes a legacy `string?`, mapped once by `BuiltInThemes.FromLegacyName` and cleared | Keep the enum property and map it | Removes the last identity read in TE; `XmlSerializer` reads the old element as text |
| D15 | Brightness | Built-in Dark only; disabled with a hint elsewhere; live in TE, WT and ST through `ThemeManager.DarkBrightness` | A lightness transform on every dark theme | The 17 brightness rules are a Dark ramp; applied to a user theme they would replace its colours  **Superseded 2026-12-07 (F43):** the brightness option is removed; a stored value of 75 percent or less on Dark becomes Black once. |
| D16 | WinForms | Not fed from the resolved definition; documented; TI shows a note | Map the 17 brightness colours from the definition | WinForms DarkUI derives every colour from one base and draws dark-only assets; a light theme would look broken there, and TI is being replaced by TIW |
| D17 | Missing stored theme | Fall back to Dark, keep the id, show it as missing, re-apply when it returns | Overwrite the setting with the fallback; or store the kind to fall back to Dark or Light | A theme on a removable or synced folder comes back without a new choice; Dark is the default every app had |
| D18 | User text rendering | Honour `darkui.textRendering`; no font family for user themes | Tie `aliased` to Tahoma | Rendering is the theme's choice (owner-approved member); a font is a separate decision |
| D19 | 82.1 fallback | Top-file `colors` through `DarkUiSectionReader.ReadWorkbenchColors` inside `CodeKitThemeSeam` | Wait for 10.9 before starting R9 | Everything but the include case builds and is tested now; the switch is one file |
| D20 | Logging | `Microsoft.Extensions.Logging` in TTW (as CodeKit and the old service); TLW adapts NLog with `NLog.Extensions.Logging` | A callback for issues | Same abstraction as CodeKit, so the reader's own warnings reach NLog too |
| D21 | Dialogs bridge | `DialogsThemeBridge` (TLW) becomes a contributor too | Leave it re-merging | The same extra invalidation walk as the Workbench bridge, in every app |
| D22 | Editor contributor home | `TombLib.Scripting.Wpf`, with `EditorHostArchitectureTests` allowing the TTW reference | Put it in SS | Tomb Editor will host CodeKit's editor without the studio and needs the same contributor |

## 10. Where the code differs from the rework plan

- The rework plan says that the built-in themes are "embedded JSON, resolved at runtime". In the code the five files are not embedded, and
  the runtime uses the token table; A3 embeds them.
- Review 1 item 1 says that the loader uses `CodeKit.Editor.Wpf.Rendering`. It does not: only `ScriptSemanticTokenStyleResolver` does. The
  loader and catalog need only CodeKit.ColorThemes, and the service needs `IScriptResourceLocator` for the bundled path.
- Review 1 item 1 puts the editor contributor in `TombLib.Scripting.Wpf`, but `EditorHostArchitectureTests` allows that project to
  reference only `TombLib.Scripting`. I3a widens the rule (decision D22).
- In TI the user themes folder and the bundled folder are the same folder (`<program>\Configs\Themes`, `StudioSettingsOptions.Default`
  and the TSW content target), so the bundled `themes.json` sits in the user folder.
- "One theme for the chrome and the code editors" lists `Nickelony.Toolkit.Theming.Wpf` as a reference of `TombLib.Theming.Wpf`; review 1
  item 1 supersedes it, and R9 does not reference it.
- Only TE persists a theme today, as an enum with no UI. WT, ST, TIW and TI are fixed on Dark, so R9 adds settings rather than moving them,
  except in TE.
