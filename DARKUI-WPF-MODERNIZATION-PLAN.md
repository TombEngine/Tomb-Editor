# DarkUI.WPF modernization plan

Audit date: 2026-11-24. Audited at `tomb-gate4` HEAD `3c14026f5`, which is `e13fc1a18` plus the
parallel agent's close-tab commit. The packages were audited at `LanguageServer-ck` branch
`tombide/codekit-gaps`, HEAD `fb4504c09`. This was read-only: nothing was built and no code changed.

Second review: 2026-11-24, at `tomb-gate4` HEAD `699db38c7` and `LanguageServer-ck` HEAD `3a8ff22fe`,
also read-only. It adds the owner's new requirements and the owner's answers to O1-O5. Section 6 lists
what changed and why.

Path prefixes used below:

| Prefix | Path |
|---|---|
| `DUI/` | `DarkUI/DarkUI.WPF/` |
| `CL/` | the Classic theme folder, `DarkUI/DarkUI.WPF/Classic*/` |
| `WF/` | `DarkUI/DarkUI/` (the WinForms DarkUI) |
| `WB/` | `TombLib/TombLib.Workbench.Wpf/` |
| `TLW/` | `TombLib/TombLib.WPF/` |
| `SS/` | `TombIDE/TombIDE.ScriptingStudio/` |
| `TE/` | `TombEditor/` |
| `WT/` | `WadTool/` |
| `ST/` | `SoundTool/` |
| `LS/` | `LanguageServer-ck/src/` (the Nickelony packages) |

- Line numbers in `TE/` and `WT/` XAML count LF line breaks.
- `WT/Features/Dialogs/AnimationEditor/AnimationEditorWindow.xaml` has 95 lone CR breaks, so Visual
  Studio numbers its lines differently.
- The Classic theme has its own member in the `Theme` enum (`DUI/Theme.cs`); this plan calls it Classic.

---

## 1. Summary for the owner

**Hard rules for every phase.** Each one is a failing test, not a review note.

| Rule | Gate |
|---|---|
| Themes are colors only: layout is identical on every theme. The size, content rectangle and position of every primitive are the same on all four themes, and never change unless the owner approves that one size. Non-primitive chrome (AvalonDock pane headers, popups such as the SearchableComboBox list) may change layout, but only in phase 3d, item by item, from images the owner approved, and still identically on every theme | One `PrimitiveSizeTests` golden set shared by all themes, not one per theme (phase 0); phase 3d regenerates only the chrome cells it changes |
| The Dark theme does not change a pixel during the refactor (every phase except 3c, the deliberate Dark color refinement, and 3d, the chrome layout refinement) | Dark pixel goldens at tolerance 0, plus a same-machine A/B render (phase 0) |
| No new animation, fade or transition; existing ones stay as they are | `AnimationScanTests` with the allow-list of section 3.10 (phase 0) |
| Every referenced resource key exists on every theme | `KeyExistenceTests` (phase 0) |

Color contrast is advisory (decision O3): contrast checks write a report and never fail a build.

**How much drift is there?** DarkUI.WPF's own primitives are mostly clean. The drift sits in code
written around them, and in the way DarkUI handles colors.

| Measure | Count | Where |
|---|---|---|
| Rounded corners in shipped UI code | 26 | 8 in host code, 18 in the packages (section 2.1); 9 of them are drift by the rule below |
| Rounded corners in DarkUI itself | 4 | 1 is the RadioButton circle |
| Phantom color keys (referenced, defined in no palette) | 5 keys, 31 call sites | Each falls back to null or the inherited color |
| Opaque white hover misuse (`Brush_HoverHighlight` as a background) | 4 sites | The white hovers you saw |
| Patterns that re-implement a DarkUI primitive or a missing generic control | 13 patterns, about 120 occurrences | Flat buttons, search boxes, empty states, section headers, muted text, ... |
| Classic template copies | 6 files, 691 lines | 92% identical to the modern templates, already drifting (section 2.2) |
| Classic copy of the AvalonDock color map | 437 lines | |
| `{x:Static Defaults.*}` references in XAML | 1,064 | 668 in DarkUI (36 files), 396 in 71 consumer files |
| Tests that pin a height, padding, radius or hover color | 0 | |

**Rounded corners: the rule (owner, 2026-11-24).** Roundness itself is not the problem. A primitive
that is square everywhere else in the suite must not suddenly be round: buttons, toggle buttons,
text boxes and other inputs, combo boxes, check boxes, scroll bar thumbs. Anything else keeps its
radius: popup and widget frames, badges, tiles, the text selection, chat bubbles, code blocks, and
the established DarkUI radii (Slider, ProgressBar, the RadioButton circle).

| Drift: these become square | Kept rounded |
|---|---|
| `Workbench_FlatButton` and `_FlatToggleButton` (`WB/Theming/FlatControls.xaml:21,54`), so also the Problems severity toggles | QuickPick popup frame (`QuickPickBox.xaml:120`) and the hover / signature popup chrome (`FeaturePopupChromeCornerRadius`) |
| `CommandCenterBox` (`SS/Workbench/CommandCenterBox.xaml:26`), which looks like a text box | Find bar frame (`FindBarCornerRadius`) |
| Find bar buttons and input: `FlatButtonTemplate`, `ChevronButtonTemplate`, the TextBox template and `InputFrame` (`FindBar.xaml:85,149,238,275`) | Result count badge pill (`ResultStyles.xaml:37`) |
| ChangeReviewPanel buttons (`ChangeReviewPanel.xaml:45`) | Text selection, drag preview, chat messages, Markdown code blocks and the inline chip, color swatches |
| Editor scroll bar thumb (`EditorSurface.xaml:64`); DarkUI scroll bars are square | Tomb Editor content browser tiles (a tile, not a primitive; owned by the WPF port) |
| The QuickPick input, if its template rounds it (it becomes the DarkUI `SearchBox`) | DarkUI Slider, ProgressBar and RadioButton; the color picker slider thumbs |

**The two-tone answer:** yes, without copying styles.
- Add one small `BevelBorder` decorator to DarkUI.WPF. It is a `Border` subclass, so it keeps
  `Border`'s measure and arrange and sizes cannot change.
- It draws the top-left edges with one brush and the bottom-right edges with another.
- Each theme supplies the two brush keys. The flat themes set them to `{x:Null}`, and then it draws
  exactly like `Border`.
- Every primitive then has one template, and the six Classic template files are deleted (section 3.2).

**Themes become data files** (section 3.6).
- Each theme is one JSON file in the VS Code color theme format, with a namespaced `darkui` section
  that holds every DarkUI token. This is the source of truth.
- The theme XAML is generated from it and committed, and a test fails when the two drift. The same
  reader loads user VS Code themes in phase 6.
- Dark keeps today's WPF values exactly through the refactor, so the pixel goldens can prove the
  refactor changed nothing. Then phase 3c refines Dark's colors on purpose (owner, 2026-11-24): the
  original DarkUI look became iconic, so improvements are welcome but nothing strikingly different.
  Parity with the WinForms DarkUI colors is not a goal in itself: whatever looks best wins
  (section 3.6.4).

**New palettes** (sections 3.7 and 3.8).
- Light is rebuilt on VS Code's Light Modern (MIT).
- Black becomes a high-contrast theme. It uses the VS Code Dark High Contrast border and focus colors
  (MIT) and the Windows high-contrast selection convention.
- Classic gets five small tweaks taken from the reference screenshot: the measured surface gray,
  darker beveled section header bands with white text, white content lists, and one vivid magenta
  accent.

**Sizes move to a XAML metrics dictionary** (section 3.9). Every `Defaults` value becomes a typed
resource with the same value, used through `StaticResource`. There is one metric set for every
theme and no theme-dependent metric, because themes are colors only. The one per-theme metric
today, the Classic color swatch inset (3 against 1), becomes the single value 1 in phase 3b, with
the Classic goldens regenerated there. `Defaults` stays as a compatibility facade until the aliases
go (O1).

**VS Code theme import: a scoped go.**
- What it can do: a VS Code color theme can color DarkUI's chrome. About 40 workbench keys map
  onto semantic tokens, and anything a theme leaves out falls back to the base theme of the same
  kind (dark, light or high contrast).
- What is out of scope: sizes, fonts, icons, the Classic bevel, and the WinForms shell of TombIDE.
- Prerequisites:
  - the token layer and the theme file reader (phase 2);
  - one upstream change: `ColorTheme` must expose the raw workbench `colors`. The reader already
    merges them internally (`LS/CodeKit/Themes/Nickelony.CodeKit.Themes/ThemeDocument.cs:12`,
    `internal`), so this is a small public API addition.
- Decided (O2): a TombIDE opt-in first (section 3.5).

**Order:**
0. Guard tests: sizes, Dark pixels, palette values, key existence, animations, the contrast report.
1. Defect fixes.
2. Tokens, theme files and metrics, with no visual change (2a color tokens, 2b theme files, 2c metrics).
3. One template per primitive (3a), the new Light, Black and Classic palettes (3b), then a subtle,
   owner-approved Dark color refinement (3c) and chrome layout refinement: AvalonDock headers,
   popups (3d).
4. Generic controls into DarkUI.WPF, then migrate the consumers, including the color picker.
5. Upstream package fixes (runs alongside phase 4).
6. VS Code chrome themes.
7. Cleanup and lock-in.

---

## 2. Findings

### 2.1 Drift list (what does not look like DarkUI)

| # | Finding | Evidence | Effect |
|---|---|---|---|
| D1 | The Command Center box at the top of the window is a `Button` that draws a fake search box. It is rounded, and its hover is solid white. | `SS/Workbench/CommandCenterBox.xaml:1,26,67,73` | Rounded; solid white hover and solid black press. This is the "QuickPick search box at the top". *White hover fix in flight.* |
| D2 | The QuickPick popup frame is rounded, and its input sets local colors. | `LS/Toolkit/QuickPick/Nickelony.Toolkit.QuickPick.Wpf/Themes/QuickPickBox.xaml:120` (radius 6, literal), `:129` (shadow), `:145-153` (local Background, BorderBrush, Padding on `PART_Input`) | Rounded popup, which the rule allows. The host TextBox style cannot win against the local values. |
| D3 | The Problems severity toggles are rounded. | `SS/Features/Problems/ProblemsView.xaml:32,38,44,64` use `Workbench_FlatToggleButton`, whose template has `CornerRadius="3"` (`WB/Theming/FlatControls.xaml:54`; the flat button has the same at `:21`) | Rounded. A checked toggle and a focused toggle look the same (`FlatControls.xaml:70,76`). The template's literal `BorderThickness="1"` ignores the style setters. |
| D4 | The result lists and group headers have a white hover. | `SS/Features/Results/ResultStyles.xaml:87,115` set `Background` to `Brush_HoverHighlight`, which is plain White (`DUI/Dictionaries/DarkColors.xaml:34`) | White rows in Find in Files and References, and white headers in Problems. *In flight.* |
| D5 | The result group count badge is a pill. | `ResultStyles.xaml:37` (`CornerRadius="8"`) | Rounded; a badge, so the rule allows it. `CountBadge` keeps a radius only if the owner wants it (section 3.4). |
| D6 | Phantom keys in TombIDE and the Workbench. | `Brush_Accent` at `SS/Features/FindInFiles/FindInFilesView.xaml:95`, `SS/Settings/KeyboardOptionsView.xaml:38,107`, `WB/Options/OptionsWindow.xaml:119,135`. `Brush_Error` at `SS/Settings/ThemeOptionsView.xaml:41`, `WB/Options/OptionsWindow.xaml:151,213` | The "filters active" and "modified" dots are invisible, and the error text is drawn in the normal text color. |
| D7 | Phantom keys in Tomb Editor and WadTool. | `Brush_Text_Low` (13 uses, e.g. `TE/Features/Dialogs/BumpMaps/BumpMapsWindow.xaml:70`), `Brush_BackgroundSlightlyDark` (8 uses, e.g. `WT/Features/Dialogs/MeshEditor/MeshEditorWindow.xaml:98`), `Brush_Highlight` (`TE/Features/DockableViews/ContentBrowser/ContentBrowserView.xaml:163,167`) | Muted text shows at full strength, header bands are invisible, and the selected tile has no border. |
| D8 | Three windows override the theme key `Brush_Selection` as `#5C5C5C`. | `TE/Features/Dialogs/LevelSettings/LevelSettingsWindow.xaml:29`, `TE/Features/Dialogs/Options/OptionsWindow.xaml:28`, `WT/Features/Dialogs/Options/OptionsWindow.xaml:28` | Every selection in these windows is gray on every theme, including Light. |
| D9 | The content browser tiles are rounded and draw their own shadow. | `ContentBrowserView.xaml:35,70,80,91` (radius 2 and 3), `:77,99` (DropShadow) | Rounded tiles, which the rule allows. The fix is tokens for their colors, not squaring. |
| D10 | Package radius keys are not zeroed by the bridge. | `FindBarCornerRadius` 4 (`LS/CodeKit/Editor/Nickelony.CodeKit.Editor.Wpf/Themes/FindBar.xaml:16`), `FeaturePopupChromeCornerRadius` 4 (`LS/CodeKit/LanguageFeatures/Nickelony.CodeKit.LanguageFeatures.Wpf/Themes/FeaturePopupChrome.xaml:13`), `EditorSurfaceSelectionRadius` 3 (`EditorSurface.xaml:15`). `WB/Theming/NickelonyThemeBridge.xaml` holds no `CornerRadius`, and a repo-wide search for `CornerRadius` in C# finds nothing. | The find bar frame, the hover and signature popups, and the text selection are rounded in the app today. These are frames and the selection, which the rounded-corner rule in section 1 allows, so this row is information, not drift. |
| D11 | The packages have literal radii that no key can reach. | `FindBar.xaml:85,149,238,275`, `EditorSurface.xaml:64` (scroll thumb), `LS/CodeKit/Documents/Nickelony.CodeKit.Documents.Views.Wpf/Themes/ChangeReviewPanel.xaml:45`, `ColorSlider.xaml:29`, `DocumentColorGenerator.cs:179`, `MarkdownLayout.cs:13` | Rounded find bar buttons and input, editor scroll thumbs, and review buttons. Only an upstream change fixes these. |
| D12 | Package inner styles are local `StaticResource`s, so the host cannot restyle them. | FindBar buttons, toggles and input (`FindBar.xaml:179-287`); ChangeReviewPanel toolbar button and list item (`ChangeReviewPanel.xaml:22,88`); AvalonDock pane menu button on the OS `ToolBar.ToggleButtonStyleKey` (`EditorDock.xaml:46`) | Own hover and focus visuals. The dock menu button shows the OS light-blue hover. |
| D13 | Package rows have no hover state. | TreeList rows (`TreeListRowElement.xaml:90-124`), QuickPick rows (`QuickPickBox.xaml:197`), ChangeReviewPanel rows, completion rows | Different from DarkUI menus. DarkUI's own ListBoxItem and DataGrid row have no hover either, which is why the host added its own (D4). |
| D14 | Section header bands are written by hand. | `TE/Features/Dialogs/TextureRemap/TextureRemapWindow.xaml:28-43`, `WT/.../AnimationEditorWindow.xaml:97-112`, `WT/.../SkeletonEditorWindow.xaml:29-44`, `MeshEditorWindow.xaml:98,177,312`, `WT/MainWindow.xaml:288-311,407-431`, `TLW/Views/LuaPropertyGridControl.xaml:221-245` | Near-copies of `SectionGroupBox` (`DUI/Styles/GroupBox.xaml:75`). |
| D15 | Muted text is faked with opacity. | About 19 sites: 0.55 to 0.8 in `SS/Features/ScriptCatalog/ScriptCatalogView.xaml:53,138,174,175`, `ResultStyles.xaml:55,72`, `WB/Options/OptionsWindow.xaml:30-33`; `TE/Features/StatisticsBar/StatisticsBarView.xaml:14-24`; `ContentBrowserView.xaml:46,50,224,255` | Four different grays, and none of them is `Brush_Text_Muted`. |
| D16 | Keyed TextBlock styles have no `BasedOn`. | `AnimationEditorWindow.xaml:26-38`, `MeshEditorWindow.xaml:26`, `SkeletonEditorWindow.xaml:24`, `StaticEditorWindow.xaml:30`, `TE/Controls/AnimCommandEditor.xaml:14`, `LevelSettingsWindow.xaml:35`; `SS/Features/ScriptCatalog/CatalogGridColumns.cs:96` | These drop the DarkUI font size, ClearType and the `TextBlockForeground.Inherit` trigger. |
| D17 | Light-only and dark-only colors are hard-coded. | `TE/Features/Dialogs/Operation/OperationDialogWindow.xaml:57` (`Foreground="White"`); `TE/Features/FlybyTimeline/UI/FlybyTimelineControl.cs:21-39` (19 literals); `TLW/CustomControls/AnimationTrackBar.cs:27-33` (10 literals); `TLW/Features/About/AboutWindow.xaml:30,39`; `TLW/CustomControls/TriggerParameterView.xaml:74`; `SS/Agent/AgentChangeReviewWindow.xaml:22-23` | Unreadable or off-palette on Light and Classic. |
| D18 | C# reads legacy keys that only Dark and Classic define. | `TE/Features/Dialogs/EventSetEditor/NodeEditorView.xaml.cs:91`; `WT/Controls/BezierCurveEditor.cs:105-109` | Dark fallbacks on Light and Black. |
| D19 | The Script Catalog focused-item details are misaligned. | `DUI/Styles/DataGridDetails.xaml:15` (left 4 px against 6 px for the cells, gap 0 above and 5 below), `:36-37,45-46` (Consolas 11 and 12 next to Segoe UI 11), `:40-51` (the value TextBox takes the implicit `Height` 24, `DUI/Styles/TextBox.xaml:12`), `:26,32` (a WrapPanel with no shared column widths), `:38,47` (muted text on the selection color) | Uneven and ragged. On Classic the text is unreadable on the black selection. |
| D20 | The Script Catalog toolbar is unlike the other panes. | `ScriptCatalogView.xaml:49-65` (its own watermark, not `WatermarkService`), `:69-90` (24 px buttons with Segoe MDL2 glyphs, while the other panes use flat buttons with SVG icons), margins at `:24,32,173` | Looks like a different product. |

### 2.2 DarkUI.WPF internal problems

**Style structure**

- Classic is a fork, not a theme.
  - The `CL/` aggregator dictionary merges six full template copies (Button, CheckBox,
    ColorPickerButton, ComboBox, TextBox, ToggleButton), 691 non-blank lines in all.
  - 633 of those lines (92%) also appear in the modern copies. The rest is the two-tone border, no
    hover, a different press fill, and old popup code. Measured with a line diff of `CL/*.xaml`
    against `DUI/Styles/*.xaml`.
- The copies already drift. Two modern fixes never reached Classic:
  - Keyboard: commit `9eae4279a` made the ComboBox arrow button non-focusable
    (`DUI/Styles/ComboBox.xaml`). Classic still lets the inner arrow take focus.
  - Wheel scroll: commit `3e4346892` made popups opaque so the wheel works again. Classic still has
    `AllowsTransparency="True"` plus a DropShadow (`CL/ComboBox.xaml:107-119`).
- Keyed variants silently use the modern template on Classic, because their `BasedOn` resolves inside
  `Generic.xaml`:
  - `ButtonFlatIconOnly`, `ButtonFlatIconAndText`, `ButtonFlatLargeIconOnly` (`DUI/Styles/Button.xaml`);
  - `DataGridCheckBoxStyle` (`DUI/Styles/CheckBox.xaml`), which has 52 uses in Tomb Editor.
  - On Classic these look modern next to beveled neighbors.
- In the Classic Button and ToggleButton templates the `IsFocused` trigger sets `BorderBrush`, which
  the template never reads: the edges use fixed keys (`CL/Button.xaml:43-45,75-77`).
- The AvalonDock color map exists twice: `DUI/Styles/AvalonDock/Theme.xaml:37+`, and a 437-line
  Classic copy at `CL/ClassicColors.xaml:120-557` that picks different tokens.
- Runtime switches to or from Classic cannot reach `StaticResource` users of Classic-redefined keys,
  for example `ButtonWithIconOnly` in `TE/Features/FlybyTimeline/FlybyTimelineView.xaml:56,65`. Themes
  are only applied at startup today, so this is latent.
- Hard-coded sizes inside DarkUI: `DUI/Styles/Button.xaml:208` (Height 40) and `:217,223` (literal 24
  instead of `Defaults.InputControl_Height`).
- DarkUI's own radii: `DUI/Styles/Slider.xaml:31,52` (2), `DUI/Styles/ProgressBar.xaml:139` (0.5),
  and `DUI/Styles/RadioButton.xaml:49` (100, the radio circle).

**Color resources**

| Problem | Evidence |
|---|---|
| Every palette repeats all 25 `Brush_*` definitions (counted by `PaletteValueSnapshotTests`; the first audit said 30). Each is just `{DynamicResource Color_*}`. | `DUI/Dictionaries/DarkColors.xaml:53-83`, the same in `BlackColors.xaml`, `LightColors.xaml`, `CL/ClassicColors.xaml:66-95` |
| A brush and its color twin disagree on some palettes. A consumer that reads `Color_X`, as the bridge does, gets another value than `Brush_X`. | Light `Brush_Border_Low` reads `Color_Background_Low` (`LightColors.xaml:72`). Light `Brush_CheckedHighlight` reads `Color_Highlight` (`:80`; the others read `Color_Selection`). Classic `Brush_Background_ClickableControl` reads `Color_Background` (`CL/ClassicColors.xaml:77`), while `Color_Background_Control` is White. |
| Names describe values or mechanics, not roles. | `High` and `Low` flip meaning between palettes: on Classic `Color_Background_High` is White. `Brush_FocusHighlight` reads `Color_Highlight`. `Brush_Text_Highlight` is yellow while `Color_Highlight` is the focus blue. The tokens mix "Hovered" and "Hover" spellings. `Color_Tab_Unselected` has 1 use. |
| Transparency is the mechanism, so the raw tokens are unusable alone. | `Color_HoveredHighlight` is White (Dark, Black, Classic) or Black (Light), and `Color_PressedHighlight` is Black. They are meant only for an overlay at `Opacity_*` (`DarkColors.xaml:34-35,41-43`). Every direct use as a `Background` paints a solid block (D1, D4). |
| Opacity use in numbers. | 24 uses of `Opacity_HoveredHighlight`, 16 of `Opacity_PressedHighlight`, 6 of `Opacity_CheckedHighlight` and 69 of `Opacity_DisabledContent` (repo count). On top of these come the roughly 19 consumer sites that dim text with literal opacity (D15). |
| Dead or misleading keys. | The 21 colors under "Original DarkUI colors - NOT USED!" (`DarkColors.xaml:85-106`): 15 have 0 uses, 6 are read by two C# files (D18), and Black and Light lack all 21. `Color_TitleBar_Active`, `_Inactive` and `_Text` (`CL/ClassicColors.xaml:47-49`) have 0 uses. |
| Phantom keys. | 5 keys at 31 call sites (D6, D7). `PaletteTokenTests.EveryPalette_HasEveryToken` (`Tests/TombLib.Workbench.Tests/Theming/PaletteTokenTests.cs:32-47`) compares the palettes with each other, not with what the code references. |
| Values defined twice. | `DropShadow_Depth` and `DropShadow_Opacity` exist as palette keys (8 uses) and as `Defaults` constants (`DUI/Defaults.cs:87-88`, used by the DarkUI popups and the Classic ComboBox). |
| Brightness code-behind. | `DUI/Dictionaries/DarkColors.xaml.cs:18-40` writes 17 color tokens and `Opacity_Icon` by string, so a rename must update it too. |
| No semantic tokens for states the apps need. | There are no error, success or warning backgrounds. Consumers use literals instead: `LevelSettingsWindow.xaml:31-32` (`#FF356B35`, `#FF6C2121`), `TE/Features/Dialogs/KeyboardLayout/KeyboardLayoutWindow.xaml:134-160`, `ST/MainWindow.xaml:153-154`. There is also no list hover token, no sidebar tab selection token (hence D8), and no disabled text token. |

**Sizes and metrics**

- `DUI/Defaults.cs` holds 86 public members (`metrics.json` counts them; the first audit said 87): `const` doubles and bools, `static readonly` doubles,
  `Thickness`, `GridLength` and `Rect` values, and one mutable public field, `CurrentTheme`.
- XAML reads them through `{x:Static}` 1,064 times. The most used are `SmallThicknessWidth` (199),
  `MediumThicknessWidth` (141) and `BorderThicknessWidth` (114), mostly as panel spacing.
- C# reads `CurrentTheme` in 6 places outside DarkUI (`SS/Documents/EditorThemeService.cs:54,75,133`,
  `WB/Theming/NickelonyThemeBridge.cs:104`, `ST/Services/SoundToolDialogs.cs:77`, the demo) and
  `SmallThicknessWidth` once (`TE/Features/DockableViews/PalettePanel/PaletteView.xaml.cs:36`).
- Problems: no value can vary per theme (the Classic swatch inset needs a template copy today), a
  consumer cannot override a metric, and `{x:Static}` names are not resource keys, so tools and tests
  that scan resource keys cannot see them.

**Library hygiene**

- `DUI/SpacingSetter.cs` had 0 uses (deleted in R11 lane 0).
- Three "spaced panel" implementations exist:
  - `DUI/CustomControls/SpacedGrid.cs` and `SpacedStack.cs`, with 45 and 49 files using them (deleted in R11 lane 0; every use is the Toolkit panel now);
  - the `SpacedGrid-WPF` package (`DUI/DarkUI.WPF.csproj`), used only by
    `TLW/Views/GeometryIOSettingsWindow.xaml:9`, which is the view AGENTS.md names as the reference;
  - Toolkit `SpacedPanels.Wpf`.
- Two color pickers exist: `DUI/CustomControls/ColorPicker.xaml`, used only by
  `TLW/Features/ColorPicker/ColorPickerWindow.xaml`, and the lookless Toolkit `ColorPicker.Wpf`
  (31 keys), which is unused in this repo. Decision O5 adopts the Toolkit one (section 3.11).
- The demo app bypasses `ThemeManager`. It swaps `MergedDictionaries[1]` between Dark and Light only
  (`DarkUI/DarkUI.WPF.Demo/App.xaml.cs:10-22`).
- Icon inversion is keyed on the `Theme` enum, not on light or dark
  (`TLW/WPFInitializer.cs:66`). This blocks any user theme.
- `DUI/Config/Colors.cs` is a verbatim copy of the WinForms `WF/Config/Colors.cs`, kept for the
  brightness option.

---

## 3. Design proposals

### 3.1 Color token layer

**Decision:**
- Each theme defines opaque semantic `Color_*` tokens. This is the "opaque base".
- One shared `Brushes.xaml` defines every `Brush_*` once.
- One `Compat.xaml` keeps every old key name as an alias.
- State overlays stay translucent by design, but each overlay brush carries its own opacity, so a
  direct use can never paint a solid white block. The opacity goes on `SolidColorBrush.Opacity` with
  today's `Opacity_*` double, not into the color's alpha byte. A byte alpha (38/255 for 0.15) can round
  one unit differently from today's element opacity, which would break the Dark pixel rule. The first
  step of phase 2a renders both forms at tolerance 0. If even `Brush.Opacity` differs, the templates keep
  the element opacity, the overlay keys stay color and opacity pairs, and `OverlayUseTests` guards
  misuse instead.
- There is no separate base color ramp. With four hand-tuned palettes, a third layer adds indirection
  without reuse, and the VS Code mapping (section 3.5) targets the semantic tokens directly.

**Token set.** About 50 tokens. The names follow the `Color_<Area>_<Part>[_<State>]` pattern, and
every `Color_X` has a `Brush_X` twin with the same value. On Dark, each new token takes the value
that the element it serves draws today, so phase 2 changes no Dark pixel.

| Group | Tokens (new) | Replaces (alias kept) |
|---|---|---|
| Surfaces | `Color_Surface`, `_Surface_Alt`, `_Surface_Sunken`, `_Surface_Raised`, `_Surface_Header`, `_Surface_Popup`, `_Window_Border` | `Background`, `Background_Alternative`, `Background_Low`, `Background_High`, `Background_ColumnHeader`, (new), `WindowBorder` |
| Sections and lists | `Color_Section_Header`, `_Section_Header_Text`, `Brush_List_Background`, `Color_List_AltRow` | (new). Dark, Black and Light today: `Background_Alternative`, `Text`, Transparent, `Background_Alternative`. Classic changes in phase 3b (section 3.8). |
| Controls | `Color_Control`, `_Control_Default`, `_Control_Disabled`, `_Text_OnControl_Default`, `_Input`, `_Input_Border` | `Background_ClickableControl`, `Background_Defaulted`, `Background_Disabled`, (new; `Text` today), `Background_TextControl`, `Border` (inputs) |
| Borders | `Color_Border`, `_Border_Strong`, `_Border_Subtle`, `_Focus`, `_Edge_Highlight`, `_Edge_Shadow` | `Border`, `Border_High`, `Border_Low`, `Highlight` (FocusHighlight), (new two-tone pair, section 3.2) |
| Selection | `Color_Selection`, `_Selection_Inactive`, `_Text_OnSelection`, `_List_Hover` | `Selection`, `Selection_LostFocus`, `Text_OnHighlight`, (new) |
| Overlays (opacity carried by the brush) | `Brush_Overlay_Hover`, `_Pressed`, `_Checked`; `Brush_Control_HoverOverlay`, `_PressedOverlay`, `_CheckedOverlay`; `Brush_Menu_HoverOverlay` | `HoverHighlight`/`HoveredHighlight` + `Opacity_HoveredHighlight`, and the press and check equivalents. Classic sets the control hover overlay to Transparent and the menu hover to White at 0.3, which keeps today's look (`CL/ClassicColors.xaml:52-55`). |
| Text | `Color_Text`, `_Text_Muted`, `_Text_Disabled`, `_Text_Error`, `_Text_Warning`, `_Text_Info`, `_Text_Success`, `_Text_Link`, `_Text_Match` | `Text`, `Text_Muted`, (new), `Text_Error`, `Text_Warning`, `Text_Info`, (new), (new), `Text_Highlight` |
| Status backgrounds | `Color_Status_Error`, `_Status_Warning`, `_Status_Success`, `_Status_Info` | the literals of section 2.2 |
| Chrome | `Color_Accent`, `_Tab_Selected`, `_Tab_Unselected`, `_Dock_*` (the AvalonDock map) | (new; Dark `#72AFEB`, today's `Text_Info`), `Tab_Unselected`, `CL/ClassicColors.xaml:120-557` |
| Non-color per theme | `Opacity_DisabledContent`, `Opacity_Icon`, `Flag_MenuHeaderTextFollowsForeground` | unchanged. None of them moves layout. The Classic `ColorPickerButton` inset of 3 against 1 (`CL/ColorPickerButton.xaml`) is not a theme value: it becomes the shared value 1 in phase 3b (themes are colors only). |

Title bar tokens: the three Classic `Color_TitleBar_*` keys have 0 uses and are deleted. A
`Color_TitleBar*` token is added only when the window template reads it, with the value that the
template draws today on every theme.

**Migration and compatibility**

1. Snapshot first (phase 0). The current value of every `Color_`, `Brush_`, `Opacity_`, `Flag_` and
   `DropShadow_` key on each palette goes into a golden file. Appendix B is the starting table.
2. `Compat.xaml` maps each old key to the new token that reproduces its value on every palette,
   including the three twin disagreements of section 2.2. Where one token cannot reproduce a quirk,
   the alias reads a `Legacy_` token that only that palette defines. Rule: the snapshot test must pass
   byte-identical before anything else changes.
3. The consumers (Tomb Editor, WadTool, SoundTool, TombIDE, and the other developers' WPF port) need
   no change to compile or to look the same. Old names keep working until the WPF port has merged, and
   then go in one breaking release (O1, decided).
4. The phantom keys are not aliased. They are fixed at the call sites (phase 1), because their current
   look is a bug.
5. The 21 legacy WinForms-era colors and the three Classic title bar keys are deleted in phase 2a,
   after phase 1 migrates their two readers (D18).
6. The brightness code of `DarkColors.xaml.cs` moves into `ThemeManager` (phase 2b) and writes the new
   names. The old names follow through the aliases.

**Tests**

| Test | Change |
|---|---|
| `PaletteTokenTests` (`Tests/TombLib.Workbench.Tests/Theming/PaletteTokenTests.cs`) | Asserts the documented token list, not just that the four palettes agree with each other. Its contrast assertion (`:132`) becomes a report line (O3). |
| `ThemeBridgeCoverageTests` (`Tests/TombLib.Workbench.Tests/Theming/ThemeBridgeCoverageTests.cs`) | The bridge (`WB/Theming/NickelonyThemeBridge.xaml`, 112 entries) moves to semantic tokens. The coverage rules stay hard: every key is mapped or exempt, no stale exemptions, one copy of each package file. The 44 contrast pairs (`:270-293`) stop failing the test: they write the contrast report, and the new semantic pairs join them (text on every surface, on selection, on list hover, status text on status backgrounds). |
| Contrast suites | `TextContrastTests` (both copies), `ThemeRenderTests`, `WorkbenchThemeTests`, `ResultPanesPaletteTests`, `DataGridHeaderPaletteTests`, `OptionsTests:497` and `VisualPassTests` assert `MinimumContrast` (3:1) or 4.5:1 today. All of them move to the shared report (section 3.6.5). `ColorContrastTests` tests the math and stays a hard test. |
| New `KeyExistenceTests` | A source scan: every referenced `(Brush\|Color\|Opacity\|Flag\|Metric\|Thickness)_*` key exists on every theme. It would have caught D6 and D7. |
| New `OverlayUseTests` | A source scan: `Brush_HoverHighlight` and `Brush_PressHighlight` never appear as a `Background` outside an overlay. It would have caught D1 and D4. |

### 3.2 Two-tone border mechanism

| Option | How | Sizes | Pixels | Template count | Verdict |
|---|---|---|---|---|---|
| A. Two stacked Borders in every template, brushes from keys | What Classic does now, applied to all themes | Safe if the overlay Borders carry no thickness into layout | Exact | 1 per control, 2 extra elements each | Workable. But every focus and hover trigger must set two targets, and a consumer's local `BorderBrush` reaches only one edge. |
| **B. `BevelBorder : Border` decorator** | `Bevel` (Raised or Sunken), `HighlightBrush`, `ShadowBrush`. `OnRender` draws top and left, then bottom and right, so the shadow wins the two off-corners as today. With both brushes null it calls `base.OnRender`. | Identical by inheritance: `MeasureOverride` and `ArrangeOverride` are `Border`'s | Exact, and equal to `Border` on the flat themes | 1 per control, no extra elements | **Recommended.** About 60 lines of C#, unit-testable, works in popups and ElementHost (no adorner). |
| C. Attached property plus adorner | Draws the bevel in the adorner layer | Not affected | Fragile: there is no adorner layer in some popups and hosted roots, and z-order issues | 1 | Rejected. |
| D. Theme-provided brush pair only, as a diagonal `DrawingBrush` used as `BorderBrush` | Two triangles split along the anti-diagonal, so the top and left edges are light and the bottom and right edges dark | Not affected | The corner pixels blend (anti-aliased diagonal) | 1, no code | Fallback only. It hides a non-solid brush behind a "brush" key, and `ThemeTestKit.Resolve` casts to `SolidColorBrush` (`Tests/TombLib.Workbench.Tests/Infrastructure/ThemeTestKit.cs`). |

How option B removes the Classic files:

| Classic difference today | After |
|---|---|
| Raised edges White and Black (`CL/Button.xaml:41-45`, `CL/ToggleButton.xaml:44-45`) | `BevelBorder Bevel="Raised"`. Classic sets `Brush_Edge_Highlight` to White and `Brush_Edge_Shadow` to Black. The flat themes set both to `{x:Null}`. |
| Sunken edges (TextBox, ComboBox, CheckBox, ColorPickerButton: `CL/TextBox.xaml:40,60`, `CL/ComboBox.xaml:32,56`, `CL/CheckBox.xaml:49,78`, `CL/ColorPickerButton.xaml:32,38`) | `Bevel="Sunken"` swaps the pair. |
| No hover on buttons, but a hover on menus | `Brush_Control_HoverOverlay` is Transparent on Classic; `Brush_Menu_HoverOverlay` is White at 0.3. |
| Press fill `Background_Low` at 1.0 (`CL/Button.xaml:50-51`) | `Brush_Control_PressedOverlay` on each palette. |
| ColorPickerButton inset 3 | The shared inset of 1 in phase 3b; the merged template keeps the modern value. The outer size is unchanged and is pinned by test. |
| ComboBox popup without the modern fixes | Takes the modern popup. This is an intended, listed Classic change. |
| AvalonDock color map copy | `_Dock_*` tokens. Only the theme file supplies values. |

The result is that `CL/` holds no `ControlTemplate`, and its palette moves into `classic.json`
(section 3.6). About 1,100 lines go: 691 template lines plus the 437-line dock copy.

### 3.3 Size invariants

These are written in phase 0, before anything changes. They run on the GPU-free path (offscreen
`RenderTargetBitmap`), as the CI memory requires.

- **Project:** new `Tests/DarkUI.WPF.Tests` (MSTest). It reuses the pattern of
  `Tests/TombLib.Workbench.Tests/Infrastructure/WpfTestHost.cs` and `ThemeTestKit.Render`.
- **Matrix:** 4 themes x every primitive and keyed variant x content variants (empty, the text "Ag",
  a 16 px icon, a 10 x 10 rectangle).
- **Pinned per cell:**
  - `DesiredSize`;
  - the size arranged in a fixed slot;
  - the content rectangle, found with `TranslatePoint` of the `ContentPresenter` or `PART_ContentHost`;
  - the effective `BorderThickness` and `Padding`.
  - These go to a golden `primitive-sizes.json`. A failing run writes the new table next to the old
    one.
  - The golden holds one value per cell for all four themes: a cell whose value differs between
    themes fails, because themes are colors only (O10). Today's known exception, the Classic color
    swatch inset, is listed in the phase 0 allow-list until phase 3b removes it. Any other
    difference between themes that phase 0 finds (the Classic template copies may hold some) joins
    that allow-list and takes the Dark value when 3a merges the templates.
  - **Phase 0 result: the cross-theme allow-list.** `PrimitiveSizeTests.AllowedThemeDifferences` holds
    24 metric cells that differ between the themes, in four groups. Each cell is pinned per theme in the
    golden (`themeSpecific`), and a cell that stops differing fails the test, so the list only shrinks.
    Every other measured cell is the same on all four themes. The Classic theme is the `WinRoomEdit`
    member of the `Theme` enum.

    | Cells | Dark, Black, Light | Classic | Cause | Removed by |
    |---|---|---|---|---|
    | `ColorPickerButton/Empty` `.border` and `.desired` | border 1, desired 2 x 24 | border 3, desired 1 x 24 | The Classic swatch inset (`CL/ColorPickerButton.xaml:20`) | 3b, with O10 |
    | `TextBox`, `TextBox.FlatDark`, `AutoCompleteBox` (its input), `NumericUpDown` (its input), each `.content` and `.desired` | content host 198 x 22 at 1,1; desired width 6 (20 with text) | content host 199 x 23; desired width 5 (19 with text); the NumericUpDown host is 180 x 21 at 2,2 | The Classic TextBox draws the sunken bevel as a border of 1,1,0,0 plus an overlay edge of 0,0,1,1, so the host is one pixel larger (`CL/TextBox.xaml:36-50`) | 3a (`BevelBorder` takes the Dark rectangle) |
    | `ComboBox` `.part-arrow` (4 content cells) | arrow glyph at x 186 | x 187 | The same 1,1,0,0 border in the Classic ComboBox toggle (`CL/ComboBox.xaml:27-34`) | 3a |
    | `ComboBox` `.popup` (4 content cells) | 200 wide, with the box width as its minimum | 8 to 34 wide, no minimum width | The Classic popup is the old template copy with its own padding (section 2.2) | 3a (the modern popup) |

    The title bar of `Window` (`Defaults.TitleBar_*`) is not measured here, because a window cannot be laid out
    without showing it; `metrics.json` pins those values, and a size golden of the window chrome belongs to
    phase 3d.
- **Metric snapshot:** every `Defaults` member and its value goes to `metrics.json`. Phase 2c then
  checks every `Metric_*` resource against it (section 3.9).
- **Primitives and the values they must keep** (from `DUI/Defaults.cs` and the style setters):

| Primitive | Pinned value | Source |
|---|---|---|
| Button, ToggleButton, TextBox, ComboBox, NumericUpDown, ProgressBar, ColorPickerButton, SearchableComboBox | Height 24 | `Defaults.cs:49`; `Button.xaml:12`, `ToggleButton.xaml:12`, `TextBox.xaml:12`, `ComboBox.xaml:66`, `NumericUpDown.xaml:88`, `ProgressBar.xaml:11`, `ColorPickerButton.xaml:12`, `SearchableComboBox.xaml:9` |
| Button padding | 6,3,6,3 | `Defaults.cs:50-51`, `Button.xaml:25-33` |
| `ButtonWithIconOnly` | MinWidth 24, padding 3 | `Button.xaml:116-117` |
| `ButtonFlatLargeIconOnly` | Height 40 | `Button.xaml:208` |
| Flat icon variants | Height 24 (literal) | `Button.xaml:217,223` |
| ComboBox arrow, NumericUpDown spinner | 17 | `Defaults.cs:70,125` |
| CheckBox and RadioButton box | 13 | `Defaults.cs:59` |
| MenuItem | 24 | `Defaults.cs:108`, `Menu.xaml:503` |
| ScrollBar | 17 | `Defaults.cs:153`, `ScrollViewer.xaml:275-277` |
| Title bar, title bar button | 30, 45 | `Defaults.cs:156-159` |
| TreeView indent | 19 | `Defaults.cs:149` |
| Font sizes | 11 default, 13 large | `Defaults.cs:15-16` |
| Plus: TabItem, SidebarTabItem, DataGrid row, cell and header, ListBoxItem, TreeViewItem, GroupBox and SectionGroupBox header, StatusBar, ToolBar button and toggle, ToolTip padding, popup content sizes | measured, then pinned | |

- **What consumers rely on** (the counts give priority, not exemptions):
  - Button `Width="80"` 86 times (TE 54, WT 29, ST 3);
  - Button `Height="22"` 16 times and `Padding="0"` 9 times, for example
    `TE/Features/Dialogs/AnimCommands/AnimCommandsEditorWindow.xaml:69-106`;
  - NumericUpDown widths 56, 64, 76;
  - C# copies of DarkUI metrics: `TE/.../NodeArgumentPanel.cs:18` (24), `TE/MainWindow.xaml.cs:62`
    (`DockCaptionHeight = 25`), and `:496` (`TabStripHeight = 22`).
- **Companion pixel tests** (`TemplatePixelTests`, goldens per theme). States that can be forced
  offscreen are covered: normal, disabled, checked, default, pressed (through the protected setter)
  and hover (by showing the named overlay part). They use text-free content.
  - Dark: tolerance 0. Dark must not change at all.
  - Light, Black and Classic: tolerance 0 too. Their goldens are regenerated only in the listed steps
    (phase 3a for Classic, phase 3b for all three), each with the diff images in the PR.
- **Dark A/B render.** Text rendering differs between machines, so goldens with text would be flaky.
  Instead, a gallery window (every primitive, state and new control, with text) is rendered under Dark
  twice in the same CI job: once from the phase 0 baseline commit and once from the change. The two
  must be byte-identical. This is the smoke-test harness pattern (baseline against patched build).
  - **How to run it (phase 0).** `./Tests/DarkUI.WPF.Tests/Scripts/Compare-DarkRender.ps1 -Baseline <commit>`
    creates a detached git worktree of the baseline commit, copies the gallery code of this tree into it
    (`Tools/DarkUiAbRender` and `Tests/DarkUI.WPF.Tests/Infrastructure`), builds `DarkUiAbRender.exe` there and
    in this tree, draws the gallery on both (`artifacts/ab/baseline/Dark.png` and `artifacts/ab/current/Dark.png`),
    compares the two files byte by byte, and removes the worktree. It exits with 1 on any difference. `-Baseline HEAD`
    compares the working tree with its last commit; `-Themes Dark,Black,Light,WinRoomEdit` draws more themes.
    CI runs it on pull requests against the base commit (`.github/workflows/job_build.yml`). The same gallery is
    `DarkAbRenderTests` in the test project, which proves it is repeatable in one process. Its mutation check: a
    changed button padding in the working tree makes the script report the difference and exit with 1.
- **Rule from phase 0 on:** a change that moves a size golden is rejected unless the owner approved
  that specific size change.

### 3.4 Generic controls to extract into DarkUI.WPF

| Control or style | Replaces (occurrences) | Size rule |
|---|---|---|
| `FlatButton`, `FlatToggleButton` (square, overlay states, checked look distinct from focus) | `WB/Theming/FlatControls.xaml:14-111` (24 uses: FindInFiles 10, Output 4, Problems 4, References 3, StringTable 2, `SS/StatusBar/StatusBarItems.cs:42`); `AnimationEditorWindow.xaml:52-60`; `MeshEditorWindow.xaml:30-39` | Height Auto (the status bar is 22, `SS/StatusBar/StatusBarView.xaml:8`). `ToolBar.ButtonStyleKey` stays 24. |
| `SearchBox` (TextBox + `WatermarkService` + optional clear and inline toggle slots) | `FindInFilesView.xaml:39-98`, `ScriptCatalogView.xaml:40-65`, `ProblemsView.xaml:58-63`, `SS/Features/Explorer/ExplorerView.xaml:19-25`, `SS/Features/Results/ResultTreeView.cs:51`, `StringTableEditorView.xaml:160-169`, `WB/Options/OptionsWindow.xaml:253-257`, `ContentBrowserView.xaml:214-258`, `TE/MainWindow.xaml:50-63`, `MeshEditorWindow.xaml:106-107`; the chrome of `CommandCenterBox.xaml` | Height 24, the same as TextBox |
| `EmptyState` | `ProblemsView.xaml:140-157`, `FindInFilesView.xaml:211-231`, `ReferencesView.xaml:62-72`, `ExplorerView.xaml:30-50`, `OutputView.xaml:72-92`, `ScriptCatalogView.xaml:126-171`, `SS/Features/Outline/OutlinePaneContributor.cs:24-34`, `SS/Workbench/Panes/PlaceholderPaneView.cs:20-28`, `TLW/CustomControls/WadTreeView.xaml:133-143`, `LuaPropertyGridControl.xaml:261-266`, `WB/Options/OptionsWindow.xaml:262-268` | n/a |
| `MutedText`, `CaptionText` TextBlock styles (`BasedOn` the implicit style) | the D15 and D16 sites | font 11 |
| `CountBadge` | `ResultStyles.xaml:33-41`; the counts in `ProblemsView.xaml:35,41,47`, `StringTableEditorView.xaml:124` | n/a. A badge may keep today's radius by the rule; square only if the owner asks. |
| `GroupHeader` (collapsible header band with chevron); a `SectionGroupBox` variant without a frame | `ResultStyles.xaml:15-96`; the D14 sites | the existing `SectionGroupBox` metrics; colors from `Color_Section_Header*` |
| `InfoBar` | `StringTableEditorView.xaml:71-91`; `TLW/PopUpInfo.cs:277-289` | n/a |
| `DialogFooter` | `TLW/Features/AnimatedTextures/InputDialog.xaml:24-38`, `TLW/Views/InputBoxWindow.xaml:39-58`, `WB/Options/OptionsWindow.xaml:217-232`, `TombIDE/TombIDE/Forms/EngineHelpWindow.xaml:130-140`, `AboutWindow.xaml:63-70` | Buttons stay Width 80 |
| Row hover and selected text in DarkUI ListBoxItem, TreeViewItem and DataGrid row | `ResultStyles.xaml:99-132` (`Studio_ResultListItem`); D19 | row heights pinned |
| Status backgrounds plus a `Validation.IsInvalid` style | `LevelSettingsWindow.xaml:31-89,103,136,143,633`, `KeyboardLayoutWindow.xaml:134-160`, `ST/MainWindow.xaml:153-154`, `TE/.../OperationDialogWindowViewModel.cs:48-50`, `WT/Controls/PanelTextureMap.cs:52` | n/a |
| `DataGridCellButton` | `KeyboardLayoutWindow.xaml:98,114`, `LevelSettingsWindow.xaml:544,709`, `StateChangesEditorWindow.xaml:198`, `ImportedGeometryWindow.xaml:139` | Height 20 (today's value) |
| Toolbar RadioButton that looks like a toggle | `TE/Features/Toolbar/ToolboxView.xaml:33-46` (DarkUI `RadioButton.xaml:115` is a plain circle) | 26 x 22 (today's value) |
| Bordered large icon button | `AnimationEditorWindow.xaml:76-95`, next to `ButtonFlatLargeIconOnly` | 28 x 33 (today's value) |
| `Brush_Checkerboard`, rubber-band selection brushes | `WT/.../SpriteSequenceEditorWindow.xaml:26-49` and `TLW/Controls/TextureMapBase.cs`; `ContentBrowserView.xaml:350-355`, `NodeEditorView.xaml:374-380` | n/a |
| A selected-tab key for `SidebarTabItemStyle` | removes the three `Brush_Selection` overrides (D8) | n/a |

Rules for every new control:
- Its user-visible text (empty-state messages, watermarks, the clear button's tool tip) comes from the
  caller or from `ILocalizationService` and `LocalizeExtension` (AGENTS.md, User Interface). DarkUI
  itself ships no English strings.
- Its state changes are trigger setters, never storyboards (section 3.10).
- It gets size and pixel goldens in the same PR.

Replace with what DarkUI already has (no new control):
- 4 hand-made color swatches become `ColorPickerButton`: `TE/.../OptionsWindow.xaml:90`,
  `WT/.../OptionsWindow.xaml:86`, `LevelSettingsWindow.xaml:754`, `ImportedGeometryWindow.xaml:85`.
- 11 unstyled side buttons become `ButtonWithIconOnly`: `AnimCommandsEditorWindow.xaml:69-110`,
  `StateChangesEditorWindow.xaml:82-120`.
- The hand-built toolbar menu becomes `DropDownButton` (`TE/Features/Toolbar/EditorToolbarView.xaml.cs:92-125`),
  if it works inside a ToolBar.
- The separator borders become a `Separator` in a ToolBar (`ToolBar.SeparatorStyleKey`):
  `AnimationEditorWindow.xaml:70`, `MeshEditorWindow.xaml:44`, `ToolboxView.xaml:48`.
- The image styles become `SmallImageIcon`: `AnimationEditorWindow.xaml:61`, `MeshEditorWindow.xaml:40`,
  `FunctionListWindow.xaml:21`.
- The hand-made status bars become the implicit `StatusBar`: `TE/Features/StatusBar/StatusBarView.xaml:12-35`,
  `AnimationEditorWindow.xaml:219`.

Moves into `TombLib.WPF`, not DarkUI:
- the options page templates (`TE/.../OptionsWindow.xaml:31-231` and `WT/.../OptionsWindow.xaml:31-123`);
- the two input dialogs, merged into one;
- the near-identical item and imported geometry browsers;
- the DarkUI style of the Toolkit color picker (section 3.11).

Library hygiene:
- delete `SpacingSetter`;
- drop the `SpacedGrid-WPF` package and move `GeometryIOSettingsWindow.xaml` to `DarkUI` `SpacedGrid`;
- keep the established radii of `Slider.xaml:31,52`, `ProgressBar.xaml:139` and the RadioButton
  circle (the rounded-corner rule in section 1).

### 3.5 VS Code theme mapping (scoped go)

**Architecture**

- DarkUI gains `ThemeManager.Apply(ThemeDefinition theme)`. A `ThemeDefinition` is the resolved token
  set of section 3.6. The four built-in themes are definitions, and a mapped VS Code theme is a
  definition built from a base definition plus the mapped overrides. DarkUI keeps no VS Code knowledge
  beyond its own file reader of section 3.6.
- A mapper next to the T31 loader, `TombLib/TombLib.Scripting.Wpf/Theming/`, which also holds
  `ScriptThemeCatalog.cs`, turns a theme from `ColorThemeReader` into overrides.
  - It reuses the catalog, the user themes folder and `HostedThemeRoots` (`TLW/Theming/HostedThemeRoots.cs`),
    which refreshes the hosted trees.
  - A user theme file may also carry a `darkui` section (section 3.6.2). Its tokens win over the map.
- Upstream change: a public `ColorTheme.WorkbenchColors`, the raw `colors` after resolving `include`
  (`dark_plus.json` has 0 own keys and includes `dark_vs.json`). The reader already builds this
  dictionary as the internal `ThemeDocument.Colors`.

**Map** (first VS Code key that is present wins; otherwise the fallback applies):

| Token | VS Code keys | Fallback |
|---|---|---|
| `Color_Surface` | `sideBar.background`, `panel.background`, `editor.background` | base theme of the kind |
| `Color_Surface_Alt` / `_Header` | `sideBarSectionHeader.background`, `editorGroupHeader.tabsBackground`, `keybindingTable.headerBackground` | base |
| `Color_Surface_Sunken` | `tab.inactiveBackground`, `statusBar.background` | base |
| `Color_Surface_Popup` | `menu.background`, `editorWidget.background`, `quickInput.background` | `Color_Surface` |
| `Color_Control` / `_Control_Default` | `button.secondaryBackground`, `dropdown.background` / `button.background` | base |
| `Color_Text_OnControl_Default` | `button.foreground` | base |
| `Color_Input` / `_Input_Border` | `input.background` / `input.border`, `contrastBorder` | base |
| `Color_Border` / `_Border_Subtle` | `panel.border`, `widget.border`, `contrastBorder` / `editorGroup.border` | base |
| `Color_Focus`, `Color_Accent` | `focusBorder`, `contrastActiveBorder` / `tab.activeBorderTop`, `activityBarBadge.background` | base |
| `Color_Selection` / `_Inactive` / `_Text_OnSelection` | `list.activeSelectionBackground` / `list.inactiveSelectionBackground` / `list.activeSelectionForeground` | base; the text is the better-contrast choice of black and white |
| `Brush_Overlay_Hover` / `_Pressed` / `_Checked` | `list.hoverBackground`, `toolbar.hoverBackground` / `toolbar.activeBackground` / `inputOption.activeBackground` | base (opacity kept) |
| `Color_Text` / `_Muted` / `_Disabled` | `foreground` / `descriptionForeground` / `disabledForeground` | base |
| `Color_Text_Error` / `_Warning` / `_Info` / `_Link` / `_Match` | `errorForeground` / `editorWarning.foreground` / `editorInfo.foreground` / `textLink.foreground` / `list.highlightForeground` | base |
| `Color_Status_*` | `inputValidation.errorBackground`, `inputValidation.warningBackground`, `inputValidation.infoBackground` | base |
| `Color_Tab_Selected` / `_Unselected` | `tab.activeBackground` / `tab.inactiveBackground` | base |
| `Color_TitleBar*` (if added, section 3.1) | `titleBar.activeBackground`, `titleBar.inactiveBackground`, `titleBar.activeForeground` | base |
| Scroll bar | `scrollbarSlider.background`, `.hoverBackground`, `.activeBackground` | base |
| `Color_Edge_*` | none (VS Code is flat) | `{x:Null}` |

**Rules**

- Fallback is the base DarkUI theme of the file's kind: Dark for `dark`, Light for `light` and
  `hcLight`, Black for `hc`. It is not derived color math. VS Code itself defaults every missing key
  per kind, and this keeps sparse themes predictable. The seven converted TombIDE themes have 5
  `colors` keys each, so their chrome stays on the base theme.
- An alpha color on an opaque surface is composed over its parent surface, which is the rule the
  reader already documents (`ColorTheme.cs:22-39`). Overlays keep their alpha.
- After mapping, the contrast pairs of section 3.1 are measured. A low pair keeps the theme's color:
  the theme author chose it (O3). The theme name, the key and the ratio go to the log as a warning and
  into the contrast report.
- Icon inversion follows the kind (`TLW/WPFInitializer.cs:66`).

**Out of scope:**
- sizes, padding and fonts;
- product icon themes;
- the Classic bevel;
- the WinForms shell of TombIDE (`TombIDE/TombIDE/TombIDE.csproj` uses WinForms; only the studio is
  WPF, hosted through `SS/Hosting/ScriptingStudioHost.cs`);
- the 3D viewport and the custom-drawn canvases (D17), until they read tokens.

Tomb Editor, WadTool and SoundTool are pure WPF (`UseWindowsForms` is off in their csproj files), so
they can take it after phase 6 has shipped (O2, decided).

**Risks:**
- low-contrast user themes: they are shown as the author made them, with a warning in the log;
- high-contrast themes expect visible `contrastBorder` everywhere, which is partly supported;
- the TombIDE WinForms chrome will not match the WPF studio while the mode is on, which is why it is
  opt-in.

**Size:** about 40 keys and one applier. The bundled set is 18 theme files under
`TombLib/TombLib.Scripting.Wpf/Themes/`, which the tests iterate.

### 3.6 Themes as data files

#### 3.6.1 Format: the options compared

| Criterion | XAML ResourceDictionary (today) | W3C Design Tokens format (DTCG) | **VS Code color theme JSON with a `darkui` section** |
|---|---|---|---|
| Status | WPF native | Community Group format, not a W3C Recommendation; no .NET or WPF tooling (Style Dictionary is a Node tool) | De facto standard for editor themes; a reader already exists (`LS/CodeKit/Themes/`) |
| Types and aliases | Typed (`Color`, `sys:Double`, `Thickness`); aliases through `DynamicResource` | Typed (`$type`), aliases (`{group.token}`), descriptions | Colors only in `colors`; the `darkui` section adds typed groups and DTCG-style `{Token}` aliases |
| Authoring and review | Verbose; 25 brushes repeated per palette; diffs mix markup and values | Compact | Compact JSONC with comments; VS Code edits it with color previews |
| User themes | Unsafe: loading user XAML with `XamlReader` runs arbitrary object graphs | Possible, but no user has such files | Users already have these files; one reader for built-in and user themes |
| Interop with phase 6 | None | None | The built-in file and a user VS Code theme have the same shape; phase 6 adds only the map |
| Designer and load cost | Best: BAML, designer support | Needs a generator anyway | Needs a generator (section 3.6.3) |

**Decision: VS Code color theme JSON (JSONC) is the source of truth for each theme**, with every
DarkUI token in a namespaced top-level `darkui` section. XAML stays the runtime form, generated from
the JSON. DTCG is not chosen: it brings a toolchain and no interop. Its alias syntax and `$description`
idea are borrowed inside the `darkui` section.

#### 3.6.2 File shape

```jsonc
// DUI/Themes/dark.json
{
  "$schema": "./darkui-theme.schema.json",
  "name": "DarkUI Dark",
  "type": "dark",              // "dark", "light", "hc" or "hcLight", as VS Code theme files use
  "colors": {},                // VS Code workbench keys; empty in the built-in files
  "darkui": {
    "version": 1,
    "colors": {
      "Color_Surface": "#3C3F41",
      "Color_Surface_Alt": "#393C3E",
      "Color_Accent": "{Color_Text_Info}"   // an alias, kept live for brightness
    },
    "overlays": { "Brush_Overlay_Hover": { "color": "#FFFFFF", "opacity": 0.15 } },
    "numbers":  { "Opacity_DisabledContent": 0.5, "Opacity_Icon": 1.0 },
    "flags":    { "Flag_MenuHeaderTextFollowsForeground": false },
    "nulls":    [ "Brush_Edge_Highlight", "Brush_Edge_Shadow" ],
    "legacy":   { "Legacy_Brush_Border_Low": "{Color_Surface_Sunken}" }
  }
}
```

- **Why a top-level section, not keys inside `colors`:** the CodeKit reader logs every unknown key in
  `colors` as ignored (`ThemeDocumentReader.cs:88`), and VS Code flags them as unknown color ids. The
  CodeKit reader skips unknown top-level members silently (`ThemeDocumentReader.cs:34-53`), and VS Code
  ignores them.
- **Groups by type:** `colors` (`#RRGGBB` or `#AARRGGBB`), `overlays` (color plus brush opacity),
  `numbers`, `flags`, `thicknesses`, `nulls`, and `legacy` (the per-palette quirks of section 3.1).
- **Aliases:** `"{Token}"` points at another token of the same file. It stays a live
  `DynamicResource` reference, so the Dark brightness option and a VS Code override reach every
  follower.
- **Built-in files are complete:** every token of the documented list has a value or an alias.
  `ThemeFileTests` enforce this. A user file may be sparse, and then the base theme of its `type`
  fills the gaps.
- **Schema:** `darkui-theme.schema.json` lists every token with its type and a description. It gives
  VS Code completion, and the tests validate against it.
- **License:** a theme derived from a third-party palette names it and its license in a `//` header,
  and the repository's third-party notices list it (Light and Black, section 3.7).

#### 3.6.3 Loading: build time or runtime

| Option | Designer | Startup cost | User themes | Build complexity | Verdict |
|---|---|---|---|---|---|
| Runtime only: embed the JSON, build the `ResourceDictionary` in code at startup | No colors in the designer unless a fallback dictionary exists | Small (4 files, about 150 keys, System.Text.Json) | Same path | None | Needed anyway for user themes; not enough alone because of the designer |
| Roslyn source generator | Same as runtime: generators emit C#, not XAML or BAML | Same as runtime | n/a | Medium | Rejected: no gain over runtime loading |
| MSBuild task that writes XAML into `obj/` before the markup compile | Yes | None (BAML) | n/a | High: the task assembly must build first and load in Visual Studio's .NET Framework MSBuild | Later option, if the committed file below becomes a burden |
| **Committed generated XAML plus a sync test** | Yes | None (BAML) | Runtime reader shares the code | Low | **Recommended** |

**Decision.**
- A small `DarkUI.WPF.Theming.ThemeFileReader` (System.Text.Json with comments and trailing commas,
  as the CodeKit reader does) parses a file into a `ThemeDefinition`.
- `ThemeXamlWriter` turns a definition into `DUI/Themes/Generated/<Name>Colors.g.xaml`, which carries an
  auto-generated header and is committed.
- `ThemeFileSyncTests` regenerates every file in memory and fails on any difference. With
  `DARKUI_REGENERATE=1` it rewrites the files instead.
- At runtime `ThemeManager` loads the generated BAML for the built-in themes. For a user theme it runs
  the same reader and builds the dictionary in code: frozen brushes, and live references for aliases.
- The brightness code moves from `DarkColors.xaml.cs` into `ThemeManager`. The generated Dark
  dictionary has no code-behind.

#### 3.6.4 The Dark theme file, and the WinForms DarkUI as its reference

The owner names the WinForms DarkUI colors (`WF/Config/Colors.cs:11-37`) as the reference for Dark.
They were compared with the WPF Dark palette (`DUI/Dictionaries/DarkColors.xaml`) and with the
brightness map (`DUI/Dictionaries/DarkColors.xaml.cs:21-39`).

**Base colors: identical.** Every WPF Dark surface, border, text and selection color is exactly a
WinForms color:

| WPF token | Value | WinForms color |
|---|---|---|
| `Color_Background` | `#3C3F41` | `GrayBackground` |
| `Color_Background_Alternative` | `#393C3E` | `HeaderBackground` |
| `Color_Background_Control`, `_TextControl` | `#45494A` | `LightBackground` |
| `Color_Background_Defaulted` | `#343942` | `DarkBlueBackground` |
| `Color_Background_Disabled` | `#525252` | `DarkGraySelection` |
| `Color_Background_High` | `#5F6566` | `LighterBackground` |
| `Color_Background_Low`, `_ColumnHeader`, `Color_Border_Low` | `#313335` | `MediumBackground` |
| `Color_Border`, `Color_Selection_LostFocus` | `#5C5C5C` | `GraySelection` (the WinForms control border, e.g. `WF/Controls/DarkButton.cs:366`) |
| `Color_Border_High` | `#B2B2B2` | `LightestBackground` |
| `Color_Highlight` | `#6897BB` | `BlueHighlight` |
| `Color_Selection` | `#4B6EAF` | `BlueSelection` |
| `Color_WindowBorder` | `#424D5F` | `BlueBackground` |
| `Color_Text` | `#DCDCDC` | `LightText` |

**Differences.** WPF draws states with overlays, while WinForms paints opaque state colors. The WPF
values are computed over the usual surface.

| What | WinForms | WPF today | Visible? |
|---|---|---|---|
| Button hover | `LighterBackground` `#5F6566` (`DarkButton.cs:368`) | White at 0.15 over `#45494A`, about `#616465` | No (2 units) |
| Button press | `DarkBackground` `#2B2B2B` (`DarkButton.cs:401`) | Black at 0.5 over `#45494A`, about `#222425` | Barely |
| Menu item hover | `GrayHighlight` `#7A8084` (`WF/Renderers/DarkMenuRenderer.cs:123`) | White at 0.15 over `#3C3F41`, about `#595C5E` | Yes: WPF is darker |
| Checked button or toggle | `HighlightFill` `#444368` with a `#6897BB` border (`DarkButton.cs:374,383`) | `Color_Selection` at 0.25 over `#45494A`, about `#465263` | Yes: blue-gray against violet-gray |
| Scroll thumb hover and drag | `#7A8084` and `ActiveControl` `#9FB2C4` (`WF/Controls/DarkScrollBar.cs:539-542`) | `#B2B2B2` for both (`DUI/Styles/ScrollViewer.xaml:109,113`) | Yes |
| Disabled text | `DisabledText` `#999999` | `#DCDCDC` at 0.5, about `#8C8E8E` on `#3C3F41` | Slightly |
| Muted text | none (WinForms uses `DisabledText`) | `#A9A9A9` | WPF only |
| Warning, error, info, match text | none | WPF-only colors | WPF only |
| Legacy key `HighlightFillColor` | `#444368` (computed) | `#454469` (`DarkColors.xaml:100`, 0 uses) | No; the key is deleted in 2a |

**Recommendation.**
- `dark.json` matches the WPF Dark palette exactly. That is what users see today, and the rule is that
  Dark does not change.
- The WinForms file stays the provenance reference: each base token's `$description` names its WinForms
  color.
- The visible state differences are decision O6. Adopting the WinForms state colors would be a
  deliberate Dark change, against the Dark rule, so the recommendation is no.

**One source of truth with the WinForms DarkUI: a parity test, not generated code.**
- WinForms computes every color from `DarkBase` and a multiplier table for the brightness option
  (`WF/Config/Colors.cs:62-93`). Its constants are therefore not free data, and generating them adds
  little.
- `WinFormsDarkParityTests` instead asserts that the 17 pairs of the brightness map are equal at
  brightness 1.0 to the values in `dark.json`, for both `WF/Config/Colors.cs` and its WPF copy
  `DUI/Config/Colors.cs`. Then a change to either side fails until both agree.
- Later, out of scope: the WPF copy could read `dark.json` plus the multiplier table.

#### 3.6.5 Contrast is a report

- One `ContrastReport` helper in the shared test kit collects every measured pair: name, theme,
  foreground, background and ratio. It writes `artifacts/contrast-report.md` and logs each pair below
  its target as a warning.
- Targets: 4.5:1 for body text, 3:1 for muted text and non-text indicators, and 7:1 for text on Black.
  They are guidance only (O3).
- Every existing contrast assertion moves to the report (section 3.1, Tests). No test fails on a ratio.
- What stays hard is defect detection, not contrast: a phantom key, a null brush, or a text token whose
  value equals its background token (`KeyExistenceTests`, `PaletteTokenTests`). These compare values,
  not ratios, and are bugs whatever the colors.

### 3.7 Light and Black, rebuilt

The owner discards today's Light and Black palettes. Both are rebuilt from established, permissively
licensed sources. Their goldens are regenerated once, deliberately, in phase 3b; their sizes cannot
change.

**Candidates considered**

| Candidate | License | For | Against | Verdict |
|---|---|---|---|---|
| VS Code Light Modern (`light_modern.json` in `microsoft/vscode`) | MIT | Current, tuned, neutral grays with one blue accent; users know it; matches the phase 6 `vs` fallback | Very light borders (`#E5E5E5`) | **Light** |
| Visual Studio 2022 Light | Proprietary product theme; no published license for its palette | Familiar to the developers | Not permissively licensed, so it cannot be copied | Rejected |
| VS Code Dark Modern | MIT | Modern | Dark already exists and must not change | Not used |
| VS Code Dark High Contrast | MIT | Accessible, recognized | Draws selection with outlines, which DarkUI templates do not have | **Black**, borders and focus only |
| A true-black OLED theme | own | Saves power on OLED | Nearly Dark with darker surfaces; little new value; pure-black surfaces with gray text smear on many panels | Rejected |

**Light: VS Code Light Modern.** Values marked LM are from `light_modern.json` (MIT, Copyright (c)
Microsoft Corporation). Values marked `vs` are the VS Code light defaults that Light Modern inherits;
check them against the file when the theme is written. Values marked "own" are this plan's.

| Token | Value | Source |
|---|---|---|
| `Color_Surface`, `_Tab_Unselected`, `_Surface_Header` | `#F8F8F8` | LM (`sideBar`, `panel`, `tab.inactiveBackground`) |
| `Color_Surface_Raised`, `_Surface_Popup`, `_Input`, `_Tab_Selected` | `#FFFFFF` | LM (`editor`, `menu`, `input.background`, `tab.activeBackground`) |
| `Color_Surface_Alt` | `#F3F3F3` | own (VS Code has no row striping) |
| `Color_Surface_Sunken` | `#EBEBEB` | own |
| `Color_Border` | `#E5E5E5` | LM (`panel.border`, `widget.border`) |
| `Color_Border_Strong`, `_Input_Border`, `_Window_Border` | `#CECECE` | LM (`input.border`, `menu.border`) |
| `Color_Control` | `#E5E5E5` | LM (`button.secondaryBackground`) |
| `Color_Control_Default`, `Color_Focus`, `Color_Accent`, `Color_Text_Info`, `Color_Text_Link` | `#005FB8` | LM (`button.background`, `focusBorder`, `textLink.foreground`) |
| `Color_Text_OnControl_Default` | `#FFFFFF` | LM (`button.foreground`) |
| `Color_Text` | `#3B3B3B` | LM (`foreground`) |
| `Color_Text_Muted` | `#6E6E6E` | own (4.8:1 on `#F8F8F8`) |
| `Color_Selection` / `_Text_OnSelection` | `#0060C0` / `#FFFFFF` | `vs` (`list.activeSelectionBackground`) |
| `Color_Selection_Inactive` | `#E4E6F1` | `vs` (`list.inactiveSelectionBackground`) |
| `Brush_Overlay_Hover` / `_Pressed` | Black at 0.06 / 0.12 | own; 0.06 over white gives `#F0F0F0`, the `vs` `list.hoverBackground` |
| `Brush_Overlay_Checked` | `#005FB8` at 0.25 | equals LM `inputOption.activeBackground` `#BED6ED` over white |
| `Color_Text_Error` / `_Warning` / `_Success` / `_Match` | `#C42B1C` / `#8A5A00` / `#2E7D32` / `#0066BF` | own, at least 4.5:1 on `#F8F8F8`; `_Match` is the `vs` `list.highlightForeground` |
| `Color_Status_Error` / `_Warning` / `_Success` / `_Info` | `#FDE7E9` / `#FFF4CE` / `#DFF6DD` / `#E5F1FB` | WinUI InfoBar severities (MIT); `_Info` own |
| `Brush_Edge_*` | null | flat |

**Black: a high-contrast theme.**
- Why high contrast, not OLED: it serves a real need (low vision, bright rooms), and it matches the
  phase 6 rule that maps VS Code `hc-black` themes onto Black. The editor packages also ship
  high-contrast variants.
- The `Theme.Black` enum value stays, so saved settings keep working. Only the display name changes,
  to "High Contrast" (O8).
- Sources: the border and focus colors are from VS Code Dark High Contrast (`hc_black.json`, MIT). The
  selection is the Windows 10 High Contrast Black convention: cyan with black text. The rest is own.

| Token | Value | Source and contrast on black |
|---|---|---|
| All surfaces, `Color_Control`, `_Input`, `_Control_Disabled` | `#000000` | VS Code HC `editor.background` |
| `Color_Border`, `_Input_Border`, `_Window_Border`, `_Text_Info` | `#6FC3DF` | VS Code HC `contrastBorder`; 10.5:1 |
| `Color_Border_Strong` | `#FFFFFF` | own |
| `Color_Focus`, `Color_Accent` | `#F38518` | VS Code HC `contrastActiveBorder` / `focusBorder`; 8.2:1 |
| `Color_Text` | `#FFFFFF` | 21:1 |
| `Color_Text_Muted` | `#D0D0D0` | own; 13.6:1 |
| `Opacity_DisabledContent` | 0.6 (white becomes `#999999`) | own; 7.4:1 |
| `Color_Selection` / `_Text_OnSelection` | `#1AEBFF` / `#000000` | Windows HC convention; 14.4:1 |
| `Color_Selection_Inactive` | `#333333` | own; white text 12.6:1 |
| `Brush_Overlay_Hover` / `_Pressed` | White at 0.25 / 0.35 | own; white text 10.4:1 / 7.0:1 |
| `Brush_Overlay_Checked` | `#1AEBFF` at 0.35 | own; white text 8.9:1 |
| `Color_Control_Default`, `_Tab_Selected` | `#1C3D5A` | own; white text 11.3:1 |
| `Color_Text_Error` / `_Warning` / `_Success` / `_Link` / `_Match` | `#F48771` / `#FFCC00` / `#89D185` / `#21A6FF` / `#FFFF00` | `_Error` VS Code HC `errorForeground`; the rest own; all above 7:1 |
| `Color_Status_Error` / `_Warning` / `_Success` / `_Info` | `#5A1D1D` / `#4D3800` / `#1E3A1E` / `#0E3A5C` | own; white text above 10:1 |
| `Brush_Edge_*` | null | flat |

Notes for both:
- Every border stays 1 px, so sizes cannot change. The default button is marked by color, not by a
  thicker border.
- Icon inversion follows the kind: Light dark icons, Black light icons.
- The bridge (`NickelonyThemeBridge`) maps the packages onto the same tokens, so the editor chrome
  follows. The Light and Black bridge goldens are regenerated with the palettes.

### 3.8 Classic tweak

The reference screenshot of the original editor was sampled pixel by pixel. What it shows:
- the surfaces are `#999999`;
- the buttons are surface gray with a 1 px white top-left edge and a black bottom-right edge;
- the selected buttons are black with white text;
- the content panels and text fields are white;
- the section header bands are `#646464` with the same raised bevel and black text;
- one button is a vivid magenta, `#C800C8` (plus or minus 2, from image compression).

Today's Classic already matches most of this. The surface `#989898` is one unit off, the button face
reads `Color_Background`, the edges are White and Black, `Color_Selection` is Black with White text,
the inputs are White, and `Color_Background_Defaulted` is `#646464`. The proposed tweaks are small, and
the two-tone `BevelBorder` design stays.

| # | Token | Today | Proposed | From the screenshot |
|---|---|---|---|---|
| C1 | `Color_Surface`, `Color_Surface_Alt` | `#989898`, `#989898` | `#999999`, `#999999` | measured surface gray |
| C2 | `Color_Section_Header` (SectionGroupBox header, `GroupHeader`), with a raised bevel | `#989898` (it reads `Background_Alternative`) with a `#888888` frame, so the band is invisible | `#646464` with White and Black edges | the header bands |
| C3 | `Color_Section_Header_Text` | Black | White | The screenshot uses black, which is 3.5:1 on `#646464`; white is 5.9:1. O9 can keep black instead. |
| C4 | `Brush_List_Background` (ListBox, TreeView, DataGrid body) and `Color_List_AltRow` | Transparent, so `#989898` shows; alternate rows `#989898`, so no striping | White; alternate rows White, still no striping | the white content panels |
| C5 | `Color_Accent` | none (`Brush_Accent` is a phantom key, D6) | `#C800C8`, used as a fill with black text (4.3:1) or with the black edge, never as text on gray (1.7:1) | the single vivid button |

Unchanged on purpose: `Color_Focus` `#333333` (4.4:1 on the surface), the menu hover (White at 0.3),
`Color_Text_Muted` `#303030`, the column header `#C0C0C0` (a recent contrast fix), and the press fill.

The tweaks land in phase 3b, after the template merge (3a), so the 3a Classic diff stays a pure
mechanism change.

### 3.9 Sizes and metrics: replacing `Defaults.cs`

**Options**

| Option | Type safety | Per-theme values | Consumer override | Runtime cost | Designer | Industry use | Verdict |
|---|---|---|---|---|---|---|---|
| Keep `Defaults.cs` with `{x:Static}` | Names checked at markup compile | No | No | Reflection at BAML load, once per use | Yes | Uncommon for WPF libraries | Keep only as a compatibility facade |
| **XAML metrics dictionary** (`sys:Double`, `Thickness`, `CornerRadius`, `GridLength`, font sizes as resources) | Keys checked by `KeyExistenceTests`; a missing `StaticResource` throws at load with the line | Yes, with `DynamicResource` where needed | Yes, merge a dictionary above | `StaticResource`: one lookup at load. `DynamicResource`: an expression per property per element | Yes | WPF UI, ModernWpf and WinUI (`ControlCornerRadius`, `TextControlThemePadding`, `ControlContentThemeFontSize`) | **Recommended** |
| Design tokens (DTCG) and a generator | Generated | Yes | Through the generated XAML | Same as XAML | Yes | Web-first | Rejected: a toolchain for static values that change rarely |
| C# constants only where compile-time is required | Compile time | No | No | None | n/a | Common for attribute arguments | Keep for the few C# uses only |

**Decision**
- **Source of truth:** `DUI/Themes/Metrics.xaml` holds every metric. Its key is `Metric_` plus today's
  `Defaults` member name, for example `Metric_InputControl_Height`, `Metric_SmallThicknessWidth` and
  `Metric_TreeView_Indentation`. The naming is mechanical, so the migration and its review are
  mechanical too.
- **Lookup:** use `StaticResource` for every metric. No metric differs per theme (themes are colors
  only), so the theme files hold no metrics, and a test fails if one appears in a theme file.
- **Load-order pitfall:** a `StaticResource` in one merged dictionary does not see a sibling merged
  dictionary while it loads. Each DarkUI style dictionary that uses a metric therefore merges
  `Metrics.xaml` itself. A test loads every style dictionary on its own to prove it, and phase 2c
  measures the startup cost before and after.
- **No custom markup extension.** `{StaticResource Metric_X}` is as short as `{dui:Metric X}`, every
  WPF developer and tool knows it, and the key tests already catch typos. A `{dui:Thickness 4,2}`
  extension would add nothing, because `Margin="4,2"` already parses through `ThicknessConverter`.
  Revisit only if typos appear in practice.
- **C#:**
  - `Defaults.CurrentTheme`, a mutable public field, becomes `ThemeManager.CurrentTheme`. A forwarding
    `Defaults.CurrentTheme` property stays until the alias release (O1).
  - The C# readers of sizes call `TryFindResource`, or use a `const` kept for a compile-time need. A
    test pins each such `const` to its resource.
- **Compatibility:** `Defaults` keeps every member, with the same values, until the alias release. The
  396 consumer `{x:Static}` uses keep working and are migrated in phase 4c with the other consumer
  work.
- **Trimming and NativeAOT** do not apply: WPF on .NET 8 supports neither, and `{x:Static}` uses
  reflection anyway.
- **Designer:** `Metrics.xaml` is merged by `Generic.xaml` and the theme root, so the designer resolves
  it like any DarkUI resource.

**Migration that keeps every size identical (phase 2c)**
1. Generate `Metrics.xaml` from `Defaults` (86 members) with a one-off script. `MetricParityTests`
   assert that each `Metric_*` resource equals its `Defaults` member and the phase 0 `metrics.json`.
2. Replace `{x:Static local:Defaults.X}` with `{StaticResource Metric_X}` inside DarkUI, one style file
   per commit (36 files, 668 uses). The size goldens and the Dark A/B render must be unchanged after
   each commit.
3. Move the literal sizes of section 2.2 (`Button.xaml:208,217,223`) onto metrics with today's values.
4. In phase 4c, migrate the 396 consumer uses. In the alias release, `Defaults` keeps only the members
   that C# needs at compile time.

### 3.10 No animations

**Rule.** The UI must not feel different after the modernization.
- No new storyboard, `*Animation`, `VisualTransition`, `PopupAnimation` other than `None`, or any
  color fade or transition.
- State changes stay instant trigger setters, as today.
- Existing animations stay exactly as they are.
- `AnimationScanTests` (phase 0) scans the XAML and C# of `DUI/`, `WB/`, `SS/`, `TLW/`, `TE/`, `WT/`
  and `ST/`. It fails on any match outside the allow-list below.

**Existing animations (the allow-list, unchanged):**

| # | Where | What | Note |
|---|---|---|---|
| 1 | `DUI/Styles/ProgressBar.xaml:76-87` and `:196-207` | The indeterminate progress bar: a scale and origin key-frame storyboard, repeated forever | Keep |
| 2 | `TE/Features/DockableViews/ContentBrowser/ContentBrowserView.xaml.cs:115-130` | The tile chosen for placement scales to 1.08 and fades to 0.4 over 0.25 s (QuadraticEase); `RestoreLastAnimation` clears it | Keep |
| 3 | `DUI/Styles/DataGrid.xaml:105-109`, `:217-221`, `:287-331` | Visual-state storyboards with discrete `ObjectAnimationUsingKeyFrames`: instant state changes, no visible motion | Removed 2026-12-06 (review 3, M1): the DataGrid, row and cell templates use triggers |
| 4 | `DUI/Styles/ComboBox.xaml:100`, `DUI/Styles/SearchableComboBox.xaml:43` | `PopupAnimation="Slide"`, dormant: WPF animates a popup only when `AllowsTransparency` is true, and both are false | Keep as is. A change that turns transparency on must set `PopupAnimation="None"` in the same edit; the scan checks the pair. |
| 5 | `DUI/Styles/Menu.xaml:264-265` | Sets `PopupAnimation="None"` while menus suspend popup animation; the menu popups set none | Keep |
| 6 | WPF's own ToolTip and ContextMenu popups | Can fade or slide with the Windows animation setting (`SystemParameters`), outside DarkUI's control | Keep; not touched |
| 7 | `TombIDE.Wpf/Views/SidebarView.xaml` | The Script tile of the sidebar pulses once (an accent overlay fades in and out over 1.2 s) when the Scripting Studio has new content, and keeps a dot until the page is opened; skipped when Windows has client area animation off | Added 2026-12-08 (round 4, F58, decision 93): the owner asked for the cue the WinForms TombIDE had |

The Nickelony packages (`LS/`) have no storyboard or animation code.

**Recommendation only (not a step):** the placement feedback (2) could respect the Windows "Show
animations" setting (`SystemParameters.ClientAreaAnimation`), as good practice for motion-sensitive
users. No other animation is recommended.

### 3.11 Color picker: the Toolkit control, DarkUI-styled (O5)

**Decision (O5).** The lookless Toolkit `ColorPicker.Wpf` (`LS/Toolkit/ColorPicker/`) replaces the
DarkUI `ColorPicker` UserControl (`DUI/CustomControls/ColorPicker.xaml`, 31 + 173 lines). DarkUI's
`ColorPickerButton` stays: it is a primitive with the Classic inset and 4 views use it.

**Style.**
- `TLW/Theming/ToolkitColorPickerStyle.xaml` maps the 31 Toolkit keys onto DarkUI tokens, as the
  bridge does for the other packages. It lives in TombLib.WPF, so DarkUI.WPF keeps no dependency on
  the packages.
- The fields use the DarkUI TextBox style, the swatches use `Brush_Border`, and the focus and
  selection use the DarkUI tokens.
- The `ColorSlider` thumb radius of 2 (`ColorSlider.xaml:29`) stays: the rule allows a slider radius.
- A coverage test like `ThemeBridgeCoverageTests` proves that every Toolkit key is mapped on all four
  themes.

**Features of the DarkUI picker, and of the window around it, that the Toolkit picker lacks.** These
are upstream items to add before the migration (phase 5):

| # | DarkUI today | Toolkit today | Upstream item |
|---|---|---|---|
| P1 | `SelectedColor` is a two-way `System.Windows.Media.Color` that updates live while the user drags (`DUI/CustomControls/ColorPicker.xaml.cs:13-15`), and the window binds it (`TLW/Features/ColorPicker/ColorPickerWindow.xaml:9`) | `Color` (`ArgbColor`) changes only on `Commit`; `LiveColor` is read-only (`ColorPicker.cs:107-132,155-163`) | A bindable live color: a `LiveColorChanged` event or a two-way `LiveColor` mode. The host adds an `ArgbColor` to `Color` converter. |
| P2 | R, G and B are DarkUI `NumericUpDown`s: spin buttons, mouse wheel and arrow-key steps, clamped to 0-255 (`ColorPicker.xaml:22-26`) | Plain `TextBox` parts `PART_RedField` and the others (`Themes/ColorPicker.xaml:144-178`) | Arrow-key and wheel steps on the channel fields, or field parts typed loosely enough for a template to supply a numeric up-down |
| P3 | The square, the hue slider and the fields are always visible | Shown only when `IsExpanded` is true | None: the host sets `IsExpanded="True"` |
| P4 | An explicit "Save custom color" button stores the color in the selected slot, and choosing a slot loads it (`TLW/.../ColorPickerViewModel.cs:27-43`) | An editable palette takes the live color on Ctrl and click or Ctrl and Enter (`ColorSwatchActionKind.Assign`) | A public method or command to assign the live color to a slot, so a host button can do it |
| P5 | The hex field accepts six digits with or without `#` and reverts invalid text on lost focus (`ColorPicker.xaml.cs:62-73`) | `ArgbColor.TryParse` with an `IsInvalid` error border | Check that six digits without `#` parse; the error border is better than a silent revert |
| P6 | A 190 px square with a 10 px ring marker (`ColorPicker.xaml:7-15`) | Template-defined | None: the DarkUI style sets the sizes |
| P7 | The custom slots persist through the TombLib configuration | `ColorPalette` plus a host save on `Changed` | None: the host wires `Changed` to its settings |

Where the Toolkit picker is ahead: alpha, intensity, recent colors, localizable `Labels`, automation
peers and keyboard handling on the square and the sliders.

**Migration (phase 4b, after P1, P2 and P4 ship upstream).**
- `ColorPickerWindow` hosts the Toolkit picker with `IsExpanded="True"` and `HasAlpha="False"`.
- Its labels come from `ILocalizationService`, and the custom slots become an editable `ColorPalette`.
- The window keeps its outer size: it is `SizeToContent="Height"`, so a size golden is added before the
  switch.
- Then the DarkUI `ColorPicker` is deleted.

### 3.12 Popup shadows (O4)

- The owner wants shadows: "too flat is not good either". The package popup shadows stay, and the
  shadow-off step is gone.
- DarkUI already draws a shadow on its menus, context menus, tool tips and the toolbar popups. These
  use a `DropShadowEffect` in a transparent 6 px margin (`DUI/Styles/Menu.xaml:239,474`,
  `ContextMenu.xaml:32`, `ToolTip.xaml:37`, `ToolBar.xaml:300,413`).
- Only the ComboBox, SearchableComboBox and AutoCompleteBox popups have none. They are opaque on
  purpose: transparency broke the wheel (commit `3e4346892`), and it would wake the dormant slide
  animation (section 3.10).

**Optional step, recommended only under these conditions:** give those three popups a subtle shadow
from the operating system, through the `CS_DROPSHADOW` class style on the popup window. That draws
outside the window, so the popup stays opaque, and its size and placement are unchanged.
- Do not use the transparent-margin pattern for them: it changes the popup window's size and the wheel
  behavior.
- Conditions: the size goldens (including popup content sizes) and a wheel test pass, and the owner
  accepts that the Dark popups gain a shadow. That is a Dark pixel change outside the popup, so it is
  approved and recorded as an exception to the Dark rule.

---

## 4. Phased plan

Sizes: S is up to 1 agent-day, M is 2 to 4 days, L is 1 to 2 weeks.

Consumer codes: TE is Tomb Editor, WT is WadTool, ST is SoundTool, IDE is TombIDE, PORT is the other
developers' WPF port of Tomb Editor.

Dependencies: 0 then 1 then 2a, 2b and 2c (2b and 2c can run in parallel after 2a), then 3a, then 3b
and 4 in parallel. Phase 5 runs alongside 4 after 2a. 4b's color picker migration waits for the
phase 5 picker items. Phase 6 needs 2b, and phase 7 comes last.

### Phase 0. Guard tests (before any change)

- [x] Create `Tests/DarkUI.WPF.Tests` (MSTest, net8.0-windows, GPU-free), add it to `Tomb Editor.sln`
      and CI.
- [x] `PrimitiveSizeTests`: the matrix and golden file of section 3.3, including popup content sizes.
- [x] `metrics.json`: every `Defaults` member and value.
- [x] `PaletteValueSnapshotTests`: every key and value per palette, including the brush-to-color
      bindings. Appendix B is the expected starting table.
- [x] `TemplatePixelTests`: forced states, text-free content, tolerance 0, per theme.
- [x] Dark A/B render job: the gallery window under Dark, baseline commit against change, byte-identical.
- [x] `KeyExistenceTests`: source scan of XAML and C#. It starts with an allow-list of the 5 phantom
      keys and 31 sites.
- [x] `OverlayUseTests`: source scan. It starts with an allow-list of the 4 sites. (This branch was cut
      after the white-hover fix, so the 4 sites already use `Workbench_FlatHoverBrush`. The list holds the one
      site that is left in the tree: the solid black press of the Command Center box,
      `CommandCenterBox.xaml:73`. The scan also covers `Color_HoveredHighlight` and `Color_PressedHighlight`.)
- [x] `AnimationScanTests`: source scan with the allow-list of section 3.10. (It reads `DUI/`, `TLW/`, `WB/`,
      `SS/` and the other `TombLib` projects, `TE/`, `WT/` and `ST/`; it finds only the three allowed files
      and the two dormant `PopupAnimation="Slide"`, and it fails on a transparent popup that animates.)
- [x] `ContrastReport` (section 3.6.5). Convert every contrast assertion listed in section 3.1 into a
      report entry. That includes the 44 pairs of `ThemeBridgeCoverageTests`; its coverage asserts stay
      hard. Retire `ThemeTestKit.MinimumContrast` as a gate in both test kits.

| | |
|---|---|
| Exit | All tests pass on HEAD in Debug and Release x64; the goldens are committed; a CI run without a GPU is green; the A/B job compares HEAD with itself byte-identically; `contrast-report.md` is produced and no test fails on a ratio. |
| Consumers | None changed. |
| Size | M |
| Model | Sonnet writes; Opus reviews the primitive and state list before the goldens are committed. |

#### Phase 0 result

The guard tests live in `Tests/DarkUI.WPF.Tests` (28 tests, about 6 seconds): they use DarkUI.WPF alone, run on one STA thread, never
show a window and draw with `RenderTargetBitmap` (the software rasterizer), so they need no GPU. A golden is
rewritten only with `DARKUI_REGENERATE=1`; a failing comparison writes what it measured to `artifacts/` and
prints the command to regenerate it. A failure message says that size goldens and Dark goldens change only
with the owner's approval.

| Test | What it pins | Committed file |
|---|---|---|
| `PrimitiveSizeTests` | for each primitive below, on all four themes: the desired size, the size in a slot of 200 x 100, the content rectangle, the effective border and padding, named parts and the popup content; one shared value per cell | `Goldens/primitive-sizes.json`: 45 primitives, 137 content cells, 752 metric cells; 24 of them differ in Classic (allow-list in section 3.3) |
| `DefaultsMetricsTests` | the 86 members of `Defaults` | `Goldens/metrics.json` |
| `PaletteValueSnapshotTests` | every color, brush, opacity, flag, drop shadow key and legacy key of each palette, and the color each brush reads; the golden matches appendix B (128 cells checked by script) | `Goldens/palette-values.json` |
| `TemplatePixelTests` | the pixels of every primitive in each state, text-free, at tolerance 0 | `Goldens/pixels/{Dark,Black,Light,WinRoomEdit}.png`, 123 cells each |
| `DarkAbRenderTests` | the gallery with text is repeatable; the comparison across two builds is the script of section 3.3 | none (rendered at run time) |
| `KeyExistenceTests` | every referenced `Brush_`, `Color_`, `Opacity_`, `Flag_`, `Metric_` and `DropShadow_` key, and the 21 legacy color names, exists on every theme | the allow-list in the test |
| `OverlayUseTests` | no overlay brush is painted without its opacity | the allow-list in the test (1 site) |
| `AnimationScanTests` | the animations of section 3.10 and no others | the allow-list in the test |
| `PaletteContrastReportTests` and the converted tests | contrast goes to `artifacts/contrast-report.md` (see below) | none |

**The primitive and state list that the goldens cover.** Content variants: empty, the text "Ag", a 16 px icon, a
10 x 10 rectangle, and for the icon-and-text variants an icon next to "Ag". The pixel goldens draw the empty and
rectangle contents only. States are forced on the element (the hover through `IsMouseOver`, the press through the
protected `IsPressed` setter, the focus through `IsFocused`, and so on), on the first item for the menus.

| Primitive (keyed variants after a dot) | Contents measured | Pixel states besides normal | Parts and popup measured |
|---|---|---|---|
| `Button` | 4 | hover, pressed, focused, disabled, default | |
| `Button.WithIconAndText`, `Button.FlatIconAndText` | 5 | hover, pressed, disabled | |
| `Button.WithIconOnly`, `.FlatIconOnly`, `.FlatLargeIconOnly`, `.ToolBar` | 4 | hover, pressed, disabled | |
| `ToggleButton` | 4 | hover, pressed, checked, disabled | |
| `ToggleButton.WithIconAndText` | 5 | hover, checked, disabled | |
| `ToggleButton.WithIconOnly`, `.ToolBar` | 4 | hover, checked, disabled | |
| `CheckBox`, `RadioButton` | 4 | hover, pressed, checked, focused, disabled | the box |
| `CheckBox.DataGrid` | empty | hover, checked, disabled | |
| `TextBox`, `TextBox.FlatDark` | empty, text | disabled | |
| `ComboBox` | 4 | disabled | the arrow, the popup |
| `SearchableComboBox`, `AutoCompleteBox` | empty, text | disabled | the popup |
| `NumericUpDown` | empty | hover and pressed on the up button, disabled | the up and down buttons |
| `ColorPickerButton` | empty | hover, focused, disabled | |
| `ProgressBar`, `ProgressBar.TombRaiderBar`, `Slider.Horizontal`, `Slider.Vertical` | empty | none (no state is drawn) | |
| `ScrollBar.Vertical`, `ScrollBar.Horizontal` | empty | disabled | |
| `ScrollViewer` | empty | none | |
| `Label`, `GroupBox`, `GroupBox.Section` | 4 | none | |
| `TextBlock` | empty, text | not drawn (text only) | |
| `TabControl`, `TabControl.Sidebar` | 4 | disabled | the tab item |
| `StatusBar` | 4 | none | the item |
| `ToolBar` | empty, icon, rectangle | disabled | the button |
| `ListBox` | 4 | selected, disabled | the item |
| `TreeView`, `TreeView.AlternatingUnstyled` | 4 | disabled | the item |
| `DataGrid` | empty, text | disabled | row, cell, header |
| `Menu` | 4 | hover, pressed, disabled | the item, the sub-menu popup |
| `ContextMenu` | 4 | hover, disabled | the item |
| `ToolTip` | 4 | none | |
| `GridSplitter` | empty | hover | |
| `DropDownButton` | 4 | hover, pressed, disabled | the popup |

Not covered, on purpose: the `Window` title bar (a window cannot be laid out without showing it; `metrics.json`
pins `Defaults.TitleBar_*`), the AvalonDock chrome (phase 3d), the indeterminate progress bar (it animates), the
text of a `NumericUpDown` (the pixel golden blanks it with a format of one space), and states that no template
draws (the hover and focus of text inputs and combo boxes, the hover of a slider).

**What phase 0 found** (each item is a decision or a later step; the first was fixed after the owner's approval):

| Finding | Where it goes |
|---|---|
| `Brush_Border_Focused` (3 sites: `ColorPickerButton.xaml` modern and Classic, `Menu.xaml`) and `Brush_Background_Pressed` (`Menu.xaml:106`) are phantom keys in DarkUI itself, which the audit missed. The focused `ColorPickerButton` therefore draws no focus border (its pixel cell is inert). | [x] Fixed with the owner's approval (2026-11-24): the focus border reads `Brush_FocusHighlight`, as the focused `Button` does, and the pressed menu scroll button reads `Brush_Background_Low`, the pressed fill of the flat buttons (`Brush_PressHighlight` is an overlay, so `OverlayUseTests` rejects it as a solid fill). The pixel goldens were regenerated on purpose, and only the `ColorPickerButton/Focused` cell changed, on all four themes. The four sites left the `KeyExistenceTests` allow-list. The pressed menu scroll button has no golden cell |
| The `AlternatingTreeView` of `EventSetEditorWindow` and `FunctionListWindow` has no `Style`, and an implicit `TreeView` style does not reach a derived type. It draws the system default; its disabled state is near white on Dark (`TreeView.AlternatingUnstyled` in the pixel golden). | Phase 4c (give it the style, as `WadTreeView` and `MeshEditorWindow` do by hand) |
| The audit counted 30 palette brushes and 87 `Defaults` members; the tests count 25 and 86. | Corrected in sections 2.2 and 3.9 |
| `Window` is not measured, so the title bar sizes are pinned only as `Defaults` values. | Phase 3d adds a size golden of the window chrome |
| The contrast pairs of `ThemeBridgeCoverageTests` keep the former level of 3:1 as their target; the bridge pairs of body text would be 4.5:1 by section 3.6.5. | Phase 2a sets each pair's target when it moves the bridge to semantic tokens |
| The existing CI test steps in `.github/workflows/job_build.yml` point at `TombLib/TombLib.Test` and `TombEditor.Tests`, which do not exist in this tree, and only the .NET 6 SDK is set up. The new `DarkUI.WPF.Tests` step and the pull request A/B step were added next to them with the correct path, and could not be run here. | The owner or the CI owner checks the workflow before it is relied on |

**The contrast report.** `Tests/Shared/ContrastReport.cs` is one helper, linked into `TombLib.Workbench.Tests`,
`TombIDE.ScriptingStudio.Tests` and `DarkUI.WPF.Tests`. A test records a pair with its ratio and its target (4.5:1,
3:1 or 7:1); a pair below its target is logged as a warning and never fails the test. Each test assembly writes
`artifacts/contrast-report/<assembly>.tsv` when its run ends, and the merged table is `artifacts/contrast-report.md`.
Every contrast assertion was converted: `PaletteTokenTests`, the 44 pairs and the flat hover pair of
`ThemeBridgeCoverageTests` (their coverage asserts stay hard), both `TextContrastTests`, `ThemeRenderTests`,
`WorkbenchThemeTests`, `ResultPanesPaletteTests`, `DataGridHeaderPaletteTests`, `OptionsTests`, `StatusBarTests`,
`HoverFillTests` and `VisualPassTests`. `ThemeTestKit.MinimumContrast` is deleted from both kits. What stays
hard is defect detection: a text token that equals its surface, a missing key, a null brush. `ColorContrastTests`
(the arithmetic) is unchanged.

### Phase 1. Defect fixes (no design change)

Start this after the parallel agent's fixes land: the white hovers (D1, D4), the breadcrumbs, the
lightbulb icon, the hover highlighting, the theme preview background and the close-tab prompt. Then
re-check D1 and D4.

- [x] Phantom keys go to existing tokens:
  - `Brush_Text_Low` to `Brush_Text_Muted`;
  - `Brush_BackgroundSlightlyDark` to `Brush_Background_Alternative`;
  - `Brush_Highlight` to `Brush_FocusHighlight`;
  - `Brush_Accent` to `Brush_Text_Info`;
  - `Brush_Error` to `Brush_Text_Error`.
  - The `KeyExistenceTests` allow-list is now empty.
  - Status: done, all 31 sites (Tomb Editor 5, WadTool 18, studio 4, Workbench options 4), each commit
    listing its visible consumer change. The last site was `SS/Features/FindInFiles/FindInFilesView.xaml:95`
    (`Brush_Accent`), which waited for the find widget work of the `Toolkit-preview.50` branch: the dot
    on the filter button of Find in Files, which showed when filters were active but painted nothing, now
    paints `Brush_Text_Info`. The scan found no new phantom key from the find widget. The four DarkUI phantom
    references that phase 0 found were fixed after the owner's approval (see "What phase 0 found").
- [x] Rounded primitives in the host go square: `FlatControls.xaml:21,54` and `CommandCenterBox.xaml:26`.
      The package radius keys keep their values: they round frames, badges and the selection, which
      the rounded-corner rule in section 1 allows. (Done. The two flat templates and the Command Center box
      lost their `CornerRadius="3"`; the border thickness, the padding and the box sizes did not change.)
- [x] `FlatControls.xaml`:
  - the checked look differs from focus;
  - the template reads `BorderThickness` and `Background`;
  - disabled uses `Opacity_DisabledContent`.
  - Done. The checked toggle takes the border of the DarkUI `ToggleButton` (`Brush_CheckedHighlight`) and
    keeps `Brush_FocusHighlight` for focus, so on Dark, Black and Classic the two borders differ. On Light the two
    tokens are the same color in the palette, as they are for the DarkUI `ToggleButton`, and a checked toggle
    differs from a focused one by its tint. The styles now set `BorderThickness` 1 and a transparent `BorderBrush`,
    and the template binds the thickness, the border brush and the background, so the sizes are unchanged.
    `FlatControlsTests` pins it.
- [x] Legacy-key readers go to tokens: `NodeEditorView.xaml.cs:91`, `BezierCurveEditor.cs:105-109`.
      `OperationDialogWindow.xaml:57` uses `Brush_Text`. (Done. The node editor canvas takes
      `Color_Background_Low`; the Bezier editor takes `Color_Background`, `Color_Border`,
      `Color_Background_Disabled`, `Color_Border_High` and `Color_Text_Muted`. Dark changes are in the commit messages.)
- Not in phase 1, listed for later: the three windows that override `Brush_Selection` as `#5C5C5C` (D8:
  `LevelSettingsWindow.xaml:29`, TE `OptionsWindow.xaml:28`, WT `OptionsWindow.xaml:28`) close in phase 4c with
  the sidebar tab key.
- [x] If the parallel fix did not cover it, the white hover sites use `Workbench_FlatHoverBrush`
      (`FlatControls.xaml:10`). The `OverlayUseTests` allow-list is now empty.
      (Done. The re-check after the find widget work found no white or solid hover: every hover fill of the
      studio and the Workbench is `Workbench_FlatHoverBrush`. The last entry of the allow-list, the solid
      black press of the Command Center box, is now an overlay rectangle that paints `Brush_PressHighlight` at
      `Opacity_PressedHighlight` between the frame and the content, as the pressRect of the DarkUI `Button`,
      and the allow-list is empty. `CommandCenterBoxChromeTests` pins the square frame, the overlay and its
      place under the content.)

| | |
|---|---|
| Exit | Both allow-lists are empty; the size goldens are unchanged; the DarkUI primitive goldens and the Dark A/B gallery are unchanged. These fixes change consumer views only, and each one is listed in its commit. |
| Consumers | IDE, TE, WT. Keep each PORT-touching diff small and separate. |
| Size | S to M |
| Model | Haiku for the key and radius replacements; Sonnet for FlatControls. |

**Phase 1 status: done (2026-11-24).** Every box above is ticked.
- Both allow-lists (`AllowedPhantoms`, `AllowedMisuse`) are empty.
- The size goldens and the DarkUI primitive pixel goldens are unchanged (`DarkUI.WPF.Tests` passes without a
  regenerated cell), and `Compare-DarkRender.ps1` against `b18e4a592` reports the Dark gallery byte-identical.
- The host changes were checked in the real TombIDE, before and after, in the states normal, hover, pressed,
  focused and checked: the Problems severity toggles and Group by file, a status bar button and the Command
  Center box. Only corners, the checked border color and the Command Center press changed.
- Not reachable in the real studio, and so checked only by the template tests: the disabled state of the flat
  buttons and toggles (none of the checked items could be disabled in a session), the Light and Classic palettes (TombIDE starts Dark).

### Phase 2a. Color token layer (no visual change)

- [ ] First, the overlay spike: render the hover, press and check overlays as element opacity and as
      `Brush.Opacity`, and compare at tolerance 0. Choose the overlay form from the result (section 3.1).
- [ ] Add the semantic tokens to the four palettes (section 3.1), each with today's value on its theme.
      Move every `Brush_*` into one shared `Dictionaries/Brushes.xaml`. Add `Dictionaries/Compat.xaml`
      with the old names.
- [ ] Add the overlay brushes. Keep `Brush_HoverHighlight` and `Brush_PressHighlight` as aliases, marked
      "overlay only" in a comment.
- [ ] Add the missing tokens: status backgrounds, list hover, disabled text, success text, link, accent,
      popup surface, section header, list background, sidebar tab selection.
- [ ] Delete the 21 legacy colors, the three Classic `Color_TitleBar_*` keys, and the duplicate
      `DropShadow_*` palette keys. The `Defaults` copies remain until 2c turns them into metrics.
- [ ] Move `NickelonyThemeBridge.xaml` to the semantic tokens. Update `PaletteTokenTests` and
      `ThemeBridgeCoverageTests` (section 3.1).

| | |
|---|---|
| Exit | The palette snapshot is byte-identical for every old key; the size goldens, the pixel goldens of all four themes and the Dark A/B gallery are unchanged; the consumers compile with no edit. |
| Consumers | All, invisibly. PORT keeps compiling against the old names. |
| Size | M |
| Model | Sonnet. Opus checkpoint review of the naming, the alias table and the snapshot diff. |

### Phase 2b. Theme files (no visual change)

- [ ] `ThemeFileReader`, `ThemeDefinition`, `ThemeXamlWriter` and `darkui-theme.schema.json` in DarkUI.WPF
      (section 3.6).
- [ ] Write `dark.json`, `light.json`, `black.json` and `classic.json` with today's values. Light and
      Black are rebuilt only in 3b. Generate the XAML, and switch `ThemeManager` to the generated
      dictionaries.
- [ ] Move the brightness code from `DarkColors.xaml.cs` into `ThemeManager`, and delete the
      hand-written palette files.
- [ ] Add `ThemeManager.CurrentTheme` and `ThemeManager.Apply(ThemeDefinition)`, and keep the
      `Apply(Theme)` overload.
- [ ] Tests: `ThemeFileTests` (complete, valid against the schema, aliases resolve, no cycles),
      `ThemeFileSyncTests`, `WinFormsDarkParityTests`, and a brightness test (brightness 0.7 gives the
      same tokens as today's code-behind).

| | |
|---|---|
| Exit | The palette snapshot is byte-identical; the pixel goldens of all four themes and the Dark A/B gallery are unchanged; the sync and parity tests pass; no hand-written palette XAML remains. |
| Consumers | None. |
| Size | M |
| Model | Sonnet. Opus review of the file format and the schema before the four files are written. |

### Phase 2c. Metrics (no visual change)

- [ ] Generate `DUI/Themes/Metrics.xaml` from `Defaults`, and add `MetricParityTests` (section 3.9).
- [ ] Migrate DarkUI's 36 style files from `{x:Static}` to `{StaticResource Metric_*}`, one file per
      commit, and merge `Metrics.xaml` where needed. Add the standalone-load test.
- [ ] Put the literal sizes of `Button.xaml:208,217,223` onto metrics with today's values.
- [ ] `Defaults.CurrentTheme` forwards to `ThemeManager.CurrentTheme`.
- [ ] Measure the startup time of Tomb Editor and TombIDE before and after (perf probe), and record it.

| | |
|---|---|
| Exit | The size goldens and `metrics.json` are unchanged; the Dark A/B gallery is unchanged; no `{x:Static ...Defaults.` remains inside DarkUI; startup is not slower by more than the measurement noise. |
| Consumers | None (they keep `{x:Static}` until 4c). |
| Size | M |
| Model | Haiku for the mechanical replacement, file by file; Sonnet for the dictionary and the tests. |

### Phase 3a. One template per primitive (two-tone)

- [ ] `DUI/Controls/BevelBorder.cs`, with unit tests:
  - measure equals `Border` for thickness 0 to 3, with and without padding;
  - pixels equal `Border` when both brushes are null;
  - pixels equal today's stacked Borders on Classic.
- [ ] Palette keys `Brush_Edge_Highlight` and `Brush_Edge_Shadow` (null on flat), the control overlay
      brushes, all in the theme files. No metric goes into a theme file.
- [ ] Merge the six Classic templates into `DUI/Styles/*` and delete them. The Classic theme then
      loads only its generated palette.
- [ ] Move the Classic AvalonDock block (`CL/ClassicColors.xaml:120-557`) onto `_Dock_*` tokens read by
      `Styles/AvalonDock/Theme.xaml`.
- [ ] Re-baseline the intended Classic changes, as a list:
  - the ComboBox keyboard and wheel fixes;
  - the flat button variants and `DataGridCheckBoxStyle` gain the bevel.
- [ ] Optional (O4): the OS shadow on the three combo popups (section 3.12), only under its conditions.

| | |
|---|---|
| Exit | Size goldens unchanged on all four themes; Dark, Black and Light pixel goldens and the Dark A/B gallery unchanged; Classic pixels unchanged except the list; no `ControlTemplate` under `CL/`. |
| Consumers | Everyone on Classic (TE through `Configuration.UI_WpfTheme`, `TE/Configuration.cs:206`). PORT benefits: `StaticResource` captures no longer differ per theme. |
| Size | M |
| Model | Sonnet. Opus checkpoint on the Classic pixel diff. |

### Phase 3b. New Light and Black, and the Classic tweak

- [ ] `light.json` on VS Code Light Modern (section 3.7), with the license header and the
      third-party notice. Check the `vs` defaults against the file.
- [ ] `black.json` as High Contrast (section 3.7). The display name changes; the enum stays.
- [ ] `classic.json` tweaks C1 to C5 (section 3.8), as decided in O9.
- [ ] The Classic color swatch inset becomes the shared value 1, so no metric differs per theme.
- [ ] The section header, list background and accent tokens are read by `SectionGroupBox`, ListBox,
      TreeView, DataGrid and the D6 dots. Their Dark values equal today's, so Dark does not move.
- [ ] Regenerate the Light, Black and Classic pixel goldens and the bridge goldens, and attach the
      before and after images to the PR.
- [ ] Publish `contrast-report.md` for the new palettes in the PR.

| | |
|---|---|
| Exit | The one shared size golden set is unchanged on all four themes; the Dark pixel goldens and the Dark A/B gallery unchanged; the Light, Black and Classic goldens regenerated in this phase only, with images in the PR; the owner has looked at the images. |
| Consumers | Everyone on Light, Black or Classic. |
| Size | M |
| Model | Opus for the palettes and the review; Sonnet for the wiring. |

### Phase 3c. Dark color refinement (deliberate, subtle)

The owner (2026-11-24): the original DarkUI theme was not the prettiest, but it became iconic. Some
color improvement is welcome; nothing strikingly different. WinForms parity is not the goal; the
best look is.

- [ ] Propose a short list of Dark color tweaks with today's and the proposed hex values, each with
      its reason: for example, the hover, checked and scroll thumb states (where the WinForms values
      of section 3.6.4 may look better), muted text, borders, and the selection.
- [ ] Keep every change small: the same hue family and a similar lightness. Render the same
      before / after gallery as phase 0 side by side, for the owner to judge.
- [ ] Apply only the tweaks the owner approves to `dark.json`, regenerate the Dark pixel goldens
      once, and attach the before and after images to the PR.
- [ ] Update the WinForms parity test to the approved values, or record which WinForms values stay
      different.

| | |
|---|---|
| Exit | The owner approved the tweaks from the images; Dark goldens regenerated in this phase only; the size goldens unchanged. |
| Consumers | Everyone on Dark: Tomb Editor, WadTool, SoundTool, TombIDE. |
| Size | S |
| Model | Opus for the proposal; Haiku to apply and regenerate. |

### Phase 3d. Chrome layout refinement (non-primitives, owner-approved)

The owner (2026-11-24): primitives keep their sizes, but non-primitive chrome may be improved. The
biggest room is the AvalonDock pane headers: they do not look great and their icons look cut off. A
header may grow by a few pixels if that balances it, but not by many. The SearchableComboBox popup is
fine today and may be refined too.

- [ ] **AvalonDock pane headers** (`DUI/Styles/AvalonDock/Theme.xaml`: the anchorable title bar, the
      tool tabs at the bottom, the document tab headers, and the auto-hide tabs):
  - find why the icons clip: the icon size against the header height, `Stretch`, the margins, the
    clip of the header grid, or DPI rounding. Pin the cause with a test that the icon's rendered
    bounds sit inside the header at 100, 150 and 200 percent;
  - propose a balanced header: padding, the icon to title gap, the title baseline, the close and pin
    buttons' hit area, and the height. A growth of 2 to 4 pixels at most, chosen by look;
  - render the before and after headers on all four themes, side by side, for the owner;
  - apply only what the owner approves, and regenerate only the header cells of the size golden and
    their pixel goldens.
- [ ] **Popups**, such as the SearchableComboBox list and the ComboBox and ContextMenu popups: list
      what could look better (padding, item height, the search box spacing, the maximum height), with
      before and after images. Apply only what the owner approves.
- [ ] TombIDE's docking layout and Tomb Editor's dock sizes are checked after a header height
      change: saved layouts still load, and no pane loses a row of content it showed before.

| | |
|---|---|
| Exit | The owner approved each change from images; header icons no longer clip at 100, 150 and 200 percent; primitive size goldens unchanged; changed chrome cells identical on every theme. |
| Consumers | Every docked window: Tomb Editor, TombIDE, WadTool and SoundTool where they dock. |
| Size | M |
| Model | Opus for the proposal and the review; Sonnet to apply. |

### Phase 4. Generic controls and consumer migration

- [ ] **Combo box wheel on hover becomes DarkUI behavior** (added 2026-11-25, after the NEW-WPF merge).
      NEW-WPF added `TombLib.WPF/ComboBoxWheelHandler`: a class handler, installed app-wide by
      `WPFInitializer`, that steps a closed combo box through its items with the wheel on hover, with an
      attached `IsEnabled` opt-out (the node editor combos use it). It reaches every `ComboBox` of the
      process, including the non-DarkUI ones of the Nickelony packages (the find bar scope list). Move it
      to DarkUI.WPF as an attached property, set to on by the DarkUI `ComboBox` and `SearchableComboBox`
      styles and turned off per control by a local value, so the behavior belongs to the DarkUI control.
      Keep the current rule (closed combo only; an open list scrolls normally). Owner question: a combo
      inside a scrolling panel takes the wheel, so the panel stops scrolling under the cursor. Keep that,
      or step only when the combo has focus?
- [ ] **4a, IDE and Workbench.** Closes D1 (restyle), D3, D4, D5, D13 (host side), D15 (IDE sites),
      D19 and D20.
  - Add `FlatButton` and `FlatToggleButton`, `SearchBox`, `EmptyState`, `MutedText` and `CaptionText`,
    `CountBadge`, `GroupHeader`, and the row hover and selected text in ListBoxItem, TreeViewItem and
    DataGrid (section 3.4).
  - Migrate `SS/` and `WB/`, then delete `WB/Theming/FlatControls.xaml` and `Studio_ResultListItem`.
  - Restyle `CommandCenterBox` with the SearchBox chrome.
- [ ] **4a, Script Catalog polish (D19, D20).**
  - `DataGridDetails.xaml`:
    - left edge at 6 px;
    - spacing symmetric with the rows;
    - one font family and size;
    - a read-only value with `Height` Auto;
    - shared column widths (`Grid.IsSharedSizeScope` with `SharedSizeGroup`);
    - the selected-row foreground.
  - The pane uses `SearchBox`, the flat buttons with SVG icons, and one margin set.
- [ ] **4b, TombLib.WPF.** Closes D14 (LuaPropertyGridControl) and D17 (TLW sites).
  - `InfoBar`, `DialogFooter`, and one input dialog.
  - `LuaPropertyGridControl` moves to `SectionGroupBox`.
  - `AboutWindow` and `TriggerParameterView` lose their literals; `AnimationTrackBar` and `PopUpInfo`
    use tokens.
  - `GeometryIOSettingsWindow` moves to the DarkUI `SpacedGrid`, and the `SpacedGrid-WPF` package is
    dropped.
  - Color picker (section 3.11), after the phase 5 picker items ship: the DarkUI style of the Toolkit
    picker with its coverage test, a size golden of `ColorPickerWindow`, the window migration, and the
    deletion of the DarkUI `ColorPicker`.
- [ ] **4c, TE, WT and ST**, in small PRs agreed with the PORT developers, done last. Closes D8, D9,
      D14, D15, D16 and D17 (TE and WT sites).
  - the status backgrounds and `Validation.IsInvalid`;
  - `DataGridCellButton`, the toolbar RadioButton, the large icon button, the checkerboard and
    rubber-band brushes;
  - the sidebar tab key, which removes D8;
  - the replace-with-existing list of section 3.4;
  - the options page templates, and the item and imported geometry browsers, move into `TombLib.WPF`;
  - the flyby timeline and Bezier editor use tokens;
  - the 396 consumer `{x:Static Defaults.*}` uses move to `{StaticResource Metric_*}`.
- [ ] New controls get their own size and pixel goldens.
- [ ] Scans:
  - no non-zero `CornerRadius` in a template or style whose target is a primitive (Button,
    ToggleButton, RepeatButton, TextBox, PasswordBox, ComboBox, CheckBox, ScrollBar and its thumb),
    outside an allow-list with reasons. Frames, badges, tiles, sliders and popups are not scanned;
  - no local `ControlTemplate` for a primitive in consumer projects outside an allow-list with
    reasons.

| | |
|---|---|
| Exit | Existing primitive size goldens unchanged; existing Dark pixel goldens and the Dark A/B gallery unchanged; the scans pass; the D-items named for each sub-phase are closed; the color picker window keeps its size golden. |
| Consumers | IDE (4a), all tools through TombLib.WPF (4b), TE, WT, ST and PORT (4c). |
| Size | L (4a M, 4b M, 4c M) |
| Model | Sonnet. Haiku for the mechanical swaps (watermarks, muted text, `BasedOn`, side buttons, metric keys). Opus checkpoint after 4a. |

### Phase 5. Upstream package fixes (alongside phase 4, after phase 2a)

- [x] Find bar part (2026-11-24, owner feedback 3): its buttons, switches, boxes and list are square and its inner styles are the keys `FindBarButtonStyle`, `FindBarToggleButtonStyle`, `FindBarInputStyle`, `FindBarComboBoxStyle` and `FindBarSplitButtonStyle`, which the bridge maps to DarkUI: package `08fb37945`, `9df64bafd`, `2937bb3d8`, `08240ae2a`, host `ca15c8e41`.
- [ ] QuickPick:
  - a `QuickPickBoxCornerRadius` key in place of the literal (`QuickPickBox.xaml:120`), keeping
    today's radius of 6 as its default: a popup frame may be rounded;
  - shadow and width keys (`:119-131`), with today's shadow as the default (O4);
  - `SearchBoxStyle` and `RowStyle` keys, applied only when they resolve, the MessageBox pattern
    (`LS/Toolkit/MessageBox/.../MessageBoxPromptInput.cs:63-80`);
  - drop the local values on `PART_Input` (`:145-153`);
  - a row hover key.
- [ ] Square the primitives of D11: the find bar buttons and input (`FindBar.xaml:85,149,238,275`),
      the ChangeReviewPanel buttons (`:45`) and the editor scroll thumb (`EditorSurface.xaml:64`). Turn
      the remaining literal radii into keys with today's values as defaults, and make the inline code
      radius (`MarkdownLayout.cs:13`) configurable. Frame, badge and selection radii keep their values.
- [ ] Expose the inner styles as keys (D12), and give the dock pane menu button its own key
      (`EditorDock.xaml:46`).
- [ ] Add the hover keys (D13), and a pressed key for ChangeReviewPanel, which reuses hover today.
- [ ] Make `ColorTheme.WorkbenchColors` public (for phase 6).
- [ ] Toolkit color picker items P1, P2 and P4, and the P5 check (section 3.11). The migration in 4b
      waits for them.
- [ ] Host:
  - adopt the new preview;
  - the bridge maps the new keys to tokens and gives the find bar the DarkUI `FlatButton` and
    `SearchBox` styles through the new keys;
  - extend the coverage tests.

| | |
|---|---|
| Exit | No package primitive (button, input, scroll thumb) has a non-zero radius; frames, badges and the selection keep theirs; the package shadows are unchanged; bridge coverage and renders pass on four themes; P1, P2 and P4 are released in a package version the host references. |
| Consumers | IDE now; TE later through Workbench; TLW for the color picker. |
| Size | M upstream, S host |
| Model | Sonnet. Opus review of the public key additions (API surface). |

### Phase 6. VS Code color themes for the chrome (opt-in)

- [ ] Add icon inversion by kind.
- [ ] Add the mapper of section 3.5, next to `ScriptThemeCatalog`. It builds a `ThemeDefinition` from
      the base theme of the kind, the mapped keys and an optional `darkui` section.
- [ ] Add a TombIDE option "Also color the window" under Options, Editor, Theme. Default off. Its
      label is localized.
- [ ] Tests:
  - all 18 bundled theme files map, and their contrast pairs go to the report;
  - a sparse theme yields exactly the base theme chrome;
  - a `darkui` section wins over the map;
  - the size goldens are unchanged under a mapped theme;
  - a runtime switch reaches hosted roots (`HostedThemeRootsTests`);
  - with the option off, the Dark A/B gallery is unchanged.

| | |
|---|---|
| Exit | All tests pass; in the real TombIDE the opt-in switches a dark and a light bundled theme and back, shown by PrintWindow captures attached to the PR. |
| Consumers | IDE (opt-in). TE, WT and ST only after this phase has shipped (O2). |
| Size | M |
| Model | Sonnet. Opus checkpoint. |

### Phase 7. Cleanup and lock-in

- [ ] Alias release (O1), after the WPF port has merged: remove `Compat.xaml`, the `Legacy_` tokens,
      and every `Defaults` member that is not a compile-time `const`, in one breaking release with
      release notes. Until then a scan lists the remaining uses of old names.
- [ ] Turn the scans into permanent tests:
  - radius;
  - literal colors in templates (with an allow-list for functional gradients:
    `DUI/CustomControls/ColorPicker.xaml` until 4b deletes it, the Toolkit picker gradients, the
    window close red `DUI/Styles/Window.xaml:251-262`);
  - overlay misuse;
  - keyed TextBlock styles without `BasedOn`;
  - animations (already permanent from phase 0).
- [ ] `DarkUI.WPF.Demo` uses `ThemeManager.Apply` and offers all four themes. It shows every primitive
      and every new control, and becomes the visual review page and the A/B gallery source.
- [ ] Delete `SpacingSetter`.

| | |
|---|---|
| Exit | The scans run in CI as tests; a demo smoke test opens every page under all four themes with no binding error in the trace; after the alias release, no old key name resolves. |
| Consumers | All. |
| Size | S |
| Model | Haiku for the scans and the demo; Opus final review. |

---

## 5. Risks and decisions

**Risks**

| Risk | Mitigation |
|---|---|
| A per-palette quirk is reproduced wrongly by an alias | Byte-identical palette snapshot, plus pixel goldens (phase 0) |
| Baked overlay opacity rounds one unit differently on Dark | The phase 2a spike decides the form at tolerance 0 before any template changes |
| The generated XAML and the JSON drift | `ThemeFileSyncTests` fail on any difference |
| `StaticResource` metrics fail to resolve in a merged dictionary | Each style file merges `Metrics.xaml`; the standalone-load test; startup measured |
| Phase 4c collides with the PORT branches | Do 4c last, in small PRs, with the aliases kept and the PORT developers agreeing the order |
| Pixel goldens depend on the machine (font rasterization) | Text-free content for the goldens; text only in the size tests and the same-job Dark A/B render |
| Overlap with the parallel agent's fixes (D1, D4, breadcrumbs, popups) | Phase 1 starts after they land, and re-checks those items |
| A Light Modern value is misremembered | Phase 3b checks every LM and `vs` value against the MIT source file |
| Turning on popup transparency wakes the dormant slide animation | The animation scan checks the pair (section 3.10) |
| The Toolkit picker gaps are not closed upstream in time | The 4b migration waits; the DarkUI picker stays until then |
| VS Code mode: low-contrast themes, and TombIDE's WinForms chrome does not follow | Shown as authored, with a log warning and the report; opt-in only |

**Decided by the owner (2026-11-24)**

| # | Decision |
|---|---|
| O1 | Keep the old key aliases until the WPF port has merged, then remove them in one breaking release. |
| O2 | VS Code chrome theming is a TombIDE opt-in first. Extend it to Tomb Editor, WadTool and SoundTool only after phase 6 has shipped. |
| O3 | Contrast standards are a suggestion, never a blocker. Contrast checks become reports or warnings; size goldens stay a hard gate. |
| O4 | Shadows are fine. Keep the package popup shadows, with no shadow-off step. A matching subtle shadow on DarkUI's own popups is optional, and only if sizes and layout do not change. |
| O5 | The Toolkit `ColorPicker.Wpf` gets a DarkUI style and replaces the DarkUI color picker after its missing features are added upstream. |

| O6 | Do not adopt the WinForms state colors as a parity step; Dark stays pixel-identical through the refactor. WinForms parity is not a goal: phase 3c refines Dark's colors subtly, by look, and may take a WinForms value where it looks better. |
| O7 | Light is rebuilt on VS Code Light Modern. |
| O8 | Black becomes High Contrast, with that display name and the same enum value. |
| O9 | Classic takes tweaks C1 to C5, with white header text (C3). |
| O10 | Themes are colors only: layout is identical on every theme, with one shared size golden set. The Classic swatch inset becomes the shared value. |
| O11 | Primitives keep their sizes; non-primitive chrome may be refined in phase 3d. The AvalonDock pane headers may grow by a few pixels to look balanced and stop clipping their icons, but not by many. |

**Open decisions**

- The optional subtle shadow on DarkUI's own popups (section 3.12) changes Dark pixels outside the
  popup. It needs the owner's explicit yes before it is done; it belongs in phase 3c if approved.
- The phase 3c Dark tweaks, when they are proposed.

**Decided here, by best practice**

| Decision | Reason |
|---|---|
| Fix the phantom keys at their call sites, not with aliases | Their current look (null brush) is a bug. |
| Classic takes the modern ComboBox fixes and the beveled variants | They are bug fixes, and they remove the fork. |
| Use `BevelBorder` (option B) | Sizes are identical by construction, pixels are exact, and there is one template. |
| Opaque semantic tokens, with translucent overlay brushes that carry their own opacity | Pixel-identical to today (proven in 2a), and a direct use can no longer paint a white block. |
| No base color ramp | Four hand-tuned palettes gain nothing from a third layer. |
| VS Code theme JSON with a `darkui` section, generated XAML committed | One format for built-in and user themes, designer support, and no build task. |
| Dark matches the WPF values; WinForms is tied by a parity test | The Dark rule; generating WinForms code would fight its brightness math. |
| Metrics as a XAML dictionary with `StaticResource`, no custom markup extension | Industry standard and overridable; one set for every theme; an extension adds nothing measurable. |
| No new animations, with a scan test | The owner's rule: the UI must not feel different. |
| Generic controls go into DarkUI.WPF; app-specific shared views and package styles go into TombLib.WPF | This follows AGENTS.md (User Interface and Code Organization) and keeps DarkUI free of package dependencies. |
| Square only the primitives that are square elsewhere; keep frames, badges, tiles, the selection and the established DarkUI radii | The owner's rule (2026-11-24): roundness is fine, a primitive suddenly turning round is not. |
| Size goldens and the Dark pixel rule are hard gates | The owner's hard requirements. |

---

## 6. Second review (2026-11-24)

What changed, and why.

**Fixes to the first version**

| Change | Why |
|---|---|
| Pixel tolerance 1 became 0, plus a same-job Dark A/B render with text | Tolerance 1 could hide a Dark change, against the new Dark rule; the A/B render covers text without machine drift. |
| Overlay opacity goes on `Brush.Opacity`, decided by a 2a spike | A byte alpha can round differently from element opacity and move Dark pixels. |
| The `Color_TitleBar*` contradiction resolved | Phase 2 both deleted the Classic title bar keys and added title bar tokens with no consumer. They are now added only when the window template reads them. |
| Missing steps added: dropping `SpacedGrid-WPF`, moving the item and geometry browsers, moving the consumer `{x:Static}` uses | Section 3.4 named them, but no phase had a checkbox. |
| Each sub-phase of phase 4 names the D-items it closes | "The D-list items are closed" was not testable. |
| Phase 7 and phase 6 exits made testable | "The demo covers everything" became a smoke test with no binding errors; the PrintWindow captures go into the PR. |
| Appendix A.5: the selection, drag preview and chat radii are kept, not zeroed | The old verdict "U default 0" contradicted the owner's rounded-corner rule and D10. |
| D5 and D9 no longer count rounded badges or tiles as drift | Same rule. |
| `ColorTheme` raw colors: a small public addition | The reader already merges them internally (`ThemeDocument.Colors`). |
| Localization and animation rules for new controls | AGENTS.md requires `ILocalizationService` for user-visible text; the new animation rule applies to new controls. |
| The Classic folder is written as `CL/` | The folder name repeats a third-party product name; the prefix avoids spreading it. |
| `SpacingSetter` deletion moved from phase 2 to phase 7 | A token phase should not carry unrelated hygiene. |
| Dependencies stated at the head of section 4 | The order of 2a, 2b, 2c, 3a, 3b, 4 and 5 was implicit. |

**Owner requirements folded in**

| Requirement | Where |
|---|---|
| Dark stays pixel-identical through the refactor, then a subtle deliberate refinement; it becomes a data file | Section 1 hard rules; 3.6; phases 0, 2a, 2b, 3c and every exit |
| Themes are colors only; layout identical on every theme (owner, after this review) | Section 1 hard rules; 3.9; phase 3b; O10 |
| Theme format: VS Code JSON with a `darkui` section, compared with XAML and DTCG; loading | 3.6.1 to 3.6.3; phase 2b |
| WinForms DarkUI as the Dark reference; differences; one source of truth | 3.6.4; `WinFormsDarkParityTests`; O6 |
| Light and Black rebuilt from established palettes | 3.7; phase 3b; O7, O8 |
| Classic tweak from the screenshot | 3.8; phase 3b; O9 |
| Defaults storage | 2.2 "Sizes and metrics"; 3.9; phase 2c |
| No animations | 3.10; `AnimationScanTests`; phase 0 |
| O1 to O5 answered | Section 5 decided table; O3 in 3.1, 3.5, 3.6.5 and phase 0; O4 in 3.12 and phases 3a and 5; O5 in 3.11 and phases 4b and 5 |

---

## Appendix A. Component inventory

**Verdicts:**
- **K**: keep.
- **R**: restyle to the DarkUI look.
- **X**: replace with an existing DarkUI control.
- **E**: extract into DarkUI.WPF as a generic control.
- **U**: fix upstream in the Nickelony package.
- **F**: fold into TombLib.WPF.

"Radius / literals / own states" covers non-zero radii, hard-coded colors or sizes, and the
component's own hover or focus visuals.

### A.1 DarkUI.WPF

| Component | Where | Used by | Duplicates | Radius / literals / own states | Verdict |
|---|---|---|---|---|---|
| Implicit Button + 6 keyed variants | `DUI/Styles/Button.xaml:10-257` | all apps | Classic copy | literal Height 24 at `:217,223`, 40 at `:208`; hover via overlay (correct) | K; merge Classic (phase 3a); metrics (2c) |
| ToggleButton + variants + `ToolBar.ToggleButtonStyleKey` | `DUI/Styles/ToggleButton.xaml:10-131` | all apps | Classic copy | overlay (correct) | K; merge Classic |
| TextBox, `FlatDarkTextBox` | `DUI/Styles/TextBox.xaml:6-73` | all apps | Classic copy | fixed Height 24 (a multiline box needs `Height="Auto"`, e.g. `MemoWindow.xaml:44`) | K; merge Classic |
| CheckBox, `DataGridCheckBoxStyle` | `DUI/Styles/CheckBox.xaml` | all apps; TE 52x | Classic copy (without the DataGrid variant) | none | K; merge Classic |
| ComboBox, ComboBoxItem, `ComboBoxItemWithIconAndText` | `DUI/Styles/ComboBox.xaml` | all apps | Classic copy, missing 2 fixes | dormant `PopupAnimation="Slide"` (section 3.10) | K; merge Classic |
| ColorPickerButton | `DUI/Styles/ColorPickerButton.xaml` | TE (4 views) | Classic copy (inset 3) | none | K; merge Classic |
| ListBox, ListBoxItem | `DUI/Styles/ListBox.xaml:66` | all | n/a | no hover state | R: add a hover token (phase 4a); list background token (3b) |
| DataGrid and details | `DUI/Styles/DataGrid.xaml`, `DataGridDetails.xaml:14-56` | TE, IDE Script Catalog | n/a | no hover; no on-selection text; details layout (D19); Consolas literals | R (phase 4a) |
| TreeView, AlternatingTreeView | `DUI/Styles/TreeView.xaml`, `DUI/CustomControls/AlternatingTreeView*.cs` | TE, WT, TLW | n/a | one hover trigger | K; row hover token |
| Menu, ContextMenu | `DUI/Styles/Menu.xaml`, `ContextMenu.xaml` | all | n/a | overlay (correct); `Flag_MenuHeaderTextFollowsForeground`; shadow | K |
| ToolBar | `DUI/Styles/ToolBar.xaml` | TE, WT | n/a | overlay (correct) | K |
| TabControl, SidebarTabControl | `DUI/Styles/TabControl.xaml`, `SidebarTabControl.xaml:50` | TE, WT options | n/a | sidebar selection = `Brush_Selection` (cause of D8) | R: own key |
| GroupBox, `SectionGroupBox` | `DUI/Styles/GroupBox.xaml:75` | Demo only | hand-made bands (D14) | focus overlay `:127-144` | K; section header tokens; add a frameless variant (E) |
| ScrollViewer, ScrollBar | `DUI/Styles/ScrollViewer.xaml` | all | package editor scroll bars | 10 hover triggers | K |
| Slider | `DUI/Styles/Slider.xaml:31,52` | TE | n/a | radius 2 (established, kept) | K |
| ProgressBar | `DUI/Styles/ProgressBar.xaml:115-175,139` | TE, SoundTool | n/a | radius 0.5; literal gradients `:119-121,157-158,173-175`; indeterminate animation (kept) | R: tokens |
| RadioButton, `ToolBar.RadioButtonStyleKey` | `DUI/Styles/RadioButton.xaml:49,115` | TE | toolbar toggle workaround (`ToolboxView.xaml:33-46`) | circle radius 100 | K; E toolbar toggle variant |
| ToolTip, StatusBar, Label, TextBlock, GridSplitter, FocusVisualStyle, Icon | `DUI/Styles/*.xaml` | all | hand-made status bars | none | K |
| Window, title bar | `DUI/Styles/Window.xaml:251-262` | all | n/a | close red literals (by design) | K |
| NumericUpDown | `DUI/Styles/NumericUpDown.xaml` | all | n/a | overlay (correct) | K |
| SearchableComboBox, AutoCompleteBox | `DUI/CustomControls/*.cs`, `DUI/Styles/*.xaml` | 28 and 5 files | each other (both are filtered pickers) | dormant `PopupAnimation` (SearchableComboBox) | K (review a merge later) |
| ColorPicker (UserControl) | `DUI/CustomControls/ColorPicker.xaml:10-22` | `TLW/Features/ColorPicker/ColorPickerWindow.xaml` | Toolkit `ColorPicker.Wpf` | functional gradients | Replace with the Toolkit picker, then delete (O5, phase 4b) |
| SpacedGrid, SpacedStack | `DUI/CustomControls/` | 45 and 49 files | `SpacedGrid-WPF` package, Toolkit SpacedPanels | none | Deleted in R11 lane 0: the Toolkit `SpacedGrid` and `SpacedStackPanel` are the only spaced panels; the package was dropped in 4b |
| SpacingSetter | `DUI/SpacingSetter.cs` | 0 | SpacedGrid | n/a | Deleted in R11 lane 0 |
| `Defaults` | `DUI/Defaults.cs` | 1,064 XAML uses, 7 C# uses outside DarkUI | none | mutable `CurrentTheme` field | Metrics dictionary (2c); facade until O1 |
| Classic templates (6) | `CL/{Button,CheckBox,ColorPickerButton,ComboBox,TextBox,ToggleButton}.xaml` | Classic | the modern templates (92%) | two-tone borders | delete (phase 3a) |
| Palettes | `DUI/Dictionaries/*Colors.xaml`, `CL/ClassicColors.xaml` | all | each other (25 brushes x 4) | 21 legacy keys, quirks (section 2.2) | Theme files (phase 2b) |
| Brightness copy of the WinForms colors | `DUI/Config/Colors.cs` | `DarkColors.xaml.cs` | `WF/Config/Colors.cs` | n/a | K; parity test (2b) |
| AvalonDock theme | `DUI/Styles/AvalonDock/Theme.xaml` (2617 lines) | TE, IDE docks | Classic map copy | 1 hex literal, no radius | K; tokens |
| Demo app | `DarkUI/DarkUI.WPF.Demo/App.xaml.cs:10-22` | n/a | bypasses ThemeManager | n/a | R (phase 7) |

### A.2 TombLib.Workbench.Wpf and TombIDE

| Component | Where | Used by | Duplicates | Radius / literals / own states | Verdict |
|---|---|---|---|---|---|
| `Workbench_FlatButton` / `_FlatToggleButton` | `WB/Theming/FlatControls.xaml:14-111` | 24 uses in SS | `ToolBar.ButtonStyleKey` and `ToolBar.ToggleButtonStyleKey`; FindBar buttons | radius 3 (`:21,54`); checked looks like focus; disabled literal 0.5 | E (FlatButton), then delete |
| `CommandCenterBox` | `SS/Workbench/CommandCenterBox.xaml` | `WorkbenchView.xaml:22` | TextBox look (fake) | radius 3; solid white hover `:67`, black press `:73`; W 260 H 24; Consolas 11 | R with the SearchBox chrome; hover in flight |
| `ResultGroupHeader` | `SS/Features/Results/ResultStyles.xaml:15-96` | Problems, result lists | `SectionGroupBox` header, TreeView expander | badge radius 8 (`:37`, allowed); white hover `:87`; own chevron | E (GroupHeader, CountBadge); hover in flight |
| `Studio_ResultListItem` | `ResultStyles.xaml:99-132` | Find in Files, References | ListBoxItem | white hover `:115` | R, then X (DarkUI row hover); in flight |
| Problems pane toggles and grid | `SS/Features/Problems/ProblemsView.xaml:23-157` | IDE | flat toggles, EmptyState | radius via FlatControls | E |
| Find in Files, References, Output panes | `FindInFilesView.xaml`, `ReferencesView.xaml`, `OutputView.xaml` | IDE | PaneToolbar, SearchBox, EmptyState | `Brush_Accent` phantom (`FindInFilesView.xaml:95`) | E / fix key |
| Script Catalog | `SS/Features/ScriptCatalog/ScriptCatalogView.xaml`, `CatalogGridColumns.cs:96-99`, `ReferenceDescriptions.cs:41-61` | IDE | WatermarkService, flat buttons | own watermark; MDL2 glyphs; mixed margins and opacities; Consolas 13 | R (phase 4a) |
| Explorer, Outline, placeholder panes | `ExplorerView.xaml:19-50`, `OutlinePaneContributor.cs:24-34`, `PlaceholderPaneView.cs:20-28` | IDE | SearchBox, EmptyState | opacity 0.6 / 0.8 | E |
| Status bar items | `SS/StatusBar/StatusBarItems.cs:13-62`, `StatusBarView.xaml:8` | IDE | StatusBarItem | bar Height 22 | K; use FlatButton |
| `ArgumentHintBox` | `SS/StatusBar/ArgumentHintBox.cs:21-164` | IDE | none | fallback Black; Consolas 12 | K |
| Lua server status text | `SS/Languages/Lua/LuaServerWatcher.cs:36` | IDE | `StatusBarItems.CreateText` | Padding 8,0 | X |
| String table editor | `SS/Languages/IrisScript/StringTable/StringTableEditorView.xaml:16-170` | IDE | InfoBar, SearchBox | tint literal opacity 0.16 / 0.14 | E (InfoBar); K grid |
| Section separator pen | `SS/Languages/IrisScript/SectionSeparatorRenderer.cs:53` | editor | none | `#90808080` | R: editor theme key |
| Agent change review window | `SS/Agent/AgentChangeReviewWindow.xaml:22-35` | IDE | ChangeReviewPanel tints | `#40E05050`, `#4050C060` | R: status tokens |
| Options shell | `WB/Options/OptionsWindow.xaml` | IDE | DialogFooter, SearchBox, MutedText | label W 250 x4; reset glyph button 22x22; `Brush_Accent` and `Brush_Error` phantoms; DimText 0.65 | R + E |
| Theme and Keyboard pages | `SS/Settings/ThemeOptionsView.xaml:20-58`, `KeyboardOptionsView.xaml:38-107` | IDE | MutedText | phantoms (D6); theme preview background in flight | R |
| Icon image | `SS/Icons/StudioIconImage.cs:30-31` | Problems, status bar | `SmallImageIcon` (16) | 14x14 against 16 in Find in Files | R: one size |
| Theme bridge | `WB/Theming/NickelonyThemeBridge.xaml` (168 lines) / `.cs:60-160` | IDE | n/a | 112 entries; 7 mapped to Transparent; 2 deliberate literals `:70-71`; no radius keys (D10) | R: semantic tokens |
| Engine help window | `TombIDE/TombIDE/Forms/EngineHelpWindow.xaml:130-140` | IDE | DialogFooter | n/a | E |

### A.3 TombLib.WPF and TombLib.Forms (WPF views)

| Component | Where | Used by | Duplicates | Radius / literals / own states | Verdict |
|---|---|---|---|---|---|
| Lua property grid category header | `TLW/Views/LuaPropertyGridControl.xaml:221-266` | IDE, TE | `SectionGroupBox`; EmptyState | FontSize 11; border color used as text | X |
| Animated textures window | `TLW/Features/AnimatedTextures/AnimatedTexturesWindow.xaml:84-86,153-155` | TE | GroupBox | Padding 6 | X |
| About window | `TLW/Features/About/AboutWindow.xaml:23-161` | all tools | Hyperlink, DialogFooter | `#B8A3E9`, `#FF202020`; 5 literal font sizes | R |
| Trigger parameter reset | `TLW/CustomControls/TriggerParameterView.xaml:69-77` | TE | danger button | `#8B0000` | R: `Brush_Text_Error` / status token |
| Wad tree empty panel and search tint | `TLW/CustomControls/WadTreeView.xaml:133-143`, `.xaml.cs:470` | TE, WT | EmptyState; validation | DarkRed mix | E / R |
| Input dialogs (two) | `TLW/Features/AnimatedTextures/InputDialog.xaml`, `TLW/Views/InputBoxWindow.xaml` | various | each other | W 340 against 420 | F: one dialog |
| Color picker window | `TLW/Features/ColorPicker/ColorPickerWindow.xaml`, `ColorPickerViewModel.cs` | TE, WT | Toolkit picker palettes | custom slots, save button | R: host the Toolkit picker (4b) |
| PopUpInfo | `TLW/PopUpInfo.cs:22-24,277-289` | tools | InfoBar | 3 literals | R + E |
| Animation track bar | `TLW/CustomControls/AnimationTrackBar.cs:27-58` | WT | none | 10 literals (Dark only) | R: tokens |
| Texture map canvas | `TLW/Controls/TextureMapBase.cs:43-48,807-808` | TE, WT | checkerboard copies | 8 literals (domain) | K; share the checkerboard |
| Geometry IO settings | `TLW/Views/GeometryIOSettingsWindow.xaml:9,34` | all | DarkUI SpacedGrid; GroupBox | uses the third-party SpacedGrid | R: DarkUI SpacedGrid (4b) |
| HostedThemeRoots | `TLW/Theming/HostedThemeRoots.cs:11-57` | IDE | n/a | n/a | K (phase 6 reuses it) |

### A.4 Tomb Editor, WadTool, SoundTool

| Component | Where | Used by | Duplicates | Radius / literals / own states | Verdict |
|---|---|---|---|---|---|
| Section panel GroupBox templates and bands | `TE/.../TextureRemapWindow.xaml:28-43`, `WT/.../AnimationEditorWindow.xaml:97-112`, `SkeletonEditorWindow.xaml:29-44`, `MeshEditorWindow.xaml:98,177,312` | TE, WT | `SectionGroupBox` | phantom `Brush_BackgroundSlightlyDark` | X |
| Focus-highlighting section headers | `WT/MainWindow.xaml:288-311,407-431` | WT | `SectionGroupBox` | own focus color | X |
| `TbBtn`, `TbToggle`, `TbImg`, `TbSep` | `AnimationEditorWindow.xaml:52-70`, `MeshEditorWindow.xaml:30-44`, `ToolboxView.xaml:48`, `FunctionListWindow.xaml:21` | WT, TE | `ToolBar` styles, `SmallImageIcon` | 26x26, 23x25 | X |
| Transport buttons | `AnimationEditorWindow.xaml:76-95` | WT | `ButtonFlatLargeIconOnly` | 28x33 | E |
| Toolbox radio-as-toggle | `TE/Features/Toolbar/ToolboxView.xaml:33-46` | TE | none | 26x22 | E |
| Status bar and statistics bar | `TE/Features/StatusBar/StatusBarView.xaml:12-35`, `TE/Features/StatisticsBar/StatisticsBarView.xaml:14-51` | TE | `StatusBar`; MutedText | opacity 0.6; FontSize 11 | X / R |
| Keyed TextBlock styles without `BasedOn` | D16 sites | TE, WT | implicit TextBlock | n/a | R |
| Validation styles and brushes | `LevelSettingsWindow.xaml:31-89,103,136,143,633`; `KeyboardLayoutWindow.xaml:134-160`; `ST/MainWindow.xaml:153-154` | TE, ST | each other | `#FF356B35`, `#FF6C2121`, `#80331111`, `#70402020`, DarkGreen, White | E: status tokens |
| Options page templates | `TE/Features/Dialogs/Options/OptionsWindow.xaml:31-231`, `WT/Features/Dialogs/Options/OptionsWindow.xaml:31-123` | TE, WT | each other | label W 260; `Brush_Selection` override `:28` | F + key fix |
| Hand-made color swatches | four sites (section 3.4) | TE, WT | `ColorPickerButton` | n/a | X |
| Content browser tiles, search, rubber band | `TE/Features/DockableViews/ContentBrowser/ContentBrowserView.xaml:26-355` | TE | SearchBox; ListBoxItem | radius 2 and 3 (tiles, allowed); shadows; White initials; opacity text; `#20007ACC`; placement animation (kept) | R + E |
| Node editor grips and rubber band | `TE/Features/Dialogs/EventSetEditor/NodeEditorView.xaml:24-70,374-380,477`; `.xaml.cs:91` | TE | overlay tokens | `#20FFFFFF`, `#33FFFFFF` hover, Orange; legacy key | R |
| DataGrid cell buttons | six sites (section 3.4) | TE | none | H 20, Padding 0 | E |
| Side icon button strips | `AnimCommandsEditorWindow.xaml:69-110`, `StateChangesEditorWindow.xaml:82-120` | WT | `ButtonWithIconOnly` | 26x22 | X |
| Toolbar menu built in C# | `TE/Features/Toolbar/EditorToolbarView.xaml.cs:92-125` | TE | `DropDownButton` | n/a | X (if it fits) |
| Flyby timeline drawing | `TE/Features/FlybyTimeline/UI/FlybyTimelineControl.cs:21-39` | TE | none | 19 literals | R |
| Bezier curve editor | `WT/Controls/BezierCurveEditor.cs:105-151` | WT | none | legacy keys | R |
| Sprite checkerboard | `WT/.../SpriteSequenceEditorWindow.xaml:26-49` | WT | TextureMapBase | `#FF666666`, `#FF999999` | E |
| Operation dialog rows | `TE/Features/Dialogs/Operation/OperationDialogWindow.xaml:57` | TE | n/a | White foreground | R |
| 2D grid pens, frozen-brush helpers | `PaletteGrid.cs:32-35`, `Panel2DGrid.cs:33-37`, `BumpMapsTextureMapView.cs:129-140` and 3 more | TE | `TLW/BrushHelpers.cs` | domain literals | K; use BrushHelpers |

### A.5 Nickelony packages (`LS/`)

| Component | Where | Duplicates | Radius / literals / own states | Verdict |
|---|---|---|---|---|
| `QuickPickBox` frame | `Toolkit/QuickPick/.../Themes/QuickPickBox.xaml:115-231` | Popup chrome | radius 6 literal `:120` (frame, allowed); shadow `:129` (kept, O4); W 600 | U: keys with today's defaults |
| QuickPick `PART_Input` | `QuickPickBox.xaml:145-153` | TextBox | local colors and padding block the host style | U |
| QuickPick rows | `QuickPickRowList.cs:11`; `QuickPickBox.xaml:173-213` | ListBoxItem | no hover; row 24 | U |
| TreeList rows | `Toolkit/TreeList/.../TreeListRowElement.xaml:16-129` | TreeViewItem | no hover; text-glyph chevron | K; U hover key |
| TreeList filter and rename boxes | `TreeListView.xaml:157-241` | TextBox | local colors | K |
| MessageBox | `Toolkit/MessageBox/.../MessageBoxContent.xaml:27`, `MessageBoxOverlay.xaml:172-196` | Window | style keys applied only when they resolve (the good pattern) | K |
| ColorPicker family | `Toolkit/ColorPicker/.../ColorPicker.xaml`, `ColorSlider.xaml:29`, `ColorSquare.xaml:40-54` | composite | slider radius 2 (allowed) | Adopt with a DarkUI style (O5); U items P1, P2, P4 (section 3.11) |
| DragPreview and drop adorners | `Toolkit/DragAndDrop/.../DragPreview.xaml:12` | ToolTip-like | radius key 3 (allowed) | K |
| FindBar | `CodeKit/Editor/Nickelony.CodeKit.Editor.Wpf/Themes/FindBar.xaml:16-374` | toolbar, TextBox, Button, ToggleButton | frame radius key 4 (allowed); literals 3, 3, 2, 3 on primitives; own states | U: square the primitives |
| Editor scroll bars | `EditorSurface.xaml:28-156` | ScrollBar | thumb radius 3 `:64`; shadows the host style | U: square |
| Text selection radius | `EditorSurface.xaml:15,165` | n/a | key 3 (allowed) | K |
| Diff and merge panels | `DiffPanel.xaml:12`, `MergePanel.xaml:11` | GridSplitter | none | K |
| Gutter, overview ruler | `shared/Editor/**`, `OverviewRuler.cs:55-112` | n/a | flat; C# fallbacks only | K |
| `FeaturePopupChrome` (hover, signature help) | `CodeKit/LanguageFeatures/.../FeaturePopupChrome.xaml:13-45` | ToolTip chrome | radius key 4 (allowed); shadow literal `:38` (kept, O4) | K |
| Completion popup and tooltip | `CompletionPresenter.xaml:60,73`; `CompletionPopup.cs:32-60` | Popup, ListBox, ToolTip | no row hover key; the keyed tooltip falls back to the OS template | U |
| Code action menu | `CodeActionPresenter.xaml:94-116` | ContextMenu | items take the host style | K |
| BreadcrumbBar and sibling menu | `BreadcrumbBar.xaml:152-192` | Button, ContextMenu | flat and square | K (in flight) |
| Sticky scroll | `StickyScrollStrip.xaml:226` | n/a | none | K |
| Document color swatch | `DocumentColorGenerator.cs:179` | n/a | radius 2 literal (swatch, allowed) | U: key with today's default |
| Chat messages | `ChatMessageElement.xaml:12` | n/a | radius key 6 (allowed) | K |
| Markdown code block and inline chip | `MarkdownRenderTheme.cs:73`, `MarkdownLayout.cs:13` | n/a | radius 3 (key) and 2 (const), allowed | U: make the const configurable |
| ChangeReviewPanel | `CodeKit/Documents/.../ChangeReviewPanel.xaml:22-174` | Button, ListBoxItem | radius 3 `:45` on buttons; pressed reuses hover; no row hover | U |
| AvalonDock document tab | `EditorDock.xaml:122-217` | TabItem | keys (good) | K |
| AvalonDock pane menu button | `EditorDock.xaml:42-84` | ToggleButton | OS `ToolBar.ToggleButtonStyleKey`, light-blue hover | U |
| Tab header | `DocumentTabHeader.cs:51-108` | n/a | emoji pin glyph | K (U: geometry) |
| Theme files | 10 packages x Light, Dark and Classic (high contrast); `Generic.xaml` merges Light | n/a | defaults: Editor 69 literals, LanguageFeatures 36, ColorPicker 30, TreeList 16, AvalonDock 15, MessageBox 14, Documents 12, Markdown 9, DragAndDrop 8, QuickPick 6 | K (the bridge overrides them) |

## Appendix B. Palette values today (the phase 0 snapshot seed)

Read from `DUI/Dictionaries/{Dark,Black,Light}Colors.xaml` and `CL/ClassicColors.xaml`. The Dark column
is also the content of `dark.json` (section 3.6.4).

| Key | Dark | Black | Light | Classic |
|---|---|---|---|---|
| Color_Text | #DCDCDC | #DCDCDC | Black | Black |
| Color_Text_Muted | #A9A9A9 | #9A9A9A | #5F5F5F | #303030 |
| Color_Text_Error | #FF6B6B | #FF6B6B | #C42B31 | #700000 |
| Color_Text_Warning | #FFB200 | #FFB200 | #C06800 | #5A3000 |
| Color_Text_Info | #72AFEB | #5AA0E8 | #0B5CAD | #000080 |
| Color_Text_Highlight | #FFFF00 | #FFFF00 | #0050C0 | #000080 |
| Color_Text_OnHighlight | White | White | Black | White |
| Color_Background | #3C3F41 | Black | White | #989898 |
| Color_Background_Alternative | #393C3E | #0A0A0A | #F8F8F8 | #989898 |
| Color_Background_Control | #45494A | #282828 | #DDDDDD | White |
| Color_Background_TextControl | #45494A | Black | White | White |
| Color_Background_Defaulted | #343942 | #16191F | #bcd4e6 | #646464 |
| Color_Background_Disabled | #525252 | #2F2C2C | #F1EDED | #888888 |
| Color_Background_High | #5F6566 | #444444 | #A0A0A0 | White |
| Color_Background_Low | #313335 | #0A0A0A | #DEDEDE | #7C7C7C |
| Color_Background_ColumnHeader | #313335 | #0A0A0A | #DEDEDE | #C0C0C0 |
| Color_Border | #5C5C5C | #444444 | #A0A0A0 | Black |
| Color_Border_High | #B2B2B2 | #CCCCCC | #333333 | White |
| Color_Border_Low | #313335 | #333333 | #B2B2B2 | #888888 |
| Color_Highlight | #6897BB | #2B5482 | #3355AA | #333333 |
| Color_Selection | #4B6EAF | #192F71 | #B0C9E4 | Black |
| Color_Selection_LostFocus | #5C5C5C | #232323 | #CCCCCC | #888888 |
| Color_HoveredHighlight | White | White | Black | White |
| Color_PressedHighlight | Black | Black | Black | Black |
| Color_Tab_Unselected | Black | White | Black | Black |
| Color_WindowBorder | #424D5F | #141A25 | #bcd4e6 | White |
| Opacity_HoveredHighlight | 0.15 | 0.15 | 0.15 | 0.3 |
| Opacity_PressedHighlight | 0.5 | 0.5 | 0.25 | 1.0 |
| Opacity_CheckedHighlight | 0.25 | 0.25 | 0.2 | 1.0 |
| Opacity_DisabledContent | 0.5 | 0.5 | 0.5 | 0.5 |
| Opacity_Icon | 1.0 | 1.0 | 1.0 | 1.0 |
| Flag_MenuHeaderTextFollowsForeground | False | False | False | True |
| DropShadow_Opacity / _Depth | 0.3 / 3 | 0.3 / 3 | 0.3 / 3 | 0.3 / 3 |

Brush bindings that differ from `Brush_X -> Color_X` (all four palettes, unless noted):

| Brush | Color it reads | Palettes |
|---|---|---|
| `Brush_Background_ClickableControl` | `Color_Background_Control` | Dark, Black, Light |
| `Brush_Background_ClickableControl` | `Color_Background` | Classic |
| `Brush_FocusHighlight` | `Color_Highlight` | all four |
| `Brush_HoverHighlight` | `Color_HoveredHighlight` | all four |
| `Brush_PressHighlight` | `Color_PressedHighlight` | all four |
| `Brush_CheckedHighlight` | `Color_Selection` | Dark, Black, Classic |
| `Brush_CheckedHighlight` | `Color_Highlight` | Light |
| `Brush_Border_Low` | `Color_Background_Low` | Light only |

Usage in the repo outside the palette files (selected keys; DarkUI's own share in brackets):

| Key | Uses (DarkUI share) |
|---|---|
| `Brush_Text` | 158 (74) |
| `Brush_Background` | 122 (19) |
| `Brush_Border` | 106 (62) |
| `Brush_Background_Low` | 33 (20) |
| `Brush_Border_High` | 31 (29) |
| `Brush_FocusHighlight` | 28 (22) |
| `Brush_Selection` | 22 (11) |
| `Brush_HoverHighlight` | 14 (11) |
| `Brush_Text_Muted` | 10 (1) |
| `Brush_Background_Defaulted` | 2 |
| `Color_Tab_Unselected` | 1 |
| `Color_TitleBar_*` | 0 |
| The 21 legacy colors | 6 uses, all in 2 C# files |
| `Opacity_DisabledContent` | 69 (63) |
| `Opacity_HoveredHighlight` | 24 (21) |
| `Opacity_PressedHighlight` | 16 (14) |
| `Opacity_CheckedHighlight` | 6 (4) |
