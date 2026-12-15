# DarkUI.WPF rework, phase R8: executable plan

Written 2026-12-06 by Opus on `Nickelony/DarkUI-rework` (HEAD `de912285b`, 0 commits behind `origin/Nickelony/NEW-WPF` `7bb40c39f`).
R8 is "generic controls into DarkUI.WPF, consumer migration, upstream package fixes" (`DARKUI-WPF-REWORK-PLAN.md`, phases table).
This file is the plan for it. It builds on the old plan (`DARKUI-WPF-MODERNIZATION-PLAN.md` sections 2.1, 3.4, 3.11, phases 4 and 5,
appendix A), the token table (`DARKUI-WPF-TOKEN-TABLE.md`), review 3 ("Later") and the "Open items by phase" table. Every file:line
below was checked against today's code (three read-only inventory passes plus spot reads); the old plan's references from 2026-11-24
are superseded where they differ. Nothing here is built yet.

Abbreviations: DUI `DarkUI/DarkUI.WPF`, SS `TombIDE/TombIDE.ScriptingStudio`, TIW `TombIDE/TombIDE.Wpf`, TI `TombIDE/TombIDE`,
WB `TombLib/TombLib.Workbench.Wpf`, TLW `TombLib/TombLib.WPF`, TE `TombEditor`, WT `WadTool`, ST `SoundTool`, LS8 `C:\ls8\src`
(the Toolkit and CodeKit sources, branch `toolkit/1.0-naming`).

## Status (updated 2026-12-06)

The owner approved the plan with all 16 recommendations (Q1 to Q16 as recommended). Lane L (the DarkUI.WPF library) is done by Sonnet in 12 commits on
`Nickelony/DarkUI-rework`, nothing pushed. RV-A (the Opus review of L3 to L11, `DARKUI-WPF-REWORK-REVIEW-4.md`) found 4 blockers, 10 should-fix items and 13
nits; all are applied in four commits (2026-12-06), see "Review 4: status of every finding" below. The app lanes I, T, E, W and S are done and merged, and the codemods have run (see the table); RV-R8 (review 6, the final review of R8) is applied, see "Review 6: status of every item" below. T6 and U7 wait for the 10.9 preview.

| Slice | State | Commit |
|---|---|---|
| L1 theme identity (`ThemeDefinition.IsDark`, `ThemeManager.Reapply`) | Done | `66d298621` |
| L2 the seven `Host*Tests`, `host-ratchets.json`, `host-allowlists.json`, `Tests/Shared/DarkUiTestApplication.cs`, the design-time `Metrics.xaml` merges | Done | `0fb95fd23` |
| L3 C1: 8 status tokens, `StatusSeverity`, `Status.Severity`, validation style, `InfoBar` severity colors, `InfoBarBand`, TombIDE.Wpf converter | Done | `79cf3a4cc` |
| L4 C2: `ButtonFlat`, `ToggleButtonFlat`, shared `ButtonFlatTemplate`, tool bar radio | Done | `bc7168e0c` |
| L5 C3: `SearchBox` | Done | `57610b30c` |
| L6 C4: `EmptyState`, `MutedText`, `CaptionText`, `Metric_CaptionFontSize` | Done | `bd0a6f8e5` |
| L7 C5: `Badge`, `ChipBadge`, 2 badge tokens, badge, chip and tile radius metrics | Done | `0bafd88c0` |
| L8 C6: `SectionGroupBoxFlat`, `SectionHeader`, `GroupHeaderToggle` | Done | `c6698c1fa` |
| L9 C7: `DialogFooter` | Done | `85496d44c` |
| L10 C8: `DataGridCellButton`, sidebar tab selection, `Patterns`, `Color_Overlay_Marquee` with `SelectionMarquee` | Done | `505600eeb` |
| L11 C9: `ComboBoxWheel` and the TombLib.WPF forwarder | Done | `e10977517` |
| L12 Demo app | Done | `18e7529ff` |
| RV-A: Opus review 4 of lane L (`DARKUI-WPF-REWORK-REVIEW-4.md`, `859782fca`) | Done, every finding applied (see "Review 4: status of every finding") | `7defad252`, `6573cf881`, `6d21433c0`, `88f1d2ab7` |
| W1 Animation Editor closes its tool windows (review 3 S9) | Done, with `AnimationEditorToolsTests` | `80197669a` |
| W2a-d section family (Animation Editor and Skeleton Editor `GroupBox` to `SectionGroupBoxFlat`; Mesh Editor and main window bands to `SectionHeader`) | Done, one commit per file | `57de7275b`, `389ae9176`, `8bb5cfde9`, `489f8a239` |
| W3 side icon buttons to `ButtonWithIconOnly`, muted texts to `MutedText` | Done | `e172c4bb2` |
| W4 tool bar separators `TbSep` to `Separator` | Done | `03dc37281` |
| W5 literals: sprite checkerboard, `BezierCurveEditor`, `PanelTextureMap` | Done, one commit per file | `f423deac9`, `65fd34216`, `ed6e9db99` |
| W6 swatches to `ColorPickerButton`, Options `Brush_Selection` override deleted | Done, one commit per file | `6a57709cf`, `029de8808` |
| W7 D16 `BasedOn` on the keyed TextBlock styles | Done except the `MainWindow.xaml:256` label (see notes), one commit per file | `f657b908a`, `a504d7acd`, `90b250c53`, `901b35db8`, `f05aef049`, `d979df031`, test `8dcdc3487` |
| S1 `ThemeManager.Reapply()` in `SoundToolDialogs` | Done | `202e03ac6` |
| S2 search box, `Status.Severity` row, alias reads | Done | `b305a93e7`, `472f61e83` |
| W and S guards: `host-ratchets.json` lowered (WT alias reads 35 to 23, WT literals 5 to 0, ST 3 to 0, 1 to 0 and 1 to 0), two group box allow-list entries deleted, token reader counts regenerated | Done | `440ac1789`, `b252051b8` |
| Section 3, upstream items U1 to U5 | Accepted into 10.9 wave 2 (I557 to I561); U7 and T6 wait for the 10.9 preview | `cbcbf6eeb` |
| Lane E, slices E1 to E11 (Tomb Editor, branch `Nickelony/DarkUI-rework-r8-te`, see "Lane E status" below) | Done except E12 (codemod, later) | `aa36e687b` to `442e45976` |
| T1 TLW theme identity (`WPFInitializer`, `DialogsThemeBridge`, `HostedThemeRoots`) | Done 2026-12-06 (lane T worker) | `6a29a087d`, `d7940a318` (PORT) |
| T2a TLW literals: `PopUpInfo`, `TriggerParameterView` Reset button, `DialogsThemeBridge.xaml` | Done | `f79b8241a` |
| T3 `LuaPropertyGridControl` on `SectionHeader`, `CaptionText`, `EmptyState` | Done (adds `TombLibWpfViewTests` and `UiThread` in TombEditor.Tests) | `383d16507` |
| T5 `GeometryIOSettingsWindow` on the DarkUI `SpacedGrid`, `SpacedGrid-WPF` dropped | Done (nothing else read the package) | `b2ab1127e` |
| T2b `AboutWindow` tokens and `DialogFooter` | Done (PORT) | `e40456e96`, test `2f4ebc77f` |
| T2c `WadTreeView` `EmptyState` and `Status.Severity` search flash | Done (PORT) | `7c05e302b`, test `f29a6e0c1` |
| T2d `AnimationTrackBar` token palette, `TextureMapBase` `Patterns` checkerboard | Done (PORT) | `4d1d281bd`, test `36dff8126` |
| T4 six dialog footers on `DialogFooter` | Done (PORT: one commit each for `InputBoxWindow`, `AnimatedTexturesWindow`, `MaterialEditorWindow`) | `3e94d4e80`, `edec82b3f`, `014440cc8`, `7f51cc9ed`, test `6c37ac1b2` |
| T6 color picker host migration | Done 2026-12-07 as R9 slice X3 (lane Y, merged `5c95bc2a4`); TombIDE's `ColorField` migrated too, DarkUI's `ColorPicker` deleted | `5c95bc2a4` |
| T7 alias rename and `Defaults` codemod in TLW | Done 2026-12-06 (codemod, `--write`): 17 alias reads and 25 `Defaults` uses rewritten, 0 refused, 5 xmlns removed, 11 files; the 2 files without NEW-WPF work in one commit, the 9 PORT files in the other | `2e956a188`, `809db620e` (PORT) |
| Lane I, slices I1 to I10 (TombIDE studio, TombIDE.Wpf, TombIDE, Workbench) | Done on `Nickelony/DarkUI-rework-r8-ide`, see "Lane I status" below; I11 and I12 done 2026-12-06 (codemod, `--write`), see "Lane I status" | `05416bd09` to `6262eb02c` |
| Lane merges | Done 2026-12-06: W and S `eb7f05f66`, E `ae0ec439c`, T `f6bc510f6`, the codemod `6c29530ef`, I `b2167bb6c`; the codemods E12, W8, T7, I11 and I12 ran after the merges (`--write`) | see above |
| RV-R8 review 6 (`DARKUI-WPF-REWORK-REVIEW-6.md`, `c99952331`) | Applied 2026-12-06 in the commits of "Review 6: status of every item" below | below |
| T6, U7, and D13 on the host side (the TreeList, completion and ChangeReview row hovers) | Done 2026-12-07 as R9 slices X3 and X2 | `f09680102`, `5c95bc2a4` |
| Owner-approved addition (2026-12-06): theme-level text rendering (the `textRendering` member of the `darkui` object, the `Text_RenderingMode`, `Text_FormattingMode` and `Text_FontFamily` resources, the setters on the root styles, Classic aliased in Tahoma) | Done in two commits on `Nickelony/DarkUI-rework`; the decision and its measured findings are in `DARKUI-WPF-REWORK-PLAN.md`, "Text rendering decision (2026-12-06)" | `b20cf102a`, `cd5b45288` |
| Text rendering for WPF content in a WinForms `ElementHost` (2026-12-06): `HostedThemeRoots.Register` sets `Text_RenderingMode`, `Text_FormattingMode` and `Text_FontFamily` on the hosted root; the auto-hide tab follows `Text_FormattingMode` instead of a local `Display` | Done | (this commit) |

Lane T notes (what differs from the slice text, and the visible changes):
- **Deviations.** T1 keeps the icon inversion and DialogsThemeBridge on ThemeChanged (they read ThemeManager.Current.IsDark inside) instead of moving them to ThemeDefinitionChanged (review 6 B1 moved them, see "Review 6: status of every item"): the subscribers that reload icons and merge the Workbench package files run on ThemeChanged and need the inversion flag and the dialogs copies first (moved to ThemeDefinitionChanged, TheBridgeKeepsOneCopyOfEachPackageFileAcrossPaletteSwaps and IconFactory_ReloadsAnIconInAWindowWhenTheThemeInvertsTheGlyphs failed). They move to ThemeDefinitionChanged together with the Workbench subscribers in slice I1; HostedThemeRoots is on ThemeDefinitionChanged already. T2c keeps the whole empty panel clickable instead of moving the click to a `ButtonLink` (the origin behavior; the message is the `EmptyState` message). The state change range tint of `AnimationTrackBar` is neutral (`Color_Border_Strong` at alpha 30) instead of the pink it had. `LuaPropertyGridControl`'s `FieldLabelStyle` (size 11, text color) was not changed: the slice text does not list it and `CaptionText` would mute the labels. T5 changes the grid that lays out `GeometryIOSettingsWindow`: in a layout dump at 400 px the package grid collapsed the second column to 8 px while the DarkUI grid gives two equal columns; the window was not run in the editor. The T4 buttons are 80 px wide through the footer (the Material editor had MinWidth 84); `InputDialog` and `ComboPickerDialog` keep their 12 px top margin.
- **Visible changes on Dark.** `PopUpInfo` titles use the status text tokens (#FFB200, #FF6B6B, #72AFEB; were #FFC080, #FF8080, #C0C0FF); the Reset button of `TriggerParameterView` is the status error face (#6C2121 with a #BE1100 frame; was #8B0000); the `LuaPropertyGridControl` header and empty text are muted (#A9A9A9; was #B2B2B2); the `AboutWindow` links are `Brush_Text_Link` (#6897BB; was #B8A3E9) and its header band is #313335 (was #202020); the failed search of `WadTreeView` shows the status error face. `AnimationTrackBar` values against the old literals are listed in the T2d commit body.
- **Tests.** New in `TombEditor.Tests`: `TombLibWpfViewTests` (loads every public TombLib.WPF dialog view and control; the property grid, About, WadTreeView, AnimationTrackBar theme and lifetime, and dialog footer checks) and `UiThread` (one STA thread and one `Application` for the view tests of the project; `DialogViewTests` uses it). Ceilings in `host-ratchets.json` were lowered by regeneration in each slice (TLW: alias reads 28 to 17, C# colors 43 to 26, chrome literals 4 to 1, theme identity reads 9 to 3, Defaults reads 31 to 25).

Library state after lane L: 94 tokens (was 83: 8 status, 2 badge, 1 marquee); DarkUI.WPF.Tests 320 (was 231); the pixel sheets grew from 2144 to 3518 px (every
old cell byte-identical except the two `TabControl.Sidebar` cells that L10 names), and `primitive-sizes.json` only gained entries. The `ControlChrome` template
floor is 39.

Where the lane differed from this plan, and what the app lanes must know:
- **Test hosts (L2).** The premise that the TombIDE.Wpf and ScriptingStudio test hosts do not merge `Generic.xaml` was stale: both start through
  `WPFInitializer`, which merges it. Only the TombEditor.Tests `DialogViewTests` built its own `Application`, and it now uses the shared helper.
- **Ceilings (L2).** The ceilings count what the scans find today (all `host-ratchets.json` numbers), which differ from the counts of section 2.1 (for
  example TE alias reads 66, TIW 63, SS 16, WB 53; Defaults uses TE 250, TIW 175, WT 76; the scans count every read, the plan counted lines or files).
  `HostLocalTemplateTests` found 14 local templates in 11 files, which are in `host-allowlists.json` with their slice; they are the plan's list except the SS
  `CommandCenterBox` template, which targets its own control type and is not a primitive template, so the scan does not see it. `HostThemeIdentityTests` counts the `Theme` enum members too, so a host that applies a
  theme (`ThemeManager.Apply(Theme.Dark)`) keeps one read until R9 (the Demo keeps 3).
- **Validation (L3).** The status triggers sit in the templates (after `IsEnabled`, before the hover outline), so a disabled control with a severity shows the
  severity. A binding of `Status.Severity` inside a template needs `{Binding Path=(local:Status.Severity), ...}`: the positional path form does not resolve the
  `local:` prefix. `ComboBox`, `SearchableComboBox`, `NumericUpDown` and `AutoCompleteBox` pass the severity to the part that draws through such a binding.
- **InfoBar (L3).** `InfoBarSeverity` is gone; `InfoBar.Severity` is `StatusSeverity`, and `InfoBarTests.ASeverityHasItsOwnGlyph...` expects 4 glyphs.
- **Flat family (L4).** The default toggle template is now the keyed `ToggleButtonTemplate` (the tool bar radio button uses it through `DynamicResource`);
  the flat toggle draws the tool bar overlays, the radio button the button overlays, as the tool bar toggle does.
- **Muted text on Light (L6).** `descriptionForeground` of Light Modern is the text color, so `MutedText` would not have been muted: the Light theme file now sets
  `Color_Text_Muted` to #717171 (VS Code's own light default, 4.7:1 on the Light surface). Classic keeps #303030 against #000000, which is barely muted; the owner
  may want a lighter value there.
- **Sidebar tab (L10).** The selected sidebar tab is `Brush_Selection_Inactive` at rest and `Brush_Selection` with `Brush_Selection_Text` while
  the keyboard focus is on the tab strip (review 4 B1: `IsKeyboardFocusWithin` of the tab item; `Selector.IsSelectionActive`, which L10 used, is also true
  while a field of the page has the focus, because the page is inside the tab control). The two DarkUI `TabControl.Sidebar` cells changed on all four themes (Dark #4B6EAF to
  #5C5C5C), which the plan had counted as "pixel-identical" because it only compared the four host overrides.
- **PORT files.** L3 did not touch `NumericUpDown.cs` (only the XAML); L10 edits `SidebarTabControl.xaml` (the trigger, the active trigger, one xmlns and
  `TextBlockForeground.Inherit` on the header presenter); L11 changes `ComboBoxWheelHandler.cs` and `WPFInitializer.cs` in the slice commit.
- **Commit bodies.** Each slice commit lists the golden cells it re-recorded; the check used was a byte comparison of the old region of each sheet.
- **Lanes W and S (2026-12-06, worktree `tomb-gate4-r8-wt`).** W8 (alias and `Defaults` codemod) was not done in that lane; it is done on the merged branch (2026-12-06): 23 alias reads and 76 `Defaults` uses rewritten, 0 refused, 12 xmlns removed, 16 files, one commit per folder (`68e3cc84f` first, the Animation Editor `ddcd885cd` last; all `W8:` commits). NEW-WPF was not merged first (rule 0.1 needs a fetch, which the lane workers may not run); the orchestrator merges it.
  - W1: `OnClosed` closes the two tools (`DialogHost.CloseTool`) before it saves, so the save keeps coming after the tools closed and their `RevertIfNotConfirmed` ran (Q16). `AnimationEditorToolsTests` hosts two uninitialized tool view models in a real `DialogHost` and a test view; the save itself is not covered (it needs a wad).
  - W2: the two group box styles are now `BasedOn="{StaticResource SectionGroupBoxFlat}"` (implicit style kept). The main window bands keep their layout (`Padding="0"` on the `SectionHeader`, the text keeps its own margin); the active band is `Brush_Overlay_Checked` instead of `Brush_WindowBorder`, and the explicit `Foreground` of the two header texts is gone so that the active text takes the selection text color. The main window has no view test (it needs the GPU device); the Animation, Skeleton and Mesh editor windows are covered by `SectionStyleTests`.
  - W3: the buttons keep their local 26 x 22, padding 0 and 16 px images; only the style is added. The `StateChangesEditorWindow` gray column text (`#7A7A7A`) is now a `MutedText` element style, which also covers the W7 item "implicit `StateChangesEditorWindow.xaml:148`".
  - W4: `TbSep` stays as a keyed style per file (margins 3,2 and 3,3) but targets `Separator` on the DarkUI separator; `ToolBarSeparatorTests` pins the 1 px width plus margins (7 px).
  - W5: `BezierCurveEditor` reads `Color_Surface`, `Color_Control_Background_Disabled` and `Color_Border_Strong` (the three aliases; `Color_Border` and `Color_Text_Muted` were tokens already). It listens to `ThemeManager.ThemeDefinitionChanged` only between `Loaded` and `Unloaded`, so the static event does not keep it alive (`BezierCurveEditorThemeTests`: redraw, stop after unload, garbage collected). `PanelTextureMap` draws its missing-file band with `Brush_Status_Error_Background` (the `Brushes.DarkRed` fallback stays, so the `HostCSharpColor` count is unchanged).
  - W6 library gap for lane L: `ColorPickerButton` paints its swatch only when `SelectedColor` changes, so a swatch whose first color is White (the default) shows the button face. The Mesh Editor vertex color starts White, so its swatch also binds `Background` to the brush for the first paint (a comment in the XAML says so); `MeshEditorSwatchTests` pins both. Painting in `OnInitialized` or a coerce callback would fix it for every host.
  - W6: the swatch binding is `SelectedColor="{Binding VertexColorBrush.(SolidColorBrush.Color), Mode=OneWay}"`, so no converter and no view model change was needed.
  - W7 skipped item: `MainWindow.xaml:256` (`lblRefLevel`, opacity 0.6). `MainWindow.xaml.cs:277-285` switches `Opacity` between 1.0 and 0.6 for the loaded and not loaded project, and the label is a `Label`, not a `TextBlock`, so `MutedText` cannot be applied without a code-behind change in a PORT file outside this slice. It stays on the opacity.
  - S2: `SearchBox` keeps the neighboring search button and the Enter behavior (`SubmitCommand`), sets `IsSearchIconVisible="False"` so the box does not show a second search glyph next to the button, and has no watermark (the origin has none). The "3 alias reads" are two in `MainWindow.xaml` and one in `Views/OptionsWindow.xaml` (its own commit).
  - Tests: WadTool.Tests 43 (was 20) and SoundTool.Tests 15 (was 13). SoundTool.Tests got its own `StaTestHost` and `MainWindowStyleTests`; the S1 change has no test (`ApplyOptions` saves the configuration).

### Lane E status (2026-12-06, branch `Nickelony/DarkUI-rework-r8-te`, base `28a3fb10e`)

| Slice | State | Commits |
|---|---|---|
| E9 Flyby timeline and depth bar on token brushes (`FlybyTimelinePalette`, `TokenBrushes`, subscribed while loaded) | Done | `aa36e687b` |
| E10 status bar on the DarkUI `StatusBar` | Done | `fe6a893d9` |
| E1 `Brush_Selection` overrides deleted | Done (one commit per file, then the ratchet) | `a904e81fa`, `82e1c9086`, `411a271da` |
| E2a Level Settings on `Status.Severity` | Done | `87c452f13`, `0655e73e8` |
| E2b Keyboard Layout conflict row and listening overlay | Done | `935eb651b`, `ccdd7a2e8` |
| E2c operation dialog: `StatusSeverity` in the view model | Done (view and view model in one commit: the binding contract changes) | `4e1274b6d`, `eadd9964b` |
| E3 `DataGridCellButton` | Done, one commit per file | `f42dcbcaa`, `b0417d969`, `51b7880b9` |
| E5 `SectionGroupBoxFlat`, `SectionHeader` | Done | `efd092952`, `f780dee4c`, `5b408ee17` |
| E6 muted, caption text and D16 `BasedOn` | Done, one commit per file | `13bcd48ab` to `14729dea7`, `4d3986bbc` |
| E11 toolbox on `ToolBar.RadioButtonStyleKey` and `Separator` | Done | `f567fcdc4`, `82a160dbb` |
| E7 content browser | Done | `32b62b138`, `a75922d0f` |
| E8 node editor | Done | `a2053e453`, `fb79f1cd5` |
| E4 swatches to `ColorPickerButton` | Done after the library fix of the default swatch color (a swatch bound to white painted nothing); one commit per file | `bda4b4b49`, `7a755ecf4`, `442e45976` |
| E12 alias rename and `Defaults` codemod | Done 2026-12-06 (codemod, `--write`): 62 alias reads and 249 `Defaults` uses rewritten, 39 xmlns removed, 53 files, one commit per feature folder (folders without NEW-WPF work first, the hottest last: `bbd617afd` first, `c1e2b4772` EventSetEditor last; all `E12:` commits). The one refusal, the C# read `PaletteView.xaml.cs:36` (`Defaults.SmallThicknessWidth`), is a hand edit: `TryFindResource("Metric_SmallThicknessWidth") is double metric ? metric : 4.0` (same 4 as before when the metric is missing, the metric when it is merged) | `bbd617afd` to `c1e2b4772`, hand edit `d47843161` |

Deviations and notes:
- **No `git fetch`.** The PORT re-check of rule 1 (NEW-WPF commits since the base) was not done in this lane: the lane brief forbids fetching. The orchestrating merge must check the PORT files (LevelSettingsWindow, Options window, KeyboardLayoutWindow, ImportedGeometryWindow, OperationDialogWindow(ViewModel), TextureRemapWindow, FunctionListWindow, StatisticsBarView, ContentBrowserView, NodeEditorView(.cs), ToolboxView) against origin.
- **E9 DepthBar** was a fixed light bar (face 245, outline 80), not a Dark one. It follows the theme now: on Dark and Black the bar is dark, which is the plan's change; the room colors of the configuration are unchanged. FlybyTimeline keeps the Dark look (values in the commit body).
- **E10** the Dark band is `Brush_StatusBar_Background` (#3C3F41), was `Brush_Background_Low` (#313335). The texts inherit `Brush_StatusBar_Text`; E6 therefore changed only the font size of `StatusText` (to `Metric_CaptionFontSize`) and left it without `BasedOn`, because the implicit TextBlock style would override the inherited foreground.
- **E1** the other selected rows of the Level Settings window (data grids, combo popups) used the gray override too; they use the theme selection now.
- **E3** also converted the third browse button of Level Settings (the sound-source grid), which has the same shape as the two the plan names.
- **E2c** the list of the operation dialog has no default face of its own any more (`#2D2D30` literal removed): it is the list face of the theme.
- **E7** `ContentBrowserView` search is a `SearchBox` without `ClearButtonToolTip` (the old clear mark had none). `ClearSearchCommand` of the view model has no XAML reader left.
- **E4** `ArgumentViewModel.ColorBrush` has no reader left; it stays.
- **Tests.** `WpfTestHost` (one STA thread and one `Application` for the process) is new in `Tests/TombEditor.Tests`; `DialogViewTests` uses it. New view tests: `TimelineThemeTests`, `StatusBarViewThemeTests`, `OperationDialogThemeTests`, `EditorViewsThemeTests`. Ratchets: TE chrome literals in XAML 17 to 1, C# color literals 116 to 87, alias reads 66 to 62, corner radii 4 to 0, the TextureRemap local template left `host-allowlists.json`.

### Review 4: status of every finding (2026-12-06)

All findings are applied; none was found wrong. Commits on `Nickelony/DarkUI-rework`: A `7defad252` (B1 to B4), B `6573cf881` (S1 to S5), C `6d21433c0` (S6 to
S10), D `88f1d2ab7` (nits). The golden cells that each commit re-recorded are in its body.

| Finding | State | Where |
|---|---|---|
| B1 sidebar tab active only on the tab strip | Done (A). The condition is `IsKeyboardFocusWithin` of the `TabItem`; the test forces the focus on the page and on the tab item (no real focus: the test host shows no window) | `SidebarTabControl.xaml`, `SmallLibraryItemsTests`, `ElementKit.ForceTabStripFocus` |
| B2 `HostScanTests` on a fixture | Done (A). Every scan takes the files as a parameter; the fixture holds each form once, the live-tree tests remain only for parsing and project folders | `HostScanTests`, `HostScans` |
| B3 `SearchBox` binding and clear | Done (A). `TextProperty` metadata: two-way, `PropertyChanged`; clear through `SetCurrentValue` | `SearchBox.cs`, `SearchBoxTests` |
| B4 one XAML namespace, `StatusSeverity` beside `Status` | Done (A). URI `http://schemas.darkui.wpf/xaml`, prefix `darkUI`, over `DarkUI.WPF`, `.CustomControls`, `.Extensions` and `.Converters`; `StatusSeverity` is in `DarkUI.WPF` (two using lines changed); existing `clr-namespace` prefixes keep working | `AssemblyInfo.cs`, `XamlNamespaceTests` |
| S1 active section header text | Done (B). The three active triggers set `Brush_Selection_Text`; the header presenters of the framed and flat section inherit the text color; the active header text on Dark and Black is now white | `SectionHeader.xaml`, `GroupBox.xaml`, `SectionFamilyTests` |
| S2 `SearchBox` glyphs on Classic | Done (B). Search glyph and clear mark stroke `Brush_Text_Muted`; test: 3:1 over the input face on all four themes | `SearchBox.xaml` |
| S3 `MutedText` inside `TextBlockForeground.Inherit` | Done (B). `MutedText` sets `Inherit` to False | `TextBlock.xaml` |
| S4 default button with a status | Done (B). The four status triggers set `Brush_Button_Text`; the test runs on the four themes with a 4.5:1 check | `Button.xaml`, `StatusSeverityTests` |
| S5 `GroupHeaderToggle` keyboard focus (owner choice) | Done (B), as recommended: `Brush_Focus` outline on `IsKeyboardFocused` | `SectionHeader.xaml` |
| S6 validation details | Done (C). Tool tip path `(Validation.Errors)/ErrorContent` in the four inputs and `AutoCompleteBox`; `AutoCompleteBox` has the empty error template and the `HasError` trigger; `Status` documents the local-value and flat-button limits. The binding error itself is not caught by a test (a trace listener on the data binding source received nothing in the test host), so a test pins the path text | `Status.cs`, `AutoCompleteBox.xaml` |
| S7 guard gaps | Done (C). Per-file ceilings in the `Files` section of `host-ratchets.json` (a file without a ceiling has 0; regeneration never adds a file); the color literal allow-list is by file, value, element and count; new ratchet `HostCSharpColor` (`Color.FromRgb`, `Color.FromArgb`, `Colors.X`, `Brushes.X`, hex strings in C# files that use `System.Windows.Media` or DarkUI.WPF; Transparent excluded); `\.BaseTheme\b` in the theme identity scan; `RuntimeThemeSwitchTests` case for `Badge` and the marquee | `HostRatchets.cs`, `HostScans.cs`, `HostCSharpColorTests.cs` |
| S8 status tokens under their VS Code keys | Done (C). The seven Light entries are deleted (they equal VS Code's light defaults; the token values are unchanged); Black's seven are in `colors` under `inputValidation.*` and `testing.iconPassed`; only `Color_Status_Success_Background` and `Color_Overlay_Marquee` stay in `darkui` | `Themes/*.json`, `Themes/README.txt` |
| S9 token values (owner items) | Done (C), taken on the recommendation of the review; the owner may veto (see below) | `darkui-light-color-theme.json`, `darkui-tokens.json` |
| S10 `ButtonFlatTemplate` alignment | Done (C). The presenter binds both content alignments; the implicit style centers, so the flat icon cells are unchanged | `Button.xaml`, `FlatButtonStateTests` |
| Nit: `DialogFooter.LeadingContent` logical child | Done (D) | `DialogFooter.cs` |
| Nit: footer implicit button style | Done (D), written in the class remarks | `DialogFooter.cs` |
| Nit: `ComboBoxWheel` ancestor check | Done (D), the line is deleted (a closed combo box can only be the source or its ancestor) | `ComboBoxWheel.cs` |
| Nit: `ThrowIfNull` on non-nullable parameters | Done (D): `Status`, `ComboBoxWheel`, `DarkUiTestApplication` | |
| Nit: literal sizes in the new templates | Done (D). New metrics: `Metric_Badge_Padding`, `Metric_Chip_Padding`, `Metric_EmptyState_IconSize`, `Metric_SearchBox_IconSize`, `_ClearButton_Size`, `_ClearMark_Size`, `_IconMargin`, `_StatusMargin`, `Metric_MediumThickness_Bottom`, `Metric_TinyThickness_Left` | `Metrics.xaml`, `MetricParityTests` |
| Nit: formatting (`NumericUpDown`, `ButtonFlatTemplate` trigger order) | Done (D) | |
| Nit: `Brush_Checkerboard` rename | Done (D): `Pattern_Checkerboard`, all call sites | `Patterns.xaml` |
| Nit: `SearchBox` frame on `IsKeyboardFocusWithin` | Done (D) | `SearchBox.xaml` |
| Nit: Classic status frame not drawn | Done (D), noted in the token notes of `Color_Status_Error_Border` | `darkui-tokens.json` |
| Nit: `ThemeManager.Reapply` decides built-in by overload | Not changed now, as asked; written into the R9 open items of the rework plan | `DARKUI-WPF-REWORK-PLAN.md` |
| Nit: glyph 3:1 checks | Done (C, D): InfoBar glyph over the surface and over its face, `SearchBox` glyphs, group header chevron. The chevron failed on Classic (`Brush_Glyph` 2.88:1 over the header band), so it now strokes `Brush_Text_Muted`; four `GroupHeader` cells re-recorded per theme | `StatusSeverityTests`, `SearchBoxTests`, `SectionFamilyTests` |
| Nit: `StatusSeverity.Information` and `Color_Status_Info_*` spellings; the InfoBar success glyph reads a border token | No change, as the review says | |

Owner decisions taken on the recommendation of review 4 (the owner vetoes; none has been answered yet):
- **B4.** One XAML namespace for the new API and `StatusSeverity` in `DarkUI.WPF`. Recommendation taken: yes. A view that uses `SearchBox` with `Status.Severity` writes
  one prefix, `darkUI`, bound to `http://schemas.darkui.wpf/xaml`.
- **S5.** `GroupHeaderToggle` draws the `Brush_Focus` outline on keyboard focus. Recommendation taken: yes.
- **S9, Light success face.** `Color_Status_Success_Background` on Light is `#D9EDD7` (was `#BED7BD`): text 9.1:1, the InfoBar success glyph 3.5:1. Taken.
- **S9, Classic success frame.** `Color_Status_Success_Border` on Classic is `#004D00` (was `#2E7D32`): 3.5:1 on the Classic surface, 6.3:1 on the success face. Taken.
- **S9, Light `Color_Text_Muted` `#717171` stays (superseded on 2026-12-06 by the Light contrast pass: `#646464`, see below).** It is VS Code's own light default (4.60:1 on the surface, 4.88:1 on inputs). Scope, so that the owner can veto with the
  facts: the token has 45 reader files (most of TombIDE.Wpf, ScriptingStudio, the Workbench bridge, the dock's disabled text), so all their secondary text lightens on Light
  and not only `MutedText`; the golden cells are text-free and cannot show it.
- **S9, Classic `Color_Text_Muted` `#303030` stays.** On the Classic surface `#989898` it is 4.58:1, and every lighter gray fails 4.5:1; if captions should look secondary on
  Classic, use the smaller size.
- **S9, Dark badge face `#45494A` stays.** It is the origin look of the ScriptingStudio counts (origin wins in R8); revisit in R9 with the theme picker.
- **Light contrast pass (owner, 2026-12-06).** The owner found Light flat (no two-tone dock, low contrast) in the real apps. An Opus pass compared two
  ladders (`previews\light-pass\` in the session notes) and the owner chose variant A (`fe1dbea13`): panes `#F8F8F8`, headers `#F2F2F2`, dock
  background, tab strip and inactive tabs `#E7E7E7`, inactive dock tab `#DEDEDE`, borders `#D4D4D4`, selection `#CCE4F7`, hover `#E8E8E8`, and
  `Color_Text_Muted` `#646464` (4.5:1 on every new tone). Variant B (white panes) is in the commit body.

### Lane I status: TombIDE studio and Workbench (2026-12-06, branch `Nickelony/DarkUI-rework-r8-ide`, from `28a3fb10e`)

| Slice | State | Commit |
|---|---|---|
| I1 theme identity | Done: `EditorThemeService`, the package theme file choice of `NickelonyThemeBridge` (a new `GetPackageThemeUris(ThemeDefinition)` picks by `IsDark`; the `Theme` overload stays), `GameIconSectionView` (Classic now starts on the light icon surface) and the 7 invalidate-only subscribers read `IsDark` and `ThemeDefinitionChanged`. `HostThemeIdentity` SS 20, TIW 2, WB 11 to 0 | `05416bd09` |
| I2 bridge off old keys | Done: 11, 6, 5, 3, 2 and 1 alias reads and the four overlay pairs (find bar checked on Light reads the highlight color now). Coordination with the 10.9 host lane: the edit is the keys of the slice only | `76b30e280` |
| I3 flat buttons | Done: 25 uses and `StatusBarItems.cs`; `FlatControls.xaml` stayed until I8 | `a44569aea` |
| I4 result lists | Done: `Studio_ResultListItem` on the DarkUI row (the list sets `AlternationCount` 0), `ResultGroupHeader` on `GroupHeaderToggle` with a `Badge`; `HoverFillTests` reads overlays. The Problems `GroupItem` needed no change (it hosts the header) | `f00f1cc87` |
| I5 search boxes | Done: Find in Files (the three toggles inline, the details switch outside), Problems, Explorer, Outline filter, String Table filter, Script Catalog (Escape and arrows stay with the view model, `ClearsOnEscape` False), Options search, TIW Level and Plugin Manager (`ListSearchBox` deleted, tests read `StatusText`, the two count automation ids are gone; `SearchBox` mirrors `StatusText` into `AutomationProperties.ItemStatus` since review 5, S4). New text `TombIDE.Search.Clear`, `OptionsLabels.ClearSearch` | `f0cf8f92d` |
| I6 empty, muted, caption, D16 | Done: `EmptyState` on 9 IDE sites and the Options window; `MutedText` on the opacity grays that sit on a plain surface; `CaptionText` on the String Table count; `BasedOn` on 5 keyed TIW styles and 24 inline TIW `TextBlock` styles (their text is 11 instead of the inherited 12). Left on purpose: String Table `TextCellStyle` and `IdCellStyle` (the cells follow the editor font by inheritance, which the implicit style size would override), the muted line numbers, folder text and group parts of the result rows (they must follow the row color on a selection), the four labels of the icon preview surface in `GameIconSectionView` (that surface decides their color) and the chevron opacity of `SubPageHeadingView` (an image) | `07508b8d1` |
| I7 `ControlChrome` templates, chips | Done: `CommandCenterBox`, the 4 TIW shell templates and the Game page jump bar item are `ControlChrome` with overlay tokens (the tile press reads `Brush_Button_Overlay_Checked`, because `Brush_Overlay_Checked` is opaque black on Classic); 4 chips are `ChipBadge`; the shape chip scrim keeps its literal with `Metric_CornerRadius_Chip`. `HostOverlayPair` is at 0 | `6df8d1222` |
| I8 delete `FlatControls` | Done: file, `FlatControlsUri` and its merge are gone; no key, merge or reader of it is left in any project (only prose of the plan documents and the note of `Legacy_Overlay_Hover_Opaque` name it); `FlatControlsTests` is `FlatStylesTests` | `9e5b0859d` |
| I9 status faces and footers | Done: String Table `InfoBarBand` (the rows went back to translucent tints in `0a95ff4e2`, see review 5 below), Agent review tints and footer, Options footer and the `Brush_Selection` override deleted, `EngineHelpWindow` footer | `c190cbc7b` |
| I10 Script Catalog polish | Done: `DataGridDetails.xaml` and the two tool bar buttons; no DarkUI pixel cell shows the details, so the goldens are untouched | `6262eb02c` |
| I11 | Done 2026-12-06 by the codemod (`--aliases --write`): 49 alias reads in TIW (19 files), 6 in SS (5 files), 0 in TI, 8 in WB (6 by the codemod, 2 refused and done by hand, see below); one commit per project, the bridge in its own commit | `ca52c41f8`, `c3fb81dcb`, `7115bda2b`, bridge `51da31e33` |
| I12 | Done 2026-12-06 by the codemod (`--defaults --write`): 165 `Defaults` uses in TIW (32 files, 23 xmlns removed), 27 in TI (1 file), 3 in WB (Options window), SS 0; no refusals | `a06def73c`, `cc7483d41`, `72395c4d7` |
| I11/I12 hand edits | The overlay pair and `Legacy_Overlay_*` refusals the plan expected were already gone (I2 and I7). The only refusals were the two `Color_Background_Control` reads of `NickelonyThemeBridge.xaml` (:133 `ChangeReviewPanelButtonBackground`, :147 `EditorAvalonDockPresenterTabBackgroundHover`), which read the Legacy twin: both now read `Color_Control_Background` (same value on Dark, Light and Black; Classic changes from White to #989898, the button face, as token table question 6 asks). `NickelonyThemeBridgeTests` pins both and the renamed keys. `Opacity_DisabledContent` stays a number (token table) | `51da31e33` |
| I11/I12 ratchets | Regenerated: `HostAliasRead`, `HostDefaultsStatic`, `HostOverlayPair` and `HostThemeIdentity` are 0 for TIW, SS, TI and WB (`HostCSharpColor` SS 10, TIW 26 and `HostChromeLiteral` WB 2 are other ratchets and stay) | `231a64252` |

#### Review 5 (RV-I, `DARKUI-WPF-REWORK-REVIEW-5.md`) applied on this branch

| Item | State | Commit |
|---|---|---|
| B1 String Table rows | Done: translucent tints again, not based on the DarkUI row, `AlternationCount` 0 kept; `StringTableRowTintTests` checks the row style and the 4.5:1 text contrast on the tints for every bundled dark and light editor theme under a dark and a light app theme. The deviation "I9: String Table rows on the DarkUI row with `Status.Severity`" is rejected and reverted | `0a95ff4e2` |
| S1 Classic presses | Done: the command center box and `ShellRowCloseButton` press with `Brush_Button_Overlay_Pressed`; tests assert the key | `19ae7b1de` |
| S2 group chevron | Done (DarkUI.WPF): the chevron strokes the foreground of the header at 0.7 opacity; four `ToggleButton.GroupHeader` cells re-recorded on each theme | `19ae7b1de` |
| S3 chip size | Done (DarkUI.WPF): the text of `Badge` and `ChipBadge` takes the badge `FontSize`; no golden changes | `19ae7b1de` |
| S4 search count | Done: `SearchBox.StatusText` sets `AutomationProperties.ItemStatus` (library), so the Level and Plugin Manager need no view binding; `TOMBIDE-WPF-REWRITE-PLAN.md` sentences updated | `19ae7b1de` |
| S5 Escape on an inline toggle | Done (DarkUI.WPF): `SearchBox` handles Enter and Escape only for its own keys | `19ae7b1de` |
| Nits | Done: the Script Catalog cell style is based on the implicit style, the footer margin is 4,2, the details comment, the test `!` and fully qualified types. Kept: `StringTableViewModel.ClearFilterCommand` (view model API). Not changed: the freed ceilings of I7 to I9 (later lanes regenerate in the slice that frees them); the Command Center content sits 1 px inside the chrome frame (harmless, I7) | `026b54f9f` |
| O2 Escape in the Find in Files box | Taken on the recommendation: `ClearsOnEscape="False"` on the find box only | `026b54f9f` |
| O3 String Table band | Taken on the recommendation: it stays at Warning | |
| O1 coordination with the 10.9 host lane | Handled by the orchestrator | |

Notes for the merge and for later lanes:
- `host-ratchets.json`, the consumers column and the token table were regenerated by I2 and I10 (and I6); the intermediate commits I7 to I9 leave the ceilings they free for the I10 commit, so those three commits report "lower it" from `HostRatchets` until I10. On a merge conflict, take either side and regenerate (rule 6).
- Ceilings at the end of the lane: SS alias 6, WB alias 8, TIW alias 49, TI alias 0; Defaults uses TIW 165, TI 27, WB 3; overlay pairs 0 everywhere; theme identity SS, TIW and WB 0.
- The local template allow-list keeps the TIW shell templates and the jump bar item (now `ControlChrome` based, reasons updated); the ResultStyles and FlatControls entries are gone.
- Visible changes beyond the plan: the Find in Files and Script Catalog toolbars changed their buttons to the flat styles (checked toggle text stays the text color), the Agent review lines use opaque status faces, the Level and Plugin Manager search boxes gained a clear button, and the Options search gained a watermark.

### Review 6 (RV-R8, `DARKUI-WPF-REWORK-REVIEW-6.md`): status of every item (2026-12-06, branch `Nickelony/DarkUI-rework`)

All items are applied; the four owner items were taken as the review recommends (the owner vetoes). The golden pixel sheets did not change in any commit.

| Item | State | Commit |
|---|---|---|
| B1 TLW `ThemeChanged` reads | Done: the icon inversion and `DialogsThemeBridge` listen to `ThemeDefinitionChanged` (subscription order kept); `HostThemeIdentity` TLW 3 to 1 (the `Theme.Dark` default of `InitializeWPF`, which goes with `TE/Configuration.cs` in R9) | `5a3888c8f` |
| B2 chrome literals | Done: the Material editor path box uses `Status.Severity` (PORT, with a view test); the content browser initials and the two squiggle colors of the bridge are allow-listed (O4 as recommended); `HostChromeLiteral` is 0 in every project | `3b9d9148e`, `40ad9339e` |
| S5 status sections | Done (this section, the table above, the lane merges and the status rows of `DARKUI-WPF-REWORK-PLAN.md`) | `8fa413f2b` and the final status commit |
| S1 node editor grid | Done: the lines are `Color_Border_Strong` at a quarter of its strength over the canvas (`Color_Border_Subtle` equals the canvas on Dark, Light and Black, and `Color_Border` is 1.19:1 on Light), frozen, no literal fallback; `EditorViewsThemeTests` checks 1.3:1 or better on Dark, Light, Black and Classic. `TombEditor` exposes its internals to `TombEditor.Tests` for it. Light is not changed. Not seen in the app (needs a level with event sets) | `c75747b66` |
| S2 muted text in selected rows (O2) | Done in the library: the list box item, data grid row and tree view item styles set the inherited `TextBlockForeground.InSelectedItem` while the item is selected and `False` otherwise (so a nested item decides for itself), and `MutedText` takes the foreground of its nearest control while it is `True`. The review proposed two data triggers with `Brush_Selection_Text`; the item foreground is the same color while the selection is active and the right one (`Brush_Text`) while it is not, and there is no binding that logs when no list item is above the text. `SelectedTextColorTests` covers the three families on four themes, active and inactive. Per-site workarounds removed: Start page, Level list, Plugin list and Setup page muted lines (TIW), the result list folder and line number (SS). The State changes grid of WadTool needed nothing. The rule is in the C4 text | `5fa8321cc`, `a79bc05b3`, `54c158abe`, `83ad59ef6` |
| S4 `ThemeTokens` (O3) | Done: `DarkUI.WPF/ThemeTokens.cs` next to `ThemeManager` (`Color`, `Brush`, `Pen`: a color or a brush key, an optional element scope, frozen, opacity factor, one fallback: Transparent plus a debug line; `WhenChanged`: Loaded to Unloaded, disposable, optionally deferred through the dispatcher for the icon classes). The seven lookups and nine subscriptions moved: `TokenBrushes` deleted, flyby timeline and 2D map (TE), node editor, animation track bar, rendering error panel (TLW), Bezier editor and panel texture map (WT), the three icon images, the output view and the argument hint box (SS), the themed menu icon (WB). Left on purpose: `ThemedTreeIcons` keeps a weak-reference follower, and the static subscribers (bridges, `EditorThemeService`, `StudioIcons`) are once per process. PORT files in their own commits | library `2f61bb064`, `db7a11fb8` (deferred), `1e8ec2c17` and `df3b8f39c` (an `IsLoaded` guard tried and taken out again); TE `e33cea56d`, `f4beae076` (PORT); TLW `5f0018d4d` (PORT), `776260d75`; WT `0f1c17f28` (PORT), `a83b6c777`; WB `165d5c04c`; SS `131fc1bce` |
| S3 test hosts | Done: `Tests/Shared/StaUiThread.cs` (linked) replaces `UiThread` and the two `StaTestHost` classes; the dispatcher comes through a `TaskCompletionSource`, so there is no `!` and a failing start surfaces | `ab05d235e` |
| Nit: content browser | Done (PORT): `EmptyState`, `Metric_SmallFontSize` for the three status texts | `2e2fc2329` |
| Nit: XAML prefixes | Not changed; written into the rework plan as an R10 codemod. The Material editor uses `darkUI:` in place of its clr prefix, so no file got a second prefix | |
| Nit: redundant `#nullable enable` | Done in the ten new `WadTool.Tests` files (`StaTestHost` is gone), and the `!` of `TimelineThemeTests` | `ab05d235e` |
| Nit: `HostCSharpColor` counts derived colors | Done (O1): only `FromRgb` and `FromArgb` with constant arguments, `Colors.X`, `Brushes.X` and hex strings count; the ratchet stays a ratchet in R8 and the R9 allow-list is an open item | `40ad9339e` |
| Nit: W6 swatch workaround | Done (PORT): the `Background` binding and its comment are gone from `MeshEditorWindow.xaml`; `MeshEditorSwatchTests` checks the library path | `5202fe925` |
| Nit: design-time metrics | Not changed; the note and the options are in the rework plan (R10) | |
| Nit: English in XAML | Done (PORT): `WadTreeView` message is `TombLib.WadTree.EmptyMessage` | `20583e6a3` |
| Nit: search boxes not in the plan | R9 backlog (rework plan) | |
| O1 to O4 | O1 ratchet only in R8, scan fixed, R9 item written; O2 library rule; O3 DarkUI.WPF; O4 allow-listed | |

Beyond the review: the collection test of the animation track bar (`TheAnimationTrackBar_IsCollectedAfterItsWindowCloses`) failed in about one run in ten before and after S4 because it did not drain the dispatcher between collections; it drains it now (`3bc159576`, 24 runs in a row pass).

Ratchets after review 6 (`HostCSharpColor` 147 reads in 34 files: Demo 37, TE 52, TIW 22, Other 12, TLW 12, SS 7, WT 3, ST 2; `HostThemeIdentity` 5: TLW 1, TE 1, Demo 3; every other `Host*` ratchet is 0).

## 0. Rules for every R8 slice

1. **Merge first.** Before the first slice of each app lane: `git fetch origin`, then `git rev-list --count HEAD..origin/Nickelony/NEW-WPF`.
   If it is not 0, merge it (own commit), run DarkUI.WPF.Tests, TombLib.Workbench.Tests, TombIDE.Wpf.Tests and TombEditor.Tests, and
   record it in the status table of the rework plan. Re-check before every slice that touches a file marked **PORT** below.
2. **Origin wins in app code.** In TE, WT, ST and TLW, the NEW-WPF behavior and layout are kept; a slice changes only what the
   theme needs (keys, tokens, a generic control with the same look). The exception is a form that the Toolkit dialog swap
   (`adbd7434d`, `TombLib.WPF/Dialogs/DialogHost.cs`, `DialogView.cs`) already forces.
3. **Aliases stay.** No old key (`Brush_Background`, `Brush_HoverHighlight`, `Defaults.*`, `ThemeManager.ThemeChanged`,
   `Defaults.CurrentTheme`, `TombLib.WPF.ComboBoxWheelHandler.IsEnabled`) is removed or marked `[Obsolete]` in R8: the other developers'
   port compiles against them. R10 removes them.
4. **Value-preserving renames, role changes only with the control.** A key rename moves an old alias to the token it already
   points to (`Brush_Background` -> `Brush_Surface`; same frozen brush instance, so no pixel can move). A role change (reading a
   different token) happens only in the slice that replaces the element with a generic control, and is listed in the commit body.
5. **One file, one slice per lane.** A slice lists the files it owns; two slices that own the same file never run at the same time.
   Files marked **PORT** are changed in their own commit with nothing else in it, as small as possible, and last in their lane.
6. **Generated files.** `DarkUI/DarkUI.WPF/Theming/darkui-tokens.json` (`consumers`), `DARKUI-WPF-TOKEN-TABLE.md`, `DesignTime.xaml`,
   the theme files, the golden sheets and the new `host-ratchets.json` are regenerated by their tests (`DARKUI_REGENERATE=1`). When
   two lanes conflict on one of them, take either side and regenerate; never hand-merge.
7. **Agents.** Opus designs and reviews, Sonnet implements, and every launch passes `model` and `effort` explicitly: library
   controls Sonnet `high`; mechanical slices (codemods, key renames, `BasedOn`) Sonnet `medium`; reviews Opus `high`. Commits are
   local, never pushed. Every slice builds the solution and passes the suites named for it plus DarkUI.WPF.Tests.
8. **AGENTS.md.** MVVM and CommunityToolkit for view models, `ILocalizationService` / `LocalizeExtension` for every user-visible
   string (DarkUI ships no English text: watermarks, tool tips and messages come from the caller), file-scoped namespaces,
   `#nullable enable` only where the project does not enable it, CRLF, ASCII, no `!`.

### Status of the "before R8" items

- The merge of NEW-WPF is current (0 behind at `de912285b`).
- Review 3 S9 (Animation Editor `CloseTool` and the save ordering) belongs to the WadTool lane (slice W1, as "Open items by phase"
  says); the owner confirms the ordering there.
- Everything else in "Before R8" is done. R8 can start with lane L.

## 1. Generic controls and library changes in DarkUI.WPF

Every new template follows "R6 template pattern" of the rework plan: one `ControlChrome` (`CustomControls/ControlChrome.cs`) draws the
background, the bevel, the state fill and the outline; triggers set brushes only, in the order disabled, variants, selection, hover,
press or check, outline; one radius token per template; the focus visual of its family; `Brush_*` reads only; metrics through
`{StaticResource Metric_*}` merged per style file (`Dictionaries/Metrics.xaml`). Each new control gets, in the same slice:

- size cells (`Goldens/primitive-sizes.json`) and pixel cells on the four themes, appended at the end of `Infrastructure/PrimitiveCatalog.cs`
  so that no existing cell moves (the sheets `Goldens/pixels/{Dark,Light,Black,WinRoomEdit}.png` are re-recorded, and the commit body
  must show every old cell byte-identical);
- the `ControlChromeTemplateTests` floor raised by its templates;
- a `RuntimeThemeSwitchTests` case when it reads a new token;
- its own behavior tests (listed per control).

New tokens follow the token rules (a component token exists only when a VS Code key targets it or a built-in theme needs a value that
differs from its semantic default). Adding one means: an entry in `darkui-tokens.json` with kind, parent, VS Code chain and rule; explicit
values in the Light and Black source files (`Themes/darkui-light-color-theme.json`, `darkui-black-color-theme.json`; no token takes its
color from the base theme); regenerated Dark and Classic exports, `DesignTime.xaml`, the token table and the palette snapshot; a reader
(`TokenReaderTests`).

### C1. Status colors and `Status.Severity` (the status backgrounds and the `Validation.IsInvalid` style)

**Enum** `StatusSeverity { None, Information, Success, Warning, Error }` (`CustomControls/StatusSeverity.cs`). `InfoBar.Severity` changes
type from `InfoBarSeverity` (`CustomControls/InfoBar.cs:12-23`, values Information, Warning, Error) to `StatusSeverity`, default
`Information` (`None` draws as Information); the only consumer is `TIW/Converters/SeverityToInfoBarConverter.cs:17-19`, changed in the same
commit (owner question Q1).

**Attached property** `Status.Severity` (static class `DarkUI.WPF.Status`, `StatusSeverity`, default `None`, not inherited). Read by the
templates of `TextBox`, `NumericUpDown`, the `ComboBox` toggle, `SearchableComboBox`, `AutoCompleteBox`, `SearchBox` (C3), `Button`,
`DataGridRow` and `ListBoxItem`:
- inputs and Button: `Background` = `Brush_Status_<S>_Background`, `BorderBrush` = `Brush_Status_<S>_Border`; the border trigger sits after
  the `IsFocused` border trigger, so the status border wins over focus (VS Code `inputValidation.*Border` does the same);
- rows: `Background` = `Brush_Status_<S>_Background` at the variant level (with `Alternation`), so the selection still wins.

**Validation.** The implicit `TextBox`, `ComboBox` and `NumericUpDown` styles set `Validation.ErrorTemplate` to an empty template (no WPF
red adorner) and a style trigger `Validation.HasError` = True sets `Status.Severity` = Error and the `ToolTip` to the first error's
`ErrorContent`. A view model then uses either `INotifyDataErrorInfo` (CommunityToolkit `ObservableValidator`) or binds `Status.Severity`.

**Tokens (8 new):**

| Token | Kind, parent | VS Code key | Rule (user themes) | Dark built-in seed |
|---|---|---|---|---|
| `Color_Status_Error_Background` | surface, `Color_Surface` | `inputValidation.errorBackground` | VS Code default | #6C2121 (today's `LevelSettingsWindow.xaml:27`) |
| `Color_Status_Error_Border` | border | `inputValidation.errorBorder` | VS Code default | #BE1100 |
| `Color_Status_Warning_Background` | surface, `Color_Surface` | `inputValidation.warningBackground` | VS Code default | #352A05 |
| `Color_Status_Warning_Border` | border | `inputValidation.warningBorder` | VS Code default | #B89500 |
| `Color_Status_Info_Background` | surface, `Color_Surface` | `inputValidation.infoBackground` | VS Code default | #063B49 |
| `Color_Status_Info_Border` | border | `inputValidation.infoBorder` | VS Code default | #007ACC |
| `Color_Status_Success_Border` | border | `testing.iconPassed` | VS Code default | #73C991 |
| `Color_Status_Success_Background` | surface, `Color_Surface` | none (DarkUI-only) | `mix(@Color_Surface, @Color_Status_Success_Border, 0.3)` | #356B35 (today's `LevelSettingsWindow.xaml:26`) |

Light seeds are VS Code Light Modern's (`#F2DEDE`, `#F6F5D2`, `#D6ECF2`, a green of the same lightness); Black and Classic are chosen in the
slice. Test: `Color_Text` on every status background is at least 4.5:1 on all four themes (add the pairs to `PaletteContrastReportTests`;
the Operation dialog's warning row #8F7A1E would be 3.2:1, which is why its value is not a seed). Check that the rule grammar accepts the
mix (it has `mix` and `withOpacity`; `ifDefinedThenElse` already reads theme keys).

**InfoBar.** The glyph takes `Brush_Text_Info`, `_Warning`, `_Error` by severity (today the frame is `Brush_Focus` for all, `Styles/InfoBar.xaml:23`).
A keyed style `InfoBarBand` (BasedOn the InfoBar style) is a full-width band: no frame, bottom border `Metric_BorderThickness_Bottom` in
`Brush_Border_Subtle`, background `Brush_Status_<S>_Background`, padding a new metric `Metric_InfoBarBand_Padding` with today's
`MessageBar` value 6,4.

**Replaces (current lines):**

| Site | Today | Becomes |
|---|---|---|
| TE `Features/Dialogs/LevelSettings/LevelSettingsWindow.xaml:26-27` and 14 readers (`InvalidBrush` at :39, :46, :53, :60, :67, :74, :81, :101, :134, :144, :636; `ValidBrush` at :141, :596, :633) | two local literal brushes, TextBox styles | `Status.Severity` bound to the view model's state (Error, Success) **PORT** |
| TE `Features/Dialogs/KeyboardLayout/KeyboardLayoutWindow.xaml:133` (conflict row `#80331111`), :154 (listening overlay `DarkGreen`, `White`) | literals, comment "DUI has no semantic error background" | row `Status.Severity` Error; overlay `Brush_Status_Success_Background` with `Brush_Text` **PORT** |
| TE `Features/Dialogs/Operation/OperationDialogWindowViewModel.cs:40-52`, :160 | 5 frozen literal brushes in the view model | the view model exposes `StatusSeverity` per row; the view maps it (`Status.Severity` on the row) **PORT** |
| ST `MainWindow.xaml:153-154` | `#70402020` row trigger | `Status.Severity` Error on the row style **PORT** |
| TLW `CustomControls/WadTreeView.xaml.cs:468-470` | `Colors.DarkRed` mix flash | `Brush_Status_Error_Background` **PORT** |
| WT `Controls/PanelTextureMap.cs:42,52` | `Brush_Text` fallback White, `Brushes.DarkRed` | `Brush_Text`, `Brush_Status_Error_Border` |
| TLW `CustomControls/TriggerParameterView.xaml:74` | reset button `#8B0000` | Button with `Status.Severity` Error |
| SS `Languages/IrisScript/StringTable/StringTableEditorView.xaml:16-17` | `ErrorTint`, `WarningTint` at opacity 0.16 and 0.14 | **stays on the editor surface** (review 5, B1): the grid is painted by the editor theme, so the rows keep translucent tints of `Color_Text_Warning` and `Color_Text_Error` (0.14 and 0.16) and are not based on the DarkUI row; the message band is an `InfoBarBand` |
| SS `Languages/IrisScript/StringTable/StringTableEditorView.xaml:71-91` | hand-made `MessageBar` | `InfoBar` with `InfoBarBand` |
| SS `Agent/AgentChangeReviewWindow.xaml:22-23` | `#40E05050`, `#4050C060` | `Brush_Status_Error_Background`, `_Success_Background` |
| TLW `PopUpInfo.cs:22-24`, :306 | three title literals | `Brush_Text_Warning`, `_Error`, `_Info` (resource references) |

Tests: `StatusSeverityTests` (each template, each severity: background and border brushes; focus does not hide the status border;
selection hides the row status; `Validation.HasError` sets Error), the contrast pairs, golden cells `TextBox/Error`, `DataGridRow/Warning`,
`InfoBarBand/<S>`.

### C2. Flat buttons: `ButtonFlat`, `ToggleButtonFlat`, and the tool bar radio

- One `ControlTemplate` resource `ButtonFlatTemplate` (TargetType `ButtonBase`) replaces the two identical templates of `ButtonFlatIconOnly`
  (`Styles/Button.xaml:141-180`) and `ButtonFlatIconAndText` (:182-222); both styles keep their keys and setters (their cells must stay
  byte-identical).
- `ButtonFlat` (TargetType `Button`, BasedOn the implicit Button style): text button for pane tool bars and status bars. Setters:
  `Background` and `BorderBrush` Transparent, `BorderThickness` `Metric_BorderThickness`, `Padding` new `Metric_Button_FlatPadding` (6,1,
  today's FlatControls value), `MinHeight` 0, `Height` Auto (the IDE status bar is 22). Template `ButtonFlatTemplate`: hover
  `Brush_Toolbar_Overlay_Hover` and `Brush_Toolbar_Border_Overlay_Hover`, press `Brush_Toolbar_Overlay_Pressed`, disabled
  `Opacity_DisabledContent` on the content, radius `Metric_CornerRadius_Control`, `ControlFocusVisualStyle`.
- `ToggleButtonFlat` (TargetType `ToggleButton`): the same, plus checked `Brush_Button_Overlay_Checked` with border
  `Brush_Button_Border_Checked`, checked and hovered `Brush_Button_Overlay_CheckedHover`. Focus is only the focus visual, so checked and
  focused no longer look alike (D3). Text stays `Brush_Text` when checked (the old toggle switched to `Brush_Text_OnHighlight` over a
  selection fill, `WB/Theming/FlatControls.xaml:107-109`).
- `ToolBar.RadioButtonStyleKey` (`Styles/RadioButton.xaml:120-123`, today the plain circle and unused) becomes the tool bar toggle look:
  TargetType `RadioButton`, template of `ToolBar.ToggleButtonStyleKey` (a `RadioButton` is a `ToggleButton`). WPF's own tool bar radio is
  a toggle; this is the convention, not a new key.
- Replaces: `WB/Theming/FlatControls.xaml:10-111` (3 brushes, 2 templates, 2 styles; 25 uses in 6 files: SS `FindInFilesView.xaml` 10 at
  :50, :60, :70, :80, :115, :165, :174, :182, :190, :198; `OutputView.xaml` 4 at :23, :31, :39, :48; `ProblemsView.xaml` 4 at :32, :38, :44,
  :64; `ReferencesView.xaml` 3 at :34, :42, :50; `StringTableEditorView.xaml` 2 at :147, :153; `SS/StatusBar/StatusBarItems.cs:42`); the
  `Workbench_FlatHoverBrush` readers `SS/Features/Results/ResultStyles.xaml:87,115` and `SS/Workbench/CommandCenterBox.xaml:77`; TE
  `Features/Panel3D/ToolPalette/ToolboxView.xaml:43-46` (`ToolRadioButton` BasedOn a local toggle style; keeps its 26 x 22 size locally).
- Tests: `ButtonVariantStateTests` gains the two styles (hover, pressed, checked, checked-hover, focused, disabled); golden cells
  `Button.Flat/*`, `ToggleButton.Flat/*`, `RadioButton.ToolBar/*`; `FlatControlsTests` (`Tests/TombLib.Workbench.Tests/Theming/FlatControlsTests.cs`)
  moves to these styles when FlatControls is deleted (slice I8).

### C3. `SearchBox`

`SearchBox : TextBox` (`CustomControls/SearchBox.cs`, `Styles/SearchBox.xaml`), the input family.

| Dependency property | Type, default | Meaning |
|---|---|---|
| `Watermark` | `string?`, null | text shown while empty (caller-localized) |
| `IsClearButtonEnabled` | `bool`, true | the clear button shows while there is text |
| `ClearButtonToolTip` | `string?`, null | tool tip and `AutomationProperties.Name` of the clear button (caller-localized) |
| `SubmitCommand` | `ICommand?`, null | Enter runs it with `Text` as the parameter (TE, WT, ST search on Enter) |
| `ClearsOnEscape` | `bool`, true | Escape clears the text; with no text, Escape is not handled, so a dialog still cancels |
| `InlineContent` | `object?`, null | content at the right, before the clear button (Find in Files match-case, word and regex toggles) |
| `StatusText` | `string?`, null | muted text at the right ("3 of 10", TIW `ListSearchBox` count) |
| `IsSearchIconVisible` | `bool`, true | the leading search glyph |
| `HasText` (read-only) | `bool` | for triggers |

- Parts: `PART_ContentHost` (ScrollViewer), `PART_Watermark` (TextBlock), `PART_ClearButton` (Button, `ButtonFlatIconOnly` with the close
  geometry of `Dictionaries/PathDefinitions.xaml`).
- Template: `ControlChrome` with `BevelStyle` Sunken, `CornerRadius` `Metric_CornerRadius_Input`, `Padding` `Metric_InputControl_DefaultPadding`,
  `Height` `Metric_InputControl_Height` (24, as TextBox).
- Tokens: `Brush_Input_Background`, `Brush_Input_Border`, `Brush_Input_Text`, `Brush_Focus` (focused border),
  `Brush_Control_Background_Disabled`, `Brush_Text_Muted` (watermark, status text), `Brush_Glyph` (icon), C1 status brushes.
- No debounce in the control (the view model's job, as `ResultTreeView.cs` does today).
- `CommandCenterBox` is not a SearchBox (it is a button that opens QuickPick), but slice I7 gives it the same chrome tokens.

Replaces (verified):

| Site | Today |
|---|---|
| SS `Features/FindInFiles/FindInFilesView.xaml:39-98` (Find box with 4 toggles in `InlineContent`; Replace, Include and Exclude stay TextBoxes with `WatermarkService`) | TextBox + `WatermarkService` + separate toggles |
| SS `Features/Problems/ProblemsView.xaml:58-63` | TextBox + `WatermarkService` |
| SS `Features/Explorer/ExplorerView.xaml:19-25` | TextBox + `WatermarkService` |
| SS `Features/Results/ResultTreeView.cs:51-54` | code-built TextBox + `WatermarkService` |
| SS `Languages/IrisScript/StringTable/StringTableEditorView.xaml:160-170` | TextBox + `WatermarkService` + Escape binding |
| SS `Features/ScriptCatalog/ScriptCatalogView.xaml:39-66` | own watermark TextBlock at opacity 0.55 (D20) |
| WB `Options/OptionsWindow.xaml:253-258` | TextBox with only a tool tip (gains a watermark: visible change) |
| TIW `Controls/ListSearchBox.xaml` (2 uses: `Views/LevelListView.xaml:335`, `Views/PluginListView.xaml:296`) | own icon, hint and count; becomes a thin wrapper or is replaced |
| TE `MainWindow.xaml:50`, `Features/Dialogs/EventSetEditor/EventSetEditorWindow.xaml:115`, `FunctionListWindow.xaml:63`, `KeyboardLayout/KeyboardLayoutWindow.xaml:49`, `Search/SearchWindow.xaml:48`, `DockableViews/ContentBrowser/ContentBrowserView.xaml:212-255` | plain TextBoxes, the content browser with its own placeholder at opacity 0.4 and a clear icon |
| WT `Features/Dialogs/MeshEditor/MeshEditorWindow.xaml:101`, `Dialogs/SelectSlot/SelectSlotWindow.xaml:59`, `DockableViews/AnimationEditor/AnimationListPanel.xaml:34` | plain TextBoxes with an Enter binding |
| ST `MainWindow.xaml:60` | plain TextBox with an Enter binding |

Tests: `SearchBoxTests` (watermark visibility, clear button visibility and action, Escape with and without text, Enter runs
`SubmitCommand`, `InlineContent` keeps focus order, `Status.Severity`), size cell equals TextBox (24), pixel cells Normal, Focused,
WithText, Disabled.

### C4. `EmptyState`, `MutedText`, `CaptionText`

- `EmptyState : ContentControl`. DPs: `Message` (`string?`, null), `Icon` (`object?`, null). `Content` is an optional action under the
  message (a `ButtonLink`). Template: centered stack, margin `Metric_LargeThickness`, icon (24 px, `Brush_Glyph`), message wrapped and centered
  in `Brush_Text_Muted`, then the content. Default alignment center; a caller sets `VerticalAlignment` Top for lists that grow. Visibility
  stays the caller's binding. No new token.
- `MutedText` (TextBlock, BasedOn the implicit TextBlock style): `Foreground` `Brush_Text_Muted`. `CaptionText` (BasedOn `MutedText`):
  `FontSize` new `Metric_CaptionFontSize` 11 (the 11 used by status texts, field labels and counts; `Metric_SmallFontSize` is 10).
- Selection rule (review 6 S2, owner item O2 taken as recommended): inside a selected list box item, data grid row or tree view item, `MutedText` (and so `CaptionText`)
  takes the foreground of the item like the rest of the row, because the muted color is chosen for the surface and is unreadable on the selection fill. The three item
  styles set the inherited `TextBlockForeground.InSelectedItem` to `True` while the item is selected and to `False` on every item (so a nested item decides for itself);
  `MutedText` reads it. A later lane puts `MutedText` on the muted parts of a row and writes no selection workaround of its own.
- Keyed TextBlock styles without `BasedOn` (D16) get `BasedOn="{StaticResource {x:Type TextBlock}}"` in their lane.
- Replaces empty states (12): SS `ProblemsView.xaml:140-158`, `FindInFilesView.xaml:211-232`, `ReferencesView.xaml:62-72`,
  `ExplorerView.xaml:30-53`, `OutputView.xaml:72-90`, `ScriptCatalogView.xaml:126-150` and :154-170, `Features/Outline/OutlinePaneContributor.cs:24-32`,
  `Workbench/Panes/PlaceholderPaneView.cs:21-29`; WB `Options/OptionsWindow.xaml:265-271`; TLW `CustomControls/WadTreeView.xaml:131-142`
  (clickable: the click becomes a `ButtonLink` command) and `Views/LuaPropertyGridControl.xaml:260-266`.
- Replaces muted text faked with opacity (D15), about 45 sites: SS and WB 21 (ExplorerView:38, FindInFilesView:158, :219, OutputView:80,
  ProblemsView:145, ReferencesView:29, :70, ResultListView:35, ResultStyles:55, :72, ScriptCatalogView:53, :138, :159, :174, :175,
  ThemeOptionsView:29, WB OptionsWindow:30-33 `DimText`, OutlinePaneContributor:31, PlaceholderPaneView:28); TIW 5 (GameIconSectionView:43,
  :53, :75, :89, SubPageHeadingView:77); TE and WT about 15 (StatisticsBarView:14-16 `StatTextBrush`, LevelScriptView:99, NodeEditorView:477,
  :521, :530, ContentBrowserView:46, :50, :224, :255, :374, :402, :420, :429; WT MainWindow:256); TLW LuaPropertyGridControl:221-228 (border
  color used as text). Caption sites: StringTableEditorView:124, TE StatusBarView:12-27, LuaPropertyGridControl:28, ResultStyles:33-41.
- Visible change, on purpose: four different opacity grays become `Brush_Text_Muted` (owner question Q3).
- Tests: `EmptyStateTests` (message, icon, content, alignment), pixel cells, a `MutedText` foreground test on four themes.

### C5. `Badge` (count badge and chip)

- `Badge : ContentControl`; the implicit style is the count badge, the keyed style `ChipBadge` is the bordered chip.
- Count badge: `CornerRadius` new `Metric_CornerRadius_Badge` 8 (today's pill; a badge may be round by the rule), `Background`
  `Brush_Badge_Background`, `Foreground` `Brush_Badge_Text`, `Padding` 6,0, `FontSize` `Metric_CaptionFontSize`.
- Chip: transparent background, `BorderBrush` `Brush_Border`, `BorderThickness` `Metric_BorderThickness`, `CornerRadius` new
  `Metric_CornerRadius_Chip` 3, `Padding` 5,0.
- The presenter sets `TextBlockForeground.Inherit`.
- Tokens (2 new): `Color_Badge_Background` (surface, parent `Color_Surface`, VS Code `badge.background`, Dark seed #45494A = today's
  `Brush_Background_ClickableControl`) and `Color_Badge_Text` (text, `badge.foreground`, Dark #DCDCDC).
- Metric `Metric_CornerRadius_Tile` 3 is added here for the content browser tiles (E7).
- Replaces: SS `ResultStyles.xaml:33-41` (count); TIW chips `Views/TitleBarView.xaml:137-146`, `Views/StartPageView.xaml:36-41`,
  `Views/LevelDetailsView.xaml:30-34` (`BackupChip`), `Views/GameSlotView.xaml:225-230` (keeps its `#CC000000` scrim over a picture as a local
  background: the comment there gives the reason; allow-listed).
- The Problems counts (`ProblemsView.xaml:35,41,47`) are text inside the severity toggles, not badges, as in VS Code; they stay.
- Tests: size and pixel cells, contrast of badge text on badge background.

### C6. Section family: `SectionGroupBoxFlat`, `SectionHeader`, `GroupHeaderToggle`

- `SectionGroupBoxFlat` (GroupBox keyed style): the header band of `SectionGroupBox` (`Styles/GroupBox.xaml:79-150`: `Brush_Surface_Header`,
  bottom `Brush_Border_Subtle`) and the content, with no outer frame; header padding `Metric_Padding_TinyBySmall` (4,2, today's band). The
  keyboard-focus highlight of `SectionGroupBox` (`Brush_Overlay_Checked` when `IsKeyboardFocusWithin`, GroupBox.xaml:147-149) is kept, so
  every section reads alike (visible change on the D14 sites, which had none; owner question Q8).
- `SectionHeader : ContentControl` with DP `IsActive` (`bool`, false): the band alone, for headers that do not wrap their content.
  `ControlChrome` with `BevelStyle` None; `IsActive` sets `OverlayBrush` `Brush_Overlay_Checked` (the same look as the group box focus).
- `GroupHeaderToggle` (ToggleButton keyed style): a full-width row with a chevron (`PathDefinitions`, rotated 90 degrees when checked),
  list family: hover `Brush_List_Overlay_Hover`, keyboard focus `OutlineBrush` `Brush_Outline_Focus`, radius `Metric_CornerRadius_ListItem`,
  no focus visual (the list channel, review 2 S2).
- Replaces: GroupBox templates TE `Features/Dialogs/TextureRemap/TextureRemapWindow.xaml:23-37` **PORT**, WT
  `Features/Dialogs/AnimationEditor/AnimationEditorWindow.xaml:36-50` **PORT**, `Features/Dialogs/SkeletonEditor/SkeletonEditorWindow.xaml:25-39`
  **PORT**; bands WT `MeshEditorWindow.xaml:93`, :172, :336 **PORT**, WT `MainWindow.xaml:336-346`, :455-465 (focus bands: `IsActive` bound to the
  DockPanel's `IsKeyboardFocusWithin`, replacing the `Brush_WindowBorder` DataTrigger) **PORT**, TE `Features/Dialogs/EventSetEditor/FunctionListWindow.xaml:70`;
  TLW `Views/LuaPropertyGridControl.xaml:230-235` and :276-279; the chevron and row chrome of SS `ResultStyles.xaml:15-96`
  (`ResultGroupHeader` keeps its class, `SS/Features/Results/ResultGroupHeader.cs:16`, and its file, folder and count content).
- Not built: a generic `Expander` style (no consumer).
- Tests: size and pixel cells; `GroupHeaderToggle` state tests (hover, focus outline, checked chevron).

### C7. `DialogFooter`

- `DialogFooter : ItemsControl`. Items are the buttons, right-aligned in a Toolkit `SpacedStackPanel` (it was the DarkUI `SpacedStack` until R11 lane 0) with `Spacing` `Metric_MediumThicknessWidth`; DP
  `LeadingContent` (`object?`, null) at the left (a reset button, a status text, "Select all"). Its resources give `Button` children
  `MinWidth` new `Metric_DialogButton_Width` 80 (today's Width 80; `Metric_StandardButtonWidth` is 75). Top margin `Metric_MediumThickness`
  top only. No background (today's look; owner question Q9).
- Replaces (IDE and TLW now; 39 TE and WT dialogs deferred, Q4): TLW `Features/AnimatedTextures/InputDialog.xaml`, `Views/InputBoxWindow.xaml`
  **PORT**, `Features/Pickers/ComboPickerDialog.xaml:23-27`, `Features/AnimatedTextures/AnimatedTexturesWindow.xaml:33-34` **PORT**,
  `Views/MaterialEditorWindow.xaml:99-100` **PORT**, `Views/GeometryIOSettingsWindow.xaml:193-198`, `Features/ColorPicker/ColorPickerWindow.xaml`
  (with C11), `Features/About/AboutWindow.xaml:56-70` **PORT**; WB `Options/OptionsWindow.xaml:202-231` (Reset page and the status text as
  `LeadingContent`); TI `Forms/EngineHelpWindow.xaml:130-139` (loses its `Brush_Background_Alternative` band); SS `Agent/AgentChangeReviewWindow.xaml:87-92`.
- Tests: layout test (buttons right, leading content left, `IsDefault` and `IsCancel` untouched), size cell.

### C8. Small library items

- `DataGridCellButton` (Button keyed style, BasedOn `ButtonWithIconOnly`): `Height` new `Metric_DataGrid_CellButton_Height` 20, `MinHeight`
  0, `Padding` 0, `Margin` `Metric_BorderThickness`. Replaces TE `KeyboardLayoutWindow.xaml:90-105`, :106-121; `LevelSettingsWindow.xaml:314-327`,
  :371-381 (the browse and preview buttons; :703 keeps its local Height 26); `Features/Dialogs/ImportedGeometryEditor/ImportedGeometryWindow.xaml:131-137`.
  All **PORT** except ImportedGeometry (1 port commit since November).
- **Sidebar tab selection (D8).** `Styles/SidebarTabControl.xaml:55` sets the selected tab to `Brush_Selection`; four windows override
  `Brush_Selection` locally to gray: TE `LevelSettingsWindow.xaml:24`, TE `Features/Dialogs/Options/OptionsWindow.xaml:24`, WT
  `Features/Dialogs/Options/OptionsWindow.xaml:24` (all `#5C5C5C`) and WB `Options/OptionsWindow.xaml:27` (`Color_Selection_LostFocus`). The
  selected tab reads `Brush_Selection_Inactive` at rest and `Brush_Selection` with `Brush_Selection_Text` while the tab control has keyboard
  focus within (the list rule). Dark is pixel-identical (its inactive selection is #5C5C5C); Light, Black and Classic get their own
  inactive selection instead of a dark gray (Q6). The four overrides are deleted in their lanes. `SidebarTabControl.xaml` had 3 NEW-WPF commits
  in November ("Sidebar tab pages fill the width"): keep this change to the one trigger.
- **Checkerboard.** `Dictionaries/Patterns.xaml` with `Pattern_Checkerboard` (renamed from `Brush_Checkerboard` by review 4: it is not a token) (a frozen `DrawingBrush`, 8 px cells #666666 and #999999: a domain
  pattern, not a theme color), and the same from C# as `DarkUI.WPF.Patterns.CreateCheckerboard(double cellSize)` for drawn controls.
  Replaces WT `Features/Dialogs/SpriteSequenceEditor/SpriteSequenceEditorWindow.xaml:24-40` **PORT** and TLW `Controls/TextureMapBase.cs:52`,
  :804-836 **PORT**.
- **Marquee.** Token `Color_Overlay_Marquee` (overlay, DarkUI-only, rule `withOpacity(@Color_Focus, 0.125)`; Dark #20 over the focus
  blue) with the border in `Brush_Focus`. Replaces TE `ContentBrowserView.xaml:347-353` (`#20007ACC`, `#FF007ACC`) and
  `Features/Dialogs/EventSetEditor/NodeEditorView.xaml:377-380` (`#804B6EAF`) **PORT** (Q11).

### C9. Combo box wheel behavior

- Today: `TLW/ComboBoxWheelHandler.cs` is a class handler on every `ComboBox` of the process, installed by `TLW/WPFInitializer.cs:51`, with
  the attached opt-out `ComboBoxWheelHandler.IsEnabled` (default true), used by TE `NodeEditorView.xaml:86,229`.
- Design: DarkUI attached property `ComboBoxWheel.IsEnabled` (`Extensions/ComboBoxWheel.cs`, default false), set True by the implicit
  `ComboBox` and `SearchableComboBox` styles; its changed callback hooks `PreviewMouseWheel` per instance. The rule is origin's: a closed,
  enabled combo steps `SelectedIndex` by one and handles the wheel; an open list scrolls normally.
- `TLW/ComboBoxWheelHandler.IsEnabled` stays as a forwarding attached property (its callback writes the DarkUI property) until R10, so
  NodeEditorView compiles and behaves unchanged; `Install()` becomes a no-op kept for the port, and WPFInitializer stops calling it.
- Effect: combos that do not use a DarkUI style lose the wheel. None is known: the package find bar combo takes `FindBarComboBoxStyle`, which
  the bridge maps to the DarkUI style. Q5.
- Tests: `ComboBoxWheelTests` in DarkUI (closed steps and clamps, open does not, disabled does not, opt-out), and the TLW shim forwards.
- **PORT**: `ComboBoxWheelHandler.cs` (2 commits), `WPFInitializer.cs` (5).

### C10. Theme identity API (R8 first step)

- `ThemeDefinition.IsDark` (Kind `Dark` or `HighContrastDark`). Classic is `Light` (`Theming/ThemeDefinition.cs:72`).
- `ThemeManager.Reapply()`: re-applies `Current` (a built-in definition through `Apply(Theme)` so the Dark brightness option applies; a
  user definition through `Apply(ThemeDefinition)`). It replaces `ThemeManager.Apply(Defaults.CurrentTheme)` in ST, which drops a user theme.
- `ThemeManager.cs` had 1 NEW-WPF commit in November; this is additive.

### C11. Color picker (old plan 3.11), the decision as it stands today

The decision holds: the lookless Toolkit picker (`LS8/Toolkit/ColorPicker/Nickelony.Toolkit.ColorPicker.Wpf`) replaces the DarkUI `ColorPicker`
UserControl (`DUI/CustomControls/ColorPicker.xaml`, 31 + 173 lines); DarkUI's `ColorPickerButton` stays. Checked against LS8 today:

| # | Item | State in LS8 (`toolkit/1.0-naming`, `c18e0213a`) | Still needed |
|---|---|---|---|
| P1 | a bindable live color | `LiveColor` is a read-only DP (`ColorPicker.cs:108-132`); `Color` changes only on commit. A read-only DP cannot be bound, so a view model cannot follow the drag | yes: an `UpdatesColorLive` DP (default false; when true, `Color` follows every live change and binds two-way). Upstream item U5 |
| P2 | stepping channel fields | `PART_RedField` and the others are plain `TextBox`es (`Themes/ColorPicker.xaml:144-178`) typed as `TextBox` in `ColorPickerSeam.cs:220,256` | yes: Up, Down, PageUp, PageDown and the wheel step R, G, B, A and the intensity field, clamped. Upstream item U5 |
| P3 | always expanded | `IsExpanded` exists | no: the host sets it |
| P4 | assign the live color to a slot | `ColorPalette.SetSlot(int, ArgbColor?)` is public (`Nickelony.Toolkit.ColorPicker/ColorPalette.cs:65`), and Ctrl+click assigns | no: with P1, the host's "save custom color" command calls `SetSlot` |
| P5 | six hex digits without `#` | `ArgbColor.TryParse` with the `IsInvalid` border | check in slice T6 (one test); an upstream fix only if it fails |
| P6, P7 | sizes, persistence | template and `ColorPalette.Changed` | no: host style and settings |

10.9 also changes the picker (locked items I048 to I057 and I060: palette subscription, intensity coercion, popup dispose, slot capture,
`LiveIntensity` as a DP). So the host migration (T6) waits for the 10.9 preview that carries them and U5.

Host side, unchanged from 3.11: `TLW/Theming/ToolkitColorPickerStyle.xaml` maps the picker's 31 keys to tokens (DarkUI.WPF keeps no package
dependency), a coverage test like `ThemeBridgeCoverageTests`, a size golden of `ColorPickerWindow` recorded before the switch (it is a
`DialogView` of width 390 sized to its content, `ColorPickerWindow.xaml`, `TLW/Dialogs/DialogView.cs:240-256`), the window hosts the picker with
`IsExpanded` True and `IsAlphaEnabled` False, labels from `ILocalizationService`, the custom slots as an editable `ColorPalette` persisted in
`ColorScheme.CustomColors` (`TLW/Services/ColorPickerService.cs:27-35`; TE registers the scheme at `TE/Program.cs:59`, WT at `WT/Program.cs:37`
without one). The 26 `PickColor(` call sites (TE 19 in 12 files, WT 4, TLW 3) do not change. Then `DUI/CustomControls/ColorPicker.xaml(.cs)`
is deleted. TLW gains a reference to `Nickelony.Toolkit.ColorPicker.Wpf` (no AvalonEdit, so WT and ST stay light).

Swatch buttons that become `ColorPickerButton` (separate from the picker): TE `Features/Dialogs/Options/OptionsWindow.xaml:86-95` **PORT**, WT
`Features/Dialogs/Options/OptionsWindow.xaml:82-92` **PORT**, TE `ImportedGeometryWindow.xaml:80`, TE `NodeEditorView.xaml:136-143` **PORT**, WT
`MeshEditorWindow.xaml:253` **PORT**. Their view models expose brushes, `ColorPickerButton.SelectedColor` is a `Color`: a converter in TLW, no
view model change.

### C12. Not generic controls (stay in the app, on tokens)

- TIW shell templates with overlay pairs: `Views/ShellStyles.xaml:64` (command-center button), :159 (tile button, checked overlay :171-173),
  :304 (menu list item, hover :316-318), :375 (row close button, :386-394); `Views/GamePageView.xaml:29` (jump bar item, hover :40-42). They
  move onto `ControlChrome` with `OverlayBrush` tokens (`Brush_Overlay_Hover`, `_Pressed`, `_Checked`, `Brush_List_Overlay_Hover`) and join
  the local-template allow-list with a reason.
- SS `Workbench/CommandCenterBox.xaml` (square already; press overlay `Brush_PressHighlight` at `Opacity_PressedHighlight` :30-36, hover
  `Workbench_FlatHoverBrush` :77): `ControlChrome` with the input tokens and `Brush_Overlay_Hover` and `_Pressed`.
- Dropped from the old 3.4 list: the "bordered large icon button" (NEW-WPF `adb0cca13` made the transport buttons flat:
  `WT/Features/DockableViews/AnimationEditor/PanelStyles.xaml:60` `TransportBtn` on `ButtonFlatIconOnly`; origin wins); the hand-built
  tool bar menu (`TE/Features/Toolbar/EditorToolbarView.xaml.cs:86-129`, no theme value, PORT); the options page templates, the merged input
  dialog and the merged geometry browsers (TLW architecture, not theming). See Q10 and Q13.

## 2. Consumer migration

### 2.1 What exists today (counts outside DUI, checked 2026-12-06)

| Project | Old alias reads (XAML) | `{x:Static Defaults.*}` | Overlay-pair reads | Theme enum consumers |
|---|---|---|---|---|
| TE | 65 (Brush_Background 52) | 243 (+ C# `Features/DockableViews/PalettePanel/PaletteView.xaml.cs:36`) | 0 | `Configuration.cs:206` (persisted enum, stays until R9) |
| TIW | 54 | 164 | 9 (ShellStyles, GamePageView) | `Views/GameIconSectionView.xaml.cs:21` |
| WB | 33 (NickelonyThemeBridge 32, FlatControls) | 4 | bridge :29, :86, :88, :90; FlatControls :10-12 | `Theming/NickelonyThemeBridge.cs:101,115,146,157,211`; `Surfaces/ThemedIconImage.cs:39-47`; `Theming/ThemedTreeIcons.cs:54-62` |
| WT | 30 | 74 | 0 | none |
| TLW | 23 (+ C# `PopUpInfo.cs:279`, `WPFInitializer.cs:58`, `Controls/Rendering/RenderingPanel.Errors.cs:53`) | 30 | 0 | `WPFInitializer.cs:43,80`; `Theming/DialogsThemeBridge.cs:46,57`; `Theming/HostedThemeRoots.cs:55` |
| SS | 12 | 0 | 2 (CommandCenterBox) | `Documents/EditorThemeService.cs:48,54,75,92,99,133`; `Features/Output/OutputView.xaml.cs:64-69`; `Icons/FileIconImage.cs:51-58`, `StudioIconImage.cs:53-61`, `SvgIconImage.cs:73-81`, `StudioIcons.cs:62` |
| TI | 1 | 30 | 0 | none |
| ST | 3 | 0 | 0 | `Services/SoundToolDialogs.cs:74` |
| DUI Demo | 1 | 67 | 0 | `DarkUI.WPF.Demo/App.xaml.cs:12-20` |

C# string reads of old keys outside DUI: TE `NodeEditorView.xaml.cs:91` (`Color_Background_Low`), WT `Controls/BezierCurveEditor.cs:105-109`
(5 keys through `GetColor`), WT `Controls/PanelTextureMap.cs:42`. Non-zero `CornerRadius` on a primitive in host code: none (the old D3 radius is
gone; the remaining radii are badges, chips and tiles, which move to the C5 metrics). Local primitive templates in host code: 14 (WB
FlatControls 2, SS CommandCenterBox and ResultStyles, TIW 5, TE ContentBrowser ListBoxItem and NodeEditor Thumb, the 3 GroupBox templates
of C6, WT `PanelStyles.xaml:77` ToggleButton). Phantom keys of D6 and D7: all fixed. D10 and D11 are package items (section 3).

### 2.2 New guard tests (lane L, slice L2), used by every app slice

All in `Tests/DarkUI.WPF.Tests` (they scan files on disk, as `KeyExistenceTests` does), with ceilings in a new
`Goldens/host-ratchets.json` that `DARKUI_REGENERATE=1` rewrites downwards only:
- `HostAliasReadTests`: per project, the number of reads of an old alias key (XAML resource references and C# string literals of the
  `aliases` list). Ceiling today's count; a slice that migrates a project lowers it to 0 at the end of its lane.
- `HostOverlayPairTests`: reads of `Brush_HoverHighlight`, `Brush_PressHighlight`, `Brush_CheckedHighlight`, `Color_HoveredHighlight`,
  `Color_PressedHighlight`, `Opacity_*Highlight`, `Legacy_Overlay_*` outside DUI; target 0 after I2 and I7.
- `HostDefaultsStaticTests`: per project, `{x:Static ...Defaults.*}` uses and C# `Defaults.` reads (except `CurrentTheme`, counted by the next test).
- `HostThemeIdentityTests`: reads of `Defaults.CurrentTheme`, `ThemeManager.ThemeChanged` and `Theme.` members outside DUI and the tests;
  target: only `TE/Configuration.cs` and `TE/Program.cs` (the persisted setting, R9).
- `HostCornerRadiusTests`: no non-zero literal `CornerRadius` in a style or template whose target is a primitive (Button, ToggleButton,
  RepeatButton, RadioButton, TextBox, PasswordBox, ComboBox, CheckBox, ScrollBar, Thumb, ListBoxItem) in host XAML (passes today: lock-in),
  and a ratchet of other literal radii (today: ResultStyles 8, TIW 3 x4, ContentBrowser 4) that the badge, chip and tile metrics bring to 0.
- `HostLocalTemplateTests`: a local `ControlTemplate` for a primitive fails unless it is in the allow-list with a reason (seeded with the 14
  of 2.1; entries go as their slices land).
- `HostChromeLiteralTests`: a ratchet of hex and named color literals in host XAML, with a domain allow-list file (the icon preview
  surfaces of `TIW/Views/GameIconSectionView.xaml:160-165`, the `GameSlotView` scrim, the content browser type colors of
  `AssetItemViewModel.cs:84-86`, the texture map selection pens).

L2 also fixes the test hosts: `StaticResource Metric_*` throws at load where `{x:Static}` did not, and TombIDE.Wpf.Tests and
TombIDE.ScriptingStudio.Tests do not merge `Generic.xaml` today (only DarkUI.WPF.Tests, TombEditor.Tests `DialogViewTests.cs` and
`ThemeBridgeCoverageTests.cs` do). A shared helper in `Tests/Shared` merges it once into the test `Application`; every test project that builds
a view calls it. The three `DesignTimeResources.xaml` (`TE/Properties`, `TI/Properties`, `TombLib/TombLib.Forms/Properties`) also merge
`Metrics.xaml`. **PORT** risk: none (test and design-time files).

Existing suites per lane: DarkUI.WPF.Tests always; IDE: TombLib.Workbench.Tests (`FlatControlsTests`, `ThemeBridgeCoverageTests`,
`PaletteTokenTests`), TombIDE.Wpf.Tests, TombIDE.ScriptingStudio.Tests, TombLib.Scripting.Wpf.Tests, TombIDE.Characterization.Tests; TLW:
TombLib.Tests (`ColorPickerViewModelTests`), TombEditor.Tests, WadTool.Tests; TE: TombEditor.Tests; WT: WadTool.Tests; ST: SoundTool.Tests.

### 2.3 Lane L: DarkUI.WPF library (serial: every slice re-records the golden sheets and regenerates the token files)

| Slice | Content | Files owned | Size | Agent |
|---|---|---|---|---|
| L1 | C10 theme identity API (`IsDark`, `Reapply`), tests | `Theming/ThemeDefinition.cs`, `ThemeManager.cs` (PORT, additive) | S | Sonnet medium |
| L2 | 2.2 guard tests, `host-ratchets.json`, the test-host helper, design-time `Metrics.xaml` merges | `Tests/DarkUI.WPF.Tests/Host*Tests.cs`, `Tests/Shared`, the test projects' fixtures, 3 `DesignTimeResources.xaml` | M | Sonnet high |
| L3 | C1 status tokens, `StatusSeverity`, `Status.Severity` in 9 templates, `Validation` style, InfoBar severity colors and `InfoBarBand`; the TIW converter | tokens, theme files, `Styles/TextBox.xaml`, `NumericUpDown.xaml` (PORT: NEW-WPF edits `NumericUpDown.cs`, not the XAML), `ComboBox.xaml`, `SearchableComboBox.xaml`, `AutoCompleteBox.xaml`, `Button.xaml`, `DataGrid.xaml`, `ListBox.xaml`, `InfoBar.xaml`, `CustomControls/InfoBar.cs`, `TIW/Converters/SeverityToInfoBarConverter.cs` | M | Sonnet high |
| L4 | C2 flat family, tool bar radio | `Styles/Button.xaml`, `ToggleButton.xaml`, `RadioButton.xaml`, `Metrics.xaml` | S | Sonnet high |
| L5 | C3 `SearchBox` | new `SearchBox.cs`, `Styles/SearchBox.xaml`, `Generic.xaml` | M | Sonnet high |
| L6 | C4 `EmptyState`, `MutedText`, `CaptionText`, `Metric_CaptionFontSize` | new files, `Styles/TextBlock.xaml` | S | Sonnet high |
| L7 | C5 `Badge`, badge tokens, `Metric_CornerRadius_Badge`, `_Chip`, `_Tile` | new files, tokens | S | Sonnet high |
| L8 | C6 section family | `Styles/GroupBox.xaml`, new `SectionHeader.cs`, `Styles/SectionHeader.xaml` | M | Sonnet high |
| L9 | C7 `DialogFooter` | new files | S | Sonnet high |
| L10 | C8: `DataGridCellButton`, sidebar selection, `Patterns.xaml`, marquee token | `Styles/Button.xaml`, `SidebarTabControl.xaml` (PORT: one trigger), new files, tokens | S | Sonnet high |
| L11 | C9 combo wheel (DarkUI property, TLW shim, WPFInitializer stops installing) | `Extensions/ComboBoxWheel.cs`, `Styles/ComboBox.xaml`, `SearchableComboBox.xaml`; TLW `ComboBoxWheelHandler.cs` (PORT), `WPFInitializer.cs` (PORT) | S | Sonnet medium |
| L12 | Demo app on `ThemeManager.Apply`, its 67 `Defaults` and 1 alias read | `DarkUI/DarkUI.WPF.Demo/**` | S | Sonnet medium |
| RV-A | Opus review of L3 to L11 (public API, token rules, the template pattern) before any app lane uses them | read-only | S | Opus high |

L12 can run at any time in parallel (its own project). L1 and L2 have no golden change and can run in parallel with each other.

### 2.4 Lane I: TombIDE studio and Workbench (first; NEW-WPF does not touch SS, TIW, TI or WB)

| Slice | What moves | Files owned | Tests | Size |
|---|---|---|---|---|
| I1 | Theme identity: `EditorThemeService` (`Select(ThemeManager.Current)`, `IsDark`), `NickelonyThemeBridge.cs` (package theme URIs from `Current.BaseTheme`, dark from `Current.IsDark`), `GameIconSectionView.xaml.cs:21` (`!Current.IsDark`; Classic then starts on the light icon surface, a small change), the 7 invalidate-only `ThemeChanged` subscribers to `ThemeDefinitionChanged` | SS `Documents/EditorThemeService.cs`, `Features/Output/OutputView.xaml.cs`, `Icons/*.cs`; WB `Theming/NickelonyThemeBridge.cs`, `Surfaces/ThemedIconImage.cs`, `Theming/ThemedTreeIcons.cs`; TIW `Views/GameIconSectionView.xaml.cs` | ScriptingStudio, Workbench (`ThemeBridgeCoverageTests`), TIW `GamePageViewTests`, `HostThemeIdentityTests` | S |
| I2 | `NickelonyThemeBridge.xaml` off old keys: 11 `Color_Background`, 6 `Color_Highlight`, 5 `Color_Text_OnHighlight`, 3 `_Alternative`, 2 `_Low`, 1 `_High`; the overlay pairs per the token table ("Readers outside DarkUI.WPF": QuickPick row hover -> `Color_List_Overlay_Hover`; find bar hover and press -> `Color_Overlay_Hover`, `_Pressed`; find bar checked -> `Color_Button_Overlay_Checked`, a visible change on Light listed in the commit). Coordinate with the 10.9 host lane, which also edits this file (`C:\ls8\temp\release-1-0\api-10.9\STATE.md`, "message before touching NickelonyThemeBridge"): one of the two goes first | WB `Theming/NickelonyThemeBridge.xaml` | Workbench coverage on four themes, `HostOverlayPairTests` | S |
| I3 | C2 flat buttons: the 25 uses and `StatusBarItems.cs:42` | SS `FindInFilesView.xaml`, `OutputView.xaml`, `ProblemsView.xaml`, `ReferencesView.xaml`, `StringTableEditorView.xaml`, `StatusBar/StatusBarItems.cs` | ScriptingStudio, `FlatControlsTests` still green | S |
| I4 | Result lists: `Studio_ResultListItem` (`ResultStyles.xaml:99-132`) becomes the DarkUI `ListBoxItem` (hover and selected text are there since R6 and `296c72c89`), `ResultGroupHeader` template BasedOn `GroupHeaderToggle` with a `Badge`, the Problems `GroupItem` (`ProblemsView.xaml:90-92`) | SS `Features/Results/ResultStyles.xaml`, `ResultListView.xaml`, `ResultGroupHeader.cs` | ScriptingStudio | M |
| I5 | C3 search boxes (7 IDE sites, TIW `ListSearchBox`), the Options search | SS `FindInFilesView.xaml`, `ProblemsView.xaml`, `ExplorerView.xaml`, `ResultTreeView.cs`, `StringTableEditorView.xaml`, `ScriptCatalogView.xaml`; WB `Options/OptionsWindow.xaml`; TIW `Controls/ListSearchBox.xaml(.cs)` | ScriptingStudio, TIW, Workbench | M |
| I6 | C4 empty states (10 IDE and WB), muted and caption text (26 sites), D16 `BasedOn` (StringTable :19, :41; TIW `GameResources.xaml:50`, `SetupPageResources.xaml:28,38,200,207` and the unkeyed TIW TextBlock styles) | SS views above, TIW `Views/*.xaml`, WB `Options/OptionsWindow.xaml` | same | M |
| I7 | `CommandCenterBox` and the TIW shell templates onto `ControlChrome` with overlay tokens (C12); chips to `ChipBadge` (C5) | SS `Workbench/CommandCenterBox.xaml`; TIW `Views/ShellStyles.xaml`, `GamePageView.xaml`, `TitleBarView.xaml`, `StartPageView.xaml`, `LevelDetailsView.xaml`, `GameSlotView.xaml` | TIW (4 tests pin button parts: update with the commit, as `29b5e0c3f` did), `HostOverlayPairTests` at 0, `HostLocalTemplateTests` | M |
| I8 | Delete `WB/Theming/FlatControls.xaml` and its merges; `FlatControlsTests` becomes DarkUI flat-style tests | WB `Theming/FlatControls.xaml`, `Tests/TombLib.Workbench.Tests/Theming/FlatControlsTests.cs` | Workbench, DarkUI | S |
| I9 | C1 and C7 in the IDE: StringTable message band to `InfoBarBand`, row tints to `Status.Severity`; `AgentChangeReviewWindow` tints and footer; WB Options footer and the sidebar `Brush_Selection` override at :27 deleted; `EngineHelpWindow` footer | SS `StringTableEditorView.xaml`, `Agent/AgentChangeReviewWindow.xaml`; WB `Options/OptionsWindow.xaml`; TI `Forms/EngineHelpWindow.xaml` | ScriptingStudio, Workbench | S |
| I10 | Script Catalog polish (D19, D20): `DUI/Styles/DataGridDetails.xaml:10-51` (left edge 6 px, spacing symmetric with the rows, one font family and size instead of Consolas 11 and 12, the value `TextBox` `Height` Auto, `Grid.IsSharedSizeScope` with `SharedSizeGroup` instead of the `WrapPanel` widths, `Brush_Selection_Text` on a selected row); the catalog tool bar buttons (`ScriptCatalogView.xaml:70-90`, MDL2 glyphs E8A5 and E80A) to `ToggleButtonFlat` and `ButtonFlat` with the studio SVG icons; one margin set | `DUI/Styles/DataGridDetails.xaml` (owned by this slice, not lane L), SS `ScriptCatalogView.xaml`, `CatalogGridColumns.cs` | ScriptingStudio, DarkUI goldens (DataGrid details cell) | M |
| I11 | Value-preserving alias rename in TIW (54), SS (12), TI (1), WB (rest) | all remaining files of the four projects | `HostAliasReadTests` to 0 for these projects | S |
| I12 | `{x:Static Defaults.*}` to `{StaticResource Metric_*}` by the codemod (section 2.9): TIW 164, TI 30, WB 4 | same | `HostDefaultsStaticTests` to 0, TIW and Workbench view tests | S |

Order: I1, I2, then I3, I4, I5, I6, I7, I8, I9, I10 (I3, I5, I6 and I9 share SS views and the WB Options window, so they are serial),
then I11, I12. I1 and I2 can run in parallel with each other and with I10. Opus review RV-I after I10.

### 2.5 Lane T: TombLib.WPF (serves TE and WT; several files are PORT)

| Slice | What moves | Files owned | PORT | Size |
|---|---|---|---|---|
| T1 | Theme identity: icon inversion `WPFInitializer.cs:80` to `!ThemeManager.Current.IsDark` on `ThemeDefinitionChanged` (Classic still inverts: it is Light), `WPFInitializer.cs:58` to `Brush_Surface_Header`; `DialogsThemeBridge.cs:46,57` and `HostedThemeRoots.cs:55` to `ThemeDefinitionChanged` and `IsDark` | `WPFInitializer.cs`, `Theming/DialogsThemeBridge.cs`, `Theming/HostedThemeRoots.cs` | WPFInitializer (5 commits): own commit | S |
| T2a | Literals: `PopUpInfo.cs:22-24,279,306` (C1), `TriggerParameterView.xaml:74` (C1), `DialogsThemeBridge.xaml` (7 brushes) to tokens | `PopUpInfo.cs`, `CustomControls/TriggerParameterView.xaml`, `Theming/DialogsThemeBridge.xaml` | no | S |
| T2b | `Features/About/AboutWindow.xaml`: `#B8A3E9` (:30) to `Brush_Text_Link`, header `#FF202020` (:39) to `Brush_Surface_Sunken`, 5 literal font sizes to metrics, footer to `DialogFooter` | `AboutWindow.xaml` | yes (2) | S |
| T2c | `CustomControls/WadTreeView.xaml:131-142` to `EmptyState`, `.xaml.cs:468-470` flash to the status token | `WadTreeView.xaml(.cs)` | yes (5) | S |
| T2d | `CustomControls/AnimationTrackBar.cs:27-56` (about 14 Dark-only literals) to brushes resolved from tokens on load and on `ThemeDefinitionChanged`; `Controls/TextureMapBase.cs:52,804-836` checkerboard to `Patterns` (the yellow and red selection pens at :43-48 are domain and stay, allow-listed); `Features/AnimatedTextures/AnimatedTextureSetsPainter.cs:21-24` (Violet, gray pens: domain, allow-listed) | `AnimationTrackBar.cs`, `TextureMapBase.cs` | yes (3, 1) | M |
| T3 | `Views/LuaPropertyGridControl.xaml`: header band (:221-235, :276-279) to `SectionHeader`, `Brush_Border_High` as text to `CaptionText`, empty state (:260-266) to `EmptyState`, `CornerRadius 0` style (:237-245) kept | `LuaPropertyGridControl.xaml` | no | S |
| T4 | Footers to `DialogFooter`: `InputDialog.xaml`, `InputBoxWindow.xaml`, `Features/Pickers/ComboPickerDialog.xaml`, `AnimatedTexturesWindow.xaml`, `Views/MaterialEditorWindow.xaml`, `GeometryIOSettingsWindow.xaml` | those files | InputBoxWindow (1), AnimatedTexturesWindow (4), MaterialEditorWindow (3): one commit each | S |
| T5 | `Views/GeometryIOSettingsWindow.xaml:10` and its 10 `sg:SpacedGrid` to the DarkUI `SpacedGrid`; drop `SpacedGrid-WPF` from `DUI/DarkUI.WPF.csproj:18` (the only reader) | `GeometryIOSettingsWindow.xaml`, `DarkUI.WPF.csproj` | GeometryIOSettings view model had 1 commit; the XAML none | S |
| T6 | C11 color picker host migration (after the 10.9 preview with U5) | `Features/ColorPicker/*`, new `Theming/ToolkitColorPickerStyle.xaml`, `TombLib.WPF.csproj`, `DUI/CustomControls/ColorPicker.xaml(.cs)` deleted | no (0) | M |
| T7 | Alias rename (23 XAML + 3 C#) and `Defaults` codemod (30) | remaining TLW files | PORT files in their own commit | S |

Order: T1 after L11 (both edit WPFInitializer); T2a, T3, T5 in parallel with anything outside TLW; T2b, T2c, T2d, T4 one at a time;
T6 when U5 ships; T7 last.

### 2.6 Lane E: Tomb Editor (after lane L; PORT files last and alone)

| Slice | What moves | Files | PORT (NEW-WPF commits since 2026-11-01) | Size |
|---|---|---|---|---|
| E1 | D8: delete the `Brush_Selection` overrides | `LevelSettingsWindow.xaml:24`; `Features/Dialogs/Options/OptionsWindow.xaml:24` | yes (8; 9 for both options windows): one-line commits | S |
| E2a | C1 in Level Settings: `ValidBrush`, `InvalidBrush` and their styles to `Status.Severity` | `LevelSettingsWindow.xaml` | yes (8) | S |
| E2b | C1 in Keyboard Layout: conflict row, listening overlay | `KeyboardLayout/KeyboardLayoutWindow.xaml` | yes (3) | S |
| E2c | C1 in the Operation dialog: view model exposes `StatusSeverity`, view maps it | `Operation/OperationDialogWindow.xaml`, `OperationDialogWindowViewModel.cs` | yes (2) | S |
| E3 | `DataGridCellButton` (C8) | `KeyboardLayoutWindow.xaml`, `LevelSettingsWindow.xaml`, `ImportedGeometryWindow.xaml` | yes: after E2a and E2b, separate commits | S |
| E4 | Swatches to `ColorPickerButton` (C11) | `Options/OptionsWindow.xaml:86-95`, `ImportedGeometryWindow.xaml:80`, `NodeEditorView.xaml:136-143` | yes (9, 1, 25) | S |
| E5 | `TextureRemapWindow.xaml:23-37` to `SectionGroupBoxFlat`; `FunctionListWindow.xaml:70` to `SectionHeader` | those | yes (2) | S |
| E6 | Muted and caption text, D16 `BasedOn`: `StatisticsBarView.xaml:14-16`, `StatusBar/StatusBarView.xaml:12-27`, `LevelScriptView.xaml:99`, `LevelSettingsWindow.xaml:30`, the implicit TextBlock styles `NodeEditorView.xaml:445`, `ContentBrowserView.xaml:281` | those | StatisticsBar (1), LevelSettings (8), NodeEditor (25) | S |
| E7 | Content browser: tile radii (:35 is 2, :70, :80, :91 are 3) to `Metric_CornerRadius_Tile` (Q14), shadows (:72-77, :94-99) to `Color_Shadow` and `Opacity_Shadow`, initials `White` (:107) stays on the type colors (allow-listed), opacity texts to `MutedText`, search (:212-255) to `SearchBox`, marquee (:347-353) to C8 | `ContentBrowserView.xaml` | yes (2) | M |
| E8 | Node editor: dot grid `#20FFFFFF` (:24-39) and grid pen `#4D7A8084` (:42-57) to `Brush_Border` and `Brush_Border_Subtle` (white dots vanish on Light today), hover `#33FFFFFF` (:66) to `Brush_Overlay_Hover`, marquee (:377-380), `Orange` (:481) to `Brush_Text_Warning`, muted texts (:477, :521, :530); C# `NodeEditorView.xaml.cs:91` to `Color_Surface_Sunken` with a `ThemeDefinitionChanged` refresh | `NodeEditorView.xaml(.cs)` | yes (25, the hottest TE file): last in lane E, smallest possible diff | M |
| E9 | `Features/FlybyTimeline/UI/FlybyTimelineControl.cs:21-39` (18 Dark-only literals) to token brushes refreshed on `ThemeDefinitionChanged`; the light-only values of `Features/Map2D/DepthBar.cs:86-97` likewise | those | no (0) | M |
| E10 | `StatusBar/StatusBarView.xaml:12-60` hand-made bar (`Brush_Background_Low` band) to the DarkUI `StatusBar` (implicit style, `Color_StatusBar_*`) | that file | no | S |
| E11 | Toolbox: `ToolRadioButton` BasedOn `ToolBar.RadioButtonStyleKey`; the separator `Border`s (`ToolSeparator` :48, uses :80, :201, :288) to `Separator` with `ToolBar.SeparatorStyleKey` | `Panel3D/ToolPalette/ToolboxView.xaml` | yes (1) | S |
| E12 | Alias rename (65) and `Defaults` codemod (243 + `PaletteView.xaml.cs:36`) | all TE XAML | many: one commit per feature folder, PORT folders last | M |

Not in R8 for TE (owner question Q4): the 29 dialog footers to `DialogFooter`.

### 2.7 Lane W: WadTool

| Slice | What moves | Files | PORT | Size |
|---|---|---|---|---|
| W1 | Review 3 S9: in `AnimationEditorWindowViewModel.OnClosed` (`Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel.cs:504`), `CloseTool` the open `AnimCommandsEditorWindowViewModel` and `StateChangesEditorWindowViewModel`; keep the save-after-close ordering (Q16) | that file | yes (the Animation Editor is the hottest WT area) | S |
| W2a-d | C6: `AnimationEditorWindow.xaml:36-50` and `SkeletonEditorWindow.xaml:25-39` to `SectionGroupBoxFlat`; `MeshEditorWindow.xaml:93,172,336` and `MainWindow.xaml:336-346,455-465` to `SectionHeader` (the main window binds `IsActive`) | one commit per file | yes (40, 6, 18, 8) | S |
| W3 | Side icon buttons (26 x 22, padding 0, 16 px icon) to `ButtonWithIconOnly`: `AnimCommandsEditorWindow.xaml:64-106`, `StateChangesEditorWindow.xaml:77,85,94,103,114`; `StateChangesEditorWindow.xaml:38` `Gray` and :149 `#7A7A7A` to `MutedText` | those | yes (4, 5) | S |
| W4 | Tool bar separators `TbSep` (`MeshEditorWindow.xaml:40`, uses :135-150; `PanelStyles.xaml:107`, uses `AnimationEditorWindow.xaml:145,155`, `TimelinePanel.xaml:55`) to `Separator`; `TbBtn`, `TbToggle`, `TbImg` stay (NEW-WPF's recent layout; they are already on DarkUI flat styles) | those | yes (18, 6, 40, 3) | S |
| W5 | Literals: `SpriteSequenceEditorWindow.xaml:24-40` to `Pattern_Checkerboard`; `Controls/BezierCurveEditor.cs:95-109` `GetColor` of 5 old keys to tokens with a `ThemeDefinitionChanged` refresh; `Controls/PanelTextureMap.cs:42,52` (C1) | those | yes (2, 1, 0) | S |
| W6 | Swatches: `MeshEditorWindow.xaml:253`, `Options/OptionsWindow.xaml:82-92` to `ColorPickerButton`; delete the `Brush_Selection` override `Options/OptionsWindow.xaml:24` | those | yes (18, 9) | S |
| W7 | D16 `BasedOn`: `AnimationEditorWindow.xaml:26,30`, `MeshEditorWindow.xaml:22`, `SkeletonEditorWindow.xaml:20`, `StaticEditorWindow.xaml:26`, `Controls/AnimCommandEditor.xaml:14`, `PanelStyles.xaml:6,17`, the implicit `StateChangesEditorWindow.xaml:148`; `MainWindow.xaml:256` opacity label to `MutedText` | those | yes (40, 18, 6, 10, 2, 6, 5, 8) | S |
| W8 | Alias rename (30) and `Defaults` codemod (74) | all WT XAML | one commit per folder, PORT last | S |

`WT/MainWindow.xaml:275-280` status band stays (it is a band in NEW-WPF's layout, with no theme defect).

### 2.8 Lane S: SoundTool

| Slice | What moves | Files | PORT | Size |
|---|---|---|---|---|
| S1 | `Services/SoundToolDialogs.cs:74` `ThemeManager.Apply(Defaults.CurrentTheme)` to `ThemeManager.Reapply()` | that file | no (0) | S |
| S2 | `MainWindow.xaml:153-154` row to `Status.Severity`; the search box :60 to `SearchBox`; 3 alias reads | `MainWindow.xaml` | yes (7) | S |

### 2.9 The codemods (I11, I12, T7, E12, W8, L12)

- One script in `Tools/` (PowerShell or a small C# console; reviewed once by Opus): it reads the `aliases` of `darkui-tokens.json` for the key
  renames, and `MetricParityTests`' map (each `Defaults` member to its `Metric_*` key, plus the composite Thickness metrics) for the metrics.
- It rewrites `{DynamicResource Old}` and `{StaticResource Old}` to the token's `Brush_`/`Color_` name, and `{x:Static prefix:Defaults.X}` to
  `{StaticResource Metric_X}`. Property-element forms such as `<Thickness Left="{x:Static darkUI:Defaults.MediumThicknessWidth}" />` work with
  `StaticResource` (resolved at load, also on CLR properties). It removes an `xmlns` that becomes unused.
- It is re-runnable and idempotent. On a NEW-WPF merge conflict in a PORT file: take origin's side, re-run the script on that file, and commit.
  This keeps the conflict cost of the largest slices near zero, which is why they can run before the port is merged (Q4).
- `Defaults` stays as the facade (other developers compile against it) until R10. `HostDefaultsStaticTests` and `HostAliasReadTests` hold
  each project at 0 after its codemod, so a later NEW-WPF merge that brings old forms fails a test and the script fixes it.

## 3. Upstream package items (old plan phase 5)

Checked against LS8 (`C:\ls8`, `toolkit/1.0-naming`, `c18e0213a`). Host version today: `1.0.0-preview.82.1` (`Directory.Build.props:24`).

| # | Item | State today | Still needed | Depends on 10.9 |
|---|---|---|---|---|
| done | Find bar primitives square, inner style keys (old phase 5 first item) | done 2026-11-24 | no | no |
| done | QuickPick: frame radius, width, input brushes, row hover key | `QuickPickBox.xaml`: `CornerRadius` is a template binding (:144), `Width` 600 a style setter (:125), `InputBackground`, `InputBorderBrush`, `InputForeground` properties (:121-123), `QuickPickBoxRowBackgroundHover` (:310); the shadow is a style setter (:130-134) a host style can replace | no (the bridge maps the keys; I2 moves their values to tokens) | no |
| U1 | ChangeReviewPanel: the button radius literal 3 (`CodeKit/Documents/Nickelony.CodeKit.Documents.Views.Wpf/Themes/ChangeReviewPanel.xaml:45`) as a key; the inner `ToolbarButton` (:22) and `ListItem` (:88) styles as keys applied only when they resolve (the MessageBox pattern); a pressed key (today pressed reuses hover, :68-76); a row hover key | accepted: 10.9 wave 2 item I557 (lane C3) | yes | no (additive; can join 10.9 wave 2 as I554 did, Q7) |
| U2 | Editor scroll thumb radius literal 3 (`CodeKit/Editor/Nickelony.CodeKit.Editor.Wpf/Themes/EditorSurface.xaml:64`) as a key | accepted: I558 (lane C1) | yes | no |
| U3 | AvalonDock pane menu button: `StaticResource {x:Static ToolBar.ToggleButtonStyleKey}` (`Toolkit/Docking/Nickelony.Toolkit.Docking.AvalonDock.Wpf/Templates/EditorDock.xaml:46`) resolves the OS style, so it shows the OS blue hover (D12); a `DynamicResource` key `EditorDockPaneMenuButtonStyle` with the package style as default | accepted: I559 (lane T4) | yes | no |
| U4 | Row hover keys: TreeList rows (`Toolkit/TreeList/.../TreeListRowElement.xaml`, no `IsMouseOver` trigger) and completion rows (`CodeKit/LanguageFeatures/.../CompletionPresenter.xaml`, none) | accepted: I560 TreeList (lane T4), I560b completion (lane C2) | yes | no |
| U5 | Color picker P1 (`UpdatesColorLive`) and P2 (stepping channel fields) | accepted: I561 (lane T4, after the other picker items) | yes | yes: the picker's 10.9 items (I048 to I057, I060) land first; T6 waits for both |
| U6 | Markdown inline code radius `MarkdownLayout.cs:13` (`internal const double InlineCodeCornerRadius = 2.0`) configurable | declined by the 10.9 lane, as recommended: a code-chip radius, which the rule allows | optional (recommend: drop from R8) | no |
| I554 | `ColorTheme.WorkbenchColors` (raw workbench colors after `include`, VS Code keys, alpha kept) | queued in 10.9 (`api-10.9/apply/items/C1-w2a.md:231-236`) | R9 consumes it (`TombLib.Theming.Wpf`); R8 only adopts the preview | yes: comes with the 10.9 preview pack |
| U7 | Host: adopt the preview, map the new keys of U1 to U4 in `NickelonyThemeBridge.xaml` (radius keys to `Metric_CornerRadius_Control` and `_ScrollThumb`, hover keys to `Color_List_Overlay_Hover`, the dock menu button key to `ToolBar.ToggleButtonStyleKey`), extend `ThemeBridgeCoverageTests` | after U1 to U5 ship | yes | the rewire after 10.9 is one step (the 10.9 host lane, `api-10.9/final/TOMBIDE.md`) |

The 10.9 lane accepted U1 to U5 on 2026-12-06 (owner calls A11 and A12 in `C:\ls8\temp\release-1-0\api-10.9\apply\OWNER-CALLS.md`, for the owner's veto). Every new key keeps today's value as its package default. The lanes choose the final key names under the repository's key rules and send them with the preview version; U7 maps them then.

Radius keys keep today's values as their package defaults (the package's own look does not change) and the bridge squares them for
DarkUI (Q8). Exit of section 3: no package primitive draws a radius in TombIDE; frames, badges and the selection keep theirs; bridge
coverage passes on four themes; P1 and P2 ship in a package the host references.

## 4. Questions for the owner (each with a recommendation; the owner vetoes)

- **Q1. One severity enum.** Replace `InfoBarSeverity` by `StatusSeverity` (None, Information, Success, Warning, Error) for the InfoBar
  and the new `Status.Severity`. Recommendation: yes; its only consumer is TIW's converter, and two enums for one idea would drift.
- **Q2. A success color without a VS Code validation key.** `Color_Status_Success_Border` maps to `testing.iconPassed`, the background is
  DarkUI-only by rule. Recommendation: yes; Level Settings and the Operation dialog need a success state, and their Dark values are kept.
- **Q3. Muted text grays change.** The faked grays (opacity 0.55 to 0.8 of the text color) become `Brush_Text_Muted` (visible on every
  theme). Recommendation: accept; it is D15's purpose, and on Light and Classic the opacity grays are the low-contrast ones.
- **Q4. The codemods in the port's files now, the dialog footers later.** The `Defaults` and alias codemods run in TE and WT in R8,
  re-runnable after each NEW-WPF merge (section 2.9); the 39 TE and WT dialog footers wait until the port merges. Recommendation: yes;
  the codemods are mechanical and their conflicts are free to redo, while 39 hand edits of footers in active files are not, for no pixel.
- **Q5. Combo wheel.** Move it into DarkUI as described in C9 and keep origin's rule (a closed combo under the cursor takes the wheel even
  inside a scrolling panel). Recommendation: yes, keep the rule; the old open question "step only when focused" changes origin behavior.
- **Q6. Sidebar selection.** Inactive selection at rest, active selection while the tab list has focus. Recommendation: yes; Dark is
  unchanged and Light, Black and Classic lose a hard-coded dark gray.
- **Q7. Where U1 to U5 land.** Append them to 10.9 wave 2 as additive items (as I554 was), so that the host rewires once and T6 runs on
  that preview. Recommendation: yes; otherwise they wait for a preview after 10.9, and T6 and U7 wait with them.
- **Q8. Radii.** Package primitive radii become keys with today's defaults and the bridge squares them; the D14 sections gain the
  `SectionGroupBox` focus highlight. Recommendation: yes to both.
- **Q9. Dialog footer look.** No band (today's TE and TLW look); `EngineHelpWindow` loses its `Brush_Background_Alternative` band.
  Recommendation: plain everywhere, no option.
- **Q10. Out of R8:** the options page templates into TLW, one input dialog instead of two, the merged item and imported geometry
  browsers (old plan 3.4 "moves into TombLib.WPF") and the bordered transport button. Recommendation: drop from R8 (not theming; the
  transport buttons are flat in NEW-WPF); list them in the backlog.
- **Q11. One marquee.** Content browser and node editor draw the same selection rectangle (`Color_Overlay_Marquee`, the focus color at
  12.5 percent, with a focus-color border). Recommendation: yes; the node editor's fill becomes lighter.
- **Q12. `ThemeChanged` and `Defaults.CurrentTheme`.** Every consumer moves off them in R8, but they are neither removed nor marked
  `[Obsolete]` until R10 (the port compiles against them). Recommendation: yes.
- **Q13. The tool bar menu built in C#** (`EditorToolbarView.xaml.cs:86-129`) stays. Recommendation: leave it; it is a PORT file and
  `DropDownButton` would change no pixel.
- **Q14. One tile radius.** The content browser's 2 and 3 become `Metric_CornerRadius_Tile` 3. Recommendation: yes (a 1 px change on the
  inner thumbnail).
- **Q15. Classic icon surface.** Moving `GameIconSectionView` to the kind starts Classic on the light icon surface (it was dark).
  Recommendation: accept; Classic is a light theme everywhere else (icon inversion already treats it so).
- **Q16. Animation Editor close ordering** (review 3 S9). Recommendation: keep the save after the tools close (it is the cancel
  semantics) and add the `CloseTool` calls (W1).

## 5. Order, estimates and parallel groups

**Measured effort (2026-12-06, replaces the agent-day sizes below as a time estimate).** The sizes below were written before any slice ran
and assumed NEW-WPF conflicts and hands-on checks that did not happen. Measured Sonnet worker time: lane L 55 min; lanes I 63, T 42, E 26,
W and S 20; the codemod 13 and its slices 8 (T7, E12, W8) and 14 (I11, I12); review fixes 39 (RV-A), 26 (RV-I), 50 (RV-R8); Opus reviews
15 to 28 min each. All of R8 except T6 and U7 took about 8 worker-hours, about 6 hours elapsed with the lanes in parallel. Keep the S and M
sizes as relative weights only.

Sizes as the rework plan: S up to 1 agent-day, M 2 to 4. Slice counts: lane L 12 (+ review), IDE 12, TLW 10, TE 14, WT 8 (W2 is four
commits), SoundTool 2, upstream 7 (with the host step). Total 65 slices: 48 S and 17 M, about 85 agent-days (17 agent-weeks) of Sonnet
work if run one at a time. That is more than the rework plan's "L" for R8, because the TE and WT consumer work of old phase 4c is counted
slice by slice here. With the parallel groups below, the elapsed time is about 7 to 8 weeks: lane L (8 S, 4 M) takes 3 to 4 weeks and the
longest app lane (IDE: 7 S, 5 M) about 4.

```
Step 1   L1 || L2 || L12                                   || U1 U2 U3 U4 U5 upstream (LS8, its own repository)
Step 2   L3 L4 L5 L6 L7 L8 L9 L10 L11 (serial: goldens and token files)
Step 3   RV-A (Opus)
Step 4   lane I  ||  lane T  ||  lane E  ||  lane W  ||  lane S
         (each starts with the NEW-WPF merge check; I2 goes before or after the 10.9 host lane's bridge edit, by agreement)
Step 5   T6 (picker) and U7 (bridge keys) after the 10.9 preview with U5; RV-I after I10; RV-R8 (Opus) at the end of R8
```

Parallel groups (no shared files):
- **G1:** L1, L2, L12 (DarkUI theme code, the test projects, the Demo).
- **G2:** lane L serial (L3 to L11 all re-record `Goldens/pixels/*.png` and regenerate the token files; binary sheets cannot be merged).
- **G3:** upstream U1 to U5 run in LS8, in parallel with everything here.
- **G4:** after RV-A, the app lanes I, T, E, W and S run in parallel; they own disjoint projects. Shared outputs are generated
  (`darkui-tokens.json` consumers, the token table, `host-ratchets.json`): regenerate on merge (rule 6). Two cross-lane couplings:
  T1 runs after L11 (both edit `WPFInitializer.cs`); I2 and the 10.9 host lane both edit `NickelonyThemeBridge.xaml`.
- **Inside lanes:** IDE: I1 || I2 || I10, then I3 to I9 serial, then I11, I12. TLW: T2a || T3 || T5, the rest serial. TE: E9 || E10 in
  parallel with E1 to E8 (different files); the PORT slices one at a time. WT and ST: serial.

PORT slices (files the other developers' port changed since 2026-11-01, small and separate, last in their lane): L3 (NumericUpDown
template only), L10 (one sidebar trigger), L11, T1, T2b, T2c, T2d, T4 (3 files), E1 to E8, E11, E12 (per folder), W1 to W8, S2. The
hottest files are WT `AnimationEditorWindow.xaml` (40 commits), TE `NodeEditorView.xaml` (25), WT `MeshEditorWindow.xaml` (18), WT
`StaticEditorWindow.xaml` (10), the two options windows (9), Level Settings (8), WT `MainWindow.xaml` (8) and ST `MainWindow.xaml` (7). NEW-WPF
also edits DarkUI.WPF itself (`Styles/Window.xaml`, `CustomControls/NumericUpDown.cs`, `Styles/SidebarTabControl.xaml`,
`Styles/AvalonDock/Theme.xaml`, `CustomControls/FloatingToolbox.cs`, `ThemeManager.cs`); lane L keeps its edits there minimal.

Exit of R8: every `Host*Tests` ratchet at 0 except the allow-lists; the existing size goldens unchanged; Dark pixel cells unchanged except
the cells listed by C1 to C8; the D-items D1, D3, D4, D5, D8, D9, D13 (host side), D14, D15, D16, D17, D18, D19, D20 closed; the color
picker window keeps its size golden; all suites pass and the solution builds.
