# DarkUI.WPF rework plan: review 2 (the R6 template pattern)

Reviewer: Opus, 2026-12-05. Subject: the R6 pattern as built in `97a2eeb9e` (BevelBorder), `8cc0b465d` (Button),
`6554130e3` (ListBoxItem), `9ace4419a` (goldens) and described in `43bcd3119` (plan, "R6 template pattern").
Read-only on the repository. `DarkUI.WPF.Tests` was run: 118 of 118 pass. A WPF probe was built in the session
scratchpad (`r6probe`, referencing the test build's `DarkUI.WPF.dll`); its results are quoted where they decide a
finding. VS Code's list CSS was checked against `src/vs/base/browser/ui/list/listWidget.ts` (main) and the embedded
`vscode-color-defaults.json`.

**Verdict: copy with changes.** The model is right (one template per primitive, translucent overlay tokens, an
Opacity-only state layer, an outline slot, radius tokens everywhere, the Classic bevel from two tokens). Two things
must change before the third template copies it: BevelBorder blurs at fractional DPI (M1), and layers 3 and 4 plus
the padding wrapper should become one DarkUI.WPF primitive (M2), because the XAML form doubles the elements per list
container, gives the outline a layout size, cannot draw VS Code's dashed and dotted outlines, and gets the inset
geometry wrong once corners are rounded. Both are small now and expensive after 15 copies.

## Must fix before the next template

### M1. BevelBorder draws soft edges at 125, 150 and 175 percent scaling

- `BevelBorder.DrawBevel` (`CustomControls/BevelBorder.cs:105-129`) draws rectangles from the raw
  `BorderThickness` in DIPs. `Border` rounds its thickness to device pixels when `UseLayoutRounding` is set; the
  bevel path does not, and pushes no guidelines.
- Probe (`VisualTreeHelper.SetRootDpi` on a 40x20 element, `RenderTargetBitmap` at the matching DPI, count of
  pixels that are neither the edge colours nor the face):

  | Scale | Old stacked Borders (Classic copy) | BevelBorder | Plain Border | BevelBorder, no edges |
  |---|---|---|---|---|
  | 1.0 | 0 | 0 | 0 | 0 |
  | 1.25 | 0 | 140 | 0 | 0 |
  | 1.5 | 0 | 170 | 0 | 0 |
  | 1.75 | 0 | 200 | 0 | 0 |

  At every fractional scale the whole bevel perimeter is anti-aliased; the old two-Border frame is crisp. Every
  Classic button regressed on a scaled display, and ToggleButton, TextBox, ComboBox, CheckBox and ColorPickerButton
  will follow when their Classic copies are deleted. The goldens are all at 96 DPI, so nothing failed.
- Change: in `DrawBevel`, when `UseLayoutRounding` is true, round each edge thickness and the inner rectangle to
  whole device pixels with `VisualTreeHelper.GetDpi(this)` (the `Border` rule: `Math.Round(value * scale) / scale`,
  and at least one device pixel for a non-zero edge); otherwise push a `GuidelineSet` at the edges. Add a
  `BevelBorderTests` case at scale 1.5 comparing BevelBorder with the stacked Borders (expect identical, as at 96).

### M2. Make layers 2 to 5 one primitive before copying them

The XAML layers are clear, but four separate problems come from expressing them as `Border` siblings, and each copy
would carry all four:

1. **Element count.** Visuals per `ListBoxItem` (item, template and the content's TextBlock): old template 4, new
   template 8. Probe, 5,000 string items, median of 5 runs, window shown off-screen:

   | Template | Non-virtualized create and lay out | Virtualized page scroll, Standard mode | Recycling |
   |---|---|---|---|
   | Old (Border, ContentPresenter) | 654 to 659 ms | 4.0 ms/page | 1.0 ms/page |
   | New (Border, Grid, 3 Borders, ContentPresenter) | 951 to 959 ms (+45%) | 5.2 to 5.8 ms/page (+30 to 45%) | 1.0 ms/page |
   | Lean XAML (no padding Border, `ContentPresenter.Margin`) | 842 to 865 ms | 5.1 to 5.4 ms/page | 1.0 ms/page |
   | One chrome element (probe `Chrome : Decorator`) | 674 to 681 ms | 4.0 to 4.3 ms/page | 1.0 ms/page |

   DarkUI's ListBox does not set `VirtualizationMode`, so Standard (re-creating containers) is the default case.
   For one ListBox this is acceptable; for TreeView (not virtualized by default, review 1 later item 4 asked for a
   5,000-node measurement), DataGrid rows and menus it is the cost that review item 4 warned about. Review 1 also
   asked for nesting without a `Grid` where the host has no border; the ListBoxItem uses a `Grid`.
2. **The outline has a layout size.** An empty `Border` with `BorderThickness` 1 desires 2x2. Probe: a ListBoxItem
   with `Padding` 0 and no content desired 0x0 before and 2x2 now; a Button with `Padding` 0 and `BorderThickness`
   0 desires 2x2 now. The catalog's paddings hide it, so the size goldens pass, but templates with zero padding
   (DataGrid cells, scroll bar thumbs, menu separators, tree item headers) would change size, which is a hard gate.
3. **A Border cannot dash.** VS Code distinguishes the list states in high contrast by line style, all at
   `outline-offset: -1px`: hover `1px dashed` (`listHoverOutline`), selection `1px dotted` (`listSelectionOutline`),
   inactive focus `1px dotted`, focus and focus-plus-selection `1px solid`. In `hc` themes all of them resolve to the
   same colour (`contrastActiveBorder` defaults to `focusBorder`), and a selected row has no background there, so
   with solid-only outlines a hovered row and a selected row look identical. That is the gap the plan's R4 row
   names, half closed.
4. **Inset geometry under a radius.** The state layer is inset with `Margin="{TemplateBinding BorderThickness}"`
   and keeps the full radius `r`. `Border` fills its background with radius `r - t/2` inside the border, so the
   layer's corners do not cover the background's corners. Probe (layer opaque over a red host, compared with the
   host filled directly), pixels that differ / largest channel delta:

   | t, r | Margin = t, radius r (built) | sibling with the same `BorderThickness` (review 1 item 3) |
   |---|---|---|
   | 1, 4 | 28 / 89 | 20 / 62 |
   | 1, 6 | 44 / 89 | 40 / 64 |
   | 2, 4 | 32 / 132 | 20 / 64 |

   The sibling form leaves only the anti-aliasing seam that any stacked translucent layer has; the built form adds
   visible corner crescents that grow with `t`. Review 1 later item 3 asked for the sibling form; it was not
   applied, and the plan's "Shape tokens" still says "padding is at least the radius" (line 162) where review 1
   showed about 0.3 r suffices.

Change (recommended): add one primitive to `DarkUI.WPF/CustomControls`, for example `ControlChrome : BevelBorder`
(the name is a suggestion), and make it the background element of every R6 template:

- Layout is `Border`'s: the child is inset by `BorderThickness` and `Padding`, so the padding `Border` goes away and
  the `ContentPresenter` is the direct child. Elements per ListBoxItem return to 4 (probe: same cost as the old
  template).
- `OnRender`: base (background, border or bevel), then the state fill clipped to the inner geometry (the background's
  own geometry: rect inset by `t`, radius `r - t/2`, pixel-rounded as in M1) under
  `PushOpacity(StateOpacity)`.
- Dependency properties: `StateBrush` and `StateOpacity` (a `double`, the only thing a `VisualStateManager`
  storyboard animates; no shared brush is touched), and for two-brush transitions `PressedBrush` and
  `PressedOpacity` instead of a second element (see S3). `OutlineBrush`, `OutlineThickness` and `OutlineStyle`
  (Solid, Dashed, Dotted) drawn by a `DrawingVisual` that the chrome adds after its child, so the outline is above
  the content (as a CSS outline is, see S4), takes no part in measure, and is not hit-testable.
- All of it reads the one `CornerRadius`, so "every layer reads the same radius token" holds by construction and
  cannot drift in a copy.

If the owner prefers to keep the layers in XAML, the minimum is: drop the padding `Border` (`ContentPresenter`
`Margin` = `Padding` inside the background element), give the state layer the host's `BorderThickness` instead of a
`Margin`, replace the `Outline` `Border` by a small `OutlineLayer : FrameworkElement` (zero desired size, dash
style, radius), and accept the measured element cost for lists. That fixes 2 to 4 but not 1.

## Should fix (with the next templates)

### S1. Flat styles opt out of the bevel by shadowing theme keys

- `ButtonFlatLargeIconOnly` redefines `Brush_Edge_Highlight` and `Brush_Edge_Shadow` in `Style.Resources`
  (`Styles/Button.xaml:364-367`). Style resources are inherited by the button's content. Probe (Classic): a default
  Button placed inside a `ButtonFlatLargeIconOnly`'s content resolves `LightEdgeBrush` to `#00FFFFFF` (flat); the
  same Button outside resolves `#FFFFFFFF`. The shadowed keys also escape the token table's consumer lists.
- The same need returns with every flat variant (tool bar toggle, check box and radio button tool bar styles), and
  `IsInverted` (sunken: Classic TextBox and ComboBox draw the inverted bevel today, `ClassicRoomEdit/TextBox.xaml:39-64`)
  is a second switch for the same concept.
- Change: one property, for example `BevelBorder.Mode` (`None`, `Raised`, `Sunken`) replacing `IsInverted`, plus a
  non-inherited attached `Bevel.Mode` on the control that the template binds with `TemplateBinding`. Flat styles
  set `Bevel.Mode=None`, input templates default to `Sunken`. Keep the visual result of today (no golden changes).

### S2. One focus channel per control; the list focus outline is `list.focusOutline`

- Button: on keyboard focus three things draw the same 1 px ring: the `IsFocused` trigger's `BorderBrush`
  (`Brush_FocusHighlight` = `focusBorder`), the outline slot's `IsKeyboardFocused` trigger (`Brush_Outline_Active` =
  `contrastActiveBorder`, which defaults to `focusBorder` in `hc`), and the `ControlFocusVisualStyle` adorner. The
  outline trigger is dead weight there and makes the pattern ambiguous.
- ListBoxItem has `FocusVisualStyle` `{x:Null}`, so the outline slot is its only focus signal. VS Code draws the
  focused row with `list.focusOutline`, whose default is `@focusBorder` in **dark and light** too (`#007FD4`,
  `#0090F1`), not only in high contrast. Mapping that state to `Outline_Active` (`contrastActiveBorder`, null in
  dark and light) loses it for every normal VS Code theme.
- Change: rule "controls with a focus visual do not use the outline for focus; items without one do". Add the
  fourth outline token the plan allowed, `Color_Outline_Focus` from `list.focusOutline` (built-in values
  transparent, so no golden changes), and use it for the item's `IsKeyboardFocused` state. Keep `Outline_Active`
  for selected and checked.

### S3. Settle the `VisualStateManager` shape now, not after 15 copies

- The plan's section is right that only `Opacity` may move and that brushes must not be keyframed. With one layer
  whose brush a trigger swaps, a fade out of Pressed (release outside the button) shows the hover colour, because the
  trigger reverts the brush at the start of the fade. The plan's remedy, a `HoverLayer` and a `PressedLayer`, adds
  one element per template (two for ToggleButton with Checked and CheckedHover).
- With M2 the same is two `double` properties on the chrome and no extra element. Either way, write the chosen form
  into the pattern before ToggleButton, because ToggleButton is the first template with three overlay states.

### S4. Outline above the content

- Layer 4 sits below the content. CSS paints an outline above the element's content. Wherever content reaches the
  edge (DataGrid cells with their own backgrounds, image tiles in the item browsers' list boxes) the outline would be
  hidden. Put it last (M2 does this with the top `DrawingVisual`; in XAML, after the content with
  `IsHitTestVisible` false).
- Also state where the outline goes for bordered controls: over the outer edge (same rect as the background, as in
  Button), not inside the border (as the ListBoxItem nesting would give a bordered item). That is VS Code's
  `outline-offset: -1px` on the element box.

### S5. The focus visual reads one family's radius

- `ControlFocusVisualStyle` hard-codes `Metric_CornerRadius_Control` (`Styles/FocusVisualStyle.xaml:27-39`). The
  plan says the other templates "move to it with their family"; a TextBox or TabItem would then get the Control
  radius. Add one keyed focus style per radius token in use (`InputFocusVisualStyle`, `TabFocusVisualStyle`), or
  draw focus in the template for those families. Review 1 item 3 asked for exactly this.

### S6. Guard tests that make the copies safe

- A XAML scan test: inside each `ControlTemplate` that has a `StateLayer` (or the M2 chrome), every `CornerRadius`
  references the same `Metric_CornerRadius_*` key, and the focus visual style of that control matches it.
- A size test for an unpadded, empty element per template (catches M2 point 2).
- A DPI test (M1).
- A Button state test like `ListBoxItemStateTests` (hover opacity, pressed brush, default-button hover brush, outline
  at rest is `Brush_Outline`), and one runtime theme switch with a hovered item (the layer's `DynamicResource` brush
  follows Dark to Light).

## Low

- The hover tint is suppressed on selected rows (S7 of review 1), but VS Code also suppresses it on the focused row
  (`:hover:not(.selected):not(.focused)`). Add `IsKeyboardFocused` False to the hover condition, or record the
  difference.
- A disabled default button keeps the full accent background (the `IsDefault` trigger comes after `IsEnabled`; this
  predates R6). VS Code dims the whole button to 0.4. Decide it in R7; the priority list's "disabled is weakest"
  should say which properties it covers.
- Part names mix cases (`border`, `contentPresenter`, `StateLayer`, `Outline`, and an unnamed background in Button).
  Pick one convention for the copies (PascalCase for the layer parts, and name the background in every template).
- `ClassicRoomEdit/Button.xaml` keeps an unused `xmlns:local`.
- `RuntimeThemeSwitchTests` finds the button background with `FindFirst<Border>`; it now finds the `BevelBorder`
  (a subclass), which is correct but implicit. Name the part and find it by name.

## The two Classic deviations

Recommendation: **keep both cells as they are; change the mechanism of the first.**

- `ButtonFlatLargeIconOnly` flat in Classic: keep the look (it matches today and avoids a Classic change that R7 may
  revert), but express it with the bevel mode of S1 instead of shadowed token keys. No golden changes.
- The residual Classic tool bar button style (disabled face kept): keep it until the R7 Classic tweak. It is 13 lines,
  documented in the file, and re-recording the six cells now would change Classic twice. Add it to the R7 checklist
  next to the flat-hover item from R3d.

## Review 1 "Later" items that apply to R6

| Item | Status |
|---|---|
| 3. Radius rule (0.3 r), sibling layer with the same `BorderThickness`, per-family focus | Not applied: the layer uses `Margin` (M2 point 4), the plan text still says padding at least the radius, one focus style for all (S5) |
| 4. Element cost: nest without a Grid, per row not per cell, measure a 5,000-node tree | Not applied: Grid used, no measurement recorded; measured here for ListBoxItem (M2 point 1) |
| 5. No brushes in `VisualState` keyframes | Honoured in the plan text; DataGrid still has them and is not migrated yet |
| 11. Motion preference for transitions | Honoured in the plan text |
| S1 of review 1: layer at `Opacity` 0 with its brush set | Honoured |
| S7 of review 1: no hover tint on a selected row | Honoured (see Low for the focused row) |

## Confirmed

- One template per primitive with the Classic difference carried by two edge tokens: BevelBorder draws exactly the
  old stacked frame at 96 DPI (the dark edge wins both corners), falls back to `Border` with transparent or null edges
  and with a radius, and the Dark, Black, Light and Classic Button goldens are byte-identical.
- Layer order (background, bevel, state, outline, content, adorner focus) and the rule that a layer is never a parent
  of the content.
- Trigger order in both templates: disabled, variants, selection, hover (not pressed; for items not selected),
  pressed; outline hover, then focus, then selected. A pressed button keeps its outline. Keyboard press (Space) shows
  the pressed layer without hover. Disabled elements report no `IsMouseOver`, so disabled plus hover cannot occur.
- Classic: the state layer sits inside the bevel as the old `pressRect` did; the bevel ignores `BorderBrush`, so the
  `IsFocused` border trigger has no effect in Classic, as before; the Classic button hover is a transparent overlay
  (`Color_Button_Overlay_Hover` `#00000000`), which is why the cells did not change.
- The outline slot's placement for Button (over the outer 1 px edge) and for an unbordered list item (inside the row)
  matches VS Code's `outline-offset: -1px`; the outline tokens are transparent on all built-in themes; the outline is
  dimmed with the content when disabled.
- Opacity-only state layer: no template mutates or keyframes a shared brush; `DynamicResource` brushes in the
  template follow a theme switch.
- Virtualized lists in Recycling mode: no measurable cost (1.0 ms/page before and after).
- Tests: 118 of 118 pass on the branch head.
