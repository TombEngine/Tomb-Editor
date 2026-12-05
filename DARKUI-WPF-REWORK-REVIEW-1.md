# DarkUI.WPF rework plan: review 1 (before R3)

Reviewer: Opus, 2026-12-05. Subject: `DARKUI-WPF-REWORK-PLAN.md` at `c2d797300`. Read-only; three small WPF
probes were built in the session scratchpad (not in the repository) to check claims. Their results are
quoted where they decide a finding.

**Verdict: go with changes.** One blocking flaw in the applier mechanism (B1) must change in the plan
before R3 writes `Brushes.xaml`. The rest of the design holds; seven items should be settled in the plan
text before R3, because R3 freezes the vocabulary and the overlay tokens that R6 copies everywhere.

## Blocking

### B1. A shared `Brushes.xaml` with `DynamicResource` colours does not follow a theme switch

- Plan: "Applier ... writes `Color_*` values into one `ResourceDictionary`. `Brushes.xaml` (shared,
  static, `DynamicResource` colours) does not change at runtime" (plan lines 91-93); `Compat.xaml` aliases.
- Evidence, probe 1: `SolidColorBrush Color="{DynamicResource C}"` in an application-level merged
  dictionary, element bound with `DynamicResource B`. After swapping the colour dictionary: brush still
  red. After writing `dict["C"]` in place: still red. Only merging a fresh copy of the brush dictionary
  updated the element.
- The repository already knows this: `NickelonyThemeBridge.cs:37` and `DialogsThemeBridge.cs:17` ("a brush
  that was merged once is not re-evaluated when the palette dictionaries are swapped") re-merge a fresh
  copy on every `ThemeChanged`. Today's runtime switch works only because each palette file carries its
  own brushes (`DarkColors.xaml:54-83`) and `ThemeManager.Apply` swaps the whole file
  (`ThemeManager.cs:180-188`).
- The same applies to `Compat.xaml`: a `StaticResource` alias captures one brush instance at load, and a
  `<Color>` cannot hold a `DynamicResource`, so the old plan's "live alias" (3.6.2) is not possible.
- Recommendation: the applier builds one detached `ResourceDictionary` per theme in code, holding every
  `Color_*`, a **frozen** `SolidColorBrush` per `Brush_*`, and every Compat alias as a second key on the
  same brush instance, then swaps it in with one `MergedDictionaries` replace. No `Brushes.xaml` or
  `Compat.xaml` at runtime; aliases are flattened by the resolver. Frozen brushes are also cheaper than
  today's unfrozen ones. `DesignTime.xaml` is generated from the same code (colours, brushes, aliases)
  and merged as a design-time resource (`ContainsDesignTimeResources`). Add to R1 a runtime-switch test:
  Dark to Light to Dark on a live window, checking a primitive, an old alias key, a bridge key and an
  ElementHost root (`HostedThemeRoots`). Never write keys one by one into a merged dictionary: each write
  raises a resource invalidation walk.

## Should fix before R3

### S1. The state layer "Transparent at rest" defeats the animation hook it is meant to provide

- Plan lines 121-133: one layer, a trigger switches its brush between three overlay tokens, `Transparent`
  at rest; later "a transition is a `DoubleAnimation` on the layer's `Opacity`".
- With the brush set to `Transparent` by trigger on leaving a state, a fade-out has nothing to fade, and
  hover to pressed is an instant brush swap. Also, opacity fades work equally for opaque per-state
  layers, so the animation argument does not decide translucent against opaque; per-surface reuse
  (inventory section 5.1, 5.2) is the argument that holds.
- The claim "WPF cannot animate the colour of a shared `DynamicResource` brush" is imprecise. Probe 3: a
  template-local brush with a `ColorAnimation To="{DynamicResource Hover}"` in a `VisualState` works per
  instance (the other instance is untouched). The real defect: after a runtime theme switch the animated
  instance kept both its old rest colour and the old `To` colour, while the non-animated instance updated.
  Opacity-only animation avoids that, so the conclusion stands for a better reason.
- Recommendation: specify the layer as `Opacity=0` at rest with its brush still set (default
  `Overlay_Hover`); states set the brush and `Opacity=1`. Write it that way in R6 now, so animations later
  touch only `Opacity`. Accept instant hover-to-pressed swaps.

### S2. Alpha pass-through is unsafe for surface tokens; the root exception is too narrow

- Plan lines 114-120 pass user alpha through everywhere except the root window background. 184 of the 738
  dark and light defaults in `vscode-color-defaults.json` carry alpha, among them
  `sideBarSectionHeader.background` = `transparent(#808080, 0.2)` and `panel.border` at 0.35.
- A DarkUI semantic token is drawn in several stacking contexts. Example: today's
  `Brush_Background_Alternative` is a header band and the alternating row (`ListBox.xaml:111-113`, 7 uses
  in Styles); a translucent value gives different results in each. Surfaces that occlude scrolled content
  (DataGrid column headers and frozen columns, sticky headers) would show content through them.
  Popups, menus, tool tips and floating dock windows are roots too, not only the main window.
- Recommendation: keep the old plan's rule (3.5): each surface token declares a parent token; the resolver
  composes a translucent surface over its resolved parent, and root surfaces (window, popup, tool tip,
  floating window) over the base kind's root. Alpha passes only for overlay, border, shadow and text
  tokens. The test "no alpha without Overlay in the name" then applies to resolved user themes too, with
  an explicit allow-list (borders, text, shadow).

### S3. Resolver order: overrides do not propagate, "first present" is undefined, step 3 is not derivation

- Step 1 overrides (the `darkui` section) never reach VS Code's dependency graph. If a file sets
  `Color_Selection` in `darkui`, `menu.selectionBackground` (default `@list.activeSelectionBackground`)
  still resolves from VS Code's default, so menu and list selection disagree.
- The old map lists several keys per token ("first VS Code key that is present wins"). After
  `VsCodeColorResolver.Resolve` every key with a default is present (`VsCodeColorResolver.cs:37-41`), so
  the chain always takes the first key. "Present" must mean "the theme defines it".
- Step 3 for keys whose default is a literal is not derivation from the theme's colours:
  `sideBar.background` #252526, `input.background` #3C3C3C, `tab.inactiveBackground` #2D2D2D,
  `list.hoverBackground` #2A2D2E are VS Code's own greys. A sparse theme then looks as it does in VS Code
  (faithful), not "like itself" as the plan says. Step 4 is reached only for DarkUI-only tokens and for
  the `hcDark` nulls (`list.activeSelectionBackground`, `tab.inactiveBackground`, `statusBar.background`).
- Recommendation: resolve in VS Code key space first. Input = the theme's `colors` plus the `darkui`
  overrides of mapped tokens written back as their primary key; run the VS Code resolver; map keys to
  tokens with "theme defines" chains; then evaluate DarkUI-only rules over tokens; apply remaining `darkui`
  overrides before the rules that read them. Reword the claim to "sparse themes look as in VS Code". Add a
  test: an empty `colors` of kind `dark` and `light` resolves every token without step 4. Name the base for
  `hc` and `hcLight` now that Black is not high contrast.

### S4. The vocabulary is not written yet, and its rules contradict each other

- R3 starts from "about 90" tokens that no table lists. The naming example `Color_Button_Background_Hover`
  (plan line 105) is an opaque per-state colour, which the state model forbids; states should exist only
  as `_Overlay_<State>`. The priority list names checked-hover (plan line 271), but only Hover, Pressed
  and Checked tokens exist.
- VS Code distinguishes variants the families do not: `button.hoverBackground` (primary, default
  `lighten(@button.background, 0.2)`) and `button.secondaryHoverBackground`. One `Button_Overlay_Hover`
  mapped from the primary key turns every normal button blue on hover.
- High-contrast themes signal state with outlines (`list.focusOutline`, `contrastActiveBorder`,
  `menu.selectionBorder`, `toolbar.hoverOutline`), and have no selection background by default. Without
  outline tokens, the "load VS Code's HC theme" answer for Black (plan line 66) does not work.
- `Dock_*` alone could exceed the budget (76 brushes in `Styles/AvalonDock/Theme.xaml`).
- Recommendation: make R3's first deliverable the full token table (token, kind: surface, overlay,
  border, text or outline; parent token; VS Code key chain; rule; the four built-in values; consumers),
  reviewed before migration. Rules: a component token exists only if a VS Code key targets it or a
  built-in theme needs a value that differs from its semantic default. Add `Button_Default_*` (primary)
  variants, `_Overlay_CheckedHover` (or define it as Checked), and 3 to 4 outline tokens with a template
  slot reserved in R6.

### S5. The pixel harness renders before triggers settle; the TabControl golden encodes that

- `PixelSheet.cs:110-131,185-196` lays out and renders without a window and without pumping the
  dispatcher. Probe 2 (committed `TabControl.xaml` from the test build): in that harness-like setup, a
  disabled TabControl's headers have `contentPresenter.Opacity` 1 with the element-form Thickness and 0.5
  with the whole `StaticResource` Thickness; after one `ApplicationIdle` pump, and in a real window
  either way, both forms give 0.5. So the real app dims disabled headers, and the golden records an
  unsettled state. The whole Thickness only changed the timing.
- Recommendation: in R1, pump the dispatcher (`ApplicationIdle`) after `Layout` and after `ForceState`,
  re-record the goldens once with the changed cells listed, then switch `TabControl.xaml:481-527` to
  `Metric_BorderThickness_LeftTopRight`. Other cells with `RelativeSource AncestorType` trigger bindings
  may carry the same artefact; the re-record shows which.

### S6. Tolerance 1 should be a one-commit allowance, not the new rule

- The arithmetic holds (`#26` is 38/255 = 0.149 against 0.15, so one unit of rounding). A permanent
  tolerance of 1 hides one-unit token drifts in later phases.
- Recommendation: allow tolerance 1 only for the R3 overlay commit, re-baseline the Dark goldens after it,
  and return to tolerance 0. The palette snapshot stays exact throughout.

### S7. Hover on selected list rows is unspecified

- VS Code does not tint selected or focused rows on hover (list hover applies to rows that are neither).
  The plan's priority covers checked but not selected; ListBoxItem, TreeViewItem and DataGridRow select
  by background today (`ListBox.xaml:115-131`, `TreeView.xaml:210-220`, `DataGrid.xaml:288-328`).
- Recommendation: the state layer is suppressed while `IsSelected`; no selected-hover token.

## Later (with the phase it must precede)

1. **Host layer dependencies (before R4).** The bridge uses Editor.Wpf, Documents.Views.Wpf,
   LanguageFeatures.Wpf, Markdown.Wpf, QuickPick, TreeList and more (`NickelonyThemeBridge.cs` usings);
   `ScriptThemeCatalog.LoadBundled` takes `IScriptResourceLocator` (TombLib.Scripting) and the loader uses
   `CodeKit.Editor.Wpf.Rendering`. Moving them into `TombLib.Theming.Wpf` would pull AvalonEdit and the
   scripting stack into WadTool and SoundTool, the reason given against `DarkUI.AvalonEdit`.
   Recommendation: `TombLib.Theming.Wpf` holds the catalog, selection, persistence, watching and the
   chrome apply (DarkUI.WPF and CodeKit.ColorThemes only) and an `IThemeContributor` seam. The editor
   colours (TombLib.Scripting.Wpf) and the package bridge (TombLib.Workbench.Wpf) register as
   contributors that write into the same detached dictionary before the single swap (B1). That also
   removes the 3 to 4 extra invalidation walks of today's re-merging bridges.
2. **`Theme` enum consumers (before R4).** About 10 product files branch on `Theme` or
   `Defaults.CurrentTheme` (icon inversion `WPFInitializer.cs:80`, bridge `IsDark`, `EditorThemeService`,
   `TombEditor/Configuration.cs`), and `ThemeChanged` is `Action<Theme>`. A user theme fits none.
   Recommendation: `ThemeDefinition` carries an id and a kind; add `ThemeDefinitionChanged`; migrate the
   sites to the kind; persist a theme id string.
3. **Corner radius rule (R6).** "Padding at least the radius" is stricter than needed: a rectangle inset by
   P clears an arc of radius r when P >= r(1 - 1/sqrt 2), about 0.3r. Enforcing P >= r would change sizes,
   which is a hard gate. WPF's `CornerRadius` is the radius of the stroke centre line, so a layer inset by
   the border thickness t needs r - t/2, not r; use a sibling layer with the same `BorderThickness`
   (transparent brush) so it fills exactly the background geometry. The focus visual is one global
   adorner style (`FocusVisualStyle.xaml:9-20`, a `Rectangle`), so it cannot share each family's token;
   use per-family focus styles or an in-template focus border.
4. **Element cost (R6).** One layer per realized container is negligible with virtualization. Prefer
   nesting (layer border inside the item border, no Grid) where the host has no border thickness. DataGrid:
   per row, never per cell. TreeView is not virtualized by default; measure a 5,000-node tree.
5. **`VisualState` storyboards hold resolved brushes (R6).** `DataGrid.xaml:110,218,288-328` set brushes
   through `DiscreteObjectKeyFrame Value="{DynamicResource ...}"`. By probe 3's mechanism, a selected row
   likely keeps the old brush after a runtime switch; include it in B1's switch test, and prefer triggers
   or the state layer.
6. **Built-in files and VS Code (R4).** With empty `colors`, the built-in files load in VS Code as VS Code's
   defaults, and CodeKit (which reads only `colors`) gets no editor colours from them. Generate the
   `colors` of each built-in file from its `darkui` tokens through the reverse map, with a sync test.
7. **Kind handling for high contrast (R4).** CodeKit fills missing keys of an `hc` file from its dark or
   light kind (`ColorThemeKind.cs` remarks); DarkUI's resolver uses `hcDark` defaults. Editor and chrome
   then disagree under HC themes; pick one rule for both.
8. **Startup (R4).** The built-in path must not touch `VsCodeColorDefaults` (3,247-line JSON). It is lazy
   today (`VsCodeColorDefaults.cs:191`); add a test that applying a built-in theme does not load it.
9. **WinForms scope (R9).** TombIDE's WinForms shell and `TombLib.Forms` use the WinForms DarkUI colours and
   will not follow a VS Code theme. State the scope; optionally feed the 17 brightness-map colours from
   the resolved definition.
10. **The WPF port (R3 to R10).** Its XAML keys are strings, so nothing fails at compile time. Ship a
    machine-readable old-to-new key map with R3 and make `KeyExistenceTests` runnable as a script against
    another tree.
11. **Animations (when lifted).** Honour `Nickelony.Toolkit.Theming.Wpf.MotionPreference` and the OS
    "show animations" setting.

## Open points from the R5 row

- **Per-file `Metrics.xaml` merges (+5.3 ms):** accept. A shared-dictionary cache class or
  relying on application-level fallback for `StaticResource` is fragile in the designer, in tests and
  in ElementHost roots, and metrics are not theme values.
- **TabControl Disabled opacity:** the golden is a harness artefact, not intended behaviour (S5).

## Confirmed

- Semantic plus component tokens, one generated per-theme dictionary, Compat aliases kept until the port
  merges (mechanism per B1).
- Translucent overlay tokens with alpha in the colour, one token per family and state: the inventory's
  per-surface numbers justify it, and opacity-only animation avoids the staleness probe 3 showed.
- Disabled stays `Opacity_DisabledContent` on the content; a disabled element reports no `IsMouseOver`.
- The Classic bevel fits: the layer sits inside the border thickness, as Classic's `pressRect` does today
  (`ClassicRoomEdit/Button.xaml:47-51`); flat themes leave the bevel brushes null.
- Deriving from VS Code's defaults is sound as a whole-graph resolution: the resolver evaluates all 462
  keys before any mapping, so defaults that reference keys DarkUI does not map are not a problem (S3 covers
  the order).
- The top-level `darkui` object read by DarkUI, and CodeKit exposing only `WorkbenchColors` (after
  includes, alpha kept). DarkUI should take the kind from CodeKit's `ColorTheme.Kind`, since VS Code's own
  light themes have no `type`.
- No `DarkUI.AvalonEdit`.
- Black as a soft true-black dark theme (keep a small surface ramp so soft borders are not the only
  hierarchy), and Light on Light Modern (MIT).
- Runtime-only JSON with a generated design-time dictionary.
- Phase order R3, R4, R6, then R7 and R8. Sizes: R3 is M only with the table settled first (S4); R4 grows
  to M to L with item 2 of "Later".
