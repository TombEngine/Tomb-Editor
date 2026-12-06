# DarkUI.WPF rework: review 6 (RV-R8, the final review of R8, 112af06a0..bb5bcda57)

Reviewer: Opus, 2026-12-06 (RV-R8 of `DARKUI-WPF-R8-PLAN.md`, section 5). Read-only on the repository except this file. Evidence beyond reading:
- Built `Tomb Editor.sln` in Release x64 in this worktree (0 errors) and ran every test suite from that build: DarkUI.WPF.Tests **396 of 396**,
  TombLib.Workbench.Tests **269** (1 skipped), TombIDE.Wpf.Tests **192**, TombEditor.Tests **151**, WadTool.Tests **43**, SoundTool.Tests **15**,
  TombLib.Tests **232**, TombLib.Scripting.Wpf.Tests **405** (2 skipped), TombLib.Scripting.Tests **1360** (1 skipped), TombIDE.Characterization.Tests
  **333**, TombIDE.ScriptingStudio.Tests **1000** (2 skipped, 9.5 minutes), TombIDE.Core.Tests **2473 of 2474** (the failure is the environment, see
  part 1).
- Ran the four apps from copies of `BuildRelease (x64)\net10.0-windows` in the session scratchpad (`...\scratchpad\rv6\<app>`), captured every
  window with `PrintWindow(hwnd, hdc, PW_RENDERFULLCONTENT)`, opened R8 dialogs by UI Automation, and read the log next to each exe and the redirected
  stderr (part 3). Tomb Editor ran on Dark, Light and Classic (`UI_WpfTheme` in its configuration); the other apps have no theme setting and always
  start on Dark (`WPFInitializer.InitializeWPF` default, no other `ThemeManager.Apply` in any host).
- Replayed the codemods: for each of the 137 XAML files of the 76 `E12`, `W8`, `T7`, `I11`, `I12` commits, the old blob with the alias table of
  `darkui-tokens.json` and the identity map `Defaults.X` to `Metric_X` applied equals the committed blob (whitespace and removed `xmlns` aside), except
  the documented hand edit of `NickelonyThemeBridge.xaml` (`51da31e33`). Every `Metric_*` key used in host XAML (111) is defined, and every `Brush_*` and
  `Color_*` key used in host XAML resolves to a token, an alias, a legacy key or a DarkUI resource.
- Compared the pixel sheets at `112af06a0` and at HEAD byte by byte over the old 768 x 2144 region.

Read: the R8 plan (Status, lane notes, sections 0 to 5), the rework plan status table, reviews 4 and 5, AGENTS.md, the merge commits of the lanes, the
lane diffs of the files named below, the guard tests and their JSON files.

**Verdict: R8 is complete apart from T6 and U7 once B1 and B2 are done (about two hours together) and the owner answers O1; S1 to S5 can follow in a
short R8 tail or open R9.** The apps are healthy: none of the four throws, logs an error or misses a resource on start or in the R8 dialogs I opened, on
any of the three Tomb Editor themes, and the codemods are exact. What keeps the exit criteria from being met is small and in the guards: the TombLib.WPF
theme identity reads that lane T deferred to I1 and I1 did not take (B1), and four chrome literals that are neither migrated nor allow-listed (B2). The
should-fixes are the same problem solved differently by different lanes (muted text in selected rows, token lookups, test hosts) and one regression of
E8 on Light and Black.

## Part 1: the exit criteria of section 5

| Criterion | Result | Evidence |
|---|---|---|
| Every `Host*Tests` ratchet at 0 except the allow-lists | **Not met** | `HostAliasRead`, `HostDefaultsStatic`, `HostOverlayPair`, `HostCornerRadiusPrimitive`, `HostCornerRadiusOther` are 0 in every project; `HostLocalTemplate` holds only allow-listed templates. Open: `HostThemeIdentity` TLW 3 (B1; TE 1 is the persisted setting the plan allows, Demo 3 was allowed by L2), `HostChromeLiteral` TE 1, TLW 1, WB 2 (B2), `HostCSharpColour` 212 in 48 files (O1). |
| The existing size goldens unchanged | Met | `primitive-sizes.json`: 287 lines added, none removed or changed since `112af06a0`; this includes the colour picker window. |
| Dark pixel cells unchanged except the cells of C1 to C8 | Met | In the old region of all four sheets only x 9 to 222, y 1453 to 1470 differ: the two `TabControl.Sidebar` cells that L10 lists. Every new cell is below y 2144. |
| D1, D3, D4, D5, D8, D9, D13 (host side), D14 to D20 closed | Met except D13, which is **blocked** | D1 (I7), D3 and D4 (I3, I4, I8), D5 (I4), D8 (E1, W6: no `Brush_Selection` key left in host XAML), D9 (E7: tile metric, `Color_Shadow`, `Opacity_Shadow`), D14 (E5, W2, T3), D15 (only the documented exceptions keep an opacity: `WT/MainWindow.xaml:255`, `ResultListView.xaml:35`, `ResultStyles.xaml:40`, `SubPageHeadingView.xaml:76`), D16, D17 (E2c, E9, T2a, T2b, T2d, I9), D18 (E8, W5), D19 and D20 (I10 and the review 5 nits). D13: the QuickPick row hover is mapped (I2); the TreeList, completion and ChangeReview rows wait for U4 and U7. See S1 for a new D17-type defect that E8 introduced. |
| The colour picker window keeps its size golden | Met | As above. |
| All suites pass and the solution builds | Met, with one environmental failure | Release x64 builds with 0 errors. `TombIDE.Core.Tests` `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens (trng,True)` fails because Windows Defender quarantined the TRNG `tomb4.exe` while the fixture copied it ("the file contains a virus or potentially unwanted software"); it failed twice the same way. R8 changes no file of `TombIDE.Core` or its tests. |
| T6 and U7 | Blocked (known) | They wait for the Toolkit 10.9 preview with U1 to U5. |

## Blockers (to call R8 complete; none blocks the use of the branch)

### B1. TombLib.WPF still reads `ThemeChanged`, which lane T deferred to I1 and I1 did not take

- Evidence: `TombLib/TombLib.WPF/WPFInitializer.cs:43` (`ThemeManager.ThemeChanged += ApplyIconInversion`, with the comment at :79 that it must run
  before the icon reloaders of `ThemeDefinitionChanged`) and `TombLib/TombLib.WPF/Theming/DialogsThemeBridge.cs:57`. The lane T notes say they "move to
  ThemeDefinitionChanged together with the Workbench subscribers in slice I1"; I1 (`05416bd09`) moved the Workbench and studio subscribers only, and no
  later commit or note picks the two up. `host-ratchets.json` therefore keeps TLW at 3 (`WPFInitializer.cs` 2, `DialogsThemeBridge.cs` 1), which the
  section 2.2 target ("only `TE/Configuration.cs` and `TE/Program.cs`") does not allow.
- Why it is safe now: after I1 no host subscribes to `ThemeChanged` any more except these two (search of all `ThemeChanged +=` outside the tests), and
  both subscribe inside `InitializeWPF`, before any view or bridge exists. Moved to `ThemeDefinitionChanged`, they still run first, because
  `ThemeDefinitionChanged` calls its handlers in subscription order. The two tests that failed for lane T
  (`TheBridgeKeepsOneCopyOfEachPackageFileAcrossPaletteSwaps`, `IconFactory_ReloadsAnIconInAWindowWhenTheThemeInvertsTheGlyphs`) failed because the
  Workbench bridge was still on `ThemeChanged` then.
- Fix: subscribe `ApplyIconInversion(ThemeDefinition)` and `DialogsThemeBridge.HandleThemeChanged` to `ThemeDefinitionChanged`, keep the
  subscription order (inversion first, then `DialogsThemeBridge.Install`), update the comment at :79, run the two tests above, and regenerate the
  ratchet. TLW then keeps 1 read, the `Theme theme = Theme.Dark` default of `InitializeWPF` (:25), which is the public entry of the persisted setting
  like `TE/Configuration.cs` and goes with it in R9; record that in the plan.

### B2. Four chrome literals are neither migrated nor allow-listed

- `TombLib/TombLib.WPF/Views/MaterialEditorWindow.xaml:54-64`: the path box draws its error with `BorderBrush="IndianRed"` (:62) and its valid state
  with `Brush_Surface_Sunken` as a border colour (:59). This is a C1 site that the plan's list missed: it is a validation state on an input. It also
  replaces the frame of the DarkUI text box, so the box has no hover or focus outline. Fix: drop both setters and set `darkUI:Status.Severity` to
  `Error` by a `DataTrigger` on `Error` not empty (or bind through a converter), keep the tool tip; own commit (PORT, 3 NEW-WPF commits). TLW chrome
  literals go to 0.
- `TombEditor/Features/DockableViews/ContentBrowser/ContentBrowserView.xaml:100` (`Foreground="White"` of the tile initials): the plan (E7) says
  "initials `White` stays on the type colours (allow-listed)", but `host-allowlists.json` has no such entry; it sits in the TE ceiling instead. Fix: add
  the allow-list entry (file, value `White`, element `TextBlock`, count 1, reason: text on the type colours of `AssetItemViewModel`), TE to 0.
- `TombLib/TombLib.Workbench.Wpf/Theming/NickelonyThemeBridge.xaml:74-75` (`DiagnosticsRendererErrorBrush` `#FFE5534B`, `...WarningBrush` `#FFD9A441`):
  the squiggle colours of the editor surface, which the editor theme paints, not the app theme (the review 5 B1 lesson). Owner item O4; recommended:
  allow-list both with that reason, WB to 0.
- Then regenerate `host-ratchets.json` (the `Files` entries of the three files go).

## Should fix

### S1. Node editor: the grid lines vanish on Light and Black (E8)

- Evidence: `TombEditor/Features/Dialogs/EventSetEditor/NodeEditorView.xaml.cs:117-118` paints the canvas with `Color_Surface_Sunken` and the grid
  lines with that colour brightened by 15 percent (`Brighten`, :139-140). Light: `#F8F8F8` becomes `#FFFFFF` (1.06:1, invisible). Black: `#0D0D0D`
  becomes `#0E0E0E` (invisible). Classic `#7C7C7C` to `#8E8E8E` and Dark `#313335` to `#383A3D` are as before. Before E8 the view read the legacy
  `Color_Background_Low`, which Light and Black did not define, so they fell back to the dark `#2B2B2B` canvas with visible lines (D18); E8 fixed the
  canvas and lost the grid. `EditorViewsThemeTests` checks the grip dots and the hatch, not this grid.
- Fix: draw the lines with a token, for example `Color_Border_Subtle` (or `Color_Border` at the old 15 percent step on Dark), resolved with the
  canvas colour on `ThemeDefinitionChanged`; freeze the two brushes; add the grid pen to `EditorViewsThemeTests` with a 1.3:1 or better check against the
  canvas on the four themes. Not seen in the app: the node editor needs a TombEngine level with event sets, which the smoke run did not build.

### S2. Muted text inside a selected row does not follow the selection (W3, and one TIW site)

- Evidence: `WadTool/Features/Dialogs/StateChangesEditor/StateChangesEditorWindow.xaml:150-153` gives the state-name column `MutedText` as its
  `ElementStyle`. In the app the selected first row shows `#A9A9A9` on the inactive selection `#5C5C5C` (2.85:1) while the other cells of the row turn
  white (capture `wt-dark-statechanges.png`, zoom `zoom-wt-statechanges.png`); on the active selection `#4B6EAF` it is 2.2:1, and on Classic `#303030` on
  `#000000` 1.5:1. W3 improved it (the old `#7A7A7A` was 1.6:1 on the inactive selection), but lane I had the rule for this case: I6 left the muted parts
  of result rows alone because "they must follow the row colour on a selection", and review 4 S3 made `MutedText` set `TextBlockForeground.Inherit` to
  False, so it never follows. The TIW engine list of the New Project page shows the same in the app ("Bundled" stays muted on the selected row,
  `tide-wpf-dark-newproject.png`), with a direct `Brush_Text_Muted`.
- Fix (library, recommended, owner item O2): in `Styles/TextBlock.xaml`, give `MutedText` two `DataTrigger`s that set `Brush_Selection_Text` when the
  nearest `DataGridCell` or `ListBoxItem` ancestor `IsSelected` (`RelativeSource AncestorType`), with a `MutedTextTests` case on the four themes. Per-site
  alternative: a `CellStyle` trigger in the State changes grid. Either way, list the rule in the C4 text so later lanes do not repeat it.

### S3. Three hand-made UI-thread test hosts, two of them bypass the shared helper

- Evidence: `WadTool.Tests/StaTestHost.cs` and `SoundTool.Tests/StaTestHost.cs` are the same 63-line class (they differ only in the field name and the
  namespace); each merges `Generic.xaml` by hand and applies `Theme.Dark`, which is exactly what `Tests/Shared/DarkUiTestApplication.cs` exists for (L2: "a
  shared helper in `Tests/Shared` merges it once ... every test project that builds a view calls it"). `Tests/TombEditor.Tests/UiThread.cs` is a third
  STA host that does use the shared helper. Both `StaTestHost` files end in `return dispatcher!;` (:63, :61), and the WadTool one names a static field
  `HostDispatcher` (AGENTS.md: `s_`).
- Fix: move `UiThread` (or one of the two) into `Tests/Shared` as `StaUiThread`, linked like `DarkUiTestApplication`, calling `DarkUiTestApplication.Install`;
  use it in TombEditor.Tests, WadTool.Tests and SoundTool.Tests; return the dispatcher through a `TaskCompletionSource<Dispatcher>` instead of `!`. The
  three `WpfTestHost` classes of SS, TIW and WB start through `WPFInitializer` and can stay.

### S4. One token lookup and one theme subscription, written seven and nine times

- Token lookups for code that draws: `TombEditor/Features/Theming/TokenBrushes.cs` (application resources, frozen brushes and pens, opacity factor,
  Transparent when missing), `TombLib/TombLib.WPF/CustomControls/AnimationTrackBar.cs:123` (`TokenColor`, element resources, Transparent),
  `WadTool/Controls/BezierCurveEditor.cs:108-123` (`GetColor` with the five old Dark values as literal fallbacks),
  `TombEditor/Features/Dialogs/EventSetEditor/NodeEditorView.xaml.cs:117` (inline, `#2B2B2B` fallback),
  `TombIDE/TombIDE.ScriptingStudio/Icons/StudioIcons.cs:54` (Gray), `StatusBar/ArgumentHintBox.cs:132` (Black), `WadTool/Controls/PanelTextureMap.cs:42,52`
  and `TombLib/TombLib.WPF/Controls/Rendering/RenderingPanel.Errors.cs:53-54` (named brushes). Six different fallbacks for "the token is not there", and
  the literal fallbacks are a good part of the `HostCSharpColour` count (O1).
- The "subscribe on Loaded, unsubscribe on Unloaded" block for `ThemeManager.ThemeDefinitionChanged` is repeated in `NodeEditorView.xaml.cs:64-75`,
  `Panel2DMap.cs:140-156`, `FlybyTimelineControl.Viewport.cs:16-28`, `AnimationTrackBar.cs:85-92`, `BezierCurveEditor.cs:45-51` and four SS and WB icon
  classes. All of them unsubscribe correctly (no leak found); the duplication is the issue.
- Fix (lane L, then one mechanical slice per project, owner item O3): a `ThemeTokens` static class in DarkUI.WPF (`Color(key)`, `Brush(key, opacity)`,
  `Pen(key, thickness, opacity)`, frozen, one fallback rule: Transparent plus a debug trace) and `ThemeTokens.WhenChanged(FrameworkElement, Action)` that
  does the loaded and unloaded subscription; `TokenBrushes` becomes its first caller and is deleted from TombEditor.

### S5. The status sections say the app lanes have not started

- `DARKUI-WPF-R8-PLAN.md:18` ("The app lanes I, T, E, W and S have not started") and :63 (the row "Lanes T, E, W, S, section 3 | Not started"); the
  lane T notes (:58-61) sit between table rows, so :62 and :63 render as loose text, not as table rows. `DARKUI-WPF-REWORK-PLAN.md:34` ends with "Open:
  the app lanes I, T, E, W and S, and section 3". The owner reads these first.
- Fix: one status update: lanes done with their merge commits (`eb7f05f66`, `ae0ec439c`, `f6bc510f6`, `6c29530ef`, `b2167bb6c`), the codemods, this
  review and its outcome, what is open (B1, B2, O1, T6, U7, D13); move the lane T notes below the table; record the B1 deferral as done or open.

## Nits

- **Content browser empty state and sizes.** `ContentBrowserView.xaml:320-327` is the empty state as a `MutedText` `TextBlock` with `FontSize="11"`; TLW
  (`WadTreeView.xaml:137`) and SS use `EmptyState` for the same "click to load" message. The status texts (:349-353, :364-378) are `MutedText` with
  literal sizes 9 and 10. Use `EmptyState` (the whole border stays clickable, as T2c did), and `CaptionText` or `Metric_SmallFontSize` for the sizes
  (there is no 9 metric; 9 is below every DarkUI text size).
- **XAML prefixes.** The new controls are written `controls:` (clr namespace `DarkUI.WPF.CustomControls`) in TE, TLW, WT, ST and WB and `darkUI:` (the
  B4 URI) in SS and TIW; `SoundTool/MainWindow.xaml` declares both for one library, and `LevelSettingsWindow.xaml` and the WB `OptionsWindow.xaml` bind
  `darkUI` to the clr namespace `DarkUI.WPF`, so the same prefix means different sets in different files. B4 keeps the old prefixes working; a one-line
  codemod in R10 to the URI is enough. At least do not add the second prefix to a file that has one.
- **Redundant `#nullable enable`.** All ten new `WadTool.Tests` files (`AnimationEditorToolsTests.cs`, `BezierCurveEditorThemeTests.cs`, `LogicalTree.cs`,
  `MeshEditorSwatchTests.cs`, `OptionsWindowSwatchTests.cs`, `SectionStyleTests.cs`, `SpriteSequenceEditorStyleTests.cs`, `TextBlockStyleTests.cs`,
  `ToolBarSeparatorTests.cs`, `ToolWindowStyleTests.cs`) and `StaTestHost.cs` carry it, while `WadTool.Tests.csproj` enables nullable (AGENTS.md). The
  SoundTool tests of the same lane do not. `TimelineThemeTests.cs:137` ends in `!`.
- **`HostCSharpColour` counts computed colours.** `Color.FromArgb(a, c.R, c.G, c.B)` derivations of token colours count as literals
  (`DepthBar.cs:463,469,493`, `AnimationTrackBar.cs:45-48,544,591`). Count only `FromRgb` and `FromArgb` with constant arguments, `Colors.X`, `Brushes.X`
  and hex strings; regenerate.
- **The W6 swatch workaround outlived its reason.** `WadTool/Features/Dialogs/MeshEditor/MeshEditorWindow.xaml:250-251` still binds `Background` to paint
  the first white, with the comment; `dbd0088d7` paints the default colour in the `ColorPickerButton` constructor. Drop the binding and the comment, and
  let `MeshEditorSwatchTests` check the library path.
- **Design-time metrics.** Only TE, TI and TombLib.Forms have a `DesignTimeResources.xaml` that merges `Metrics.xaml`. After the codemods, the XAML
  designer of WT, TLW, TIW, SS and WB cannot resolve `{StaticResource Metric_*}` (the `x:Static` it replaced resolved there). The three TIW dictionaries
  `GameResources.xaml`, `SetupPageResources.xaml` and `ShellStyles.xaml` read `Metric_*` without merging `Metrics.xaml` and rely on the application
  fallback at run time (which works: the shell starts). Either add the design-time file to those projects or note that the designer is not supported.
- **English in XAML.** `WadTreeView.xaml:137` `Message="Click here to load new wad file."` keeps the origin literal; the TE content browser has the same
  message localized (`EmptyStateMessage`). Use `Localize`.
- **Search boxes not in the plan.** TE Keyboard Layout ("Search for command") and the WT Mesh Editor mesh list keep a `TextBox` with a search button, as
  SoundTool had before S2. For the R9 backlog, so all three apps look alike.

## Part 2: cross-lane consistency (summary)

| Topic | What the lanes did | Verdict |
|---|---|---|
| `ThemeDefinitionChanged` subscriptions | Every lane subscribes on `Loaded` with `-=` then `+=` and unsubscribes on `Unloaded` (TE, TLW, WT, SS, WB); `Panel2DMap` also in `Dispose`; static subscribers (`StudioIcons`, `HostedThemeRoots`, `EditorThemeService`) are once per process. | Consistent and leak-free; duplicated (S4). The two TLW `ThemeChanged` subscribers are the exception (B1). |
| Token lookups in code | Seven implementations with six fallbacks. | S4. |
| Empty states | SS, WB, TLW use `EmptyState` (C# too: `OutlinePaneContributor`, `PlaceholderPaneView`); TE content browser uses a muted `TextBlock`. | Nit. |
| Footers | `DialogFooter` in TLW (6), WB Options, TI `EngineHelpWindow`, SS Agent review; TE and WT footers wait (Q4). | As planned. |
| Section headers | `SectionHeader` and `SectionGroupBoxFlat` in TE (2), WT (4), TLW (1), TIW and SS (`GroupHeaderToggle`). | Consistent. |
| Muted text | `MutedText` everywhere; lane I kept row parts on the row colour, lane W put `MutedText` in a selectable grid. | S2. |
| Status | `Status.Severity` in TE Level Settings, Keyboard Layout, Operation dialog, ST samples, SS String Table band; TLW Material editor keeps a literal. | B2. |
| Test hosts | `DarkUiTestApplication` in TE; copies in WT and ST. | S3. |
| Generic helpers in an app | `TokenBrushes` in TombEditor (belongs in DarkUI.WPF); `TombLibWpfViewTests` lives in TombEditor.Tests because TombLib.Tests has no DarkUI resources (accepted in `ff7550a13`). | S4; the test placement is fine. |
| Library use | `SearchBox` with `IsSearchIconVisible="False"` next to an extra search button (ST) matches the origin; `ColorPickerButton` with a `Background` workaround (WT) contradicts the library fix. | Nit (W6 workaround). |
| Codemods (E12, W8, T7, I11, I12) | 137 XAML files replayed: alias and metric rewrites exact; the one refusal (`PaletteView.xaml.cs:36`) and the bridge hand edit are documented and right. | No wrong rewrite. |

## Part 3: the real apps

Setup: robocopy of `BuildRelease (x64)\net10.0-windows` (built from HEAD) into `C:\Users\Nicke\AppData\Local\Temp\claude\s\615631757529\scratchpad\rv6\<app>`;
the 14 `.git` gitfiles that the output carries under `TIDE\LuaLS\meta\3rd\*` (from `TombIDE.Shared`'s `LuaLS.zip`) were deleted from the copies before
any run. Each exe was started with `SetErrorMode(0x8003)` and stdout and stderr redirected; every PID was recorded and every process was closed by
`WM_CLOSE` and exited. All stderr files are empty; no log has an error except the one TombIDE item below. The captures are in the same folder.

| App and theme | What was opened | Result | Captures |
|---|---|---|---|
| Tomb Editor, Dark | Main window; Level Settings (Game, Texture Files, Sound Sample Paths, Path Placeholders); Options (General, User interface, 3D window, Node editor); Keyboard Layout | No exception, no missing resource. Status error faces on the four invalid paths, readable (white on `#6C2121` with the red frame). The sidebar selection is the inactive grey at rest and the accent while the tab strip has focus (L10). The `ColorPickerButton` swatches paint white and grey (E4 with `dbd0088d7`). Statistics bar, status bar (E10), flyby timeline (E9), content browser search and empty state (E7) look right. | `te-dark-main.png`, `te-dark-levelsettings.png`, `te-dark-levelsettings-soundsamplepaths.png`, `te-dark-options-userinterface.png`, `te-dark-keyboardlayout.png` |
| Tomb Editor, Light | Main window; Level Settings; Options (User interface) | No exception. Status faces light pink with a red frame; text readable everywhere; timeline and status bar follow the theme. | `te-light-main.png`, `te-light-levelsettings.png`, `te-light-options-userinterface.png` |
| Tomb Editor, Classic | Main window; Level Settings; Keyboard Layout | No exception. Grey Classic chrome; checked tool bar buttons darker; status faces pink without a frame (known, review 4 nit). | `te-classic-main.png`, `te-classic-levelsettings.png`, `te-classic-keyboardlayout.png` |
| WadTool, Dark | Main window with `TombEngine.wad2`; Animation Editor for LARA with State changes and Anim commands; closed the editor; Options; Mesh editor; the save prompt | No exception. W1 verified in the app: closing the Animation Editor closed both tool windows. The active `Destination` band (W2, `#3E495A`) and the plain `Source` band; Bezier blending curve (W5) and the timeline (T2d) are fine. One defect: S2 (muted state names on the selected row). | `wt-dark-main.png`, `wt-dark-animationeditor.png`, `wt-dark-statechanges.png`, `wt-dark-animcommands.png`, `wt-dark-mesheditor.png`, `wt-dark-options.png`, `wt-dark-confirm.png` |
| SoundTool, Dark | Main window empty and with `Sounds.tr4.xml` (360 sounds); Options | No exception. `SearchBox` beside the search button (S2 of lane S). The `[not found]` error row was not exercised (no reference project, so no sample resolves). | `st-dark-main.png`, `st-dark-options.png` |
| TombIDE.Wpf, Dark | Start page; New Project steps 1 and 2; Create (with `--config-dir` in the scratchpad) | No exception from the UI. The command center box (I7), tiles, the empty start page and the wizard are fine; the creation error shows as readable error text. Create fails because the build output has no `TombIDE\Assets` folder (not R8, see below). | `tide-wpf-dark-start.png`, `tide-wpf-dark-newproject.png`, `tide-wpf-dark-newproject-step2.png`, `tide-wpf-dark-project.png` |
| TombIDE.exe, Dark | The classic start window | No exception. | `tide-classic-exe-0.png` (the classic IDE, Dark theme) |

Not reached: the Scripting Studio (it needs a project, and the build output cannot create one), the TE node editor (needs a TombEngine level with event
sets), and the TIW switcher and help menus (their popups did not open under UI Automation invoke; `tide-wpf-dark-switcher.png` shows only the start page).
Their R8 changes are covered by the suites above, not by this run.

Observed in the apps but not caused by R8 (for the backlog, no action in R8):
- Light: the sector-option buttons of Tomb Editor that sit on a colour face invert their glyph like every icon, so the black "wall" button is black on
  black and the dark-blue one nearly so (`zoom-te-light-sector.png` against `zoom-te-dark-sector.png`). The inversion predates R8 (T1 only re-keyed it).
- Level Settings, Sound Sample Paths: the origin browse button (`LevelSettingsWindow.xaml:697`, `Height="26"` in `RowHeight="30"`) is clipped at the
  bottom by the cell (`zoom-te-ls-browse.png`). The line is origin's (2026-10-30); E3 converted the other three browse buttons, not this one.
- WadTool: closing the Mesh editor with its close button marks the wad changed (the title gains `*` and the save prompt appears).
- TombIDE.Wpf: `ProjectCreator` cannot create a project from the build output (`DirectoryNotFoundException` for `...\TombIDE\Assets`); the engine
  templates are not part of the build.
- The build output ships 14 `.git` gitfiles (`gitdir: ../../../.git/modules/...`) under `TIDE\LuaLS\meta\3rd`; a copy of the output keeps them. Strip them
  from `LuaLS.zip` or skip them in the extract target.
- Cleanup done: the two `%LOCALAPPDATA%\Tomb_Engine_Team\*_Url_*` folders the runs created today (WadTool and SoundTool, both naming the scratch path) and
  the empty `%APPDATA%\TombIDE\WpfPreview` folder the first TIW run created were deleted; no other user folder changed.

## Owner items (each with a recommendation; the owner vetoes)

- **O1. `HostCSharpColour` and the exit criterion.** The ratchet came with review 4 S7, after section 5 was written, and has no allow-list; 212 reads in
  48 files remain, most of them domain palettes (2D map, texture maps, room colours of the depth bar, splash and picture previews, the Demo comparison
  form) plus derived colours (nit) and literal fallbacks (S4). Recommendation: treat it as a ratchet only for R8 (it may not rise), fix the scan, and give
  it a per-file allow-list with reasons in R9, when the 2D map and texture map palettes get their tokens.
- **O2. Muted text in selected rows.** Library rule (`MutedText` follows the selection text inside a selected cell or list item) or per site.
  Recommendation: the library rule; every list that shows muted parts needs it and lane I already wrote it down as a rule.
- **O3. Where the shared token helper lives.** DarkUI.WPF (all hosts can use it, the Workbench and the studio included) or TombLib.WPF.
  Recommendation: DarkUI.WPF, next to `ThemeManager`.
- **O4. The squiggle colours of the bridge.** Allow-list them as editor-surface colours or map them to `Color_Status_Error_Border` and
  `Color_Status_Warning_Border`. Recommendation: allow-list; the editor theme decides that surface, and a light editor theme under a dark app would get
  app colours otherwise.

## Order

B1 and B2 first (TLW, TE allow-list, bridge allow-list; one ratchet regeneration), with S5 in the same status commit. S1 in TE (one view and one test).
S2 and S4 are small lane L slices (TextBlock style; `ThemeTokens`) followed by mechanical host commits; S3 is test-only. The nits can ride with those
slices. Then R8 is complete except T6 and U7, which wait for the 10.9 preview.
