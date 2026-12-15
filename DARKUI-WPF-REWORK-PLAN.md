# DarkUI.WPF rework plan (VS Code themes, architecture)

Written 2026-12-05 by Opus. Branch `Nickelony/DarkUI-rework` (worktree `tomb-gate4-rework`): it starts
from `Nickelony/TombIDE-Rewrite` `ccb608351` (the newest WPF TombIDE) and merges
`Nickelony/DarkUI-modernization` `549a38656`, which holds the old plan's phase 0 and phase 1 work.
It builds on `DARKUI-WPF-MODERNIZATION-PLAN.md` (the "old plan", 2026-11-24). It does not replace it:
the old plan keeps its findings (section 2), inventory (appendix A) and palette snapshot (appendix B).
This file says what still holds, what changes, the target architecture, the phases, and the status.

## Status

| Phase | State |
|---|---|
| R0. Decisions and architecture (this file) | Done 2026-12-05 (Opus) |
| R0b. Overlay inventory with composed Dark values | Done 2026-12-05 (Sonnet): see "Overlay inventory" below |
| R1. Guard tests | Done on `DarkUI-modernization` (old phase 0, commits `70a2269a5` to `abaff9ea3`), merged here. The tolerance work that R1 left for R3 is finished: the pixel goldens compare at tolerance 0 (`GoldenFiles`, `TemplatePixelTests`), and the Dark A/B gallery is compared outside the test process (`Tests/DarkUI.WPF.Tests/Scripts/Compare-DarkRender.ps1`). |
| R2. Defect fixes | Done. The old phase 1 work is merged here, and `6399157e4` removed the 6 `Menu.xaml` `Margin` attributes bound to `BorderBrush` (the effective margin stays 0). |
| R3 | Done 2026-12-05, after review 1 (see "Review 1 decisions" for the order R3a to R3d). **R3a done** (Sonnet): `852aab5d0` makes the harness settle the dispatcher. It re-recorded the cells that only drew correctly after settling: DataGrid Normal and Disabled, GroupBox Normal and TabControl Disabled, listed in the commit. `20038658d` moves TabControl to the whole-Thickness metric, and `749f86440` adds `RuntimeThemeSwitchTests` (Dark, then Light, then Dark on a live window). The bridge and ElementHost parts are left for R9, because the test project references only DarkUI.WPF. Tests: 53 of 53. **R3b done** (Opus): `DARKUI-WPF-TOKEN-TABLE.md` and `DarkUI/DarkUI.WPF/Theming/darkui-tokens.json`, with 80 tokens (23 surface, 21 overlay, 15 border, 17 text, 3 outline, 1 shadow), 116 aliases and 5 Legacy_ tokens. Every old key in the repo is accounted for. The planning session (Opus) accepted its 4 disagreements. Its 10 open questions, each with a recommendation, wait for the owner's veto; none of them blocks R3c. **R3c done** (Sonnet, `9a769fd0b`, `ce7e1364e`, `bc0a596b1`): `DarkUI.WPF.Theming` has `TokenTable` (the embedded `darkui-tokens.json`, plus a `compat` section for 122 palette-only keys) and `ThemeDictionaryBuilder`, which builds one dictionary per theme with frozen brushes and the aliases. `ThemeManager.Apply` swaps it in with one replace. Brightness is ported, with a test. The parity test compares 384 keys across the 4 themes, all equal. The palette XAML files (Dark, Black, Light, Classic) stay in the repository as the parity reference of Dark and Classic; R10 deletes them. Tests: DarkUI 64 of 64, Workbench 269 of 270 (1 skipped), ScriptingStudio 996 of 998 (2 skipped); the solution builds. **R3d done** (Sonnet, `575a397de` to `aae93d283`). Every DarkUI.WPF overlay is now one `StateLayer` Border: at Opacity 0 at rest with the hover brush set, and triggers raise it and swap the brush. The overlay brushes carry their alpha in the color, and a test now forbids the retired overlay keys inside DarkUI.WPF. Dark, Light and Black did not change a pixel. Classic changed two cells: `Button.FlatLargeIconOnly` hover is now none and pressed is `#7C7C7C`, following the Classic Button copy's tokens. Stacked states now show only the top state (top-level menu hover plus open, and the dock button hover plus press). Tests: DarkUI 65 of 65 at tolerance 0, Workbench 269 of 270; the solution builds. **R3 is done.** The hover that R3d took from the Classic flat icon-only buttons is back since the Classic pass: every Classic button has a hover. |
| R4 | Done 2026-12-05, completed 2026-12-06 (Sonnet). VS Code's color defaults are embedded and `DarkUI.WPF.Theming.VsCode` is ported from VS Code's color code with its rounding (`eea5d834a` to `299aa4175`). `DarkUiSectionReader` reads the top-level `darkui` object and `type` (`65a4a6adb`). `ThemeResolver` and `ThemeDefinition` (`f28b7b475`) resolve in the order of "Review 1 decisions" S3: the `darkui` override, the VS Code key, the chain default, the rule, and the base theme last. Surface alpha is composed over the parent, and an empty theme of every kind resolves every token without the base theme (base per kind: Dark, Light, Black for `hc`, Light for `hcLight`). `ThemeDictionaryBuilder.Build(ThemeDefinition)` and `ThemeManager.Apply(ThemeDefinition)` (`a677441f5`) leave `Apply(Theme)` unchanged, and `BuiltInThemeStartupTests` guards that `Apply(Theme)` never reads the VS Code defaults. `DesignTime.xaml` is generated (`b6e65ad99`). Six real VS Code themes resolve completely in the tests. The five built-in themes are VS Code theme files in `DarkUI/DarkUI.WPF/Themes` (batch 3 of the review 3 decisions): Light (Light Modern) and Black are the sources, Dark and Classic are exports of the token table (`VsCodeThemeWriter`, with sync and round-trip tests), and Dark (Original) is the old Dark kept as a file. Every file carries the `tokenColors`, `semanticTokenColors` and editor keys of its script theme (VS15 for Dark and Black, Light Modern for Light and Classic). The hc gap that the first cut had (a selected list row showed no background) is closed: list rows draw the outline tokens. Open, with the phase: the kind of a user theme comes from the caller or the file's `type` (null when absent); R9 passes CodeKit's `ColorTheme.Kind`, and the one HC rule is decided in "Review 3 decisions" (review 1 item 7). |
| R5. Metrics | Done 2026-12-05 (Sonnet, `e9a9837ff` to `09ec815a6`); guard tests 52 of 52, no golden changed. No `{x:Static ...Defaults.*}` is left in DarkUI.WPF's XAML. `Dictionaries/Metrics.xaml` holds 134 `Metric_*` entries, among them the 7 `Metric_CornerRadius_*` at 0, and `MetricParityTests` checks them against `Defaults`; the palette snapshot skips `Metric_*` (`a8c482c11`). Closed by review 1: each style file merges its own copy of `Metrics.xaml` (+5.3 ms on the `Generic.xaml` load, accepted), and the disabled TabControl header golden was a harness artifact, fixed in R3a (`852aab5d0`, `20038658d`). |
  - 86 `Metric_*` mirroring `Defaults`;
  - 37 composite Thickness metrics;
  - 3 Button metrics;
  - 7 `Metric_CornerRadius_*` at 0.

  `MetricParityTests` checks them, and the palette snapshot skips `Metric_*` (`a8c482c11`). **For the review:**
  - Each style file merges its own copy of `Metrics.xaml`. The `Generic.xaml` load went from a median of 49.3 ms to 54.6 ms (+5.3 ms). Share one instance or accept it.
  - In `TabControl.xaml`, the whole-Thickness metric makes the Disabled+Top trigger's opacity take effect where the golden shows that it did not. The golden may encode a defect (disabled tab headers not dimmed). It is kept as the element form for now (`f151fe43f`). |
| R6 | Done 2026-12-06 (Sonnet; Opus review 2 after the first two templates). `ControlChrome` (`CustomControls/ControlChrome.cs`, derived from `Border`) draws the background, the bevel, the state fill, the outline above the content and an optional fade in one element, with the options `Shape` (ellipse), `BackgroundUnderBorder` and `BorderOpacity`; the pattern, its measurements and its deviations are in "R6 template pattern". 33 templates are built on it, and `ControlChromeTemplateTests` guards the floor, one radius token per template and the focus visual of the same family. They are Button and its variants (outline, link, flat icon-only, flat icon-and-text), ListBoxItem, ToggleButton and the two tool bar toggles, CheckBox, RadioButton, TextBox, ColorPickerButton, the combo box toggle, NumericUpDown with its spinner, TreeViewItem, the four MenuItem templates with the menu check box and scroll button, the three tab items, both scroll thumbs, both tool bar overflow buttons, DataGridRow, the two AvalonDock buttons, the focus highlight of the section group box, and the popups of SearchableComboBox and AutoCompleteBox (these last ones and the variants in batch 3 of the review 3 decisions). No XAML in DarkUI.WPF has a `StateLayer` element any more, and `OverlayUseTests` forbids the retired overlay keys. No golden cell changed in any of these steps except the Classic pass (R7). A `ListBoxItem` is 4 visuals and 479 ms for 5,000 items. Not on `ControlChrome`, because they draw no fill or overlay state: the plain GroupBox, the scroll bar line buttons, GridSplitter, InfoBar, ProgressBar, Slider, the tool bar frame and thumb, the tree expander, DataGridCell and DataGridColumnHeader (a disabled fill only), the TabControl and ItemsControl frames, and the AvalonDock tab, auto-hide tab, glyph and caption templates, which recolor token brushes. Left as they are on purpose: `ComboBoxItem` (opaque selection fills, no hover) and the Window close button (fixed OS red). Open, with their phases, in "Open items by phase": the hover on `EmbeddedTabItem`, the hover tint on the keyboard-focused list row, and the `ControlChrome` hit test and timer items. |
| R7 | Done 2026-12-06 (Sonnet; the owner approved the proposals and chose Dark "refined A"). Light and Black are the theme files `darkui-light-color-theme.json` and `darkui-black-color-theme.json` (`1df4a779f`, `5637d597e`); `BuiltInThemeValuesTests` writes their resolved values into the Light and Black columns of `darkui-tokens.json` (`DARKUI_REGENERATE=1`) and fails when they differ. No token takes its color from the base theme, surfaces are opaque and overlays keep their alpha. Light error and warning text are #C02A0C and #855B00 (above 4.5:1), and the plain Light button has a #CECECE border (`6dc886a61`). The Classic pass (`dd98845ed`, `976b5579f` and the re-record commit, see "Classic pass and CheckBox/RadioButton") left Classic as data only: no template copy, 41 WinRoomEdit cells re-recorded on purpose. Dark refined A (`53f54f274`, the original kept as `darkui-dark-original-color-theme.json` by `2c75ae79c`): `Color_Border`, `Color_Button_Border`, `Color_Input_Border`, `Color_Dropdown_Border` and `Color_Menu_Separator` are #4F5355 (were #5C5C5C), the hover overlays are #1AFFFFFF (were #26FFFFFF), and the compat number `Opacity_HoveredHighlight` of Dark is 0.1; 80 Dark pixel cells were re-recorded and every other golden stayed. `Themes/README.txt` says which file is a source and which an export. The VS Code package 0.0.4 holds the five themes (Dark, Dark (Original), Light, Black, Classic), built in the session scratchpad and not installed. `29b5e0c3f` updated 4 TombIDE tests that pinned the pre-rework button parts. Open owner items, no phase: the unfocused selection is subtle on Light (#E4E6F1 on #F8F8F8) and on Black (#222222 on #0D0D0D); Light `Color_Border` (1.19:1) and Black (1.28:1) are soft by design; the progress bar draws its percent text in `Color_Text` over a blue fill on Light and Black until a text-on-fill token exists. |
| Merge | 2026-12-06: `a42baec20` merges `origin/Nickelony/NEW-WPF` (`7bb40c39f`: .NET 10 and the Animation Editor updates). The solution builds; DarkUI 174, Workbench, TombIDE.Wpf 190 and TombEditor 134 pass. Owner rule: merge the latest NEW-WPF again before R8 touches any app. |
| Owner decisions 2026-12-06 | All 10 recommendations of `DARKUI-WPF-TOKEN-TABLE.md` are accepted. Light and Black are adopted. R8 does not start before everything before it is finished. Later that day the owner chose the Light contrast pass, variant A (two-tone dock, borders `#D4D4D4`, muted text `#646464`; see the R8 plan, review 4 decisions). |
| Before R8 (in order) | 1. **Done 2026-12-06** (`6dc886a61`): the Light error and warning text and the plain Light button border (see R7). 2. **Done 2026-12-06** (`1039f1d05`, `0df581d97`): the Classic AvalonDock copy is deleted from `ClassicColors.xaml` with its 103 palette snapshot entries. 3. **Done 2026-12-06** (`b6e65ad99`): `DesignTime.xaml` (Dark) is generated by `DesignTimeDictionaryWriter` and merged by the three host `DesignTimeResources.xaml` files; `DesignTimeDictionaryTests` guards drift. 4. **Done 2026-12-06** (`10d59ffac`): CheckBox and RadioButton on `ControlChrome`. 5. **Done 2026-12-06** (`dd98845ed`, `976b5579f`, the re-record commit): the Classic pass. 6. **Done 2026-12-06**: Dark "refined A" (see R7). 7. **Done 2026-12-06**: the three batches of "Review 3 decisions" (M1, M2, M3 and the small fixes; commits are listed there). 8. **Done 2026-12-06** (`296c72c89`, `7543009be`): the selected text color of the list rows (review 3 S3, second half) and the test hygiene (review 3 S8). **Still open before R8** (the owner rule is that R8 does not start before these are finished; details in "Open items by phase"): the merge of the latest NEW-WPF and review 3 S9 (Animation Editor close ordering, which needs the owner to confirm it). |
| R8 | **Complete 2026-12-06; T6 and U7 (and D13 on the host side) done 2026-12-07 in R9 as X3 and X2**, after the Toolkit 10.9 preview with U1 to U5; the lanes I, T, E, W and S, the codemods and review 6 (`DARKUI-WPF-REWORK-REVIEW-6.md`) are applied, item by item in the R8 plan ("Review 6: status of every item"). Planned 2026-12-06: `DARKUI-WPF-R8-PLAN.md` (Opus) has 65 slices in 7 lanes (about 85 agent-days, 7 to 8 weeks with parallel lanes), 16 open questions with recommendations, and an Opus review after the DarkUI library lane. The owner approved the plan with all 16 recommendations. **Lane L (the DarkUI.WPF library) is done 2026-12-06** (Sonnet, 12 commits `66d298621` to `18e7529ff`: theme identity API, the seven host guard tests, status tokens and `Status.Severity`, the flat family, `SearchBox`, `EmptyState` with the muted text styles, `Badge`, the section family, `DialogFooter`, the small items, `ComboBoxWheel`, the Demo); no slice was skipped. RV-A (the Opus review of L3 to L11, `DARKUI-WPF-REWORK-REVIEW-4.md`: 4 blockers, 10 should-fix items, 13 nits) is **applied 2026-12-06** in four commits (`7defad252`, `6573cf881`, `6d21433c0`, `88f1d2ab7`), item by item in the "Review 4: status of every finding" table of the R8 plan, with the owner decisions B4, S5 and S9 taken on the review's recommendation (the owner may veto). The app lanes I, T, E, W and S are done and merged (2026-12-06) and RV-R8 is applied; open: T6 and U7 (they wait for the Toolkit 10.9 preview), D13 on the host side, and section 3 (upstream). The per-slice table and the deviations from the plan are in the "Status" section of the R8 plan. |
| Text rendering (owner-approved addition, 2026-12-06) | Done on `Nickelony/DarkUI-rework` (Sonnet): the `textRendering` member of the `darkui` object, the `Text_*` resources, the root styles, Classic aliased in Tahoma; see "Text rendering decision (2026-12-06)" below. Not done: the ElementHost roots of the apps (`HostedThemeRoots`), see the decision. |
| Watch | The Workbench suite failed once twice under parallel build or test load (1 to 3 tests, not identified); it passed 24 quiet runs. Next time, capture a trx. |
| R9 | **Complete 2026-12-07.** The 10.9 host branch (`Nickelony/TombIDE-Rewrite` f8bea5ece, Toolkit 1.0.0-preview.83.3) is merged (`34943c9d0`); then X1 (included `colors` reach the chrome through `ColorTheme.WorkbenchColors`), X2 (the new 10.9 theme keys in the bridge; this also closes R8's U7 and D13 on the host side) and X3 (R8's T6: the color dialog and TombIDE's `ColorField` host the Toolkit picker; DarkUI's `ColorPicker` is deleted), merged in `f09680102` and `5c95bc2a4`. Also done: `TombLib.Theming.Wpf` (`AppThemeService`, catalog, contributors), the picker in Tomb Editor, Wad Tool, Sound Tool and the Scripting Studio, the user themes folder, one swap per apply and per startup, the editor colors as a contributor of the window theme, `HostThemeIdentity` at 0 without a ratchet, the real-app check (V1) and the user README of the themes folder. The record of every slice, the findings of V1 and what is left open is the Status table of `DARKUI-WPF-R9-PLAN.md`. The R9 misc lane has its own row below. |
| R9 misc lane | Done 2026-12-06 (Sonnet, worktree `Nickelony/DarkUI-rework-r9-misc`): R9 also took the items of review 6 that R8 leaves: the per-file allow-list with reasons for `HostCSharpColor` (see "Open items by phase"), the last theme enum reads, and the search boxes of the Keyboard Layout and the Mesh Editor. (1) `HostCSharpColor` is now a per-file allow-list in `host-allowlists.json` with a reason for each file (`6ddd48cc1`): 29 files and 142 reads (the 147 of the ratchet minus 4 `Colors.Brightness` reads that are no color and are no longer counted, and the `Brushes.Gainsboro` default of `BlendCurvePreview`, which now reads `Brush_Text` through `ThemeTokens` when no `Stroke` is set; the same color in Dark). The ratchet is gone from `host-ratchets.json`; the test fails with file and line for a read in a file that is not listed, and for a listed file without reads. Reasons: domain palettes (2D map, sector grids, texture maps, depth bar rooms, asset kinds, swatches, splash and picture previews, the Demo comparison form), data defaults, and one chrome color without a token, left for R10: the section line of `SectionSeparatorRenderer` (half-transparent gray). (2) The command search of the Keyboard Layout and the mesh list search of the Mesh Editor are `SearchBox` like the one of SoundTool (`c0e1d793a`): the magnifier button stays, the icon in the box is off, Enter runs the same `SearchCommand` (find next), `ClearsOnEscape` is off so Escape still belongs to the dialog; the box adds the clear button. The theme enum reads went in R9 proper (G2). |
| F43 (owner feedback) | Done 2026-12-07 (lane H, `Nickelony/DarkUI-rework-ow-h`): one theme per app for the window, the editors and the code. The picker has a List layout (TombIDE shows it with code previews beside it); a theme file may name a DarkUI `base` in its `darkui` object, and the seven TombIDE code themes use it; the Dark brightness option, `ThemeManager.DarkBrightness`, its token rules and `Config.Colors` are gone (a stored brightness of 75 percent or less on Dark becomes Black once); the Scripting Studio `editor.theme` override is gone (the stored value is ignored); Tomb Editor's view colors have their own tab. Supersedes R9 plan D9, D12 (in part) and D15, and overnight decisions N5 and N8. |
| R10 | Not started. |

Nothing is pushed.

## Open items by phase (2026-12-06)

Everything the reviews and the status rows left open, with the phase that owns it. "Before R8" items stop R8 from starting (the owner
rule). The owner vetoes a recommendation; it does not have to answer.

| Item | Source | Phase | Recommendation |
|---|---|---|---|
| Merge the latest `origin/Nickelony/NEW-WPF` again | owner rule, "Merge" row | before R8 | First thing; run the DarkUI, Workbench, TombIDE.Wpf and TombEditor tests after it. |
| Selected text color of the list rows: `ListBoxItem`, `TreeViewItem` and `DataGridRow` set no selected foreground (Dark: `Color_Selection_Text` #FFFFFF against `Color_Text` #DCDCDC; Classic: `Color_Selection` and `Color_Text` are both #000000) | review 3 S3, second half | before R8 | **Done 2026-12-06** (`296c72c89`): `ListBoxItem`, `TreeViewItem` and `DataGridRow` read `Brush_Selection_Text` in the selected triggers while the selection is active and `Brush_Text` while it is not (the table has no inactive selection text token), with `TextBlockForeground.Inherit` on the content; the data grid cell follows its row. No pixel cell changed on any theme, because the pixel goldens draw text-free content. `SelectedTextColorTests` pins the text and the contrast: selection text on selection 5.06 Dark, 17.14 Light, 11.50 Black, 21.00 Classic; text on the inactive selection 4.88, 9.01, 10.95, 5.92. |
| Test hygiene: about 70 `!` in the new tests, 9 test files and `Generic.xaml` with LF endings, 2 test files without a trailing newline | review 3 S8 | before R8 (not blocking) | **Done 2026-12-06** (`7543009be`): `ElementKit.FindRequired`, `FindRequiredPart` and `ColorOf` removed the `!` from the DarkUI.WPF tests (the two in `SearchableComboBox` are older than the rework and stay); the nine LF-only files are CRLF and the two files without a trailing newline have one. |
| Animation Editor: close the open anim-commands and state-changes tools in `OnClosed`; the save now runs after the tool windows closed, so an unconfirmed command is dropped (reasoned from the window close order, not tested) | review 3 S9 | with the WadTool part of R8; the owner confirms the ordering | Keep the new ordering (it is the cancel semantics) and add the `CloseTool` calls. |
| Move the consumers of `Theme` and `Defaults.CurrentTheme` to the kind: `EditorThemeService`, `NickelonyThemeBridge`, `DialogsThemeBridge`, `GameIconSectionView`, `SoundToolDialogs` (it re-applies the base theme and drops a user theme), the icon inversion of `WPFInitializer`, `TombEditor/Configuration.cs`; then deprecate `Defaults.CurrentTheme` for identity | review 1 item 2, review 3 S4 | R8, first step | Use `ThemeManager.Current.Kind` and `ThemeDefinitionChanged`. |
| The readers outside DarkUI.WPF move from the old alias keys to the tokens, bridges and `FlatControls` off the opaque `Legacy_Overlay_*` pair and `Opacity_*Highlight`; the Demo `App.xaml.cs` moves to `ThemeManager.Apply` | token table, review 3 later | R8 | The `consumers` column and "Reader files" show what is left. |
| Animations honor `MotionPreference` and the OS setting | review 1 item 11 | when animations are lifted | Not scheduled. |
| `TombLib.Theming.Wpf` keeps AvalonEdit and the scripting stack out of WadTool and SoundTool: catalog, selection, persistence and the chrome apply in it, the editor colors and the package bridge as contributors that write into the same dictionary before the swap | review 1 item 1 | R9, before the project is created | Follow review 1 item 1, not the first design in "One theme for the chrome and the code editors". |
| A user theme is persisted by id string; the kind comes from CodeKit; the one HC rule | review 1 items 2 and 7 | R9 | See the decision on item 7 above. |
| `ThemeManager.Reapply` decides "built-in" by which `Apply` overload ran last, so a built-in theme applied as a definition (the R9 catalog loads Light and Black from files) loses the Dark brightness option on `Reapply`. Decide it from the definition instead (all sources `BuiltIn`, or an `IsBuiltIn` flag) | review 4 nit | R9, when the catalog starts | Behavior unchanged until then. |
| `HostCSharpColor` stays a ratchet in R8 (147 reads in 34 files at the end of R8; it may not rise). Give it a per-file allow-list with reasons (domain palettes: the 2D map, the texture maps, the room colors of the depth bar, splash and picture previews, the Demo comparison form) and take the rest to tokens, when the 2D map and texture map palettes get theirs | review 6 O1 | R9 | Taken as recommended. |
| The last theme identity reads: `Theme theme = Theme.Dark` of `WPFInitializer.InitializeWPF` (TLW 1), the persisted setting in `TE/Configuration.cs` (1) and the Demo `App.xaml.cs` (3); they go with the theme picker | review 6 B1, R8 plan section 2.2 | R9 | `HostThemeIdentity` is 5 in total, in those three files. |
| The search boxes of the Tomb Editor Keyboard Layout ("Search for command") and of the WadTool Mesh Editor mesh list are still a `TextBox` with a search button; move them to `SearchBox` so all three apps look alike | review 6 nit | R9 | Not in the R8 plan. |
| One XAML prefix for the library: the new controls are written `controls:` (clr namespace) in TE, TLW, WT, ST and WB and `darkUI:` (the URI) in SS and TIW, and a few files bind `darkUI` to the clr namespace `DarkUI.WPF` | review 6 nit | R10 | A one-line codemod to the URI; until then a file that has one prefix does not get a second. |
| Design time: only TE, TI and `TombLib.Forms` have a `DesignTimeResources.xaml` that merges `Metrics.xaml`; the XAML designer of WT, TLW, TIW, SS and WB cannot resolve `{StaticResource Metric_*}` (the three TIW dictionaries `GameResources.xaml`, `SetupPageResources.xaml` and `ShellStyles.xaml` read the metrics without merging them and rely on the application at run time, which works). The designer of those projects is not supported until each gets the design-time file | review 6 nit | R10 | Add the file to those projects, or keep the note. |
| State that TombIDE's WinForms shell and `TombLib.Forms` do not follow a VS Code theme (optionally feed their 17 brightness colors from the resolved definition) | review 1 item 9 | R9 | Write the scope into the picker documentation. |
| On high-contrast themes the window title is white on the contrast frame color (about 1.9:1), because the window template fills the title bar from `Color_Window_Frame`; give the title bar its own text token (VS Code `titleBar.activeForeground`) | R9 V1 | R10 | Found in the real apps. |
| Classic: the white glyphs of the TombIDE Start Page tiles on the gray Classic face are faint; check the tile glyph color token on Classic | R9 V1 (orchestrator) | R10 | Classic only. |
| Delete the palette XAML files (`DarkColors`, `BlackColors`, `LightColors`, `ClassicColors`), the 20 Dark and Classic-only compat colors that nothing reads, the old aliases, and `LegacyToken.Base` (never read); fix the `Animation` target name in `ProgressBar.xaml` (no reader in the repository) | review 3 later | R10 | Mechanical. |
| `ControlChrome`: the hit test covers the whole rectangle also for an ellipse and ignores geometry hit tests, the outline layer is invalidated on every render, the transition timer is not stopped on `Unloaded` | review 3 later | with the first template that sets `TransitionDuration` | Fix them together. |
| The dock buttons, the tool button and the menu scroll button have no `ControlFocusVisualStyle` | review 3 later | with the first non-zero radius token | Add them then. |
| Owner items with no phase: the disabled default button keeps the accent face; a top-level `MenuItem` without a submenu fills on `IsFocused` only; the keyboard-focused list row keeps the hover tint (VS Code suppresses it); `EmbeddedTabItem` has no hover fill; the unfocused selection is subtle on Light and Black; the progress bar text on its fill (needs a text-on-fill token); Black cells that batch 2 re-recorded with the Black token values | reviews 2 and 3 | any time | Leave them until a theme or an app asks; the batch 2 Black deviation stands unless the owner vetoes it. |

## Answers to the owner's questions

**Feasible?** Yes. The old plan already prepared most of it: semantic tokens, themes as VS Code JSON
files with a `darkui` section, a mapper, and the guard tests. The new part is that a VS Code theme
should color all of DarkUI, not only an opt-in for TombIDE. The token design makes that a
resolver rule, not more work in every control.

**How far does today's budget go?** Only the design: this file and one Sonnet inventory. Weekly
usage was 95% at the start. The rework is about 6 to 9 agent-weeks of Sonnet work. That estimate adds
up the old plan's phase sizes, minus the parts this file drops.

**Skipping Opus reviews between phases:** agreed for the mechanical phases (R1, R2, R5, R8, R10).
Your worry is real at exactly one point: the token vocabulary, the state model and the VS Code
resolver (R3, R4 and R6). Every template and every theme file builds on them, so a flaw there spreads
everywhere and is expensive to undo. Today's work stops before any of that is built, so tomorrow's
review comes at the cheapest moment. Recommendation: review this file before R3 starts, review once
more after R6's first two templates (Button, ListBoxItem), and then run reviews only at the end of a
phase.

## What holds from the old plan, and what changes

| Old plan | Verdict |
|---|---|
| Hard gates: sizes identical on every theme, key existence, a size golden set | Holds |
| "Dark does not change a pixel" at tolerance 0 | **Changes.** Tolerance 1 per channel for R3 (alpha moves into the color, which can round one unit differently). The A/B gallery stays as the check. Deliberate Dark changes still wait for R7. |
| No animations; `AnimationScanTests` forbids them | **Changes.** None today, but the state model (below) is built so transitions are an opacity animation later. The scan stays as a ratchet: it lists today's animations and fails on new ones until you lift it. |
| Rounded-corner rule (primitives square, frames may be round) | Holds as today's values. **Changes** in mechanism: every radius becomes a metric token (below), so rounding later is a value change. |
| Semantic `Color_*` tokens, one shared `Brushes.xaml`, `Compat.xaml` aliases | Holds |
| Translucent state overlays, opacity carried by the brush | Holds, refined: the alpha goes into the color (`#26FFFFFF`), one token per state, not a color key plus an `Opacity_*` double. Your own suggestion was opaque states; see "State model" for why this is better. |
| Themes are VS Code JSON files with a `darkui` section | Holds, and becomes the only theme source |
| Generated, committed theme XAML plus a sync test | **Changes.** Built-in themes are embedded JSON, resolved at runtime into one dictionary. A test generates one committed `DesignTime.xaml` (Dark) for the XAML designer only. One code path serves built-in and user themes. |
| VS Code import as a TombIDE opt-in (phase 6) | **Changes.** Every app can take any VS Code theme. A missing key is derived from the theme's own colors first, and only then taken from the base theme (see "Resolver"). |
| Light rebuilt on VS Code Light Modern | Holds (your "from scratch"; softer borders are part of it) |
| Black becomes high contrast | **Changes** (recommendation, you can veto): Black becomes a true-black *dark* theme with soft borders. You named harsh borders as the problem; high contrast makes them harsher. Anyone who needs high contrast loads VS Code's own HC Black theme, which the importer now supports. |
| Classic: `BevelBorder` decorator, one template per primitive, the six Classic copies deleted | Holds. It costs one `Border` subclass and two brush tokens, and it compromises nothing: flat themes set the bevel brushes to null. Not a priority; it lands in R6 only because it deletes 691 duplicated lines. |
| Phase 0 guard tests, phase 1 defect fixes | Hold, as R1 and R2 |
| Metrics dictionary replacing `Defaults` | Holds (R5), plus the corner radius tokens |

## Architecture

### Layers

1. **Theme source.** A VS Code color theme JSON file: `type` (`dark`, `light`, `hc`), `colors`
   (workbench keys) and an optional top-level `darkui` object with DarkUI tokens by name. VS Code
   ignores unknown top-level keys, so the built-in files stay valid VS Code themes and load in VS Code.
2. **Resolver** (`ThemeResolver`, plain C#, no WPF types, unit-testable). It turns a file into a
   complete `ThemeDefinition`, which is every token mapped to a color. For each token, the first of
   these that applies wins:
   1. the token in the file's `darkui` section;
   2. the mapped VS Code key (the old plan's table in section 3.5, extended to the state tokens);
   3. a **derivation rule** from tokens already resolved. For a mapped VS Code key, the rule is
      VS Code's own default expression for that key: its color registry (MIT) defines defaults
      with `transparent()`, `lighten()`, `darken()` and `oneOf()`. A DarkUI-only token gets a rule
      in the same style, for example `Border_Subtle = mix(Surface, Text, 12%)`;
   4. the base built-in theme of the same `type`.

   Step 3 is new. It makes sparse themes (most user themes set 5 to 40 keys) look like themselves
   instead of a patchwork of the base theme. The rules live in one table in code, with tests.
3. **Applier** (`ThemeManager.Apply(ThemeDefinition)`). It writes `Color_*` values into one
   `ResourceDictionary`. `Brushes.xaml` (shared, static, `DynamicResource` colors) does not change
   at runtime, and `Apply(Theme)` stays as an overload.
4. **Templates** read `Brush_*` component tokens only. They never read a VS Code key and never
   compute a color.

### Token levels

- **Semantic tokens** (surfaces, text, borders, accent, selection, status): the old plan's
  section 3.1 table.
- **Component tokens** where a control family needs its own value: `Button_*`, `Input_*`,
  `List_*`, `Tab_*`, `Menu_*`, `ScrollBar_*`, `Toolbar_*`, `Dock_*`. Each defaults to a semantic token
  through a resolver rule. That gives each VS Code component key (`button.background`,
  `list.hoverBackground`) a 1:1 target without templates knowing about VS Code.
- Naming: `Color_<Family>_<Part>[_<State>]`, for example `Color_Button_Background_Hover`.
  The target is about 90 tokens. A test lists them; a new token needs an entry in the resolver
  table, with a rule or a base value.

### State model (transparency, and the hook for animations)

- In the **built-in** themes, rest colors are opaque: surfaces, control backgrounds, borders, text
  and selection. No token without "Overlay" in its name may have alpha below 255 there, and a test
  checks the built-in files.
- **User VS Code themes keep their alpha.** VS Code colors are `#RRGGBBAA`, and its own defaults
  use alpha in places: the scroll bar slider, toolbar hover, widget shadow, find matches, and the
  `transparent()` defaults. The browser composes them over whatever is beneath. WPF composes alpha
  the same way, so the resolver passes alpha through unchanged, and DarkUI stacks its surfaces the
  way VS Code stacks its parts (sidebar over the workbench, widget over the editor). The one
  exception is the root window background: nothing is beneath it, so an alpha value there is
  composed over the base theme's background.
- Interactive states are **state layers**: one `Border` per template, above the background and
  below the content. Its `Background` is an overlay token with the alpha in the color, for example
  `Color_Button_Overlay_Hover = #26FFFFFF` (today's White at 0.15). A trigger switches the layer's
  brush between `Overlay_Hover`, `Overlay_Pressed` and `Overlay_Checked`. The layer is
  `Transparent` at rest.
- Why translucent wins here (your question):
  - One hover token works on every surface. A flat toolbar button over a panel, a header or a popup
    then needs no per-surface opaque token, which the opaque scheme would multiply.
  - VS Code itself uses translucent hovers (`toolbar.hoverBackground`, `list.hoverBackground` in
    several themes). An opaque VS Code value also works: it is an overlay at full alpha.
  - **Animations later:** a transition is a `DoubleAnimation` on the layer's `Opacity` in a
    `VisualStateManager` transition. It never mutates a shared brush. WPF cannot animate the color of
    a shared `DynamicResource` brush in a template, so opaque swaps would need a custom behavior.
  - What was wrong today was the carrying, not the transparency: a color and a separate opacity
    double, where one used alone paints a solid white block (the D1 and D4 defects).
- Disabled stays `Opacity_DisabledContent` on the content presenter.

### Shape tokens (rounded corners later)

- `Metric_CornerRadius_Control`, `_Input`, `_ListItem`, `_Popup`, `_Tab`, `_ScrollThumb` and
  `_Focus`, all `0` today. The established radii keep their values: Slider, ProgressBar, the
  RadioButton circle and the package frames.
- Rule: in a template, the background border, the state layer and the focus visual all read the
  same radius token, and padding is at least the radius, so content never needs clipping. Overlays
  drawn as separate `Rectangle`s with no radius are what would break rounding today; the state layer
  removes them.
- Radii are metrics, not theme values: themes stay color only, as the old plan's rule says.

## R6 template pattern (Button and ListBoxItem; the ControlChrome form after review 2, 2026-12-05)

This is what the remaining templates copy. Reference implementations: `Styles/Button.xaml` (the default `Button` template) and the
`ListBoxItem` template in `Styles/ListBox.xaml`; the element is `CustomControls/ControlChrome.cs`. Tests: `ControlChromeTests`,
`ControlChromeLayerTests`, `ControlChromeTemplateTests`, `ListBoxItemStateTests`, `FocusVisualPixelTests` and the pixel goldens.

**One element draws the chrome.** `ControlChrome` derives from `Border`, so measure, arrange and the default rendering are `Border`'s; the
single child is the content (the `ContentPresenter`), inset by `BorderThickness` and `Padding`. It replaces the background, the bevel, the
state layer, the outline and the padding wrapper of the layered form (the `Grid` of `Border`s of the first R6 cut is gone).

| Layer, bottom to top | How it is drawn | Property |
|---|---|---|
| Background and border | `Border`'s own rendering | `Background`, `BorderBrush`, `BorderThickness`, `CornerRadius` |
| Bevel | two-tone edges inside the border thickness, square corners only; then `BorderBrush` is not used | `BevelStyle` (`None`, `Raised`, `Sunken`), `LightEdgeBrush`, `DarkEdgeBrush` |
| State fill | `OverlayBrush`, clipped to the background's own rounded geometry (inner radius = `r` - t/2) | `OverlayBrush` |
| Content | the child | `Padding` |
| Outline | a zero-size visual child after the content, so it is drawn above it; solid is a ring, dashed and dotted are a dashed line on the middle of the band | `OutlineBrush`, `OutlineThickness`, `OutlineStyle` (`Solid`, `Dashed`, `Dotted`), `OutlineOpacity` |
| Focus visual | the adorner of `FocusVisualStyle` (`ControlFocusVisualStyle` for Button) | the radius token of its own family |

Rules:
- Templates set brushes from triggers (`OverlayBrush`, `OutlineBrush`, `Background`); nothing is animated and no shared brush is mutated. A `null` or fully transparent brush draws nothing, which is the state at rest.
- The outline and the fill are inside the bounds: no layer takes layout space, and an empty unpadded element measures as a plain `Border` (guarded, also with an outline that draws). The outline layer is created only when an outline first draws, so the built-in themes (all outline tokens transparent) add no element.
- The background, the fill, the outline and the focus visual of one family read the same radius token (`Metric_CornerRadius_Control` for Button, `_ListItem` for list items); a scan test fails a `ControlChrome` template that reads two radii, or whose `FocusVisualStyle` is not `<Family>FocusVisualStyle`. Radii are metrics, not theme values.
- With layout rounding every thickness lies on whole device pixels as `Border` draws it (review 2, M1; guarded at 1.25, 1.5 and 1.75).
- The whole area of the chrome is hit testable, as the old state layer made it, whatever the background.
- `BevelStyle` is an attached property with a default of `Raised`, bound with `TemplateBinding controls:ControlChrome.BevelStyle`; a flat style sets `controls:ControlChrome.BevelStyle` to `None` instead of shadowing the edge keys (so a button inside its content keeps its bevel). Input templates will set `Sunken`.
- Templates read `Brush_*` only, never a `Color_*` and never a VS Code key.

```xml
<controls:ControlChrome x:Name="Chrome" Padding="{TemplateBinding Padding}" Background="{TemplateBinding Background}"
    BevelStyle="{TemplateBinding controls:ControlChrome.BevelStyle}" BorderBrush="{TemplateBinding BorderBrush}"
    BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="{StaticResource Metric_CornerRadius_Control}"
    DarkEdgeBrush="{DynamicResource Brush_Edge_Shadow}" LightEdgeBrush="{DynamicResource Brush_Edge_Highlight}"
    OutlineBrush="{DynamicResource Brush_Outline}" OutlineThickness="{StaticResource Metric_OutlineThickness}"
    SnapsToDevicePixels="{TemplateBinding SnapsToDevicePixels}" UseLayoutRounding="{TemplateBinding UseLayoutRounding}">
    <ContentPresenter x:Name="contentPresenter" ... />
</controls:ControlChrome>
```

**Trigger priority.** In a template, a later trigger wins over an earlier one for the same property, and a `Style.Trigger` (a keyed style such as the tool bar button) wins over a template trigger. Order, weakest first:
1. `IsEnabled` false: disabled background, content dimmed, `OutlineOpacity` dimmed.
2. Variants: `IsDefault` (background, text), `Alternation` (list).
3. Selection (list): the active selection brush, the inactive selection brush.
4. Hover: `IsMouseOver` and not `IsPressed` sets `OverlayBrush` to the hover brush (a list item: also not `IsSelected`, review 1 S7), then the default button's hover brush.
5. Press or check: `IsPressed` (or `IsChecked`) sets `OverlayBrush` to the pressed (checked) brush. A pressed state hides the hover state because it comes later.
6. Outline: hovered, then keyboard focused (items without a focus visual only), then selected or active; the strongest wins. The outline hover trigger does not depend on `IsPressed`, so the outline stays while pressed.

**One focus channel per control (review 2, S2 and S5).** A control with a focus visual does not use the outline for focus: Button draws its focus ring with `ControlFocusVisualStyle` (the `Control` radius) and the `IsFocused` border trigger, and has no outline-on-focus trigger. A control without one uses the outline: the list item sets `OutlineBrush` to `Brush_Outline_Focus` (token `Color_Outline_Focus`, VS Code `list.focusOutline`) on keyboard focus, in every theme that defines the token; the built-in themes keep it transparent, as they show no focus ring on a row today. Each family gets its own keyed focus visual style, `<Family>FocusVisualStyle`, reading `Metric_CornerRadius_<Family>` (a test checks the name against the radius).

**Tokens and metrics a new template needs.** A family needs `Color_<Family>_Overlay_Hover` (and `_Pressed` or `_Checked` where it has them), none of which is created in the template. The outline and bevel tokens are shared (`Color_Outline`, `_Hover`, `_Active`, `_Focus`; `Color_Edge_*`). The radius is `Metric_CornerRadius_<Family>`, and `Metric_OutlineThickness` is the one outline thickness.

**State transitions are decided and built, not used.** When `OverlayBrush` changes on a chrome that has been arranged and `TransitionDuration` is not zero, the chrome fades from the previous brush to the new one in its own render (`TransitionProgress` from 0 to 1, driven by a `DispatcherTimer` at render priority). No template sets a duration yet (the default is 0, the switch is immediate). A template that wants one reads the motion preference (later item 11) and gives 0 when animations are off. Tests: zero duration is immediate; a duration starts at 0, renders the half-way mix, and ends at 1. No `VisualStateManager` storyboard is needed for this pattern.

**Measurements** (probe, Release, 5,000 string items, non-virtualized `ListBox`, window shown off-screen, median of 5 runs; visuals per `ListBoxItem` count the item, the template and the content's `TextBlock`):

| Template | Visuals per item | Create and lay out, 5,000 items | Virtualized page scroll, Standard mode |
|---|---|---|---|
| Before R6 (Border, ContentPresenter) | 4 | 505 ms | 4.5 ms/page |
| Layered form (Border, Grid, state layer, outline, padding Border) | 8 | 690 ms (+37%) | 6.0 ms/page |
| `ControlChrome` (current) | 4 | 479 ms | 4.3 ms/page |

The review's own numbers (654, 951 and 674 ms) came from a slower run of the same probe; the ratios agree. The chrome form is at the cost of the old template.

**Known deviations.**
- Classic: `ButtonFlatLargeIconOnly` sets `BevelStyle` to `None`, so that it stays flat as today. `ClassicRoomEdit/Button.xaml` keeps one `Style` (no template), the tool bar button, because the shared style makes a disabled tool bar button transparent and the Classic copy does not. Both are the "intended Classic changes" of the old plan (3a) and wait for the R7 Classic tweak.
- The default Classic button does not invert its bevel when pressed (it fills with `Brush_Button_Overlay_Pressed`, as today). `BevelStyle.Sunken` is there for the sunken controls and for a later pressed look.
- `ControlFocusVisualStyle` draws a `Border` where the global focus visual draws a `Rectangle`; a test shows the same pixels at radius 0. The other templates move to their family style with their family.
- `ButtonFlatIconOnly`, `ButtonFlatIconAndText`, `ButtonOutline` and `ButtonLink` keep their own templates for now (they are not the default template); `ToggleButton` and the other `StateLayer` templates move next, with the three overlay states of ToggleButton as the first test of the pattern.
- The hover tint is also drawn on the keyboard-focused row; VS Code suppresses it there (review 2, low). Decide it with the list focus colors in R7.

## One theme for the chrome and the code editors (added 2026-12-05)

The owner asked whether one theme selection can also color the AvalonEdit editors that CodeKit themes
(ScriptingStudio today, and Tomb Editor later), and whether a `DarkUI.AvalonEdit` package is the right
middle layer.

**Recommendation: one selection, one parse, and no `DarkUI.AvalonEdit`.** The middle layer is a
small host project that owns the selection: `TombLib.Theming.Wpf`. You can veto the name or the split.

What exists today:
- `Nickelony.CodeKit.ColorThemes` (`LS/CodeKit/Themes`) reads VS Code theme files completely: the
  `include` chains, JSON with comments, `tokenColors`, `semanticTokenColors`, and the `colors` mapped
  onto CodeKit's resource keys, with alpha composed where a surface must be opaque.
- `Nickelony.CodeKit.Editor.Wpf` is CodeKit's editor control, built on AvalonEdit, and already themed
  through those keys.
- In the host:
  - `TombLib.Scripting.Wpf/Theming` (`ScriptThemeService`, catalog, loader) owns the bundled and
    user theme folders and watches them;
  - `TombLib.Workbench.Wpf/Theming/NickelonyThemeBridge` maps DarkUI tokens onto CodeKit's keys, so
    editor popups, menus and scroll bars match the chrome.

Design:
1. **The theme file is one VS Code theme for both.** DarkUI's built-in themes (Dark, Light, Black,
   Classic) become full VS Code theme files with `tokenColors`, so the code colors come with the theme.
   The editor needs no separate selection, matching VS Code.

   A separate "code theme" override for ScriptingStudio is possible later, if users ask for one.
2. **CodeKit parses; DarkUI never sees JSON from outside.** DarkUI's `ThemeResolver` takes plain data:
   the kind, the workbench colors as a dictionary, and the DarkUI extension colors. DarkUI reads its
   own embedded built-in files with `System.Text.Json`; those are plain JSON without includes.

   User files go through CodeKit's reader in the host. This needs one upstream addition, already
   listed in the old plan: `ColorTheme.WorkbenchColors`, the raw `colors` after the includes are
   resolved.
3. **DarkUI's own tokens live in a top-level `darkui` object** (checked against VS Code's source,
   2026-12-05).
   - VS Code loads both forms and ignores the extra entries at runtime.
   - A `darkui.*` key inside `colors` gets a "Property is not allowed" warning when the theme file is
     edited in VS Code, because the theme schema sets `colors` to `additionalProperties: false`.
   - A top-level object gets no warning; the loader reads only `include`, `settings`, `colors`,
     `tokenColors` and `semanticTokenColors`.

   DarkUI reads the `darkui` object itself, with `System.Text.Json`: comments skipped, trailing
   commas allowed. CodeKit then still needs only `WorkbenchColors` and knows nothing of DarkUI.

   Limit: a `darkui` object in an included file is not merged. The built-in files keep it in the
   top file.
4. **`TombLib.Theming.Wpf`**, a new project, references DarkUI.WPF, `Nickelony.CodeKit.ColorThemes` and
   `Nickelony.Toolkit.Theming.Wpf`.
   - It holds an `AppThemeService`: the theme catalog (bundled, user folder, file watching),
     the current selection and its persistence, and one `Apply`.
   - `Apply` reads the file once through CodeKit, gives the workbench colors to DarkUI's resolver,
     writes CodeKit's editor keys, then runs the bridge for the editor chrome keys the theme leaves out.
   - `ScriptThemeService`, its catalog and loader, and `NickelonyThemeBridge` move into it. They are
     not script-specific: a theme is a theme. TombIDE, Tomb Editor and WadTool reference it.
5. **Why not `DarkUI.AvalonEdit`:**
   - DarkUI.WPF must stay free of AvalonEdit and CodeKit, because WadTool, SoundTool and the WinForms
     tools load it without an editor.
   - CodeKit must stay free of DarkUI: it is a public package with its own theming.
   - CodeKit's editor already wraps AvalonEdit with theming, and the glue between the two is
     theme-level, not control-level.
   - Tomb Editor should host CodeKit's editor control rather than raw AvalonEdit; then it gets
     themes, folding and the rest for free.

Effect on the phases:
- R4 uses this split. The resolver takes dictionaries, and the built-in files gain `tokenColors`:
  Dark from the current bundled dark script theme, Light from Light Modern.
- R9 becomes "create `TombLib.Theming.Wpf`, move the catalog and the bridge, one picker in every app".
- The upstream `WorkbenchColors` addition joins R8 (upstream package fixes), before R4 needs it for
  user files. The built-in files do not need it.

## Review 1 decisions (2026-12-05)

An Opus review (`DARKUI-WPF-REWORK-REVIEW-1.md`) said "go with changes". Opus
(the planning session) accepted every finding. These decisions override the sections above where the two
differ:

- **B1. No shared `Brushes.xaml` or `Compat.xaml` at runtime.** A brush whose color is a
  `DynamicResource` does not follow a theme switch; the reviewer checked this with a probe, and the
  bridges already re-merge for this reason. The applier builds one detached `ResourceDictionary` per
  theme in code:
  - every `Color_*`;
  - a frozen `SolidColorBrush` per `Brush_*`;
  - each old (Compat) key as a second key on the same brush instance.

  It swaps that dictionary in with one `MergedDictionaries` replace, and never writes keys one at a time.
  `DesignTime.xaml` is generated by the same code. R1 gains a runtime-switch test: Dark, then Light,
  then Dark on a live window, checking a primitive, an old key, a bridge key and an ElementHost root.
- **S1.** The state layer keeps its overlay brush and sits at `Opacity` 0 at rest. A trigger (later a
  `VisualStateManager` transition) sets the opacity to 1 and changes the brush between states.
- **S2. User alpha is composed for surfaces.** Each surface token declares a parent token; a
  translucent surface is composed over its resolved parent. The root surfaces (window, popup, tool tip,
  floating dock window) are composed over the base kind's root. Alpha passes through only for overlay,
  border, shadow and text tokens. The "no alpha without Overlay in the name" test applies to resolved
  user themes too, with an allow-list for borders, text and shadow.
- **S3. The resolver works in VS Code key space first.**
  1. Input: the theme's `colors`, plus the `darkui` overrides of mapped tokens written back as their
     primary VS Code key.
  2. Run `VsCodeColorResolver`.
  3. Map keys to tokens. In a chain, the first key the *theme defines* wins; otherwise the primary key's
     resolved default is used.
  4. Evaluate the rules for the DarkUI-only tokens, then apply the remaining `darkui` overrides.

  The claim becomes "a sparse theme looks as it does in VS Code". The base for `hc` and `hcLight` is
  VS Code's own HC defaults, resolved by the same code. A test checks that an empty `dark` or `light`
  theme resolves every token without the base-theme step.
- **S4. R3 starts with the full token table.**
  - Each row: the token; its kind (surface, overlay, border, text or outline); its parent; the VS Code
    key chain; its rule; the four built-in values; its consumers.
  - The table is reviewed before any migration.
  - States exist only as `_Overlay_<State>` tokens, plus `_Overlay_CheckedHover`.
  - Buttons have primary (`Default`) and secondary variants.
  - 3 or 4 outline tokens exist for high-contrast themes, with a template slot reserved in R6.
  - A component token exists only when a VS Code key targets it or a built-in theme needs a value that
    differs from its semantic default.
- **S5.** The pixel harness pumps the dispatcher (`ApplicationIdle`) after layout and after forcing a
  state. The goldens are re-recorded once, with the changed cells listed. The disabled TabControl
  headers are then dimmed, as in the real app. After that, `TabControl.xaml` uses the whole-Thickness
  metric.
- **S6.** Tolerance 1 is allowed only for the R3 overlay commit. The Dark goldens are then re-baselined,
  and the tolerance goes back to 0. The palette snapshot stays exact.
- **S7.** Following VS Code, there is no hover tint on selected list rows: the state layer is
  suppressed while `IsSelected`.
- The +5.3 ms of the per-file `Metrics.xaml` merges is accepted.
- The later items in the review file are carried forward with the phases they must precede. Read them
  before R4, R6 and R9.

New R3 order:
1. R3a: the harness pump, the re-recorded goldens, TabControl, and the runtime-switch test.
2. R3b: the token table (Opus), then its review.
3. R3c: the code-built theme dictionary with today's palette values and the aliases, with no visual
   change.
4. R3d: the templates move from the overlay `Rectangle`s to overlay tokens (tolerance 1, once).

## Review 2 decisions (2026-12-05, the R6 template pattern)

`DARKUI-WPF-REWORK-REVIEW-2.md` said "copy with changes". The planning session (Opus) accepted every
finding. These decisions override "R6 template pattern" where the two differ:

- **M1.** `BevelBorder` (and its successor) snaps its edge thicknesses to device pixels as `Border` does.
  A pixel test at 1.5 scale guards this; the goldens are all rendered at 96 DPI and missed it.
- **M2. One element instead of layers.** `ControlChrome`, a DarkUI.WPF control derived from (or
  replacing) `BevelBorder`, draws in one `OnRender`:
  - the background and the bevel (`BevelStyle`: None, Raised or Sunken, which replaces `IsInverted`
    and the per-style edge-key overrides, review 2 S1);
  - the state fill (`OverlayBrush`) clipped to the same rounded geometry as the background;
  - the outline (`OutlineBrush`, `OutlineThickness`, `OutlineStyle` Solid, Dashed or Dotted, so high
    contrast can tell hover, focus and selection apart as VS Code does), drawn above the content (S4)
    and inside the bounds, so the outline never takes layout space.

  A ListBoxItem goes back to about its old element count. An empty, unpadded element keeps its old
  size.
- **S3. The transition form is decided now.** `ControlChrome` owns any future state transition: when
  `OverlayBrush` changes, it may cross-fade from the previous brush to the new one in its own render,
  with a `TransitionDuration` of 0 today. Templates only set brushes from triggers; no
  `VisualStateManager` storyboards are needed, and no shared brush is ever mutated.
- **S2.** List item keyboard focus uses `list.focusOutline` (a token that maps to it) in every theme,
  not only high contrast. Button drops its outline-on-focus trigger, because the focus visual already
  draws that ring.
- **S5.** Each focus visual style reads the radius token of its own family.
- **S6.** New guard tests:
  - one radius per template;
  - an empty element's size is unchanged;
  - the 1.5-scale DPI test;
  - Button states;
  - a theme switch while an element is hovered.
- Classic: both deviations stay. `FlatLargeIconOnly` moves to `BevelStyle=None`. The leftover Classic
  toolbar-button style waits for the R7 Classic pass.
- Review 1 "Later" items 3 (one radius rule) and 4 (element cost) are met by `ControlChrome`.
- **Done (2026-12-05, Sonnet):** M1 in `50e014155`; M2, S1, S3 and S4 in `aa1ac94ec` (`BevelBorder` retired); the two templates, S2 and S5 in `0eaa1e2ff`, with `Color_Outline_Focus` (transparent on the built-in themes, so no golden cell changed and none was re-recorded); S6 in the guard tests after it. The S3 transition is built into the chrome (default 0, no template uses it yet).

## Classic remainders: decision (2026-12-05)

The R6 batch left Classic template copies for TextBox, ColorPickerButton, ComboBox and CheckBox, and
setters-only styles for the toolbar Button and ToggleButton. Reproducing them in the shared templates
would need Classic-only additions to `ControlChrome`:
- a bevel whose hover recolors only the dark edges;
- fixed 1 px edges inside a zero `BorderThickness`;
- box-background and combo-face tokens.

**Decision (Opus; the owner can veto):** do not add those. The owner ranked the retro bevel below a
clean design.
- In R6, the flat templates migrate fully, and the Classic copies stay as they are.
- In R7 (the Classic pass), Classic moves onto the shared templates with Classic colors and the plain
  `BevelStyle` Raised or Sunken. Its goldens are then re-recorded on purpose, with the changed cells
  listed.
- Only a Classic difference the owner asks to keep gets a token, and only when it fits the token rules.

## Classic pass and CheckBox/RadioButton (2026-12-06, before R8 items 4 and 5)

Item 4 (`10d59ffac`): the flat `CheckBox` and `RadioButton` boxes are one `ControlChrome` each. `ControlChrome` gained three options, all
default to the old behavior: `Shape` (`ChromeShape.Rectangle` or `Ellipse`; an ellipse ignores `CornerRadius`, and the overlay and the outline
follow it), `BackgroundUnderBorder` (the background also fills under the border, as a CSS background does) and `BorderOpacity` (dims the
border or the bevel edges only). The disabled and pressed box that dims its frame over an undimmed fill is `BackgroundUnderBorder` plus
`BorderOpacity`, with no second element; the old marks were dimmed twice (their own opacity inside the box group), so the marks keep a
`boxMarks` group that carries the same second opacity. The box fill is the new token `Color_CheckBox_Background` (DarkUI-only, overlay kind,
rule `ifDefinedThenElse(@checkbox.background, @checkbox.background, #00000000)`: transparent unless the theme defines `checkbox.background`;
Light Modern's own #F8F8F8 is kept from filling the box by an explicit override in the Light file). `ThemeResolver` now evaluates a token rule
over the keys the theme defines (not over the resolved defaults), which is what makes `ifDefinedThenElse` work in a rule; every other rule
resolves as before. Every Dark, Light, Black and Classic cell was byte-identical after item 4 and nothing was re-recorded.

Item 5: the Classic copies of CheckBox, TextBox, ColorPickerButton and ComboBox are deleted, and with them the Classic toolbar `Button` and
`ToggleButton` setter styles and the `ClassicRoomEdit.xaml` template merge (`ThemeManager` merges only the built palette now). `ClassicRoomEdit`
holds only `ClassicColors.xaml`, the parity reference of the Classic palette. Nothing Classic-specific is left in any template. What carries the
Classic look is data:
- `Color_CheckBox_Border` and `Color_CheckBox_Foreground` are read by the check box and radio templates (Classic Black; the Light and Black
  files override `checkbox.border` and `checkbox.foreground` with `Color_Border_Strong`, the color the box always had there, so no flat pixel
  moved); `Color_CheckBox_Background` is White on Classic; the check box box is `BevelStyle.Sunken` on the edge tokens.
- `Color_ComboBox_Background` (new, `dropdown.background`, same color as `Color_Control_Background` on the flat themes, White on Classic) is the
  combo face; the arrow box keeps the clickable face.
- `Color_Button_Overlay_Hover` and `Color_Button_Default_Overlay_Hover` are #4DFFFFFF on Classic (the value of their rule) instead of
  transparent: every Classic button, toggle and drop-down button has a hover, including the flat icon-only ones (the R3d owner item).
  Recommendation for the owner: if a hover on the raised default buttons of Classic is not wanted, give the flat styles their own hover
  token; it is one token and one template trigger.
- The accepted Classic quirks: the radio ring and mark are Black; a disabled tool bar button is transparent as everywhere else.

Sizes: themes are colors only, so every cell of the size allow-list (24 cells: the Classic TextBox, AutoCompleteBox, NumericUpDown, ComboBox
arrow and popup and ColorPickerButton differences) now equals the Dark value; `AllowedThemeDifferences` is empty and `primitive-sizes.json`
moved those 24 cells from `themeSpecific` to the shared section with their Dark values. No Dark, Light or Black size changed, and no Classic
size outside that list changed.

Classic pixel cells re-recorded on purpose (`WinRoomEdit.png`; Dark, Light and Black pixels are byte-identical, max difference is per channel
including alpha):

| Cell | Max per-channel difference | Pixels | Reason |
|---|---|---|---|
| `Button.FlatLargeIconOnly/Hover` | 31 | 1888 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `Button.ToolBar/Disabled` | 16 | 1892 | a disabled tool bar button is transparent, as on the other themes, instead of keeping the disabled face |
| `Button.ToolBar/Hover` | 31 | 1792 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `Button.WithIconAndText/Hover` | 31 | 1792 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `Button.WithIconOnly/Hover` | 31 | 1792 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `Button/Hover` | 31 | 1792 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `CheckBox.DataGrid/Checked` | 255 | 144 | check box on the shared template: sunken bevel (black top-left, white bottom-right), White box fill, black marks; a disabled box dims its frame over the disabled fill |
| `CheckBox.DataGrid/Disabled` | 128 | 23 | check box on the shared template: sunken bevel (black top-left, white bottom-right), White box fill, black marks; a disabled box dims its frame over the disabled fill |
| `CheckBox.DataGrid/Hover` | 204 | 169 | check box on the shared template: sunken bevel (black top-left, white bottom-right), White box fill, black marks; a disabled box dims its frame over the disabled fill |
| `CheckBox.DataGrid/Normal` | 255 | 144 | check box on the shared template: sunken bevel (black top-left, white bottom-right), White box fill, black marks; a disabled box dims its frame over the disabled fill |
| `CheckBox/Checked` | 215 | 53 | check box on the shared template: sunken bevel (black top-left, white bottom-right), White box fill, black marks; a disabled box dims its frame over the disabled fill |
| `CheckBox/Disabled` | 60 | 146 | check box on the shared template: sunken bevel (black top-left, white bottom-right), White box fill, black marks; a disabled box dims its frame over the disabled fill |
| `CheckBox/Focused` | 51 | 23 | check box on the shared template: sunken bevel (black top-left, white bottom-right), White box fill, black marks; a disabled box dims its frame over the disabled fill |
| `CheckBox/Hover` | 51 | 23 | check box on the shared template: sunken bevel (black top-left, white bottom-right), White box fill, black marks; a disabled box dims its frame over the disabled fill |
| `CheckBox/Pressed` | 51 | 144 | check box on the shared template: sunken bevel (black top-left, white bottom-right), White box fill, black marks; a disabled box dims its frame over the disabled fill |
| `ColorPickerButton/Disabled` | 204 | 111 | shared template: 1 px frame and swatch inset 1 (was 3), no dark-edge-only hover and focus recolor |
| `ColorPickerButton/Focused` | 255 | 111 | shared template: 1 px frame and swatch inset 1 (was 3), no dark-edge-only hover and focus recolor |
| `ColorPickerButton/Hover` | 255 | 111 | shared template: 1 px frame and swatch inset 1 (was 3), no dark-edge-only hover and focus recolor |
| `ColorPickerButton/Normal` | 255 | 2 | shared template: 1 px frame and swatch inset 1 (was 3), no dark-edge-only hover and focus recolor |
| `ComboBox/Disabled` | 136 | 374 | shared combo box: 1 px sunken frame inside the border, White text face beside the gray arrow box, disabled face |
| `ComboBox/Normal` | 255 | 72 | shared combo box: 1 px sunken frame inside the border, White text face beside the gray arrow box, disabled face |
| `DropDownButton/Disabled` | 16 | 1892 | a disabled tool bar button is transparent, as on the other themes, instead of keeping the disabled face |
| `DropDownButton/Hover` | 31 | 1786 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `NumericUpDown/Disabled` | 136 | 178 | shared text box: one 1 px sunken bevel inside the border (the copy drew a doubled top and left edge) |
| `NumericUpDown/Hover` | 255 | 88 | shared text box: one 1 px sunken bevel inside the border (the copy drew a doubled top and left edge) |
| `NumericUpDown/Normal` | 255 | 88 | shared text box: one 1 px sunken bevel inside the border (the copy drew a doubled top and left edge) |
| `NumericUpDown/Pressed` | 255 | 88 | shared text box: one 1 px sunken bevel inside the border (the copy drew a doubled top and left edge) |
| `RadioButton/Checked` | 255 | 146 | radio button: ring and mark go Black (accepted Classic quirk), box fill White, disabled dims the ring over the disabled fill |
| `RadioButton/Disabled` | 128 | 75 | radio button: ring and mark go Black (accepted Classic quirk), box fill White, disabled dims the ring over the disabled fill |
| `RadioButton/Focused` | 103 | 144 | radio button: ring and mark go Black (accepted Classic quirk), box fill White, disabled dims the ring over the disabled fill |
| `RadioButton/Hover` | 103 | 144 | radio button: ring and mark go Black (accepted Classic quirk), box fill White, disabled dims the ring over the disabled fill |
| `RadioButton/Normal` | 255 | 146 | radio button: ring and mark go Black (accepted Classic quirk), box fill White, disabled dims the ring over the disabled fill |
| `RadioButton/Pressed` | 103 | 145 | radio button: ring and mark go Black (accepted Classic quirk), box fill White, disabled dims the ring over the disabled fill |
| `SearchableComboBox/Disabled` | 136 | 374 | shared combo box: 1 px sunken frame inside the border, White text face beside the gray arrow box, disabled face |
| `SearchableComboBox/Normal` | 255 | 72 | shared combo box: 1 px sunken frame inside the border, White text face beside the gray arrow box, disabled face |
| `ToggleButton.ToolBar/Disabled` | 16 | 1892 | a disabled tool bar button is transparent, as on the other themes, instead of keeping the disabled face |
| `ToggleButton.ToolBar/Hover` | 31 | 1792 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `ToggleButton.WithIconAndText/Hover` | 31 | 1792 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `ToggleButton.WithIconOnly/Hover` | 31 | 1792 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `ToggleButton/Hover` | 31 | 1792 | Classic buttons gain a hover (white at 30 percent), including the flat icon-only ones (owner item of R3d) |
| `ToolBar/Disabled` | 8 | 1452 | a disabled tool bar button is transparent, as on the other themes, instead of keeping the disabled face |

## Review 3 decisions (2026-12-06, the whole of day 1)

`DARKUI-WPF-REWORK-REVIEW-3.md` said "ready for R8 with fixes". The planning session (Opus) accepted
every finding. R8 starts only after these batches:

- **Batch 1:** M1, the DataGrid storyboard brushes go stale on a theme switch, so DataGrid moves to
  template triggers; `RuntimeThemeSwitchTests` also covers a DataGrid, the dock and
  `Apply(ThemeDefinition)`. Plus the small should-fixes:
  - the `dropdown.background` primary-key collision;
  - the exporter writes only DarkUI-only tokens into `darkui`;
  - the Light submenu hover contrast;
  - a user theme reported under its own name;
  - the AvalonDock local brushes over the palette's dock keys;
  - `Color_Shadow` gets a consumer or goes.

  **Batch 1 done 2026-12-06 (Sonnet), one commit per item, no pixel golden changed on any theme, DarkUI.WPF.Tests 204 of 204, Workbench 269 (1 skipped), TombIDE.Wpf 190, the solution builds:**
  - M1, `2f600cd81`: the DataGrid disabled fill and the row fills (alternating, selected active and inactive, editing) are template triggers, the `DataGrid.xaml` storyboards and its `AnimationScanTests` entry are gone. The current cell state is removed, not moved: its `BorderBrush` never drew, because the cell template has no border thickness (nothing changes). `RuntimeThemeSwitchTests` now cover a DataGrid (alternating and selected row, disabled grid), an AvalonDock `DockingManager` with `DarkUIDockTheme` and a switch through `Apply(ThemeDefinition)` (Dark, a user theme, Dark, then Light and Dark definitions); the DataGrid part fails on the old XAML.
  - S1, `806c6d9ed`: `Color_ComboBox_Background` has no VS Code key now (its rule is `@Color_Control_Background`, and a theme's `dropdown.background` still reaches it through that token), so every token has one primary key; tests: no two tokens share a primary key, and overrides of the two tokens stay separate.
  - S2, `40ee46d67`: the exporter resolves its own output and writes into `darkui` only the tokens that the keys do not give back (8 of 88 for Dark), dropping any that a later one makes redundant. The committed Dark file and the original Dark file are regenerated (same resolved values; the `colors` did not change). Round trip tests: Dark, Light, Black and Classic, with and without code colors; every listed token is needed; an edit of `sideBar.background` reaches `Color_Surface`. Light and Black files are untouched.
  - S3, `e40f80a5e`: the submenu item and submenu header templates make their text follow the row and set the highlighted foreground to `Brush_Menu_Text_Highlight` (menu selection foreground). Light hover text goes from 1.8:1 to white on `#005FB8`; no Light cell changed, because the goldens never open a submenu. Look change on Dark and Black: the text of a hovered open-submenu row is `#FFFFFF`, not the default text color. Classic's `Color_Menu_Text_Highlight` is now `#000000` (its hover is a light veil), so Classic keeps black text. Test: text color and 4.5:1 on all four themes. The top-level header still uses `Brush_Text_OnHighlight`.
  - S4, `f77600b16`: `ThemeManager.Current` and `ThemeDefinitionChanged` carry the applied definition with its own name; `ThemeChanged` and `Defaults.CurrentTheme` still report the base theme for the existing consumers, which move in R8.
  - S7, `ab8208fee`: the popup shadows (context menu, menus, tool bar, tool tip) read the color of `Color_Shadow`. A probe showed that `DropShadowEffect` ignores the alpha of its `Color` (the review's "Opacity 1" would draw a full-strength shadow), so the strength stays `Metric_DropShadow_Opacity` 0.3 on every theme: reading the token's alpha (Light 0.16, Black 0.36, Dark and Classic 0.302) changes every ContextMenu and ToolTip cell, including Dark, Black and Classic. **Owner decision:** read the alpha as the effect opacity, with a re-record of those cells (recommendation: yes for Light and Black, which were designed with it; Dark and Classic move by one level).
  - S6, `ca71d14f7`: the 64 local `ResourceKeys` brushes of the dock `Theme.xaml` are deleted and the dock reads the palette's keys; the colors are identical on all four themes (checked for each key). The palette aliases of the navigator and the tool window tabs point at the tokens that give the old colors (`Color_Surface`, `Color_Text`, `Color_Surface_Sunken`), so the tab tokens reach the dock tabs in batch 2 with its Light and Black re-record. The 90 Classic-only compat entries for these keys are deleted, the `SystemColors` reads are `Brush_Text_Muted` and `Brush_Background`. The two caption grips and the auto-hide tab brushes stay local (no token). Guards: the dock dictionary shadows no palette key; every palette dock key has a reader.
- **Batch 2:** M2, every control family reads its own component tokens, and two tests guard it: every
  VS Code-mapped token has a reader, and a cap on old-alias reads inside DarkUI.WPF that can only go
  down.

  **Batch 2 done 2026-12-06 (Sonnet), one commit per control family, Dark and Classic pixel goldens byte-identical, DarkUI.WPF.Tests 212 of 212 (was 204), Workbench 269 (1 skipped), TombIDE.Wpf 190, the solution builds:**
  - Commits: Button `28cc462dc`, inputs `e81577687`, combo boxes `4536b8c1d`, toggles and check boxes `343f54081`, tabs `0bd36af5e`, status bar `9e8b3b6c6`, menus `b7d2bb6de`, list box, tree view and DataGrid `ed4604cb5`, scroll bars `6908b3323`, tool bar `0d7a119e2`, tool tip `063cce992`, group box `40601ca1c`, small controls (slider, progress bar, splitter, info bar, color picker, focus visuals) `f79bfaacc`, window chrome `d70014385`, dock `1ea3fe6f1`, popup shadow strength `f464ba29c`, the guards `101d3c5c4`, the two TombIDE.Wpf button tests that compared brush instances `6a1fbd0cf`.
  - Alias reads inside DarkUI.WPF (the XAML resource references and the C# key literals of the alias list, the palette files and the theming code excluded): **151 before, 0 after**; the review's 172 counted every mention, the guard counts reads only. `TokenReaderTests` holds the ceiling constant (0) and fails with the file and key of a new read. Where a family has no token of its own, the template reads the semantic token by its own name (`Brush_Surface`, `Brush_Surface_Sunken`, `Brush_Border_Subtle`, `Brush_Focus`, `Brush_Selection_Inactive`, `Brush_Control_Background_Disabled`), not the alias. The old aliases stay in the palette for the hosts until R10.
  - Reader guard, 6 exemptions with a cause (`TokenReaderTests.s_unread`): `Color_Accent` (no template draws an accent stroke), `Color_Text_Error`, `_Warning`, `_Info` and `Color_Text_Highlight` (read by the hosts and the bridge only), `Color_ProgressBar_Fill` (blue on Light and Black, while the bar draws its percent text in `Color_Text` over the fill: 3B3B3B on 005FB8 on Light; waits for a text on fill token in R7). `Color_Overlay_Drop` counts as read: the dock reads its `PreviewBoxBackgroundBrushKey`, an alias of it.
  - **Deviation from "Black stays identical", owner veto please:** the Black tokens were authored with their own values (`darkui-black-color-theme.json`: popup and tool tip #141414, status bar and inactive tab #080808, input and drop-down border #333333, button face #1F1F1F, alternate row #151515, translucent separators and grid lines), so a template that reads its own token paints them. The review lists "Black popups" among the cells that change on purpose; I treated every Black cell where the token differs the same way and re-recorded it, listing each cell in the commit body. The alternative is to set those Black token values to today's pixels (about a dozen values in `darkui-tokens.json` and `darkui-black-color-theme.json`) and re-record nothing on Black; R7 redesigns Black either way.
  - Light cells re-recorded (all because the family token deliberately differs from the old shared key): Button 12 (face #FFFFFF to #E5E5E5, default border, flat layers), inputs 12 and combo boxes 4 (border #E5E5E5 to #CECECE), toggles 11 (the button tokens), tabs 2 (page and selected tab #FFFFFF), menus 3 (translucent separator), lists 7 (alternate row #F1F1F1, grid lines), scroll bars 11 (thumb #E5E5E5 to #BDBDBD), tool bar 2 (gripper), popup shadow 4 (ContextMenu and ToolTip, 0.3 to 0.16). Black cells re-recorded: Button 14, inputs 12, combo boxes 4, toggles 10, tabs 2, status bar 1, menus 3, lists 8, tool bar 2, tool tip 1, popup shadow 3 (ContextMenu, 0.3 to 0.36).
  - One data fix on Dark: `Color_ScrollBar_Thumb` was #5C5C5C, the pre-refinement `Color_Border`, while the thumb draws `Color_Border` (#4F5355). The token, `darkui-dark-color-theme.json`, `DesignTime.xaml`, the token table and the refined-token list of `DarkOriginalThemeFileTests` say #4F5355, so Dark stays identical.
  - Popup shadow (the owner item of batch 1, recommendation applied): `ThemeDictionaryBuilder` defines `Opacity_Shadow` as the alpha of `Color_Shadow` over 255, rounded to two decimals (Dark and Classic #4D000000 give 0.3, Light 0.16, Black 0.36); the context menu, the menus, the tool bar overflow popups and the tool tip read it instead of `Metric_DropShadow_Opacity` (now unread). Only the Light and Black ContextMenu and ToolTip cells moved.
  - Judgment calls: Button, toggle and outline button faces read `Brush_Button_Background`; `NumericUpDown` and the combo toggle keep `Brush_Control_Background` because Classic draws them gray while its text box is white; the hovered and pressed scroll bar arrows keep `Brush_Border_Strong` because the translucent thumb layers would leave them nearly invisible on Black; the top-level menu headers keep `Color_Surface` and only the popups and the submenu rows read `Color_Popup_Background`; the embedded tabs read `Color_Tab_Text_Active` only, because the inactive tab text token would move Dark. The dock aliases of the selected tool window tabs, the hovered unselected tab and the navigator window now point at `Color_Tab_Background_Active`, `Color_Tab_Text_Active`, `Color_Tab_Background_Inactive` and `Color_Popup_Background` (Dark and Classic unchanged; no golden draws the dock). The nine local auto-hide tab brushes and the four `Dock_*` brushes are deleted; the template reads the token brushes. The `consumers` column of `darkui-tokens.json` still listed the old readers then; batch 3 regenerated it.
- **Batch 3:** M3. The R6 leftovers (ButtonOutline, ButtonLink, GroupBox state layers; SearchableComboBox,
  AutoCompleteBox). R4: `tokenColors` for the Light and Black files, a Classic theme file, and the stale "Left" list.
  Review 1 later items 2, 5 and 8 done, and item 7 decided. The status table is corrected to match the code.

  **Batch 3 done 2026-12-06 (Sonnet), one commit per item. DarkUI.WPF.Tests 227 of 227 (was 212), Workbench 269 (1 skipped),
  TombIDE.Wpf 190, TombLib.Scripting.Wpf 405 (2 skipped), TombIDE.ScriptingStudio 996 (2 skipped), the solution builds. No pixel golden of
  any theme changed.**
  - R6 leftovers, `241f35c75` (and `5ccbafd52` for the two TombIDE.Wpf tests that read the old template parts): ButtonOutline,
    ButtonLink and the two flat icon buttons (`ButtonFlatIconOnly`, `ButtonFlatIconAndText`, which review 3 listed too) are built on
    `ControlChrome`, the focus highlight of the section group box is a `ControlChrome` overlay, and the popup frames of
    SearchableComboBox and AutoCompleteBox are `ControlChrome` with the Popup radius, `BevelStyle` None (its toggle, search button and
    text box were on it already). Verified by rendering the old and the new templates in every state (rest, hover, pressed, focused,
    disabled; text, icon and rectangle content; the popup frames) on all four themes: every image is byte-identical. ButtonLink keeps its
    `Grid` with a separate underline and a padded content `Border`, because one `ControlChrome` around the content moved the text by 1 px
    (two roundings of the centered content). The outer popup frame of SearchableComboBox keeps `Brush_Surface_Sunken`, because no popup
    token has that value on Dark. Guards: the scan floor is 33 templates, and `ButtonVariantStateTests` pins the overlay tokens.
  - R4, `2743c12c5`: the Light and Black theme files carry `tokenColors`, `semanticTokenColors`, `semanticHighlighting` and the editor
    keys of the script theme that pairs with them (Light Modern for Light, VS15 for Black, the dark script theme that Dark uses); Classic
    has a theme file, `darkui-classic-color-theme.json` ("DarkUI Classic", type `light`, an export of the token table with the code colors
    of the default light script theme, with a sync test and a round trip). Black keeps its own `editor.background` #000000, because the
    VS15 value #202020 would make the Black editor not black; the editor keys that VS15 has and Black does not set (`editor.foreground`,
    `editorHoverWidget.*`) are added. A light theme gets the current line the way Dark does, a faint veil (black at 4 percent) and no border.
    The built-in definition of Classic is now named "Classic" (it was "WinRoomEdit"). No token value of any theme changed. The VS Code
    package 0.0.4 holds the five themes; it is built in the session scratchpad and not installed.
  - Review 1 later items: item 2 is done in batch 1 (S4: `ThemeDefinition` carries a name and a kind, `ThemeDefinitionChanged` and
    `ThemeManager.Current` report the applied definition); migrating the consumers to the kind is the first step of R8 and persisting a
    theme id string is R9. Item 5 is done (batch 1, M1). Item 8 is done, `2819d066b`: `VsCodeColorDefaults.AccessCount` counts reads of
    `Instance`, and `BuiltInThemeStartupTests` shows that `Apply(Theme)` leaves it alone, with a control that resolving a user theme
    moves it (a load context probe broke the resource lookup of the other tests, and "is it loaded" depends on test order). Item 10 is
    covered: the `aliases` of `darkui-tokens.json` are the machine-readable old-to-new key map, and `KeyExistenceTests` scans the whole
    repository. Item 6 is covered: Dark and Classic are exports with a sync test, Light and Black are sources with `colors`.
  - The `consumers` column and the tables, `959a2599c`: `TokenConsumers` scans the sources of the product for the files that read each
    token (its color or brush key, or an old alias key that points to it) and rewrites the `consumers` arrays of
    `darkui-tokens.json`; `TokenTableDocument` writes the summary, the token tables, the alias tables and the legacy table of
    `DARKUI-WPF-TOKEN-TABLE.md` between `<!-- generated:name -->` markers; `TokenConsumersTests` fails when either file drifts and
    rewrites them with `DARKUI_REGENERATE=1`. The "Uses" column is now "Reader files", the number of files. 34 of the 88 lists changed
    (the DarkUI templates read the tokens by their own names since batch 2).
  - The status table was rewritten from the code: R1, R3 (two stale sentences), R4, R5, R6, R7 (with the follow-up row), "Before R8".
    Every open item is in "Open items by phase".
- **Decision, review 1 later item 7 (one HC kind rule; the owner vetoes, not answers).** Recommendation: DarkUI's rule is the one rule.
  An `hcDark` or `hcLight` theme is resolved with VS Code's own HC defaults, as `ThemeResolver` does today. CodeKit keeps filling a missing
  key of an `hc` file from its dark or light kind, but for the code colors only; the host reads the kind once (CodeKit's
  `ColorTheme.Kind`, which also knows the VS Code light themes that have no `type`) and passes it to DarkUI, and the bridge writes the
  resolved DarkUI colors into the editor chrome keys that the file leaves out, so that the editor and the chrome cannot disagree.
  Reason: VS Code itself resolves an HC theme against its HC defaults, so a theme looks as it does there, and CodeKit stays free of
  DarkUI. Nothing is built for it before R9, because no app loads a user theme before then; it needs no upstream change beyond
  `ColorTheme.WorkbenchColors` (I554).
- **Decision, review 3 S5 (one source of truth per built-in theme).** Light and Black are sources (their files); Dark and Classic are
  exports of the token table (`VsCodeThemeWriter`, with sync tests), and Dark (Original) is a frozen file. All five exist as theme files
  with code colors, so the R9 catalog can list the built-in themes as files.
- **Text rendering decision (2026-12-06, owner approved).** A theme sets how its text is rendered. The top-level `darkui` object of a theme file takes
  `"textRendering"`: `"auto"` (the default when absent, today's behavior), `"grayscale"`, `"cleartype"` or `"aliased"`; it is not a token and VS Code ignores it.
  `DarkUiSectionReader` reads it (an invalid value is a `ThemeIssue` of kind `InvalidTextRendering` and renders as `auto`, DarkUI.WPF has no logging
  dependency, so the host logs the issue), `ThemeDefinition.TextRendering` carries it, `ThemeResolver` passes it through, `VsCodeThemeWriter` writes it into
  `darkui` when it is not `auto`, and `ThemeDictionaryBuilder` emits `Text_RenderingMode` (the WPF `TextRenderingMode`), `Text_FormattingMode` (`Display` for
  aliased, `Ideal` otherwise) and `Text_FontFamily`. Classic is `aliased`; the Classic font is Tahoma through `Text_FontFamily` (no theme-level font family existed;
  the size stays `Metric_DefaultFontSize` 11 DIP, about the 8 pt of Windows XP).
  *Where the setters go (measured, not assumed):* WPF applies the mode that is set on a root to what is drawn from that root, and an element that only inherits
  the value is drawn with the default when it is drawn alone (`RenderTargetBitmap.Render` of a child, a popup window of its own). So the setters are on the
  style or template of every root, not on an ancestor: `CustomWindowStyle`, the `ContextMenu` and `ToolTip` styles, the AvalonDock floating window styles, the
  pane style of the auto-hide window (`AnchorableStyle`; the pane is the root of its window, the auto-hide control is not), the child of every popup in a template
  (the ComboBox, SearchableComboBox, AutoCompleteBox, menu and submenu, tool bar overflow popups) and the border of `FloatingToolbox`. Setting them on the
  `Popup` element does nothing for its content. `TextRenderingTests` asserts that the value of each root comes from its style or template, not by inheritance.
  *Editors:* AvalonEdit (6.3) reads the inherited `TextFormattingMode` for its formatter and CodeKit's `ActiveLineNumberMargin` does too; neither sets any
  `TextOptions`, so the editors follow the root they sit in (a Classic window with an AvalonEdit editor draws 2 colors, pure on and off pixels). The CodeKit
  packages are unchanged. *Visible consequence:* on Classic a cell that measures text is a little smaller (Tahoma): seven cells of `primitive-sizes.json` moved to its
  `themeSpecific` section with their cause; no pixel golden changed. *Not done (an owner call, recommendation yes):* content in a WinForms `ElementHost` has no
  window above it, so it is a root that no DarkUI style reaches; `HostedThemeRoots.Register` (TombLib.WPF) would set the three resources on the root it already
  gives the foreground.
- The CodeKit addition R9 needs, `ColorTheme.WorkbenchColors`, is Toolkit 10.9 item I554. It is
  coming in the next preview pack.

## Phases

**Measured effort (2026-12-06).** The S, M and L sizes below are relative weights, not time: R0 to R7 took about 5 elapsed hours on
2026-12-05 and the morning of 2026-12-06, and R8 (without T6 and U7) about 6 elapsed hours (about 8 Sonnet worker-hours) on 2026-12-06.
Estimate what is left from that pace: T6 and U7 about 30 to 60 min after the 10.9 preview; R9 about 2 to 3 hours (partly waiting on I554);
R10 about 1 hour after the WPF port merges.

Sizes: S is up to 1 agent-day, M is 2 to 4, L is 1 to 2 weeks. Sonnet does the work. Opus reviews
only where the "Review" section says so.

| Phase | Content | Old plan | Size |
|---|---|---|---|
| R1 | Guard tests: sizes, palette snapshot, key existence, animation ratchet, Dark A/B gallery (tolerance 1), contrast report | 0 | M |
| R2 | Defect fixes: phantom keys, white hovers, FlatControls | 1 | S |
| R3 | Token layer: semantic and component tokens, `Brushes.xaml`, `Compat.xaml`, overlay tokens with alpha in the color, the 21 legacy colors deleted. Dark keeps its look (tolerance 1). | 2a | M |
| R4 | Theme files and resolver: `ThemeResolver` with derivation rules, `dark.json`, today's `light.json` and `black.json` as files, the brightness code moved into the resolver, runtime apply, `DesignTime.xaml` | 2b, 3.5 | M |
| R5 | Metrics and corner radius tokens; `{x:Static Defaults.*}` gone from DarkUI | 2c | M |
| R6 | One template per primitive: state layer, radius tokens, `BevelBorder`, Classic copies deleted. Button and ListBoxItem first, then Opus review, then the rest. | 3a | L |
| R7 | New Light and Black palettes; subtle Dark refinement (owner-approved images); Classic tweak | 3b, 3c | M |
| R8 | Generic controls into DarkUI.WPF, consumer migration, upstream package fixes | 4, 5 | L |
| R9 | User VS Code themes in every app: picker UI and the user themes folder (the resolver is done in R4) | 6 | S to M |
| R10 | Cleanup: aliases removed after the WPF port merges, lock-in tests | 7 | S |
| R11 | Spacing by panels (owner F69, round 4, 2026-12-08; lane 0 done 2026-12-13): siblings are spaced by spaced panels, not by margins and paddings on the children. The panels are the Toolkit `SpacedGrid` and `SpacedStackPanel` (`Nickelony.Toolkit.SpacedPanels.Wpf`), the only spaced panels of the repository since lane 0; the parity lanes convert the margins, with `Tools/ViewRender` and the spacing ratchet as their checks. See "R11 spacing audit" below. | - | M to L |

Order: R1, R2, R3, then R4 and R5 in parallel, then R6, then R7 and R8 in parallel, then R9 and R10. R11 comes after R10.
R3d (chrome layout refinement) and the color picker items stay as the old plan describes them,
under R7 and R8.

## R11 spacing audit (owner F69, filed 2026-12-08)

The owner expects spacing between siblings to come from spaced panels, not from Margin and Padding on the children.
Rough count on the rework branch at ece056ffc (grep, not a review; template-internal margins are included):

| Area | XAML files | Non-zero Margin attributes | Padding attributes | Spaced panels or Spacing today |
|---|---|---|---|---|
| TombIDE (all projects) | 58 | 390 | 7 | 10 |
| TombLib.WPF | 14 | 87 | 8 | 14 |
| DarkUI.WPF | 50 | 101 | 14 | 1 |

TombIDE code also sets Margin or Padding 274 times in C# (code-built views such as the Studio status bar and the setup pages).
The most common TombIDE values are one-sided gaps between siblings (0,8,0,0 37 times; 8,0,0,0 30; 0,0,6,0 27; 6,0,0,0 25;
4,0,0,0 20), which is the pattern the owner wants replaced. Margins inside DarkUI control templates (glyph to text, chrome
insets) are part of the control and mostly stay; the audit targets the view layouts first (TombIDE, then TombLib.WPF).

Plan when it starts: pick the panel (the Toolkit package or DarkUI's own), add a guard test that counts one-sided sibling
margins per view and only lets the count go down, then convert view by view with pixel renders before and after.

From round 5 (F75, 2026-12-09) wrapping rows used the Toolkit's SpacedWrapPanel (package Nickelony.Toolkit.SpacedPanels.Wpf, referenced by
TombIDE.ScriptingStudio) and stacks used DarkUI's own SpacedStack. Lane 0 made the package the one source: DarkUI has no spaced panel of its own any more.

R11 lane 0 (done, 2026-12-13): the Toolkit panels are the only spaced panels of the repository. DarkUI.WPF references
`Nickelony.Toolkit.SpacedPanels.Wpf`, every `SpacedGrid` and `SpacedStack` of DarkUI became the Toolkit `SpacedGrid` and `SpacedStackPanel`
(`RowSpacing`, `ColumnSpacing`, `Spacing` and `Orientation` keep their names; `StackPanel.Margin` property elements became `SpacedStackPanel.Margin`), and
`SpacedGrid.cs`, `SpacedStack.cs` and `SpacingSetter.cs` are gone. Two tools serve the parity lanes:

- `Tools/ViewRender` (README there) draws every view of the suite off-screen and compares two builds pixel by pixel:
  `Tools/ViewRender/Compare-ViewRender.ps1 -Baseline <commit>`. The move above was proved with it: 262 pictures (Dark and Light) byte-identical and asking for the same sizes.
- `SpacingRatchetTests` counts one-sided sibling margins per XAML file against `Tests/DarkUI.WPF.Tests/Goldens/spacing-ratchet.json` (694 in 99 files at the start;
  heuristic in `Infrastructure/SpacingScan.cs`; `SPACING_RATCHET_UPDATE=1` lowers the baseline; the report with every line is `artifacts/spacing-ratchet.txt`).

The behavior differences of the move are these (the A/B render found none in a base state; the first is the one that shows, in the collapsed states):

1. A collapsed child leaves no gap in the Toolkit stack; the DarkUI stack left a gap after every child.
2. The DarkUI stack measured a child with the length of the panel minus the gaps, so a wrapping child (a TextBlock with `TextWrapping`) wrapped at the room that was left;
   the Toolkit stack measures a child with an unbounded length along the stack. A wrapping child in a horizontal stack wraps later, or not at all.
3. Across the stack the DarkUI stack arranged a child at the panel width; the Toolkit stack arranges it at the larger of the panel width and its desired width, so a child that
   is wider than the panel overflows instead of being clamped.
4. The Toolkit panels round the gaps to device pixels when `UseLayoutRounding` is on, so every gap has the same number of device pixels (at 150 % a gap of 5 is 7.5 device pixels:
   the DarkUI stack gave gaps of 7 and 8, the Toolkit stack gives 8 everywhere, or 7 when it rounds down). At 100 % the two are the same, which is what the render check covers (96 dpi only).
5. `SpacedStackPanel` derives from `Panel`, not from `StackPanel`: it has no `IScrollInfo` (a `ScrollViewer` scrolls it by pixels, `CanContentScroll` has no effect), and code
   that looks for a `StackPanel` in the tree does not find it.

The first difference, per stack: Children of the
converted stacks whose `Visibility` is bound, triggered or set (XAML scan; no code-behind sets the `Visibility` of a child of a stack), the old gap in a real state, and the call.
Grids are not affected (both grids space rows and columns, not children). The pictures are `artifacts/viewrender-collapse/diff/Dark/<view>~c<panel>.<child>.cmp.png`
(`-States collapse`: baseline, change, changed pixels):

| Stack | Collapsed child | Old gap visible? | Call |
|---|---|---|---|
| `EventSetEditorWindow` event set toolbar (spacing 4, left aligned) | last: Unassign button, shown only for volumes | No: a 4 px phantom after the last icon, nothing is aligned to it | Removing is right; no pixel changes. |
| `MeshEditorWindow` footer (spacing 8, right aligned) | last: Cancel, hidden in tree mode with editing tools | Yes: OK sat 8 px off the right edge (`MeshEditorWindow~c0.1`) | Right: OK is flush with the edge, as in every dialog. |
| `MeshEditorWindow` toolbar (spacing 3) | Button and Separator after the tree buttons, hidden unless tree mode | Yes: two phantom gaps (6 px) in the middle of the toolbar outside tree mode (`~c2.13`, `~c2.14`) | Right: even spacing. |
| `MeshEditorWindow` texture toolbar (spacing 3, right aligned) | last: the "show all textures" toggle | Yes: 3 px off the right edge (`~c3.4`) | Right. |
| `MeshEditorWindow` texture tools (spacing 4) | both buttons, hidden together | A 4 px empty stack (`~c5.0`) | Right. |
| `SkeletonEditorWindow` right column (spacing 4) | the Skin row, TombEngine wads only | Yes, in every wad of another engine: 8 px between the bone buttons and the current mesh instead of 4 (`~c3.1`) | Right: it was a doubled gap. |
| `StringTableEditorView` section row (spacing 4, horizontal) | first: the diagnostic icon, hidden until the section has a diagnostic | The badge sat 4 px right of where it belongs in every row without a diagnostic (not in the render: the view needs the studio) | Right. |

No view relied on a phantom gap for real spacing, so no margin was added. The SoundTool options page was converted to spaced panels after f22f10c67 added a margin to it: its base picture is identical to the one of f22f10c67 in Dark and Light (same hash of the pixels, same size, same size asked for). `DialogFooter` items (the dialog footer is a spaced stack too) are never collapsed in the repository.

## Review

- Before R3: an Opus review of this file. Check the token levels, the state-layer model, the
  resolver order and its derivation rules, and the Black recommendation.
- After R6's Button and ListBoxItem: one Opus review of the template pattern before the remaining
  templates copy it.
- Otherwise, a review only at the end of a phase.

## Overlay inventory (R0b)

The full tables are in `DARKUI-WPF-OVERLAY-INVENTORY.md`: every use, the composed Dark, Light and
Black colors, and the proposed tokens. It was written by Sonnet; Opus checked the two anomalies
marked "checked" against the source. The rest is unverified input for R3.

- 35 uses inside DarkUI.WPF:
  - 21 overlay `Rectangle`s or `Border`s that use element opacity: Button, ToggleButton,
    NumericUpDown, the ToolBar overflow, GroupBox, Menu, the AvalonDock buttons and Classic;
  - 19 AvalonDock brush keys that use `Brush.Opacity`, one of them at a hard-coded 0.12;
  - a few opaque uses.

  There are 12 hits outside DarkUI.WPF. No ListBoxItem, TreeViewItem, DataGrid or ComboBox template
  uses an overlay. Those have opaque or no hover today, so R6 adds their hover with the state layer.
- **The inventory confirms the state-layer decision.** Opaque states would need two colors for
  every state, because the surface beneath differs. Hover on a control is `#616465` over
  `#45494A`, but `#595C5E` over the window background. Several overlays also sit on a transparent
  background (the AvalonDock buttons, the ToolBar overflow), where no single opaque color can match
  today. One translucent token per family and state reproduces all of these.
- Stacking exists today: top-level MenuItem hover plus press, a submenu check over hover, and the
  AvalonDock button hover while it is pressed. The state layer shows one state at a time, with this
  priority: pressed, then checked-hover, then checked, then hover. Pressed stays darker than rest on
  every surface. That changes these few combinations by more than tolerance 1; R1 lists them as
  expected differences, so R3 and R6 do not fail on them.
- A pressed ToggleButton shows the checked look. Keep it.
- Defects for R2:
  - `Menu.xaml` binds `Margin` to `BorderBrush` (lines 204, 209, 278, 284, 336, 432; checked);
  - `CommandCenterBox.xaml:73` used `Brush_PressHighlight` as an opaque background. The inventory
    ran on the older branch; `36f67f3f7` (merged here) already fixed it.
- Palettes differ in ways the resolver must keep:
  - Light's overlays are Black, and its checked state uses `Color_Highlight`;
  - Black's `Color_Tab_Unselected` is White;
  - Classic uses the opacities 0.3, 1.0 and 1.0 over `Brush_Background_Low`.

  After R3, each of these is just a different overlay color (alpha included) in its theme file.
