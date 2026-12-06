# DarkUI.WPF rework: review 4 (R8 lane L, 112af06a0..18e7529ff, plus f4769137b)

Reviewer: Opus, 2026-12-06. Read-only on the repository. Evidence beyond reading:
- `Tests/DarkUI.WPF.Tests` built and run in Release in this worktree: **320 of 320 pass**; the worktree is still clean after the run.
- The four golden sheets of `112af06a0` and `18e7529ff` compared pixel by pixel over the old 2144 rows: the only difference on every theme is the box
  (9,1453)-(223,1471), 2896 px, which is the `TabControl.Sidebar` Normal and Disabled cells that L10 names. The "old cells byte-identical" claim holds.
- One throwaway WPF probe in the session scratchpad (`selprobe`, plain WPF, no DarkUI): a `TabControl` with a `TextBox` on its page and an OK button
  outside it. Focus on OK: `Selector.IsSelectionActive` of the tab item is False; focus in the page's TextBox: **True**; focus on the tab item: True.
- WCAG ratios computed from `darkui-tokens.json` for every new pair (quoted where they decide a finding).
- The new golden rows were viewed (crops of `WinRoomEdit.png`, `Dark.png`, `Light.png` from row 2144 down).

Read: the R8 plan (status, sections 0, 1 C1 to C10, 2.2, 2.3, 4), the rework plan (R6 template pattern and every decisions section), review 3, the
token table, AGENTS.md, the whole diff of the 12 slices and the status commit, and the guard test infrastructure.

**Verdict: the app lanes can start after four small fixes (B1 to B4, about half an agent-day together).** The library is in good shape: every new
template is one `ControlChrome` with one radius, reads `Brush_*` through `DynamicResource` only, has no storyboard, and the alias ceiling inside
DarkUI.WPF stays 0. `InfoBarSeverity` has no consumer left anywhere. The blockers are the ones the app lanes would build on or trip over: the sidebar
selection rule is active whenever a field of the page has focus, the scan sanity test fails as soon as the lanes succeed, the search box's clear does
not reach a view model with the default binding, and the XAML namespace of the new API should be decided before hundreds of call sites write it.
Should-fixes S1 to S4 are library-only and can land in parallel, but each should precede the first app slice that uses the control it touches.

## Blockers (must fix before the app lanes)

### B1. The sidebar tab is "active" whenever any field of its page has the keyboard focus

- Evidence: `Styles/SidebarTabControl.xaml:60-69` switches the selected tab to `Brush_Selection` with `Brush_Selection_Text` on
  `Selector.IsSelectionActive`. That property belongs to the `TabControl`, and the tab control's page content is inside it. The probe above shows it is
  True while a `TextBox` on the page is focused.
- Scenario: TE Level Settings, TE Options, WT Options and WB Options (the four users, all with a page full of fields). Today their local override
  keeps the selected tab #5C5C5C. The plan deletes those overrides in the lanes on the premise "Dark is pixel-identical" (C8, Q6). After that, the
  selected tab turns #4B6EAF with white text as soon as the user clicks into any field, which is almost always in an options dialog. It is grey only
  while focus is outside the tab control (the footer buttons). Even with the overrides in place, the active trigger already turns the header text
  white on Dark while a field is focused.
- The L10 re-record itself is what the plan asked for: the DarkUI cell had no override, so its rest state moved from the active to the inactive
  colour on all four themes. The defect is the condition, not the golden.
- Fix: condition the active state on the tab strip, not on the selector. In the MultiTrigger use `IsKeyboardFocusWithin` of the `TabItem` (its
  content is hosted by the `TabControl`'s content presenter, not under the item, so it is True only when the header has focus). Add a test to
  `SmallLibraryItemsTests`: focus a `TextBox` on the selected page, assert the inactive fill and `Brush_Text`; focus the tab item, assert the active
  fill. No golden changes (the `TabControl.SidebarActive` cell forces the active state).

### B2. `HostScanTests.EachScan_FindsAKnownForm` will fail when the lanes succeed

- Evidence: `Tests/DarkUI.WPF.Tests/HostScanTests.cs:19-23` asserts, on the live repository, alias reads > 0, overlay pair reads > 0,
  `Defaults` uses **> 100**, and other literal radii > 0. The plan's targets for exactly these scans are 0 (2.2: overlay pairs 0 after I2 and I7,
  radii 0 through the C5 metrics; section 5 exit: "every Host*Tests ratchet at 0").
- Scenario: the TE and TIW `Defaults` codemods (E12, I11) take the total from 564 to below 100, and the sanity test fails in a slice that did nothing
  wrong. Each lane would then "fix" the test its own way.
- Fix: test each scan on a fixture, not on the repository: a small in-memory `SourceFile` (XAML and C#) that holds one known form of each kind, and
  assert that each scan counts it exactly once (this also pins the regexes). Keep only the project-folder test on the live tree.

### B3. `SearchBox` clear and binding default

- Evidence: `CustomControls/SearchBox.cs:167` (Escape) and `:190` (clear button) do `Text = string.Empty`. `SearchBox` keeps the `TextBox` metadata
  of `TextProperty`, whose default `UpdateSourceTrigger` is `LostFocus`.
- Scenarios:
  - A view model bound with the default binding (`Text="{Binding Query}"`) does not see a clear until focus leaves the box, and the clear button
    keeps the focus in the box (`:191`, the button is not focusable). Typed text does not reach it either until focus leaves. A filter pane therefore
    keeps filtering by the old text after the user cleared it.
  - A one-way binding (`Mode=OneWay`) is replaced by the local value on the first clear, and the box stops following the view model.
  - `SearchBoxTests.TheBox_KeepsTheTextBoxBehaviour_BindingsAndSelection` (`:244`) tests no binding at all.
- Why before the lanes: about 20 call sites in four lanes (C3 table) will each either add `UpdateSourceTrigger=PropertyChanged` or not. The default
  belongs in the control, and changing it after the lanes leaves dead or inconsistent markup at every site.
- Fix: in the static constructor, `TextProperty.OverrideMetadata(typeof(SearchBox), new FrameworkPropertyMetadata(string.Empty,
  FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.Journal, null, null, true,
  UpdateSourceTrigger.PropertyChanged))` (keep the `TextBox` flags), and clear with `SetCurrentValue(TextProperty, string.Empty)`. Tests: a two-way
  binding sees typing and both clears at once; a one-way binding survives a clear.

### B4. One XAML namespace for the new API, and `StatusSeverity` beside `Status` (owner choice)

- Evidence: the new public surface is split over three CLR namespaces: `DarkUI.WPF` (`Status`, `Patterns`, `TextBlockForeground`, `ThemeManager`),
  `DarkUI.WPF.CustomControls` (`SearchBox`, `Badge`, `EmptyState`, `SectionHeader`, `DialogFooter`, `InfoBar`, and the enum `StatusSeverity`,
  `CustomControls/StatusSeverity.cs:1`) and `DarkUI.WPF.Extensions` (`ComboBoxWheel`). DarkUI.WPF has no `XmlnsDefinition`. The hosts already map
  the prefix `darkUI:` to `DarkUI.WPF` in 113 files and to `DarkUI.WPF.CustomControls` in 2, and use `controls:` and `darkUIControls:` for the
  latter. A view that uses `SearchBox` with `Status.Severity` needs two prefixes, and a view model that exposes a row severity (C1, the Operation
  dialog) needs `using DarkUI.WPF.CustomControls` for an enum whose attached property lives in `DarkUI.WPF`.
- Recommendation (the owner vetoes): before the lanes, add `[assembly: XmlnsDefinition(<one URI>, ...)]` for `DarkUI.WPF`,
  `DarkUI.WPF.CustomControls`, `DarkUI.WPF.Extensions` and `DarkUI.WPF.Converters`, with `XmlnsPrefix` `darkUI`, and move `StatusSeverity` to
  `DarkUI.WPF` next to `Status` (two using lines change: the TIW converter and the TIW InfoBar test). The lanes then write one prefix in the files
  they touch; existing `clr-namespace` prefixes keep working, so nothing else moves. Doing either after the lanes means touching every migrated
  file again. If the owner declines, record in the plan which prefix each lane uses for which namespace.

## Should fix

### S1. Classic: an active section band is black text on an opaque black overlay

- Evidence: `SectionHeader.xaml:57-58` (`IsActive`) and `GroupBox.xaml:195` (`SectionGroupBoxFlat`, keyboard focus within) set `OverlayBrush`
  to `Brush_Overlay_Checked`, which is `#FF000000` on Classic (`darkui-tokens.json:1018` ff.). The header text is `Brush_Text`, `#000000` on
  Classic: 1:1. The new golden rows show the solid black band (`WinRoomEdit.png`, `GroupBox.SectionFlat/Focused` and `SectionHeader/Active`); the
  cells are text-free, so the test cannot see the text. `SectionGroupBox` (`GroupBox.xaml:148`) has had the same defect, but Q8 now spreads the look
  to every D14 section, and the WT main window binds `IsActive` to the panel that has focus (C6), so on Classic the title of the focused WadTool
  panel disappears.
- Fix: in the three active triggers also set the header foreground to `Brush_Selection_Text` (white on Classic, Dark and Black, black on Light; on
  the Dark and Black veils it reads at 9:1 or more), and give the `SectionGroupBoxFlat` and `SectionGroupBox` header presenters
  `TextBlockForeground.Inherit`. Add a test: text over the composed active band reaches 4.5:1 on the four themes. Side effect: the active header
  text on Dark and Black goes from the text grey to white (recommended; it is the selection look). Changing the Classic token instead would move
  the Classic menu check cells.

### S2. Classic: the search glyph and the clear mark of `SearchBox` are invisible

- Evidence: `SearchBox.xaml:62` and `:122` stroke with `Brush_Glyph`, which is `#FFFFFF` on Classic, over the Classic input face `#FFFFFF`: 1.00:1.
  In `WinRoomEdit.png` the `SearchBox` Normal, Focused and WithText cells show no glyph; only the Disabled cell does.
- Fix: stroke both with `Brush_Text_Muted`, the watermark colour (Classic 13.2:1, Light 4.9:1, Black 5.4:1, Dark 3.9:1, enough for a glyph).
  Re-record only the new `SearchBox` cells.

### S3. `MutedText` and `CaptionText` are not muted inside a template that sets `TextBlockForeground.Inherit`

- Evidence: `TextBlock.xaml:24` (base trigger) wins over the `MutedText` setter (`:32`): a style trigger beats a style setter, and `Inherit` is an
  inherited property. Badge, Menu, `SectionHeader`, `GroupHeaderToggle` and the sidebar headers set it on their presenters.
- Scenario: the C4 caption sites and the C6 `ResultGroupHeader` (a file name and a muted folder and count inside `GroupHeaderToggle`) render the
  muted parts in the normal text colour; a count in a `SectionHeader` too.
- Fix: one setter in `MutedText`, `local:TextBlockForeground.Inherit` = False (a style setter beats the inherited value). Test: a `MutedText`
  inside a `SectionHeader` and a `GroupHeaderToggle` keeps `Brush_Text_Muted`.

### S4. Light: a default button with a status keeps white text on the pale status face

- Evidence: `Button.xaml:75` sets `Brush_Button_Default_Text` for `IsDefault`; the status triggers (`:84-102`) change the face and frame only.
  Light `Color_Button_Default_Text` is `#FFFFFF`: on `#F2DEDE` that is 1.29:1. `StatusSeverityTests.AButtonWithAStatus_ShowsItOverTheDefaultFace`
  runs on Dark only, where both text tokens are `#DCDCDC`.
- Fix: the four status triggers also set `Foreground` to `Brush_Button_Text`; extend the test to the four themes with a contrast check.

### S5. `GroupHeaderToggle` has no visible keyboard focus on Dark, Black and Classic (owner choice)

- Evidence: `SectionHeader.xaml:72` removes the focus visual, and `:154-155` draws focus with `Brush_Outline_Focus`, which is transparent on every
  built-in theme except Light. It is a tab stop that does not select anything, so unlike a list row nothing else shows where focus is.
- Recommendation: draw `Brush_Focus` as the outline on `IsKeyboardFocused` for this style (VS Code's own default for `list.focusOutline` is
  `focusBorder`). The alternative, `Focusable` False with the owning list handling the keys, needs keyboard code in every consumer.

### S6. Validation details

- `TextBox.xaml:117`, `ComboBox.xaml:209`, `NumericUpDown.xaml:239`, `SearchableComboBox.xaml:184` bind the tool tip to
  `(Validation.Errors)[0].ErrorContent`. When the error clears, the binding re-evaluates before the trigger goes and logs an
  `ArgumentOutOfRangeException` binding error each time. Use `(Validation.Errors)/ErrorContent`.
- `AutoCompleteBox` passes `Status.Severity` to its text box but has neither the empty `Validation.ErrorTemplate` nor the `HasError` trigger, so a
  validated auto-complete box still draws WPF's red adorner. Add both to its style.
- Document on `Status`: a local `Status.Severity` (a binding) hides a validation error, because the trigger is a style value; and the flat button
  styles and the tool bar buttons draw no status.

### S7. The guard tests catch growth, but some regressions slip through

The ratchets are meaningful: each ceiling is today's count, it can only go down, `Other` is 0 so a new project cannot hide, and the primitive radius
lock-in is 0. They do bless today's counts by design. Gaps:
- Per-project sums (`Infrastructure/HostRatchets.cs:28`): a slice that removes 5 reads from one file and adds 3 to another passes, and regeneration
  then lowers the ceiling over the new reads. Fix: also fail when a file that had no count in the last regeneration has one now (keep a per-file
  section in `host-ratchets.json`, written by the same regeneration).
- The colour literal allow-list is by line range (`Goldens/host-allowlists.json`, `GameSlotView.xaml` 213-242): a PORT merge that shifts lines makes
  the entry stale or lets an unrelated literal fall inside the range. Anchor entries by file and literal value (and an element name where needed).
- Only XAML literals are counted. The C1 table's C# sites (`OperationDialogWindowViewModel.cs:40-52`, `WadTreeView.xaml.cs:468-470`,
  `PopUpInfo.cs:22-24`, `PanelTextureMap.cs:52`) are invisible to every guard. Add a C# ratchet for `Color.FromRgb`, `Color.FromArgb`, `Colors.X`,
  `Brushes.X` and hex strings in files that reference DarkUI.WPF.
- `ThemeIdentityRead` (`HostScans.cs:302`) does not count `ThemeManager.Current.BaseTheme` or `.BaseTheme`, the obvious replacement for
  `Defaults.CurrentTheme` that keeps the enum identity. Add `\.BaseTheme\b`.
- The plan's rule "a `RuntimeThemeSwitchTests` case when it reads a new token" is met for the status brushes only; `Badge` (`Brush_Badge_*`) and
  `SelectionMarquee` (`Brush_Overlay_Marquee`) have none.

### S8. Status tokens in the `darkui` sections of the Light and Black files

- Evidence: `Themes/darkui-light-color-theme.json:185-192` and `darkui-black-color-theme.json:64-71` put the eight status tokens into `darkui`.
  Seven of them have VS Code keys (`inputValidation.*`, `testing.iconPassed`). On Light all seven equal VS Code's light defaults, so they add nothing;
  on Black they are custom values. Dark and Classic, which are exports, carry them in `colors` as `inputValidation.*`.
- Scenario: review 3 S2 again. A user who copies the Light or Black file and edits `inputValidation.errorBackground` sees the change in VS Code
  and none in DarkUI, because the `darkui` override wins.
- Fix: delete the seven redundant Light entries (or, if `BuiltInThemeValuesTests` wants every value explicit, write them under their VS Code keys
  in `colors`); move Black's seven into `colors` under their keys. Only `Color_Status_Success_Background` and `Color_Overlay_Marquee` (no VS Code
  key) stay in `darkui`.

### S9. Token values (owner items, each with a recommendation)

- **Light success face** `#BED7BD` is the rule's output, not the plan's seed ("a green of the same lightness" as `#F2DEDE`, `#F6F5D2`,
  `#D6ECF2`, relative luminance about 0.8; `#BED7BD` is 0.63). It reads heavier than the other three, and the InfoBar success glyph
  (`#388A34`) on it is 2.81:1, below 3:1 for graphics. Recommendation: `#D9EDD7` (text 9.1:1, glyph 3.5:1).
- **Classic success frame** `#2E7D32`: the InfoBar success glyph on the Classic surface `#989898` is 1.78:1. Recommendation: `#004D00`
  (3.5:1 on the surface, 6.3:1 on the Classic success face).
- **Light `Color_Text_Muted` #717171** (L6): accept. It is VS Code's own light default; 4.60:1 on the surface, 4.88:1 on inputs, 3.92:1 on an
  inactive selection. But it is not only `MutedText`: the token has 45 reader files (most of TombIDE.Wpf, ScriptingStudio, the Workbench bridge,
  the dock's disabled text), so all their secondary text lightens on Light. The goldens cannot show it (the cells are text-free). Record it in the
  plan as an owner decision with that scope.
- **Classic `Color_Text_Muted` #303030**: keep it. The Classic surface is mid-grey `#989898`; #303030 is 4.58:1 there, and every lighter grey fails
  4.5:1 (#404040 3.59, #505050 2.80, #6D6D6D 1.79). The worker's "lighter" suggestion trades legibility on the panels, where empty states and
  captions sit, for distinctness. If the owner wants captions to look secondary on Classic, use their smaller size, not a lighter colour.
- **Dark badge face** `#45494A` is 1.16:1 against the surface, so the pill is almost invisible and the badge reads as plain text. Keep it: it is the
  origin look of the ScriptingStudio counts (origin wins in R8), and its text is 6.6:1. Revisit in R9 with the theme picker.
- The other new values pass: text on every status face 4.63:1 or more (Dark success is the lowest), badge text 6.6:1 or more, the marquee follows
  `Color_Focus` (it changes the content browser's marquee from #007ACC to #6897BB on Dark; Q11 covers it).

### S10. `ButtonFlatTemplate` hard-codes centred content

- Evidence: `Button.xaml:176-177`: the presenter is `HorizontalAlignment="Center"` and `VerticalAlignment="Center"` instead of the template
  bindings. `ButtonFlat` is the text button of status bars and pane tool bars; a caller cannot left-align it (a full-width flat row), and
  `HorizontalContentAlignment` is silently ignored.
- Fix: bind both to `HorizontalContentAlignment` and `VerticalContentAlignment`. The implicit Button style sets both to Center, so the cells of
  `ButtonFlatIconOnly` and `ButtonFlatIconAndText` stay byte-identical.

## Nits

- `DialogFooter.LeadingContent` is not a logical child (`CustomControls/DialogFooter.cs:41`): `DataContext` reaches it only once the template is
  applied, and `LogicalTreeHelper` does not see it. Add it with `AddLogicalChild` in the changed callback and override `LogicalChildren`, as
  `HeaderedContentControl` does with its header.
- `DialogFooter.xaml:60-64`: the implicit Button style in `Style.Resources` also reaches buttons in `LeadingContent` (fine) and replaces any host
  implicit Button style inside the footer. Say so in the class remarks.
- `ComboBoxWheel.cs:64`: with the drop-down closed (checked at `:61`), the source is always inside the combo, so this check only matters when
  `OriginalSource` is a `ContentElement` (a `Run` in an item template), and then `IsAncestorOf` throws. The line came from origin; delete it or
  guard with `source is Visual`.
- AGENTS.md: `Status.cs:28, 38`, `ComboBoxWheel.cs:28, 38` and `Tests/Shared/DarkUiTestApplication.cs:24` guard non-nullable parameters with
  `ThrowIfNull`; the rule says not to, and the sibling `TextBlockForeground` does not.
- Literal sizes in new templates where metrics exist or would be natural: `Badge.xaml:27, 61` (6,0 and 5,0), `EmptyState.xaml` (24 px icon,
  `0,0,0,8`, `0,8,0,0`), `SearchBox.xaml` (14 and 16 px parts, several margins).
- Formatting: no blank line before `IsMouseOver` at `NumericUpDown.xaml:75-76`; `ButtonFlatTemplate` puts its triggers without blank lines and the
  disabled trigger last (the R6 order puts it first; no property conflicts today).
- `Brush_Checkerboard` (`Dictionaries/Patterns.xaml`) carries the token prefix but is not a token. Rename it (for example `Pattern_Checkerboard`)
  before slices T and W read it; two call sites.
- `SearchBox` takes the focus frame on `IsKeyboardFocused` (`SearchBox.xaml:136`), so tabbing to an inline toggle drops the frame of the box.
  `IsKeyboardFocusWithin` keeps the find box framed while its options have focus.
- On Classic the input templates draw a sunken bevel instead of `BorderBrush`, so the status frame is not drawn there; the face alone carries the
  status (visible in the `*.Status` rows of `WinRoomEdit.png`). Acceptable; note it in the token notes.
- `ThemeManager.Reapply` (`ThemeManager.cs:79`) decides "built-in" by which `Apply` overload ran last. A built-in applied as a definition (the R9
  catalog loads Light and Black from files) loses the Dark brightness option on `Reapply`. Decide it from the definition (all sources `BuiltIn`, or
  an `IsBuiltIn` flag) when R9 starts.
- `PaletteContrastReportTests` gains the status and badge pairs, but that class asserts no ratio; the real checks are in `StatusSeverityTests:279`
  and `BadgeTests:76` (text only). Glyph contrast (3:1) is unchecked, which is how S9's two glyph values got in.
- `StatusSeverity.Information` and the tokens `Color_Status_Info_*` use two spellings. Keep both: the enum follows WPF and the old `InfoBarSeverity`,
  the tokens follow VS Code's `inputValidation.info*`.
- The InfoBar success glyph reads a border token (`Brush_Status_Success_Border`) because there is no success text token. Fine while S9 holds;
  revisit if a `Color_Text_Success` is ever added.

## The questions of the brief

- **Each new control.** SearchBox: Enter runs `SubmitCommand` with the text and is otherwise left to the default button; Escape clears and is left
  unhandled without text, so a dialog still cancels (`MessageBoxEscapeHandler` only acts on message boxes); the watermark hides with text or without
  a watermark; the clear button is not a tab stop and carries the caller's name. Open: B3, S2. Badge and chip: correct, contrast tested. EmptyState:
  correct; the automation name is the message. SectionHeader and the section styles: S1, S3, S5. DialogFooter: layout, 80 px minimum and
  `IsDefault`/`IsCancel` tested and correct. `Status.Severity`: correct on the nine templates, the order after the focus border is right, selection
  wins on rows; S4, S6. ButtonFlat and ToggleButtonFlat: correct, S10. ComboBoxWheel: origin's rule kept, the TLW forwarder keeps
  `NodeEditorView` compiling with the same behaviour. `ThemeManager.Reapply` and `ThemeDefinition.IsDark`: correct and tested (Classic is light).
- **Theme switch.** No new template reads a colour with `StaticResource`, there is no storyboard, and the alias reads inside DarkUI.WPF stay at the
  ceiling 0 (`TokenReaderTests` passes). The one-element pattern holds: 39 `ControlChrome` templates (floor raised), one radius each, the family
  focus visual or none (`GroupHeaderToggle`, list channel). DPI: every new edge is a `ControlChrome` thickness, which the existing 1.25, 1.5 and
  1.75 tests guard; the glyph paths opt out of layout rounding on purpose.
- **InfoBarSeverity removal.** No consumer is left: `git grep` finds no use on this branch, `origin/Nickelony/NEW-WPF`, `Nickelony/Toolkit-preview.50`
  or `origin/master`, nor in `C:\ls8\src`. The only consumer, `TIW/Converters/SeverityToInfoBarConverter.cs`, now returns `StatusSeverity`, and
  the XAML string values Information, Warning and Error still parse. The numeric values moved (Information 0 to 1), but nothing persists them.
  Nothing is broken.
- **L10.** The re-recorded `TabControl.Sidebar` cells are what the plan asked for (the DarkUI cell had no override). The condition is not (B1).
- **API that the lanes copy.** B3 and B4 are the two that would be costly after the lanes. The rest (`ButtonFlat`, `ToggleButtonFlat`,
  `GroupHeaderToggle`, `DataGridCellButton`, `SelectionMarquee`, `MutedText`, `CaptionText`, `InfoBarBand`, `SearchBox` property names and defaults,
  `EmptyState.Message`/`Icon`, `Badge`/`ChipBadge`, `DialogFooter` as an `ItemsControl`, `SectionHeader.IsActive`) is consistent with the
  existing names and can stay.
- **AGENTS.md.** CRLF and ASCII in every changed file; the XAML keeps the BOM of its neighbours; no `!` in new code; nullable is enabled
  project-wide (no new directives); public members have XML docs; DarkUI ships no English text. Deviations: the guards and literals in the nits.

## Order

1. Before any app slice: B1, B2, B3, B4 (B4 as the owner decides).
2. Before the first slice that uses the control (can run in parallel with the lane starts): S1 before E5, W2 and the WT focus bands; S2 before the
   first SearchBox slice; S3 before I4 and the C4 caption slices; S4 before T's reset button; S5 with I4.
3. Any time in R8: S6 to S10 and the nits; S9's values are an owner yes or no.
