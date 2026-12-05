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
| R1. Guard tests | Done on `DarkUI-modernization` (old phase 0, commits `70a2269a5` to `abaff9ea3`), merged here. Still to do for this plan: relax the Dark A/B and pixel goldens to tolerance 1, and list the stacked-state differences as expected (both in R3). |
| R2. Defect fixes | Done. The old phase 1 work is merged here, and `6399157e4` removed the 6 `Menu.xaml` `Margin` attributes bound to `BorderBrush` (the effective margin stays 0). |
| R3 | Started 2026-12-05 after review 1 (see "Review 1 decisions" for the order R3a to R3d). **R3a done** (Sonnet): `852aab5d0` makes the harness settle the dispatcher. It re-recorded the cells that only drew correctly after settling: DataGrid Normal and Disabled, GroupBox Normal and TabControl Disabled, listed in the commit. `20038658d` moves TabControl to the whole-Thickness metric, and `749f86440` adds `RuntimeThemeSwitchTests` (Dark, then Light, then Dark on a live window). The bridge and ElementHost parts are left for R9, because the test project references only DarkUI.WPF. Tests: 53 of 53. **R3b done** (Opus): `DARKUI-WPF-TOKEN-TABLE.md` and `DarkUI/DarkUI.WPF/Theming/darkui-tokens.json`, with 80 tokens (23 surface, 21 overlay, 15 border, 17 text, 3 outline, 1 shadow), 116 aliases and 5 Legacy_ tokens. Every old key in the repo is accounted for. The planning session (Opus) accepted its 4 disagreements. Its 10 open questions, each with a recommendation, wait for the owner's veto; none of them blocks R3c. **R3c done** (Sonnet, `9a769fd0b`, `ce7e1364e`, `bc0a596b1`): `DarkUI.WPF.Theming` has `TokenTable` (the embedded `darkui-tokens.json`, plus a `compat` section for 122 palette-only keys) and `ThemeDictionaryBuilder`, which builds one dictionary per theme with frozen brushes and the aliases. `ThemeManager.Apply` swaps it in with one replace. Brightness is ported, with a test. The parity test compares 384 keys across the 4 themes, all equal. The palette XAML files stay as the parity reference until R3d is done. Tests: DarkUI 64 of 64, Workbench 269 of 270 (1 skipped), ScriptingStudio 996 of 998 (2 skipped); the solution builds. **R3d done** (Sonnet, `575a397de` to `aae93d283`). Every DarkUI.WPF overlay is now one `StateLayer` Border: at Opacity 0 at rest with the hover brush set, and triggers raise it and swap the brush. The overlay brushes carry their alpha in the colour, and a test now forbids the retired overlay keys inside DarkUI.WPF. Dark, Light and Black did not change a pixel. Classic changed two cells: `Button.FlatLargeIconOnly` hover is now none and pressed is `#7C7C7C`, following the Classic Button copy's tokens. Stacked states now show only the top state (top-level menu hover plus open, and the dock button hover plus press). Tests: DarkUI 65 of 65 at tolerance 0, Workbench 269 of 270; the solution builds. **R3 is done.** Owner item: Classic flat icon-only buttons lost their hover tint. Recommendation: accept it for now, and give the Classic flat styles a hover in R7 (Classic tweak). |
| R4 | Mostly done 2026-12-05.

  - VS Code's defaults are embedded, and the `DarkUI.WPF.Theming.VsCode` resolver is ported from VS Code's colour code with its rounding (`eea5d834a` to `299aa4175`).
  - `65a4a6adb`: `DarkUiSectionReader` (the top-level `darkui` object and `type`, with issues instead of exceptions).
  - `f28b7b475`: `ThemeResolver` and `ThemeDefinition`, as review S3 describes. VS Code keys come first, then the chain fallback, the rules, and the base theme last. Surface alpha is composed (S2). An empty theme of every kind resolves all 85 tokens without the base theme.
  - `a677441f5`: `ThemeDictionaryBuilder.Build(ThemeDefinition)` and `ThemeManager.Apply(ThemeDefinition)`; `Apply(Theme)` is unchanged.
  - Six real VS Code themes resolve completely in the tests. Tests: 101 of 101, no golden changed; the solution builds.

  Left:
  - the built-in themes as VS Code files with `tokenColors` (paired with the bundled script themes);
  - `DesignTime.xaml` generation;
  - the resolver reads the kind only when it is passed explicitly.

  Base theme per kind: Dark, Light, Black for `hc`, and Light for `hcLight`.

  Preview renders of six themes (in the session notes folder, `previews/`) led to `44ac81912`: the default button's text now follows `button.foreground`.

  Known gap for R6: in `hc` themes a selected list row shows no background, because VS Code uses an outline there (`contrastActiveBorder` and `list.focusOutline`). The outline tokens and the template slot (review S4) are needed. |
| R5. Metrics | Done 2026-12-05 (Sonnet, `e9a9837ff` to `09ec815a6`); guard tests 52 of 52, no golden changed. No `{x:Static ...Defaults.*}` is left in DarkUI.WPF's XAML. `Dictionaries/Metrics.xaml` holds:
  - 86 `Metric_*` mirroring `Defaults`;
  - 37 composite Thickness metrics;
  - 3 Button metrics;
  - 7 `Metric_CornerRadius_*` at 0.

  `MetricParityTests` checks them, and the palette snapshot skips `Metric_*` (`a8c482c11`). **For the review:**
  - Each style file merges its own copy of `Metrics.xaml`. The `Generic.xaml` load went from a median of 49.3 ms to 54.6 ms (+5.3 ms). Share one instance or accept it.
  - In `TabControl.xaml`, the whole-Thickness metric makes the Disabled+Top trigger's opacity take effect where the golden shows that it did not. The golden may encode a defect (disabled tab headers not dimmed). It is kept as the element form for now (`f151fe43f`). |
| R6 | Started 2026-12-05 (Sonnet), first two templates. `BevelBorder` (`CustomControls/BevelBorder.cs`), the default `Button` template for every theme (the Classic template copy is gone; the Dark, Black, Light and Classic goldens of Button are byte-identical), and the `ListBoxItem` template with a hover state layer, an outline slot and the S7 suppression (the new `ListBox/Hover` golden cell is the only changed or new cell). The pattern is in "R6 template pattern"; an Opus review follows before the other templates copy it. |
| R7 to R10 | Not started. |

The merge, this plan and the inventory are the only changes. Nothing is pushed.

## Answers to the owner's questions

**Feasible?** Yes. The old plan already prepared most of it: semantic tokens, themes as VS Code JSON
files with a `darkui` section, a mapper, and the guard tests. The new part is that a VS Code theme
should colour all of DarkUI, not only an opt-in for TombIDE. The token design makes that a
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
| "Dark does not change a pixel" at tolerance 0 | **Changes.** Tolerance 1 per channel for R3 (alpha moves into the colour, which can round one unit differently). The A/B gallery stays as the check. Deliberate Dark changes still wait for R7. |
| No animations; `AnimationScanTests` forbids them | **Changes.** None today, but the state model (below) is built so transitions are an opacity animation later. The scan stays as a ratchet: it lists today's animations and fails on new ones until you lift it. |
| Rounded-corner rule (primitives square, frames may be round) | Holds as today's values. **Changes** in mechanism: every radius becomes a metric token (below), so rounding later is a value change. |
| Semantic `Color_*` tokens, one shared `Brushes.xaml`, `Compat.xaml` aliases | Holds |
| Translucent state overlays, opacity carried by the brush | Holds, refined: the alpha goes into the colour (`#26FFFFFF`), one token per state, not a colour key plus an `Opacity_*` double. Your own suggestion was opaque states; see "State model" for why this is better. |
| Themes are VS Code JSON files with a `darkui` section | Holds, and becomes the only theme source |
| Generated, committed theme XAML plus a sync test | **Changes.** Built-in themes are embedded JSON, resolved at runtime into one dictionary. A test generates one committed `DesignTime.xaml` (Dark) for the XAML designer only. One code path serves built-in and user themes. |
| VS Code import as a TombIDE opt-in (phase 6) | **Changes.** Every app can take any VS Code theme. A missing key is derived from the theme's own colours first, and only then taken from the base theme (see "Resolver"). |
| Light rebuilt on VS Code Light Modern | Holds (your "from scratch"; softer borders are part of it) |
| Black becomes high contrast | **Changes** (recommendation, you can veto): Black becomes a true-black *dark* theme with soft borders. You named harsh borders as the problem; high contrast makes them harsher. Anyone who needs high contrast loads VS Code's own HC Black theme, which the importer now supports. |
| Classic: `BevelBorder` decorator, one template per primitive, the six Classic copies deleted | Holds. It costs one `Border` subclass and two brush tokens, and it compromises nothing: flat themes set the bevel brushes to null. Not a priority; it lands in R6 only because it deletes 691 duplicated lines. |
| Phase 0 guard tests, phase 1 defect fixes | Hold, as R1 and R2 |
| Metrics dictionary replacing `Defaults` | Holds (R5), plus the corner radius tokens |

## Architecture

### Layers

1. **Theme source.** A VS Code colour theme JSON file: `type` (`dark`, `light`, `hc`), `colors`
   (workbench keys) and an optional top-level `darkui` object with DarkUI tokens by name. VS Code
   ignores unknown top-level keys, so the built-in files stay valid VS Code themes and load in VS Code.
2. **Resolver** (`ThemeResolver`, plain C#, no WPF types, unit-testable). It turns a file into a
   complete `ThemeDefinition`, which is every token mapped to a colour. For each token, the first of
   these that applies wins:
   1. the token in the file's `darkui` section;
   2. the mapped VS Code key (the old plan's table in section 3.5, extended to the state tokens);
   3. a **derivation rule** from tokens already resolved. For a mapped VS Code key, the rule is
      VS Code's own default expression for that key: its colour registry (MIT) defines defaults
      with `transparent()`, `lighten()`, `darken()` and `oneOf()`. A DarkUI-only token gets a rule
      in the same style, for example `Border_Subtle = mix(Surface, Text, 12%)`;
   4. the base built-in theme of the same `type`.

   Step 3 is new. It makes sparse themes (most user themes set 5 to 40 keys) look like themselves
   instead of a patchwork of the base theme. The rules live in one table in code, with tests.
3. **Applier** (`ThemeManager.Apply(ThemeDefinition)`). It writes `Color_*` values into one
   `ResourceDictionary`. `Brushes.xaml` (shared, static, `DynamicResource` colours) does not change
   at runtime, and `Apply(Theme)` stays as an overload.
4. **Templates** read `Brush_*` component tokens only. They never read a VS Code key and never
   compute a colour.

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

- In the **built-in** themes, rest colours are opaque: surfaces, control backgrounds, borders, text
  and selection. No token without "Overlay" in its name may have alpha below 255 there, and a test
  checks the built-in files.
- **User VS Code themes keep their alpha.** VS Code colours are `#RRGGBBAA`, and its own defaults
  use alpha in places: the scroll bar slider, toolbar hover, widget shadow, find matches, and the
  `transparent()` defaults. The browser composes them over whatever is beneath. WPF composes alpha
  the same way, so the resolver passes alpha through unchanged, and DarkUI stacks its surfaces the
  way VS Code stacks its parts (sidebar over the workbench, widget over the editor). The one
  exception is the root window background: nothing is beneath it, so an alpha value there is
  composed over the base theme's background.
- Interactive states are **state layers**: one `Border` per template, above the background and
  below the content. Its `Background` is an overlay token with the alpha in the colour, for example
  `Color_Button_Overlay_Hover = #26FFFFFF` (today's White at 0.15). A trigger switches the layer's
  brush between `Overlay_Hover`, `Overlay_Pressed` and `Overlay_Checked`. The layer is
  `Transparent` at rest.
- Why translucent wins here (your question):
  - One hover token works on every surface. A flat toolbar button over a panel, a header or a popup
    then needs no per-surface opaque token, which the opaque scheme would multiply.
  - VS Code itself uses translucent hovers (`toolbar.hoverBackground`, `list.hoverBackground` in
    several themes). An opaque VS Code value also works: it is an overlay at full alpha.
  - **Animations later:** a transition is a `DoubleAnimation` on the layer's `Opacity` in a
    `VisualStateManager` transition. It never mutates a shared brush. WPF cannot animate the colour of
    a shared `DynamicResource` brush in a template, so opaque swaps would need a custom behaviour.
  - What was wrong today was the carrying, not the transparency: a colour and a separate opacity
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
- Radii are metrics, not theme values: themes stay colour only, as the old plan's rule says.

## R6 template pattern (Button and ListBoxItem, 2026-12-05)

This is what the remaining templates copy. Reference implementations: `Styles/Button.xaml` (the default `Button` template) and the
`ListBoxItem` template in `Styles/ListBox.xaml`. Tests: `BevelBorderTests`, `FocusVisualPixelTests`, `ListBoxItemStateTests` and the pixel goldens.

**Layer order, bottom to top.** Layers are siblings in one `Grid` (a layer cannot be a parent of the content, because its `Opacity` would dim the content).

| # | Layer | Element | Reads |
|---|---|---|---|
| 1 | Background | `BevelBorder` (Button) or `Border` (list item), `x:Name` `border` or unnamed | `Background`, `BorderBrush`, `BorderThickness` by TemplateBinding; `Metric_CornerRadius_<Family>` |
| 2 | Bevel | the same `BevelBorder`, no extra element | `Brush_Edge_Highlight` (top, left), `Brush_Edge_Shadow` (bottom, right); transparent on every theme but Classic, which BevelBorder treats as no bevel and then draws exactly like `Border` |
| 3 | State layer | `Border x:Name="StateLayer"`, `Opacity` 0 at rest, `Margin` = `BorderThickness` when the host has a border | `Brush_<Family>_Overlay_Hover` at rest; `_Pressed`, `_Checked`, `_CheckedHover` are swapped in by a trigger; the same corner radius token |
| 4 | Outline | `Border x:Name="Outline"`, no margin, `IsHitTestVisible` false | `Brush_Outline` (Button at rest; a list item rests transparent), `Brush_Outline_Hover`, `Brush_Outline_Active`; thickness `Metric_OutlineThickness`; the same corner radius token. All outline tokens are transparent on the built-in themes, so the layer draws nothing there. |
| 5 | Content | `Border` with `Padding`, holding the `ContentPresenter` | `Padding` by TemplateBinding; disabled dims the presenter with `Opacity_DisabledContent` |
| 6 | Focus visual | the adorner of `FocusVisualStyle` (`ControlFocusVisualStyle`, a `Border`), plus the `IsFocused` trigger that sets `BorderBrush` | `Brush_FocusHighlight`, `Metric_BorderThickness`, the same corner radius token |

Rules for all layers:
- The background, the bevel, the state layer, the outline and the focus visual of one family read the same radius token (`Metric_CornerRadius_Control` for Button, `_ListItem` for list items).
- The state layer and the outline are drawn inside the border thickness or over the border; neither takes part in measure or arrange. A template must keep the size of the element it replaces (the size goldens pin this).
- A bevel is for square corners only: with a non-zero `CornerRadius` `BevelBorder` falls back to a plain `Border`. Classic keeps radius 0.
- Templates read `Brush_*` only, never a `Color_*` and never a VS Code key.

**Trigger priority.** In a template, a later trigger wins over an earlier one for the same property, and a `Style.Trigger` (a keyed style such as the tool bar button) wins over a template trigger. Order, weakest first:
1. `IsEnabled` false: disabled background, content dimmed (and the outline).
2. Variants: `IsDefault` (background, text, the default hover brush), `Alternation` (list).
3. Selection (list): the active selection brush, the inactive selection brush.
4. Hover: `IsMouseOver` and not `IsPressed` raises the state layer; for a list item also not `IsSelected` (review 1, S7: no hover tint on a selected row).
5. Press or check: `IsPressed` (or `IsChecked`) swaps the layer brush and raises it. A pressed state hides the hover state because it comes later.
6. Outline: hovered, then keyboard focused, then selected or active; the strongest wins. The outline hover trigger does not depend on `IsPressed`, so the outline stays while pressed.

**Tokens and metrics a new template needs.** A family needs `Color_<Family>_Overlay_Hover` (and `_Pressed` or `_Checked` where it has them), none of which is created in the template. The outline and bevel tokens are shared (`Color_Outline*`, `Color_Edge_*`). The radius is `Metric_CornerRadius_<Family>`, and `Metric_OutlineThickness` is the one outline thickness.

**How a `VisualStateManager` transition plugs in later (not built).**
- The state layer already has the form a transition needs: one element whose only moving part is `Opacity`. `CommonStates` (Normal, MouseOver, Pressed, Disabled) becomes a `VisualStateGroup`, with a `DoubleAnimation` of `StateLayer.Opacity` for each state and a `VisualTransition` for the duration. The triggers for the layer are then removed; the triggers for variants, selection and outline stay.
- The brush must not be animated or keyframed: a `DiscreteObjectKeyFrame` holds a resolved brush and goes stale after a runtime theme switch (review 1, later item 5). When hover and press need different brushes, use two layers, `HoverLayer` and `PressedLayer`, each with a fixed `DynamicResource` brush, and animate only their opacities. The golden harness forces states by setting the read-only properties by reflection; check that the forced state reaches the VSM before the goldens are re-recorded.
- Honour the OS "show animations" setting and `MotionPreference` (later item 11) by giving the transitions a zero duration when animations are off.

**Known deviations (for the review).**
- Classic: `ButtonFlatLargeIconOnly` sets `Brush_Edge_Highlight` and `Brush_Edge_Shadow` to transparent in its style resources, so that it stays flat as today. Without that, every flat style that inherits the template gains the bevel. `ClassicRoomEdit/Button.xaml` keeps one `Style` (no template), the tool bar button, because the shared style makes a disabled tool bar button transparent and the Classic copy does not. Both are the "intended Classic changes" of the old plan (3a) and wait for the R7 Classic tweak.
- The default Classic button does not invert its bevel when pressed (it fills with `Brush_Button_Overlay_Pressed`, as today). `BevelBorder.IsInverted` exists for the sunken controls and for a later pressed look.
- `ControlFocusVisualStyle` draws a `Border` where the global focus visual draws a `Rectangle`; a test shows the same pixels at radius 0. The other templates move to it with their family.
- `ButtonFlatIconOnly`, `ButtonFlatIconAndText`, `ButtonOutline` and `ButtonLink` keep their own templates for now (they are not the default template).

## One theme for the chrome and the code editors (added 2026-12-05)

The owner asked whether one theme selection can also colour the AvalonEdit editors that CodeKit themes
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
   Classic) become full VS Code theme files with `tokenColors`, so the code colours come with the theme.
   The editor needs no separate selection, matching VS Code.

   A separate "code theme" override for ScriptingStudio is possible later, if users ask for one.
2. **CodeKit parses; DarkUI never sees JSON from outside.** DarkUI's `ThemeResolver` takes plain data:
   the kind, the workbench colours as a dictionary, and the DarkUI extension colours. DarkUI reads its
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
   - `Apply` reads the file once through CodeKit, gives the workbench colours to DarkUI's resolver,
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

- **B1. No shared `Brushes.xaml` or `Compat.xaml` at runtime.** A brush whose colour is a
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

## Phases

Sizes: S is up to 1 agent-day, M is 2 to 4, L is 1 to 2 weeks. Sonnet does the work. Opus reviews
only where the "Review" section says so.

| Phase | Content | Old plan | Size |
|---|---|---|---|
| R1 | Guard tests: sizes, palette snapshot, key existence, animation ratchet, Dark A/B gallery (tolerance 1), contrast report | 0 | M |
| R2 | Defect fixes: phantom keys, white hovers, FlatControls | 1 | S |
| R3 | Token layer: semantic and component tokens, `Brushes.xaml`, `Compat.xaml`, overlay tokens with alpha in the colour, the 21 legacy colours deleted. Dark keeps its look (tolerance 1). | 2a | M |
| R4 | Theme files and resolver: `ThemeResolver` with derivation rules, `dark.json`, today's `light.json` and `black.json` as files, the brightness code moved into the resolver, runtime apply, `DesignTime.xaml` | 2b, 3.5 | M |
| R5 | Metrics and corner radius tokens; `{x:Static Defaults.*}` gone from DarkUI | 2c | M |
| R6 | One template per primitive: state layer, radius tokens, `BevelBorder`, Classic copies deleted. Button and ListBoxItem first, then Opus review, then the rest. | 3a | L |
| R7 | New Light and Black palettes; subtle Dark refinement (owner-approved images); Classic tweak | 3b, 3c | M |
| R8 | Generic controls into DarkUI.WPF, consumer migration, upstream package fixes | 4, 5 | L |
| R9 | User VS Code themes in every app: picker UI and the user themes folder (the resolver is done in R4) | 6 | S to M |
| R10 | Cleanup: aliases removed after the WPF port merges, lock-in tests | 7 | S |

Order: R1, R2, R3, then R4 and R5 in parallel, then R6, then R7 and R8 in parallel, then R9 and R10.
R3d (chrome layout refinement) and the colour picker items stay as the old plan describes them,
under R7 and R8.

## Review

- Before R3: an Opus review of this file. Check the token levels, the state-layer model, the
  resolver order and its derivation rules, and the Black recommendation.
- After R6's Button and ListBoxItem: one Opus review of the template pattern before the remaining
  templates copy it.
- Otherwise, a review only at the end of a phase.

## Overlay inventory (R0b)

The full tables are in `DARKUI-WPF-OVERLAY-INVENTORY.md`: every use, the composed Dark, Light and
Black colours, and the proposed tokens. It was written by Sonnet; Opus checked the two anomalies
marked "checked" against the source. The rest is unverified input for R3.

- 35 uses inside DarkUI.WPF:
  - 21 overlay `Rectangle`s or `Border`s that use element opacity: Button, ToggleButton,
    NumericUpDown, the ToolBar overflow, GroupBox, Menu, the AvalonDock buttons and Classic;
  - 19 AvalonDock brush keys that use `Brush.Opacity`, one of them at a hard-coded 0.12;
  - a few opaque uses.

  There are 12 hits outside DarkUI.WPF. No ListBoxItem, TreeViewItem, DataGrid or ComboBox template
  uses an overlay. Those have opaque or no hover today, so R6 adds their hover with the state layer.
- **The inventory confirms the state-layer decision.** Opaque states would need two colours for
  every state, because the surface beneath differs. Hover on a control is `#616465` over
  `#45494A`, but `#595C5E` over the window background. Several overlays also sit on a transparent
  background (the AvalonDock buttons, the ToolBar overflow), where no single opaque colour can match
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

  After R3, each of these is just a different overlay colour (alpha included) in its theme file.
