# DarkUI.WPF rework: review 5 (R8 lane I, 28a3fb10e..b205f99c0)

Reviewer: Opus, 2026-12-06 (RV-I of `DARKUI-WPF-R8-PLAN.md`). Read-only on the repository except this file. Evidence beyond reading:
- Built and run in Release (x64) in this worktree: DarkUI.WPF.Tests **341 of 341**, TombLib.Workbench.Tests **269 of 269** (1 manual test skipped),
  TombIDE.Wpf.Tests **191 of 191**, TombIDE.ScriptingStudio.Tests **997 of 997** (2 skipped, 10.5 minutes). The worktree is clean after the runs.
- One throwaway WPF probe in the session scratchpad (`chipprobe`, references the built `DarkUI.WPF.dll`, merges `Generic.xaml`, Dark): a `Badge` with
  `ChipBadge` and a local style `FontSize` 10 (the TIW chip styles) shows its text at **11**, the badge itself at 10; a `TextBlock` with an inline style
  without `BasedOn` takes the inherited **12** (the window default), with `BasedOn` the implicit style **11**.
- WCAG ratios computed from `darkui-tokens.json` where they decide a finding.
- The coordination note of the 10.9 host lane read in `C:\ls8\temp\release-1-0\api-10.9\STATE.md` (line 82 to 85).

Read: the R8 plan (status and lane I notes, sections 0, 1, 2.1 to 2.4, 4), review 4, the token table section "Readers outside DarkUI.WPF", AGENTS.md,
the whole diff of the 12 commits, the DarkUI templates the lane builds on (`SearchBox`, `Badge`, `GroupHeaderToggle`, `DataGridRow`, `DialogFooter`,
`TextBlock`), the deleted `ListSearchBox`, and the code-behind of every migrated view.

**Verdict: merge lane I after B1 (about an hour), with S1 to S5 before or right after the merge.** The lane is careful work: every slice of the plan is
there, the theme identity of the IDE reads the kind, `FlatControls` is gone without a trace, every new brush read is a `DynamicResource`, no colour
is read once in code, the bridge edit is 33 one-line value swaps that match the token table, and the ceilings are exact (the ratchet test fails on
a ceiling that is too high, and it passes at HEAD). One change makes text unreadable in a supported setup (B1). The should-fixes are small: S1, S2
and S4 are Classic or accessibility losses, S3 and S5 are library gaps that the lane exposed (lane L can take them after the merge).

## Blocker (must fix before the merge)

### B1. String Table: the rows paint app-theme faces under the text of the editor theme

- Evidence: `SS/Languages/IrisScript/StringTable/StringTableEditorView.xaml:55` makes `RowStyle` `BasedOn` the DarkUI `DataGridRow` style and sets
  `Status.Severity` (:58, :61). The grid draws on the editor theme, not the app theme: `Background` and `Foreground` of the grid are
  `EditorSurfaceBackground` and `EditorSurfaceForeground` (:186-187), and the text cells set `EditorSurfaceForeground` (:19). The DarkUI row now paints
  `Brush_Status_*_Background` (opaque, app theme) and, on hover, `Brush_List_Overlay_Hover` (`DarkUI/DarkUI.WPF/Styles/DataGrid.xaml:325`, opaque
  `#F2F2F2` on Light), with the hover and selection outlines, under cells whose background is transparent (`CellStyle`, :44).
- Scenario: the editor theme is chosen freely in Options (`EditorThemeService.Select`, `ThemeOptionsPage`: the catalog is not filtered by the app
  theme). Light app with a dark editor theme: every hovered row is near white under light text (`#D4D4D4` on `#F2F2F2`, 1.3:1), an error row is
  `#F2DEDE` under the same text (1.2:1). Dark app with a light editor theme: a warning row is `#352A05` under black text (1.5:1). Before the lane the
  row was the WPF default row (the explicit `RowStyle` skipped the DarkUI one): no hover fill, and tints of 16 and 14 percent that read on any surface.
- The plan (C1 table, "row `Status.Severity`") did not see that this grid is painted by the editor theme; the slice followed it.
- Fix: keep the row off the DarkUI row: drop the `BasedOn` and `Status.Severity`, and give the two triggers translucent tints again, from the editor
  theme if it has them (the colours of `EditorResourceKeys.DiagnosticsRendererErrorBrush` and `...WarningBrush` at 0.16 and 0.14; the bridge defines
  both) or the old `Color_Text_Error` and `Color_Text_Warning` tints. Keep `AlternationCount="0"`. Add a test that the row has no `OverlayBrush` trigger (or no
  `ControlChrome`) and that the severity tint is translucent. Record in the plan (C1 table) that the String Table rows stay on the editor surface.
  The `InfoBarBand` of the same view is fine: it sits above the grid on the app surface.

## Should fix

### S1. Classic: two presses paint opaque black under dark content

- Evidence: `SS/Workbench/CommandCenterBox.xaml:80` and `TIW/Views/ShellStyles.xaml:381` (`ShellRowCloseButton`) press with `Brush_Overlay_Pressed`,
  which is `#FF000000` on Classic; the command center text and glyphs are `Brush_Text_Muted` `#303030`, the close icons are dark. The test documents
  it instead of fixing it (`CommandCenterBoxChromeTests.cs:44-47`, "the press of Classic is opaque").
- It was so before the lane (the old `Opacity_PressedHighlight` is 1 on Classic), so it is not a regression, but the lane had the fix at hand and used
  it for the tile (`ShellStyles.xaml:175`, see deviations).
- Fix: `Brush_Button_Overlay_Pressed` at both sites. Its values equal `Color_Overlay_Pressed` on Dark, Light and Black (`#80000000`, `#40000000`,
  `#80000000`), so no pixel moves there, and it is `#7C7C7C` on Classic (the muted `#303030` reads 3.2:1 on it, black 5.0:1; on the opaque black it
  is 1.6:1). Drop the Classic exception from the test and assert the
  key; add the row close button to `HoverFillTests` or a sibling press test.

### S2. Find in Files and References: the group chevron no longer follows a selected row

- Evidence: `ResultGroupHeader` is now `BasedOn` `GroupHeaderToggle` (`SS/Features/Results/ResultStyles.xaml:19`), whose chevron strokes
  `Brush_Text_Muted` (`DarkUI/DarkUI.WPF/Styles/SectionHeader.xaml:115`). In `ResultListView` the header is the content of a selectable list row and
  takes the row foreground (`ResultListView.xaml:24`); the old chevron stroked that foreground at 0.7.
- Scenario: a selected group row. Classic: `#303030` on the black selection, 1.6:1 (old: white at 0.7, about 10:1). Dark: `#A9A9A9` on `#4B6EAF`,
  2.2:1 (old about 3.3:1). Light and Black pass. The folder text of the same header still follows the row (it inherits), so only the chevron is lost.
- Fix (library, one line, lane L owns the file): stroke the chevron with `{TemplateBinding Foreground}` at `Opacity` 0.7, as before. Over the
  header band this is 4.3:1 or better on all four themes (Light 4.3, Classic 4.7, Dark 4.9, Black 6.8), so review 4's 3:1 check still holds; on a
  selected row it follows the selection text. Re-record the four `GroupHeader` cells. If lane L cannot take it now, a local copy of the template in `ResultStyles.xaml` is the fallback
  (allow-listed with this reason).

### S3. The chips of the shell are 11 px instead of 10 px

- Evidence: the four chips set `FontSize` `Metric_SmallFontSize` on the `Badge` (`TIW/Views/StartPageView.xaml:36` twice, `LevelDetailsView.xaml:29`,
  `TitleBarView.xaml:141`), as their design comments say ("10 px"). The badge presenter (`DarkUI/DarkUI.WPF/Styles/Badge.xaml:39`, :75) shows a string
  through a `TextBlock` that the implicit `TextBlock` style sets to 11; a style setter beats the inherited 10. The probe above shows 11. Before the lane
  each chip had its own `TextBlock` with a local `FontSize` 10.
- Fix (library, lane L): in both badge templates, give the presenter a `ContentPresenter.Resources` `TextBlock` style `BasedOn` the implicit one that
  binds `FontSize` to the badge (`{Binding FontSize, RelativeSource={RelativeSource AncestorType={x:Type controls:Badge}}}`), and a `BadgeTests` case
  that a badge with `FontSize` 10 shows its text at 10. Until then the chips are a 1 px visible change that the lane notes do not list.

### S4. The search count of the Level and Plugin Manager is no longer reachable by UI Automation

- Evidence: the count was a `TextBlock` in the content of `ListSearchBox` (deleted), an element of its own with the ids `LevelSearchCount` and
  `PluginSearchCount`. It is now `SearchBox.StatusText` (`TIW/Views/LevelListView.xaml:341`, `PluginListView.xaml:302`), a `TextBlock` inside the
  `TextBox` template, which has no automation peer; `SearchBox` adds none.
- No test or script in the repository uses the two ids any more (the lane updated `LevelManagerViewTests`), so dropping the ids is acceptable, but a
  screen reader no longer hears "1 of 4".
- Fix: bind `AutomationProperties.ItemStatus` to `SearchCountText` at the two sites now; better, have `SearchBox` set `ItemStatus` from `StatusText`
  (lane L, one line in the style) and test it in `SearchBoxTests`. Update the two sentences of `TOMBIDE-WPF-REWRITE-PLAN.md` (:731, :775) that
  still promise the `ListSearchBox` ids.

### S5. Escape on an inline toggle of the find box clears the find text

- Evidence: `SearchBox.OnKeyDown` (`DarkUI/DarkUI.WPF/CustomControls/SearchBox.cs:181`) clears on Escape without looking at the source. The Find in
  Files toggles live in `InlineContent` (`FindInFilesView.xaml:48-77`), so a `KeyDown` from a focused toggle bubbles through it.
- Scenario: Tab from the find box to Match Case, press Escape: the query (often a long regular expression) is gone.
- Fix (library, lane L): handle Escape and Enter only when `e.OriginalSource == this` (or `IsKeyboardFocused`), with a `SearchBoxTests` case. See
  also owner item O2 for Escape inside the find box itself.

## Nits

- **Ratchet commits.** I7, I8 and I9 leave freed ceilings for I10, so their DarkUI.WPF.Tests fail (`HostRatchets.cs:72`, "lower it"). Rule 7 asks
  every slice to pass. No rewrite is needed for a merge of the whole lane; later lanes regenerate in the slice that frees the ceiling.
- **D16 site left out.** `SS/Features/ScriptCatalog/CatalogGridColumns.cs:94-101` builds the cell `ElementStyle` as `new Style(typeof(TextBlock))`
  without `BasedOn`; D16 lists it and I10 owns the file, but neither the commit nor the lane notes mention it. The size is not affected (the DarkUI
  `DataGrid` style sets 11 and the cells inherit it), only the ClearType hint and the layout rounding of the implicit style are lost. Fix:
  `new Style(typeof(TextBlock), (Style)Application.Current.FindResource(typeof(TextBlock)))`; the selected row still recolours the text, because the
  DarkUI row sets the inherited `TextBlockForeground.Inherit`.
- **Script Catalog margins.** D20 asked for one margin set; the footer is still `6,2` against `4` elsewhere (`ScriptCatalogView.xaml:159` against
  :27 and :35).
- **Details comment.** `DataGridDetails.xaml:8` says "the font of the grid"; the text takes the implicit size 11, not the grid's font. Say so, or bind it.
- **Command Center content offset.** `ShellStyles.xaml` `ShellCommandCenterButton`: the old presenter was placed by `Padding` from the outer edge;
  `ControlChrome` places it inside the 1 px frame, so the content moves 1 px. Harmless; mention it in the I7 body if the commit is reworded.
- **Tests.** `CommandCenterBoxChromeTests.cs:63` adds a null-forgiving `!` (AGENTS.md); `ResourceKey as string ?? throw ...` avoids it. The same file
  and `ColumnPriorityTests.cs` write `System.Windows.Controls.Primitives.ButtonBase` and `System.Windows.Media.SolidColorBrush` in full where a `using`
  would do.
- **Dead command.** `StringTableViewModel.ClearFilterCommand` has no view any more (the Escape binding went with I5); only
  `StringTableEditorTests.cs:518` calls it. Keep it as the view model API or delete it with the test line.

## Owner items (each with a recommendation; the owner vetoes)

- **O1. Coordination with the 10.9 host lane.** `STATE.md` (:82-85) asks to message session `local_d7130cc2` before touching
  `NickelonyThemeBridge.*`. The lane notes say the edit is the keys of the slice only; there is no record that the message was sent. The edit is 33
  lines of `Color=` values in the `.xaml` and, in the `.cs`, one added overload, `FlatControlsUri` removed (public) and the subscription moved to
  `ThemeDefinitionChanged`. A 10.9 rename of the resource keys of the packages touches the same lines (`x:Key` side), so every one of them will conflict,
  trivially. Recommendation: merge lane I first and send the message now with the commit ids (`76b30e280`, `05416bd09`, `9e5b0859d`); the host lane
  then resolves by taking its key and this lane's colour on each line.
- **O2. Escape in the Find in Files box.** With `SearchBox`, Escape in a non-empty box clears it (plan C3 default); before, Escape did nothing there.
  The other migrated boxes are filters, where clearing is the expected Escape. Recommendation: `ClearsOnEscape="False"` on the find box only (the query
  is a search, not a filter; the clear button stays). Not listed in the lane notes as a visible change either way.
- **O3. String Table message band.** The band is always `Warning` (`StringTableEditorView.xaml` `Severity="Warning"`), as the old text was always the
  warning colour. Recommendation: keep it; give the view model a severity only if an informational message appears.

## Answers to the brief

- **Panels, keyboard, commands, bindings.** Preserved: Find in Files Enter still runs the search (the toggles handle Enter themselves), the
  `PaneFocus` targets and `FindBox.Focus()/SelectAll()` work on the `SearchBox`, Script Catalog keeps Up, Down, Escape and Return as input bindings
  (they run before `OnKeyDown`, and `ClearsOnEscape` is False), Explorer and Outline filters clear through `TextChanged`, the String Table filter's
  Escape moves from a `KeyBinding` to the box (same effect with text; with no text Escape is no longer swallowed). Problems, References and Output
  keep their commands and automation names. Tab order of the find bar is unchanged (box, three toggles, details switch). Exceptions: S5, O2.
- **Automation ids.** `LevelSearch` and `PluginSearch` are kept on the box; `LevelSearchCount` and `PluginSearchCount` are gone (S4). No other
  automation id changed.
- **Theme switch.** Every added brush read is `DynamicResource`; the `StaticResource` reads are styles and metrics, which hold no colour, and the
  palette is one swapped dictionary (no template swap), so a `BasedOn` captured at load stays valid. No brush is read once in C#. The theme identity
  subscribers move to `ThemeDefinitionChanged`, which `ThemeManager.Apply` raises right after `ThemeChanged`; the remaining `ThemeChanged` subscribers
  (TLW `DialogsThemeBridge`, `HostedThemeRoots`) still run before the bridge, as they did by subscription order.
- **`NickelonyThemeBridge.xaml` (I2).** Every changed line matches the alias table (`Color_Background` -> `Color_Surface`, `_Alternative` ->
  `Color_Surface_Header`, `_Low` -> `_Sunken`, `_High` -> `_Raised`, `Color_Highlight` -> `Color_Focus`, `Color_Text_OnHighlight` -> `Color_Selection_Text`)
  and the four overlay rows of "Readers outside DarkUI.WPF". Pressed and checked find bar text stays readable on all four themes (Classic: white on the
  opaque press). The file stays small: no line added or moved. The weakened alpha check of `ThemeBridgeCoverageTests` and `HoverFillTests` (now "paints
  something" plus a 3:1 text check) is right for opaque list overlays.
- **I6 font size (D16).** Intended, not a regression. D16 names exactly this ("these drop the DarkUI font size"); the 12 is the system default that an
  inline style without `BasedOn` inherits where no ancestor sets a size (probe), not a TIW design size, and siblings show it: `GameSectionHeader.xaml:48` ("Show details", inline
  style) was 12 while :61 ("Hide details", no style) was 11; the form labels and values of the setup pages were 12 next to 11-px controls. No changed
  site sits under a parent with an explicit `FontSize` (`TitleBarView`'s 12 holds none of them; `NewProjectView`'s two 12s are local on headings).
  Sites with a local `FontSize` do not change. The chips are a separate, unintended change (S3).
- **I7 Classic press.** The tile press on `Brush_Button_Overlay_Checked` is right: Dark is identical (`#404B6EAF`), Light is within a few units of the
  old blend, Classic becomes `#7C7C7C` instead of opaque black. The command center and row close presses were left on the opaque Classic press (S1).
- **I8.** Complete: no key, merge, reader, URI or allow-list entry of `FlatControls` or `Workbench_Flat*` is left; only the `Legacy_Overlay_Hover_Opaque`
  note in `darkui-tokens.json` and the `FlatStylesTests` summary name it, as history. `FlatStylesTests` keeps the three old cases on the DarkUI styles.
- **I9.** String Table: B1. Agent review: tints on the status faces read 4.5:1 or better (they sit on the app surface, so the app faces are right); the
  footer tab order is now Select all, Select none, Accept, Reject, which matches the visual order (before, Reject came before Accept in Tab order while
  it was drawn after it): an improvement. Options footer: same tab order as before (Reset, Apply, OK, Cancel), `IsDefault` and `IsCancel` kept;
  `EngineHelpWindow` loses the band as Q9 says.
- **I10 against D19 and D20.** D19: left edge 6, symmetric 3 px, one family and size, value box auto height, shared label width, row foreground on a
  selection (bound to the row, so the inactive selection is right too): done. D20: watermark, flat buttons with studio SVG icons (both icons exist):
  done; one margin set: not quite (nit). The cell style of `CatalogGridColumns.cs` is still without `BasedOn` (nit).
- **Ratchets.** Lowered honestly: the test fails when a ceiling is above the count, it passes at HEAD, every ceiling went down or out, and no file
  entry was added. `HostOverlayPair` and `HostThemeIdentity` are 0 for SS, TIW and WB; `HostCornerRadiusOther` is 0 for SS and TIW.
- **AGENTS.md.** File-scoped namespaces, `DynamicResource` brushes, localized texts (`TombIDE.Search.Clear`, `OptionsLabels.ClearSearch` with an
  English default like its siblings), CRLF and ASCII in every touched file (four views that were LF before stay LF, untouched by the rule). Exceptions
  are the test nits above.

## The deviations of the lane notes

| Deviation | Verdict | Reason |
|---|---|---|
| I1: package files by `IsDark` (new `GetPackageThemeUris(ThemeDefinition)`), the `Theme` overload kept | Accept | `ThemeResolver` derives the base theme from the kind, so both give the same files for every theme; the kind is the direct statement. |
| I1: Classic starts on the light icon surface | Accept | Q15, approved. |
| I2: find bar checked reads the button overlay (Light `#BED6ED`) | Accept | Listed in the token table and the plan. |
| I4: `AlternationCount` 0 on the result list; Problems `GroupItem` unchanged | Accept | The old rows had no alternation; the `GroupItem` only hosts the header. |
| I5: `ListSearchBox` deleted, the two count ids gone | Accept with S4 | Nothing reads the ids; the count must stay reachable by automation. |
| I5: Script Catalog `ClearsOnEscape` False | Accept | Its view model clears at once, without the debounce. |
| I6: String Table cell styles, result row parts, icon preview labels, `SubPageHeadingView` chevron left as they are | Accept | Each has a stated reason that holds (editor font, row colour, preview surface, image). |
| I6: 24 inline TIW styles `BasedOn`, text 11 instead of 12 | Accept | D16 (see the answers). |
| I7: tile press on `Brush_Button_Overlay_Checked` | Accept | Same Dark pixels, readable Classic. Apply the same reasoning to S1. |
| I7: shape chip scrim keeps `#CC000000` with `Metric_CornerRadius_Chip` | Accept | Domain literal over a picture, allow-listed by L2. |
| I9: String Table rows on the DarkUI row with `Status.Severity` | Reject | B1. |
| I9: Agent review on opaque status faces | Accept | App-surface window; contrast holds. |
| I10: no golden re-recorded | Accept | No DarkUI cell shows the details; DarkUI.WPF.Tests pass. |
| I7 to I9 leave ceilings to I10 | Reject for later lanes | Nit above; no action for this merge. |
| Visible: flat toolbars in Find in Files and Script Catalog, clear button in the TIW search boxes, Options watermark | Accept | Planned (C2, C3, D20). |
| Not listed: chips 10 to 11 px, Escape clears the find query | Fix or decide | S3, O2. |

## Order

B1 in lane I before the merge (SS only). S1, the view half of S4 and the nits in lane I (`ShellStyles.xaml`, `CommandCenterBox.xaml`, the two list
views and `CatalogGridColumns.cs` are owned by the lane). S2, S3, S5 and the library half of S4 are DarkUI.WPF changes for lane L (one small serial
slice, re-recording the four `GroupHeader` cells); they do not block the merge. Send O1's message before the merge.
