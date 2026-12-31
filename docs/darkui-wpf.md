# DarkUI.WPF

DarkUI.WPF is the WPF control and theme library of the suite: the control templates, the color theme model, the AvalonDock
dock theme and a few generic controls. Tomb Editor, WadTool, SoundTool and TombIDE draw all of their chrome with it. This
file describes how the library is built and which rules keep it that way. `DarkUI/DarkUI.WPF.Demo` shows the controls in their
states.

Related: `DarkUI/DarkUI.WPF/Theming/darkui-token-table.md` (the generated token table),
`DarkUI/DarkUI.WPF/Themes/README.txt` (the theme files), `TombLib/TombLib.Theming.Wpf/Themes/README.md` (the user guide to color
themes), `docs/wpf-apps.md` (how the applications host the library).

It stays a library that can live without the suite (owner, 2026-12-23): it has its own copies of the icons it draws and does not reference `TombLib.Icons`.

## Principles

- **Themes are colors only.** The size, content rectangle and position of every primitive are the same on every theme.
  Sizes live in `Dictionaries/Metrics.xaml` as `Metric_*` resources; `Defaults` is a facade over the same values.
- **One template per primitive.** The Classic bevel is drawn by the same templates as the flat themes, from two edge
  tokens, so no theme has template copies of its own.
- **Templates read tokens, not colors.** A template reads `Brush_*` resources of its family and never a VS Code key, a
  literal color or an old alias key. Hosts follow the same rule.
- **A theme switch is one replace.** The palette is built in code as one detached dictionary and swapped in once.
- **Nothing animates by accident.** State changes are trigger setters; the animation scan allows only the animations that
  are listed.
- **Contrast is a report.** The contrast of the palettes is measured and written to a report; no build fails on a ratio.

## The token model

The tokens are defined in `Theming/darkui-tokens.json`, which is embedded in the assembly and read once by `TokenTable`. Each
token has a kind, a parent, a VS Code key chain, a rule, the built-in value on Dark, Light, Black and Classic, and the list of
files that read it. `Theming/darkui-token-table.md` is the generated table of the file, with the naming rules and the design
notes.

Kinds:

| Kind | Holds | Alpha in built-in themes |
| --- | --- | --- |
| surface | opaque fills; each has a parent token it is composed over | never |
| overlay | state layers; the alpha is in the color | yes |
| border | strokes, separators, focus | only the transparent Classic bevel pair |
| text | foregrounds and glyphs | never |
| outline | high-contrast outlines | transparent |
| shadow | the popup shadow color | yes |

Names follow `Color_<Family>_<Part>[_<Variant>][_Overlay_<State>]`, and every `Color_X` has a frozen `Brush_X` twin with the same
value. Semantic tokens (surface, border, text, selection, status, overlays) serve every control; a component token such as
`Color_Button_Background` or `Color_List_Overlay_Hover` exists only when a VS Code key targets it or a built-in theme needs a
value that differs from the semantic default.

Every old key (`Brush_Background`, `Opacity_HoveredHighlight`, the AvalonDock `ResourceKeys` brushes and the
`Dock_*` keys) is an alias of one token and holds the same frozen instance, so code written against the old names keeps its
value on every theme. Where one token cannot reproduce a quirk of an old key on every palette, the alias reads a `Legacy_`
token. A snapshot test pins every old key on every theme.

Per-theme values that are not colors (`Opacity_DisabledContent`, `Opacity_Icon`, `Flag_MenuHeaderTextFollowsForeground`, the text
rendering values) are listed under `nonColour` in the JSON and added to the dictionary by `ThemeDictionaryBuilder`.

### State layers

An interactive state is drawn as a layer above the background and below the content. Its brush is an overlay token whose color
carries the alpha (`Color_Button_Overlay_Hover` is a faint translucent white on Dark), so one hover token works on every surface and a
template never needs an opaque token per background. The layer is empty at rest and a trigger swaps its brush.

`CustomControls/ControlChrome` is the element that draws a template's chrome. It derives from `Border`, so measure and arrange are
`Border`'s, and it adds, inside the same bounds:

- the **bevel** (`BevelStyle` None, Raised, Sunken), two edge brushes (`Brush_Edge_Highlight`, `Brush_Edge_Shadow`) drawn
  inside the border thickness for square corners; the flat themes set both to transparent, so the element then draws as a plain
  `Border`;
- the **state fill** (`OverlayBrush`), clipped to the rounded background;
- the **outline** (`OutlineBrush`), drawn after the content so that content at the edge cannot hide it;
- an optional **fade** between two state fills (`TransitionDuration` is 0, so every change is immediate).

Rules for a template built on it:

- Triggers set brushes; nothing is animated and no shared brush is changed.
- Trigger priority, weakest first: disabled, variants (`IsDefault`, alternation), selection, hover (not while pressed, and not on a
  selected list row), press or check, outline.
- The background, the fill, the outline and the focus visual of one family read the same radius token
  (`Metric_CornerRadius_Control`, `_Input`, `_ListItem`, `_Popup`, `_Tab`, `_ScrollThumb`, `_Focus`). All of them are 0; the badge,
  chip and tile radii are the only non-zero ones.
- A control with a focus visual draws focus with that visual (`ControlFocusVisualStyle` for the button); a control without one
  uses the outline.
- Every thickness lies on whole device pixels under layout rounding.

### Overlay rules

The hover and press overlays of the old palettes were a color and a separate opacity number. Used as a background without that
opacity they painted a solid white or black block. The rule now is: an overlay is a translucent color token, it is only ever
drawn above a surface, and `Brush_HoverHighlight`, `Brush_PressHighlight` and `Brush_CheckedHighlight` with their `Opacity_*` partners
are read nowhere. `OverlayUseTests` scans for a pair used as a background, and `HostOverlayPairTests` keeps the hosts off it.

The built-in value of an overlay folds the opacity into the alpha byte as `round(opacity * 255)` away from zero, so 0.3 is
`#4D`. A checked item that is hovered has an overlay of its own (`Color_Overlay_CheckedHover`).

## Resolving a theme

A built-in theme is applied straight from the token table. Any other theme (a VS Code color theme file) is resolved by
`ThemeResolver`:

1. The `darkui` overrides of mapped tokens are written back as the token's first VS Code key, then `VsCodeColorResolver` resolves
   every VS Code key for the theme kind (dark, light, hcDark, hcLight) with VS Code's own default expressions.
2. A mapped token takes the first key of its chain that the theme defines, else the first key that has a default for the kind,
   else its rule.
3. A DarkUI-only token takes its override, else its rule. A rule is an expression over tokens and VS Code keys (`mix`,
   `transparent`, `lighten`, `oneOf`, `ifDefinedThenElse` and the rest of the grammar in `Theming/VsCode/vscode-color-defaults.md`).
4. A surface with alpha is composed over its parent; a root over the base theme's value.
5. A token with a `minContrast` keeps that contrast over its surfaces, and the borders of inputs, buttons and check boxes are
   kept visible; an override always stays as written.

The base theme of a kind is Dark (dark), Light (light), Black (hcDark) or Light (hcLight). A theme file can name another
built-in theme in `darkui.base` to take its colors instead of VS Code's defaults for what the file leaves out.
`ThemeDefinition` is the result: a color for every token, the source of each color, the issues found (invalid JSON, unknown token,
bad color, rule cycle, unknown base), and the text rendering. A bad theme file never throws; its problems are `ThemeIssue`s.

`VsCodeThemeWriter` is the reverse: it writes a resolved theme as a VS Code theme file. Every token writes to every key of its
chain, and a top-level `darkui` object holds only what `colors` cannot carry, so the file opens in VS Code and reproduces
exactly in DarkUI. The built-in Dark and Classic files in `Themes/` are such exports; Light and Black are the sources of their values.

### Built-in themes

`BuiltInThemes` lists Dark, Light, Black, Classic and Dark (Original) with the stable ids `darkui.dark`, `darkui.light`,
`darkui.black`, `darkui.classic` and `darkui.dark-original`. Their files are embedded in the assembly. The first four have a
palette (the `Theme` enum; Classic is `Theme.WinRoomEdit`) and are applied from the token table; Dark (Original) has none and is
resolved from its file. Classic draws aliased text in Tahoma through the `textRendering` member of its `darkui` object.

## Applying a theme

`ThemeManager.Apply` builds the palette with `ThemeDictionaryBuilder` into a detached `ResourceDictionary` (a `Color_*` and a
frozen `Brush_*` for every token, every alias as a second key on the same instance, the non-color resources), lets the one
contributor add its keys, and replaces the previous palette with a single swap in the application resources. Templates
use `DynamicResource`, so every control follows without a reload. Then it raises `ThemeChanged` (the base `Theme`) and
`ThemeDefinitionChanged` (the definition, which tells two user themes of one base apart).

- A host asks `ThemeManager.Current` (for example `IsDark`) and listens to `ThemeDefinitionChanged`; it never reads the `Theme`
  enum or `Defaults.CurrentTheme`, which cannot tell user themes apart.
- Code that draws with a `DrawingContext` cannot use `DynamicResource`: it reads `ThemeTokens` (`Color`, `Brush`, `Pen`) and
  follows changes with `ThemeTokens.WhenChanged`, which subscribes only between `Loaded` and `Unloaded`.
- `ThemeManager.Reapply` applies the current definition again; a user theme stays the user theme.
- `Dictionaries/DesignTime.xaml` is the Dark palette written for the XAML designer (`DesignTimeDictionaryWriter`); a test fails
  when it drifts.

### TombLib.Theming.Wpf

The applications do not call `ThemeManager` directly. `AppThemeService` (TombLib.Theming.Wpf) owns the contributor slot and
is the one place that applies a theme:

- The **catalog** lists the five DarkUI themes, the bundled themes (the manifest `Themes/themes.json` of the project: TombIDE, VS Code, One Dark Pro, Tokyo
  Night, Ayu) and the user's folder: every top-level `.json` theme file and every `.vsix` extension (unpacked once under
  `Cache\ThemeExtensions`, with limits on size and entry count). A file that cannot be read becomes a `ThemeFileIssue` and is
  skipped. The folder is watched with a debounce, so a dropped or edited file shows up by itself, and an edit of the applied
  file is applied again.
- **Contributors** (`IThemeContributor`) add their own resources to the palette before the swap, in `Order`: 100 the dialogs
  bridge (`DialogsThemeBridge`, TombLib.WPF), 200 the control package bridge (`NickelonyThemeBridge`, TombLib.Workbench.Wpf), 300 the
  editor colors (`EditorColorsContributor`, TombLib.Scripting.Wpf), 310 the editor tab surface (TombIDE.ScriptingStudio). A key
  written later wins. A failing contributor is logged and skipped.
- The **selection** is stored by id through an `IThemeSelectionStore` per application. `Preview` applies without storing,
  `SelectAsync` stores. A stored id that the catalog lacks applies Dark, keeps the id and applies the theme when it reappears.
- **Suite theme**: Tomb Editor, WadTool, SoundTool and TombIDE can share one theme through `SuiteTheme.json`; each application
  records whether it uses the shared theme. A tool that does not have the shared theme file shows the DarkUI theme named by its base.
- **Text rendering**: a theme that draws aliased text (Classic) honors the user's choice of aliased, smooth, or smooth in the
  script editor only (`TextRenderingChoice`); the editor has resource keys of its own for it.
- A built-in selection reads no file and parses no CodeKit theme unless a contributor asks for `ThemeContribution.CodeTheme`.

`TombLib.Theming.Wpf` references DarkUI.WPF and the CodeKit color theme reader only; the editor stack stays out so that WadTool
and SoundTool load no AvalonEdit. A migration (`LegacyThemeMigration`) turns an old stored brightness of 75 percent or less on
Dark into Black once.

## Guard tests

`Tests/DarkUI.WPF.Tests` holds the rules as tests. Most compare against files in `Goldens/` and fail with the command that
regenerates the file.

| Area | Tests | What they keep |
| --- | --- | --- |
| Sizes | `PrimitiveSizeTests`, `MetricParityTests`, `DefaultsMetricsTests` | the size of every primitive is one value for all themes; every `Defaults` member has a `Metric_*` resource with the same value |
| Pixels | `TemplatePixelTests`, `ControlChrome*Tests`, per-family state tests | every primitive in every state on every theme, compared with committed images at tolerance 0 (text-free content, so fonts do not matter) |
| Palette values | `PaletteValueSnapshotTests`, `ThemeDictionaryParityTests` | every old key keeps its value on every theme |
| Keys | `KeyExistenceTests`, `TokenReaderTests` | every referenced key exists on every theme; every mapped token has a reader; templates read no alias key |
| Overlays | `OverlayUseTests`, `HostOverlayPairTests`, `DockPaletteTests` | no overlay pair used as a background; the dock defines no brush that shadows a palette key |
| Animations | `AnimationScanTests` | no new storyboard, animation or transition outside an allow-list |
| Hosts | `HostAliasReadTests`, `HostChromeLiteralTests`, `HostCSharpColorTests`, `HostCornerRadiusTests`, `HostDefaultsStaticTests`, `HostLocalTemplateTests`, `HostThemeIdentityTests`, `SpacingRatchetTests` | ratchets over host code (see below) |
| Theming | `Theming/*` | resolver, built-in theme files, theme writer, design-time dictionary, token table, built-in values |
| Contrast | `PaletteContrastReportTests` | writes the report; fails on nothing |
| Library | the per-control tests (`SearchBoxTests`, `BadgeTests`, `StatusSeverityTests`, `DialogFooterTests`, wheel and focus behavior, ...) | behavior of the generic controls |

**Host ratchets.** The numbers in `Goldens/host-ratchets.json` are ceilings that a regeneration only lowers: reads of an old alias
key, hex and named color literals in host XAML, color constructors in host C#, `{x:Static Defaults.*}` uses, non-zero radii on a
primitive, local templates for a control the library themes (each remaining one is in `Goldens/host-allowlists.json` with its
reason), and the one-sided sibling margins that a spaced panel should replace (`Goldens/spacing-ratchet.json`). The host
ceilings are 0, so any new use fails; the spacing ratchet still counts the one-sided margins that remain and never goes up.

**Dark A/B render.** `Tests/DarkUI.WPF.Tests/Scripts/Compare-DarkRender.ps1 -Baseline <commit>` draws a gallery of every primitive
and state, with text, from a baseline commit (a temporary worktree) and from this tree, and compares the two PNG files byte for
byte; it exits with 1 on a difference. Use it for a change that must not move a pixel of Dark. `Tools/ViewRender` does the same
for the views of the applications.

## Regenerating generated files

Set `DARKUI_REGENERATE=1` for a test run and the tests rewrite their files instead of comparing: the `consumers` column of
`darkui-tokens.json` and `darkui-token-table.md` (`TokenConsumersTests`), the Light and Black values of the token file
(`BuiltInThemeValuesTests`), the Dark and Classic theme exports, `DesignTime.xaml`, the pixel sheets and the size, metric and palette
goldens. A regeneration is deliberate: review the diff and commit it with the change that caused it.

```
$env:DARKUI_REGENERATE = "1"
dotnet test Tests/DarkUI.WPF.Tests -p:Platform=x64 --filter ClassName~TokenConsumersTests
```

Adding a token means: an entry in `darkui-tokens.json` with kind, parent, VS Code chain and rule; explicit values for Light and
Black in their theme files; a regeneration; and a template that reads it. The size and Dark pixel goldens pin the look of the
product: change them only on purpose.

A path-keyed file travels with a move of its subject: pack URIs (`component/<path>`), `host-allowlists.json`,
`spacing-ratchet.json`, and the consumer paths in the token file.

## Generic controls and styles

The library holds the controls the applications share: `SearchBox`, `EmptyState` with the `MutedText` and `CaptionText`
styles, `Badge` and `ChipBadge`, `InfoBar` with the `Status.Severity` attached property (status face and frame, also on inputs and
rows), `SectionHeader` and the section group box styles, `DialogFooter`, `NumericUpDown`, `ColorPickerButton`, `AutoCompleteBox`,
`SearchableComboBox`, `ComboBoxWheel` (wheel behavior), `WheelStepCollector` (whole wheel steps from a touchpad), the flat button
styles and the AvalonDock theme with its flyout sizing and floating-window helpers. One XAML namespace, `http://schemas.darkui.wpf/xaml` with the prefix `darkUI`, reaches the controls,
attached properties, converters and extensions; the CLR namespace prefixes keep working.

### Icons

DarkUI draws its own icons and references no icon library. Each has a name that the templates read with `DynamicResource`, so a host
replaces it by defining the same name in the resources of its application, or of one window or control only:

```xml
<PathGeometry x:Key="SearchGlyph" Figures="M 2,2 H 14 V 14 H 2 Z" />
<sys:Double x:Key="IconStrokeThickness">1.5</sys:Double>
```

| Names | What they are |
| --- | --- |
| `SearchGlyph`, `CloseMark` | lines in a box of 16 by 16, the shapes of the applications' `General/search` and `General/close`. The style `LineIcon` draws them with round ends in the line width `IconStrokeThickness` (1) |
| `SeverityInfoGlyph`, `SeveritySuccessGlyph`, `SeverityWarningGlyph`, `SeverityErrorGlyph` | filled signs of `InfoBar` in a box of 16 by 16, the shapes of `General/severity-*` (the applications have no sign for success) |
| `WindowMinimizeIcon`, `WindowMaximizeIcon`, `WindowRestoreIcon`, `WindowCloseIcon` | the caption buttons: a `ControlTemplate` for `Control`, 12 by 12, which strokes with the `Foreground` of the button |
| `WideArrowUp`, `WideArrowDown`, `WideArrowLeft`, `WideArrowRight`, `NarrowArrowUp`, `NarrowArrowDown`, `NarrowArrowRight`, `DropDownArrow`, `ChevronRight`, `CheckMark`, `GripperPattern` | small arrows and marks, drawn on whole pixels at their own size |
| `PinClose`, `PinAutoHide`, `PinMenu`, `PinDocMenu`, `PinMaximize`, `PinRestore`, `HTabGroup`, `VTabGroup`, `DockPaneEmpty`, `DockPaneLargeEmpty` | the icons of the dock, from the AvalonDock package |

An icon in a button of its own takes the text color, as the icons of the applications do; an icon that only decorates a box (the
search icon and the clear mark of `SearchBox`) takes the muted color of the watermark. A new icon gets a name here and in
`Dictionaries/PathDefinitions.xaml`. When the applications draw one of the copied icons anew, copy it: a test compares the pixels.

### Search boxes

A search or a filter uses `SearchBox` and binds `SearchText`, not `Text`. It follows the typing after a pause; an empty text goes
through at once, and Enter passes the waiting text on before it runs `SubmitCommand`. No view model has a delay of its own.
`SearchMode` says when a text goes on: `AsYouType` (the default) or `OnEnter`, for a search that goes to the next match with Enter.
`SearchDelay` is the pause of `AsYouType`, 200 ms by default; zero searches with every key.

A box that filters names the list in `FilteredList`: Enter then only applies the text, and Down goes to the selected row or the first
row of the list. Typing changes neither the selection nor the value of a list; `FilteredSelection` of TombLib.WPF keeps the chosen row
while the filter hides it.

A search in `SearchableComboBox` never filters `Items`: the matches are shown in a list of their own, so the selection, its bindings
and other lists over the same collection stay as they are until the user takes a match: a click, or an arrow key and Enter. The open
drop-down keeps the size and the place that the whole list gives it. Its search box is a `SearchBox`, set by the same `SearchMode` and
`SearchDelay` on the list. Text that is typed on the list goes to the search box, open or closed. Use `Matches` to read what a search found, and `KeyboardInput.IsListKey` of TombLib.WPF to keep the
plain-letter shortcuts of a window away from drop-down lists.

A drop-down list makes all its entries when it opens, which takes seconds for a list with thousands of them. Give such a list
`TextListPanel` as its `ItemsPanel`: it makes only the entries in view, and the drop-down keeps the size it has with all of them.

DarkUI's controls take their text from the caller. All `SearchableComboBox` share theirs: the application sets the string resources
`Text_DropDown_Search`, `Text_DropDown_ClearSearch` and `Text_DropDown_NoItems` once (`WPFInitializer`).
