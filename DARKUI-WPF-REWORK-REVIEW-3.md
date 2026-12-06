# DarkUI.WPF rework: review 3 (the whole day, ccb608351..7b9f634df)

Reviewer: Opus, 2026-12-06. Read-only on the repository; nothing in the worktree was built or run. Two throwaway probes
were built in the session scratchpad (`dockprobe`: plain WPF; `resprobe`: references the Release `DarkUI.WPF.dll` from
`Tests/DarkUI.WPF.Tests/bin/x64/Release/net10.0-windows`). Their results are quoted where they decide a finding.
Read: the plan (status table and every decisions section), reviews 1 and 2, the token table, all of `Theming/**`,
`ThemeManager.cs`, `ControlChrome.cs`, the test project, and every `Styles/*.xaml` (a scripted key and trigger scan, then
spot checks), plus merge `a42baec20`.

**Verdict: ready for R8 with fixes.** The core holds up. The resolver order, surface composition, frozen code-built
dictionary with one swap, `ControlChrome` measure, arrange, render and DPI snapping, and the design-time dictionary
isolation are correct and well tested. The Animation Editor merge keeps NEW-WPF's behaviour. Three things must be done
before R8 touches an app. DataGrid rows do not follow a runtime theme switch (probe-confirmed). DarkUI's own templates
do not read most family tokens, so many VS Code keys do nothing, and R8 would copy that pattern into every app. The
status table says everything before R8 is done when R4, R6 and review 1 items are still open.

## Must fix before R8

### M1. DataGrid rows and the current cell keep the old theme after a runtime switch

- Evidence: `Styles/DataGrid.xaml:111` (grid disabled), `:219` (current cell) and `:295, 303, 311, 319, 327, 335` (the
  row's `Normal_AlternatingRow`, `Normal_Selected`, `Unfocused_Selected`, `MouseOver_*` states). Each sets `Chrome.Background`
  with `DiscreteObjectKeyFrame Value="{DynamicResource ...}"` inside a `VisualState` storyboard.
- Probe (`dockprobe`, the same template shape): put the control in the state with a red palette, then swap the palette
  dictionary to blue with one `MergedDictionaries` replace (what `ThemeManager.Swap` does). Result: the state is still red.
  Leaving the state and entering it again also gives red. The keyframe's resource is resolved once per template instance,
  and the clock holds a frozen copy.
- Scenario: in WadTool or SoundTool, switch from Dark to Light. Every odd row (`AlternationCount=2`, `DataGrid.xaml:15`)
  and every selected row keeps its Dark fill. Recycled rows keep it for the life of the grid. Review 1 later item 5 flagged
  this and asked for a runtime-switch check. `RuntimeThemeSwitchTests.cs:28-84` covers only a Button, a ListBox and an
  alias Border.
- Fix: replace the brush storyboards with template triggers on `ControlChrome.Background`, as every other R6 template does
  (`AlternationIndex`, `IsSelected` with `Selector.IsSelectionActive`, `IsMouseOver`, `IsEditing`, `IsEnabled`). Lower the
  DataGrid entry in `AnimationScanTests`. Extend `RuntimeThemeSwitchTests` with a three-row DataGrid (alternate row and
  selected row), an AvalonDock `DockingManager` with `DarkUIDockTheme`, and one switch through
  `Apply(ThemeDefinition)`. Today only `Apply(Theme)` is tested.

### M2. DarkUI's own templates read generic aliases, so 26 mapped tokens have no reader

- Evidence: a key scan of `Styles/**` found 172 reads of old alias keys, and 26 tokens that map to VS Code keys and are
  read by no DarkUI.WPF XAML. Examples:
  - `Color_Button_Background` and `Color_Button_Text`: Button reads `Brush_Background_ClickableControl`, which is
    `Color_Control_Background` (`Styles/Button.xaml:21`).
  - `Color_Input_Border`: `Styles/TextBox.xaml:22`, `ComboBox.xaml:21`, `NumericUpDown.xaml:19` and
    `ColorPickerButton.xaml:20` read `Brush_Border`.
  - Not read anywhere: `Color_Dropdown_Border`, `Color_Popup_Background`, `Color_ToolTip_Background`,
    `Color_StatusBar_Background` and `_Text` (`StatusBar.xaml:15` reads `Brush_Background`), all four `Color_Tab_*`,
    `Color_Menu_Text_Highlight`, `Color_Menu_Separator`, `Color_ScrollBar_Track`, `Color_List_Background_Alternate`,
    `Color_List_GridLine`, `Color_ProgressBar_Fill`, `Color_Window_Frame`, `Color_Toolbar_Overlay_*`, `Color_Glyph`,
    `Color_Text_Link` and `Color_Accent`.
- Scenarios:
  - A VS Code theme that sets `button.secondaryBackground`, `input.border`, `statusBar.background`, `tab.activeForeground`
    or `editorHoverWidget.background` changes nothing in DarkUI. That breaks the plan's claim ("Templates read `Brush_*`
    component tokens only", plan line 118) and R9's promise.
  - On built-in Light today, text boxes, combo boxes, spinners and the colour picker draw `#E5E5E5` borders (`Color_Border`)
    on `#F8F8F8`. The Light file gives inputs `#CECECE`. It is the same faint-frame defect fixed for Button in pre-R8
    item 1, and `ToggleButton.xaml:20` still has it next to the fixed Button.
  - On Black, popups, tool tips and the status bar paint `#0D0D0D` where their tokens give `#141414` and `#080808`.
- Why before R8: R8 builds the generic controls and moves Tomb Editor, WadTool, SoundTool and TombIDE onto tokens. They
  will copy DarkUI's templates, so the alias pattern spreads to every app. R10 cannot remove aliases while DarkUI's own
  templates read them.
- Fix:
  1. Move each family template to its own `Brush_<Family>_*` token (input, dropdown, popup, tool tip, status bar, tab,
     menu, scroll bar, list, progress, window).
  2. Re-record the cells that change on purpose (Light borders, Black popups) and list them.
  3. Add two guards:
     - every token with a non-empty `vscode` chain has at least one reader in DarkUI.WPF XAML, or is on an allow-list
       with a reason;
     - a ratchet on alias reads per file in DarkUI.WPF, which may only go down.

### M3. The status table says "everything before R8 is done", but it is not

The owner rule is "R8 does not start before everything before it is finished" (plan line 51). Still open:
- R4, "Left" (plan lines 27-30):
  - Built-in themes with `tokenColors`: `Themes/darkui-light-color-theme.json` and `darkui-black-color-theme.json` have
    none (`grep -c tokenColors` is 0), and Classic has no theme file at all.
  - The resolver takes the kind only when it is passed explicitly. The same list still names "`DesignTime.xaml`
    generation", which is done (`b6e65ad99`), so the list is stale either way.
- R6: the row still says "Started". Not done:
  - `ButtonOutline`, `ButtonLink` and `GroupBox` keep the old `StateLayer` Border with `Opacity` 0/1
    (`Button.xaml:239, 305`, `GroupBox.xaml:130`).
  - `ButtonFlatIconOnly` and `ButtonFlatIconAndText` swap opaque surfaces for hover and press (`Button.xaml:163-171`,
    `202-210`).
  - `SearchableComboBox` and `AutoCompleteBox` are not migrated. The row's own "Next" list names them.
- Review 1 "Later" items that the plan carried "with the phases they must precede":
  - Item 2 (theme identity before R4) is open. See S4.
  - Item 5 (DataGrid storyboards) is open. See M1.
  - Item 8 (a test that `Apply(Theme)` does not load `VsCodeColorDefaults`) is open: no test references
    `IsValueCreated` or the defaults outside `VsCodeColorResolverTests`.
  - Item 7 (one HC kind rule for CodeKit and DarkUI) has no recorded decision.
- Fix: either finish these, or move each into a named later phase in the status table with the owner's veto. Do not
  leave a "Done" headline over open lists.

## Should fix

### S1. A `darkui` override is lost when two tokens share a primary VS Code key

- Evidence:
  - `Color_Control_Background` (`darkui-tokens.json:369`) and `Color_ComboBox_Background` (`:1450`) both have the
    primary key `dropdown.background`.
  - Step a writes each override into its primary key (`ThemeResolver.cs:194-198`), so the later token wins.
  - `ResolveMapped` then returns `_keyed[key]` with the source `Override` for both tokens (`ThemeResolver.cs:250-256`).
    It does not return the token's own override.
- Probe (`resprobe`):
  - Overrides Control `#989898` and ComboBox `#FFFFFF` resolve to Control `#FFFFFF (Override)`.
  - An override of only `Color_ComboBox_Background` red gives `Color_Control_Background` red (`ThemeKey`).
  - Exporting Classic with `VsCodeThemeWriter` and resolving the export gives one difference:
    `Color_Control_Background #FF989898 -> #FFFFFFFF`. The R7 claim "the export resolves to the built-in values
    exactly" holds for Dark, Light and Black only because the two values are equal there.
- Fix:
  - In `ResolveMapped`, return `_overrides[token.Name]` first when it exists.
  - In step a, write a primary key only when exactly one token owns it.
  - Add a table test that primary keys are unique, or an explicit allow-list for shared keys.
  - Add Classic to `VsCodeThemeWriterTests`.

### S2. The exporter writes every token into `darkui`, so edits to an exported theme's `colors` do nothing

- `VsCodeThemeWriter.cs:76-79` writes all 88 token and legacy colours into the `darkui` object. Step a then also writes
  each override over its primary key. A user who copies the bundled `darkui-dark-color-theme.json` (or the 0.0.3 VSIX
  themes) and edits `colors` in VS Code sees the change in VS Code, but DarkUI ignores it.
- That is the R9 "user VS Code themes" path. The round-trip test passes by construction (override wins).
  `TheDarkExport_WithoutTheDarkUiSection_...` (`VsCodeThemeWriterTests.cs:64`) covers surface and text tokens of Dark
  only.
- Fix: write only the tokens whose resolved value without the section differs from the built-in value (overlays, edges,
  legacy, and the shared-key losers). Make the round-trip test resolve the minimal export, for all four themes.

### S3. Highlighted and selected text ignores the selection-foreground tokens

- `Menu.xaml:386-389` (SubmenuItem) and `:475-478` (SubmenuHeader) set `Foreground` to `Brush_Text_OnHighlight`
  (`Color_Selection_Text`). The header `TextBlock` does not follow it, because the implicit style
  (`TextBlock.xaml:20-26`) wins unless `TextBlockForeground.Inherit` is set. On Light,
  `Flag_MenuHeaderTextFollowsForeground` is false.
- Scenario: a hovered Light submenu item is `#3B3B3B` on the opaque `#005FB8` of `Color_Menu_Overlay_Hover`, about 1.8:1.
  `Color_Menu_Text_Highlight` (`menu.selectionForeground`, `#FFFFFF`) has no reader.
- The same gap is in the list items: `ListBoxItem`, `TreeViewItem` and `DataGridRow` never set a selected foreground.
  - A VS Code `light` theme that keeps VS Code's default `list.activeSelectionBackground` `#0060C0` shows dark text on
    blue.
  - On Classic, `Color_Selection` and `Color_Text` are both `#000000`. Check this in the app.
- Fix:
  - Set `TextBlockForeground.Inherit` True and `Foreground` to `Brush_Menu_Text_Highlight` in the highlight triggers.
  - Do the same with `Brush_Selection_Text` in the selected triggers of the list families.
  - Add a foreground assertion to `MenuItemStateTests` and `ListBoxItemStateTests` (they pin only the overlay).

### S4. Theme identity: a user theme is reported as its base theme

- `ThemeManager.cs:44-45` sets `Defaults.CurrentTheme = definition.BaseTheme` and raises `ThemeChanged(BaseTheme)`
  (`Action<Theme>`, `:20`). Every consumer keys on that enum:
  - `EditorThemeService.cs:54, 75, 133`;
  - `NickelonyThemeBridge.cs:115`;
  - `DialogsThemeBridge.cs:46`;
  - `GameIconSectionView.xaml.cs:21`;
  - `SoundToolDialogs.cs:74`, which re-applies `Defaults.CurrentTheme` and so silently drops a user theme for the
    built-in one.
- Two user themes on the same base cannot be told apart, and an `hcLight` theme is reported as `Light`.
- This is review 1 later item 2. R9's `AppThemeService` depends on it.
- Fix in R8, before consumers migrate:
  - `ThemeDefinitionChanged(ThemeDefinition)` with an id and a kind;
  - `ThemeManager.Current` (the definition);
  - migrate consumers to `Kind` or `IsDark`, not `Theme`;
  - deprecate `Defaults.CurrentTheme` for theme identity.

### S5. Built-in theme sources are three different things

- Light and Black are sources (`BuiltInThemeValuesTests` writes the table from them). Dark is an export of the table
  (`Themes/README.txt`). Classic exists only as a column of `darkui-tokens.json`.
- R9's catalog ("one Apply", "the theme file is one VS Code theme for both", plan lines 264-267) cannot list the
  built-ins as files. Built-in Light and Black give the script editor no code colours.
- Fix: decide one source of truth per built-in before R9, add `tokenColors` to Light and Black (R4's own leftover), and
  give Classic a file or record that Classic stays enum-only.

### S6. AvalonDock: the palette's dock keys are dead, and tab tokens never reach the dock

- `Styles/AvalonDock/Theme.xaml:38-133` defines 66 brushes under AvalonDock's own `ResourceKeys`. The dock merges that file
  into its own resources, so these local brushes win over the palette. The palette defines 103 dock keys, and 66 of them
  are exactly these (checked by script). The other 37 are Classic-only `compat` entries, shadowed by the VS2013
  dictionaries that `Theme.xaml` merges.
- Pre-R8 item 2 deleted the Classic dock copy from `ClassicColors.xaml`, but the same values still ship in `compat`.
- The local brushes are built from `Color_Background_Low` and similar aliases, so `tab.*` keys of a VS Code theme do not
  colour dock tabs.
- `Theme.xaml:295, 387, 457, 2436, 2445` use `SystemColors` for disabled text and a background: Windows colours, not the
  theme's.
- The `dockprobe` shows that element-level brushes with `DynamicResource` colours do follow a swap, so this is not a
  staleness bug. It is dead data, plus unthemed tabs.
- Fix: point the local brushes at `Brush_Tab_*` and `Brush_Dock_*` tokens and replace `SystemColors` with
  `Brush_Text_Muted`. Then delete the dead `[ResourceKeys.*]` aliases and compat entries.

### S7. `Color_Shadow` has no consumer

- Every `DropShadowEffect` uses the fixed `Metric_DropShadow_Opacity` 0.3 and default black:
  `ContextMenu.xaml:35`, `Menu.xaml:230, 455`, `ToolBar.xaml:292, 409` and `ToolTip.xaml:36`.
- The `DropShadow_Opacity` alias to `Color_Shadow` is always replaced by the compat value 0.3.
- Light's `#29000000` and a theme's `widget.shadow` are ignored.
- Fix: `Color="{DynamicResource Color_Shadow}"`, `Opacity` 1, and drop the compat entry. This is a re-record of the
  popup cells.

### S8. Test gaps and test hygiene

- Missing guards: no test that `Apply(Theme)` leaves `VsCodeColorDefaults` unloaded (review 1 item 8), and no runtime
  switch through `Apply(ThemeDefinition)` (M1).
- `!` (null-forgiving) is used about 70 times in the new tests, for example `RuntimeThemeSwitchTests.cs:69, 73` and
  `ControlChromeTemplateTests.cs:257-258, 308`. AGENTS.md asks for flow analysis. A `FindRequired<T>` helper that
  asserts and returns non-null removes all of them.
- Line endings in the working tree: these files are LF, not CRLF: `DataGridRowStateTests.cs`, `DockButtonStateTests.cs`,
  `ListBoxItemStateTests.cs`, `MenuItemStateTests.cs`, `TreeViewItemStateTests.cs`,
  `ToolBarOverflowButtonStateTests.cs`, `Theming/ThemeDictionaryParityTests.cs`, `Theming/TokenTableTests.cs` and
  `DarkUI.WPF/Generic.xaml`. The index is LF because of `text=auto`, so this is cosmetic, but it breaks the stated
  convention.
- `Theming/BuiltInThemeValuesTests.cs` and `ThemeSourceFileTests.cs` end without a trailing newline.
- Production C# under `Theming/**`, `ControlChrome.cs` and `ThemeManager.cs` is clean: CRLF, ASCII, no `!`, XML docs on
  the public surface, guards only on public entry points.

### S9. Animation Editor merge: two small hardening points (behaviour is kept, see Confirmed)

- If `DialogHost` cannot resolve the owner, a tool falls back to the main native owner (`TombLib/TombLib.WPF/Dialogs/DialogHost.cs:186`).
  The tool then outlives the Animation Editor, and the next editor's `FindTool` returns a view model bound to the closed
  editor. NEW-WPF would have opened a second window.
  - Fix: in `AnimationEditorWindowViewModel.OnClosed` (`WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel.cs:504`),
    `CloseTool` any open `AnimCommandsEditorWindowViewModel` or `StateChangesEditorWindowViewModel`.
- Ordering change: NEW-WPF saved in `Closing`, before the owned tool windows closed. The merge saves in `OnClosed`, after
  `RevertIfNotConfirmed` ran in the anim-commands tool.
  - Scenario: add a command in Anim Commands without OK or Apply, then OK the Animation Editor. NEW-WPF saved the command;
    the merge drops it.
  - This is reasoned from Win32 owner/owned close order, not tested. Arguably it is the correct cancel semantics. The
    owner should confirm it.

## Later

- `ControlChrome` (`CustomControls/ControlChrome.cs`):
  - `HitTestCore` (`:315-316`) hits the whole rectangle, also for `ChromeShape.Ellipse`.
  - `HitTestCore(GeometryHitTestParameters)` is not overridden, so rubber-band hit tests see only the drawn content.
  - `OnRender` invalidates the outline layer on every render (`:332`), which costs one extra layout pass per render of a
    chrome that has drawn an outline once.
  - The transition timer (`:612-627`) is not stopped on `Unloaded`.
  - None of this matters until high contrast or transitions are used. Fix it when `TransitionDuration` is first set by a
    template.
- `Opacity_*Highlight` compat numbers replace the alias rule (alpha of the token) on all four themes. A user theme's
  `Legacy_Overlay_*_Opaque` then follows the theme, while the paired opacity stays the base theme's. The mismatch is
  small, and it disappears when R8 moves the bridges and `FlatControls` off the opaque pair.
- `LegacyToken.Base` (`TokenRecords.cs:254`) is documented as "the token that the legacy token follows in user themes",
  but `ThemeResolver.ResolveLegacy` never reads it. Every legacy token has a rule today. Drop the field, or use it as the
  fallback.
- The 20 Dark and Classic-only compat colours (`GreyBackgroundColor` and the rest) have no reader outside tests and the
  palette files. Delete them in R10.
- `DarkUI.WPF.Demo/App.xaml(.cs):11-19` still merges and swaps `DarkColors.xaml` and `LightColors.xaml` by `Source`. The
  demo shows the pre-R7 palettes, and it does not follow a theme switch the way the apps do. Move it to
  `ThemeManager.Apply`.
- Pre-existing: `Styles/ProgressBar.xaml:201, 206` target `Storyboard.TargetName="Animation"`, but the element is
  `x:Name="animation"` (`:150`). Starting the indeterminate state of `TombRaiderBar` should throw (not run). The style
  has no reader in the repository.
- Pre-existing: a top-level `MenuItem` without a submenu gets its fill on `IsFocused` only (`Menu.xaml:289`). The disabled
  default button keeps the accent face (`Button.xaml:65-77`; review 2 low, still undecided).
- The dock button and tool button templates (`Theme.xaml:154, 193`) and the menu scroll button (`Menu.xaml:72`) set no
  `ControlFocusVisualStyle`. This matters only when radii become non-zero.

## Confirmed

- Resolver order: theme key, then chain default, then rule, then base, with overrides written back as primary keys
  (except S1). Rules see theme-defined keys plus VS Code defaults, so `ifDefinedThenElse` works. Translucent surfaces are
  composed over their parent, and roots over the base value (probe: `editor.background #10203080` gives
  `Color_Surface #262F38`). An empty `dark` theme resolves every token without the base step.
- Theme switching: `ThemeManager.Swap` replaces one detached dictionary of frozen brushes in place. Aliases are second
  keys on the same instance. App-level brushes no longer depend on `DynamicResource` colours. Element-level dock brushes
  follow a swap (probe). Brightness applies only to the built-in Dark and matches the old code-behind.
- `DesignTime.xaml`:
  - generated from the same builder and drift-tested;
  - merged only by the three host `DesignTimeResources.xaml` pages, which are marked `ContainsDesignTimeResources`;
  - no DarkUI.WPF dictionary merges it, so it cannot leak into run time.
- `ControlChrome`:
  - Measure and arrange are `Border`'s, and the outline layer has zero desired size.
  - Thicknesses snap to device pixels by `Border`'s rule.
  - The overlay is clipped to the inner `r - t/2` geometry.
  - The outline is above the content, and dashes are pixel-aligned.
  - A zero duration switches at once, and the fade test's 3 s budget for a 60 ms fade is not flaky.
- Templates:
  - no colour is read with `StaticResource`;
  - no `{x:Static Defaults.*}` remains;
  - every style file that reads a `Metric_` key merges `Metrics.xaml` itself;
  - every `DynamicResource` key resolves on all four themes, except AvalonDock's own geometry and size keys, which come
    from the VS2013 dictionaries;
  - each chrome template reads one radius;
  - the focus visual families match;
  - trigger order (disabled, variants, selection, hover not pressed and not selected, pressed or checked, outline) is
    right in ListBoxItem, TreeViewItem, DataGridRow, the three tab items, Button, ToggleButton, NumericUpDown, the scroll
    thumbs and the dock buttons.
- Merge `a42baec20`, Animation Editor (`WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel.Editing.cs:240-263`):
  - Single instance: `FindTool<TVm>` is keyed per view model type, and `TrackTool` removes the entry only if it is still
    the same instance (`DialogHost.cs:33, 87-89, 117, 154-171`).
  - Reopen: `ActivateTool` restores a minimized window and activates it, then calls `SelectCommandOrAdd`, as NEW-WPF did.
    State changes only activate, also as NEW-WPF did.
  - Close: the refresh `AnimationEditorAnimationChanged(CurrentAnim, false)` runs exactly once, after
    `RevertIfNotConfirmed`.
  - Owner: the tools are still owned by the Animation Editor window.
  - `DockLayoutVersion` is saved with the layout in `OnClosed`.
  - The `StateChangesEditorWindow` double-click handler uses no `Window` members.
