# DarkUI.WPF color token table

The machine-readable source is `DarkUI/DarkUI.WPF/Theming/darkui-tokens.json`, which is embedded in DarkUI.WPF. The design that
the table belongs to is described in `docs/darkui-wpf.md`.

**The tables are generated.** Every block between `<!-- generated:name -->` and `<!-- /generated:name -->` is written by
`TokenTableDocument` from the JSON; the prose around the blocks is by hand. The "Reader files" column is the number of files
that read the token (its color or brush key, or an old alias key that points to it), found by scanning the sources of the
product: it is the length of the token's `consumers` array, which the same scan writes into the JSON (`TokenConsumers`).
`TokenConsumersTests` fails when either file drifts. After a token or a reader changes, run the class with `DARKUI_REGENERATE=1`
and commit the JSON and this file:

```
$env:DARKUI_REGENERATE = "1"
dotnet test Tests/DarkUI.WPF.Tests -p:Platform=x64 --filter ClassName~TokenConsumersTests
```

Run the class again without the variable to prove that the committed files are stable.

<!-- generated:summary -->
**Summary:** 101 tokens (31 surface, 24 overlay, 21 border, 20 text, 4 outline, 1 shadow), 116 aliases, 5 Legacy tokens.
<!-- /generated:summary -->

## Rules

### Sources

- Light and Black take their values from the VS Code color theme files in `DarkUI/DarkUI.WPF/Themes`
  (`darkui-light-color-theme.json`, `darkui-black-color-theme.json`): `BuiltInThemeValuesTests` rewrites those values in the
  JSON under `DARKUI_REGENERATE=1` and fails when they differ. Dark and Classic are not sourced from a file; their values are
  edited in the JSON, and the Dark and Classic theme files are exports of them.
- `Tests/DarkUI.WPF.Tests/Goldens/palette-values.json` pins the value of every old key (`Color_`, `Brush_`, `Opacity_`, `Flag_`
  and `DropShadow_` names) on each palette. Every old key keeps its value, whichever token it aliases.
- A component token takes the value that its template draws on each palette, which is not always the value of the old key it
  replaces. Examples: the Classic check mark is Black (its own template), while the modern template draws
  `Color_Border_Strong`. The Classic button press is an opaque `#7C7C7C` (the old `Brush_Background_Low` at full opacity), not
  Black.
- AvalonDock: `DarkUIDockTheme` merges `Styles/AvalonDock/Theme.xaml` into every `DockingManager` and floating window, so the
  dock reads its brushes from that one file. The dock keys (`ResourceKeys` brushes and the `DarkUIAutoHideTab*` and `Dock_*`
  keys) are aliases of tokens, listed below.

### Kinds

| Kind | Meaning | Alpha in built-in themes | Alpha from user themes |
|---|---|---|---|
| surface | Opaque fill with a parent token | never (`#RRGGBB` only) | composed over the resolved parent; a root (parent null) over the base theme's value of the same token |
| overlay | State layer, alpha in the color | allowed; the name contains `Overlay` | passed through |
| border | Strokes, separators, accent | only the transparent Classic-bevel pair on flat themes | passed through |
| text | Foregrounds and glyphs | never | passed through |
| outline | High-contrast outlines | transparent | passed through |
| shadow | Popup shadow color | yes | passed through |

Roots: `Color_Surface` (window and floating dock windows), `Color_Popup_Background`, `Color_ToolTip_Background`.
The floating dock window has no token of its own: it is `Color_Surface` on every palette and no VS Code key targets it.

### Names

- `Color_<Family>_<Part>[_<Variant>][_Overlay_<State>]`; each token has a `Brush_` twin with the same suffix.
- Semantic tokens come first (surfaces, borders with focus and accent, text, state overlays, outlines and shadow, status),
  then the families Badge, Title bar, Button, Input (with drop-down and check box), List, Menu, Tab, Toolbar, ScrollBar (with
  the progress and status bars), Window with the Classic bevel, and Dock.
- Eight tokens keep their old names because their meaning holds: `Color_Text`, `_Text_Muted`, `_Text_Error`,
  `_Text_Warning`, `_Text_Info`, `_Text_Highlight`, `Color_Selection` and `Color_Border`. Their `Brush_` twins
  are the old brushes, with identical values.
- A component token exists only if a VS Code key targets it or a built-in palette needs a value that differs from
  its semantic default. Each component token's notes in the JSON say which.
- State backgrounds exist only as `_Overlay_<State>` (Hover, Pressed, Checked, CheckedHover, plus Drop). There is
  no selected-hover token. See "Design notes" for the text, border and disabled cases.
- Buttons have a secondary (normal) variant, `Color_Button_*`, and a primary variant, `Color_Button_Default_*`,
  which follows `IsDefault`. The Default variant defines only what differs; it shares the pressed and checked layers.
  The IsDefault trigger of both Button templates sets the face (`Color_Button_Default_Background`) and the text
  (`Color_Button_Default_Text`, `button.foreground`; the content also takes `TextBlockForeground.Inherit`, because the
  implicit TextBlock style beats an inherited foreground).

### VS Code key chain and rule

Resolution order for a user theme (`ThemeResolver`, and the `resolution` member of the JSON):

1. The `darkui` overrides of mapped tokens are written back as the token's first chain key, then
   `VsCodeColorResolver` resolves every VS Code key for the theme kind.
2. A mapped token takes the first key of its chain that **the theme defines**. If the theme defines none, it takes
   the first key of its chain that **has a default for the theme's kind**. If none has one (typically the `hcDark`
   nulls), the token's **rule** applies.
3. DarkUI-only tokens (empty chain) take their override, else their rule, in table order (a rule reads only tokens above
   it or VS Code keys). A token with neither takes the value of the base built-in theme of the same kind; every token
   of the table has a rule or a chain key with a default in every kind, so that step is a safety net.
4. Surfaces with alpha are composed over their parent (a root over the base theme's value).
5. Tokens that carry a `minContrast` keep that contrast against their surfaces, and the border tokens of the input,
   drop-down, button and check box are kept visible against the surfaces they sit on (`ThemeResolver.ControlEdgeFills`);
   a `darkui` override always stays as written.

Rules use the grammar of `Theming/VsCode/vscode-color-defaults.json` (documented in `vscode-color-defaults.md`): `@Color_X`
names a token, `@a.b` a VS Code key, with `transparent`, `opaque`, `mix`, `withOpacity`, `lighten`, `darken`, `lessProminent`, `oneOf`
and `ifDefinedThenElse`. A rule is one expression for every kind, or one per kind (`dark`, `light`, `hcDark`, `hcLight`) where
the palettes differ by kind (the pressed overlay is Black at 0.5 on dark themes and at 0.25 on light ones). The built-in
themes never evaluate a rule: their values are the table's literals, so the built-in path does not load the VS Code defaults.

### Overlay values

- An overlay's built-in value is its color with its opacity folded into the alpha byte: `round(opacity * 255)`, **half away
  from zero**. 0.15 gives `#26`, 0.2 `#33`, 0.25 `#40`, 0.3 `#4D`, 0.5 `#80`, 0.7 `#B3`, 1.0 `#FF`. C#'s default `Math.Round`
  rounds to even and gives `#4C` for 0.3, so every conversion passes `MidpointRounding.AwayFromZero`.
- Classic's opacities (hover 0.3, pressed and checked 1.0) and Light's black overlays are folded the same way. An overlay that
  is opaque (flat button hover, scroll thumb states, sidebar tab hover, the dock tool button's checked fill) is written
  `#FFRRGGBB`.
- The unselected dock tool tab is a surface, composed to an opaque value over its only background, the tab strip
  (`Color_Surface_Sunken`).

### Aliases

- Every old key maps to the one token (or Legacy token) that reproduces its value on all four palettes. The applier adds
  the old key as a second key on the same frozen brush or color.
- A `Brush_` old key aliases the token's brush; a `Color_` old key its color.
- `Opacity_HoveredHighlight`, `_PressedHighlight` and `_CheckedHighlight` and `DropShadow_Opacity` map to a token as a
  number: the token's alpha divided by 255 (0.149 for 0.15, within a tolerance of 1 of the alpha byte).
- Where no token reproduces a value on every palette, the alias reads a `Legacy_` token. A Legacy token has a rule over its
  base token for user themes and differs from that base only on the palettes named in its row.
- DarkUI.WPF's own templates read no alias key (`TokenReaderTests` holds the ceiling at 0), and neither do the hosts
  (`HostAliasReadTests`). The aliases keep code that was written against the old keys working.

## Token tables

<!-- generated:tokens -->
### Semantic surfaces

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Surface` | surface | root | `sideBar.background`, `panel.background`, `editor.background` | - | #3C3F41 | #F8F8F8 | #0D0D0D | #989898 | 105 |
| `Color_Surface_Header` | surface | `Color_Surface` | `sideBarSectionHeader.background`, `panelSectionHeader.background` | `@Color_Surface` | #393C3E | #F2F2F2 | #121212 | #989898 | 16 |
| `Color_Surface_Sunken` | surface | `Color_Surface` | `editorGroupHeader.tabsBackground` | `@Color_Surface` | #313335 | #E7E7E7 | #0D0D0D | #7C7C7C | 32 |
| `Color_Surface_Raised` | surface | `Color_Surface` | - | `mix(@Color_Surface, @Color_Text, 0.25)` | #5F6566 | #C8C8C8 | #3F3F3F | #FFFFFF | 7 |
| `Color_Surface_Accent` | surface | `Color_Surface` | - | `mix(@Color_Surface, @Color_Selection, 0.3)` | #424D5F | #EAF2F7 | #121A25 | #FFFFFF | 2 |
| `Color_Popup_Background` | surface | root | `menu.background`, `editorWidget.background`, `quickInput.background` | `@Color_Surface` | #3C3F41 | #F8F8F8 | #141414 | #989898 | 7 |
| `Color_ToolTip_Background` | surface | root | `editorHoverWidget.background` | `@Color_Popup_Background` | #313335 | #F8F8F8 | #141414 | #7C7C7C | 1 |
| `Color_Selection` | surface | `Color_Surface` | `list.activeSelectionBackground` | `@Color_Surface` | #4B6EAF | #CCE4F7 | #1E3A5F | #000000 | 12 |
| `Color_Selection_Inactive` | surface | `Color_Surface` | `list.inactiveSelectionBackground` | `@Color_Surface` | #5C5C5C | #E4E6F1 | #222222 | #888888 | 7 |
| `Color_Control_Background` | surface | `Color_Surface` | `dropdown.background` | `mix(@Color_Surface, @Color_Text, 0.08)` | #45494A | #FFFFFF | #161616 | #989898 | 4 |
| `Color_Control_Background_Disabled` | surface | `Color_Surface` | - | dark: `mix(@Color_Control_Background, @Color_Text, 0.1)`; light: `mix(@Color_Control_Background, @Color_Surface, 0.8)`; hcDark: `@Color_Control_Background`; hcLight: `@Color_Control_Background` | #525252 | #F9F9F9 | #292929 | #888888 | 13 |

### Semantic borders, focus and accent

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Border` | border | - | `panel.border`, `editorGroup.border` | `mix(@Color_Surface, @Color_Text, 0.25)` | #4F5355 | #D4D4D4 | #262626 | #000000 | 66 |
| `Color_Border_Strong` | border | - | - | `mix(@Color_Surface, @Color_Text, 0.75)` | #B2B2B2 | #6A6A6A | #A3A3A3 | #FFFFFF | 8 |
| `Color_Border_Subtle` | border | - | - | dark: `ifDefinedThenElse(@sideBar.border, @sideBar.border, ifDefinedThenElse(@editorGroup.border, @editorGroup.border, ifDefinedThenElse(@panel.border, @panel.border, mix(@Color_Surface_Sunken, @Color_Text, 0.12))))`; light: `ifDefinedThenElse(@sideBar.border, @sideBar.border, ifDefinedThenElse(@editorGroup.border, @editorGroup.border, ifDefinedThenElse(@panel.border, @panel.border, mix(@Color_Surface_Sunken, @Color_Text, 0.12))))`; hcDark: `@Color_Border`; hcLight: `@Color_Border` | #313335 | #E7E7E7 | #0D0D0D | #888888 | 23 |
| `Color_Focus` | border | - | `focusBorder` | - | #6897BB | #005FB8 | #3B82F6 | #333333 | 28 |
| `Color_Accent` | border | - | `tab.activeBorderTop`, `activityBarBadge.background` | `@Color_Focus` | #72AFEB | #005FB8 | #007ACC | #000080 | 3 |

### Semantic text

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Text` | text | - | `foreground` | - | #DCDCDC | #3B3B3B | #D6D6D6 | #000000 | 93 |
| `Color_Text_Muted` | text | - | `descriptionForeground` | - | #A9A9A9 | #646464 | #8C8C8C | #303030 | 46 |
| `Color_Text_Error` | text | - | `errorForeground` | - | #FF6B6B | #C02A0C | #F48771 | #700000 | 15 |
| `Color_Text_Warning` | text | - | `editorWarning.foreground`, `list.warningForeground` | - | #FFB200 | #855B00 | #CCA700 | #5A3000 | 16 |
| `Color_Text_Info` | text | - | `editorInfo.foreground` | - | #72AFEB | #0063D3 | #3794FF | #000080 | 9 |
| `Color_Text_Highlight` | text | - | `list.highlightForeground` | `@Color_Focus` | #FFFF00 | #0066BF | #2AAAFF | #000080 | 2 |
| `Color_Text_Link` | text | - | `textLink.foreground` | `@Color_Focus` | #6897BB | #005FB8 | #4C9AFF | #000080 | 3 |
| `Color_Selection_Text` | text | - | `list.activeSelectionForeground` | `@Color_Text` | #FFFFFF | #000000 | #FFFFFF | #FFFFFF | 14 |
| `Color_Glyph` | text | - | `icon.foreground` | `@Color_Border_Strong` | #B2B2B2 | #3B3B3B | #C5C5C5 | #FFFFFF | 3 |

### Semantic state overlays

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Overlay_Hover` | overlay | - | - | `transparent(@Color_Text, 0.15)` | #1AFFFFFF | #263B3B3B | #26D6D6D6 | #4DFFFFFF | 8 |
| `Color_Overlay_Pressed` | overlay | - | - | dark: `transparent(#000000, 0.5)`; light: `transparent(#000000, 0.25)`; hcDark: `transparent(#000000, 0.5)`; hcLight: `transparent(#000000, 0.25)` | #80000000 | #40000000 | #80000000 | #FF000000 | 4 |
| `Color_Overlay_Checked` | overlay | - | - | dark: `transparent(@Color_Focus, 0.4)`; light: `transparent(@Color_Focus, 0.2)`; hcDark: `transparent(@Color_Focus, 0.4)`; hcLight: `transparent(@Color_Focus, 0.2)` | #404B6EAF | #33005FB8 | #663B82F6 | #FF000000 | 3 |
| `Color_Overlay_CheckedHover` | overlay | - | - | `@Color_Overlay_Checked` | #404B6EAF | #33005FB8 | #663B82F6 | #FF000000 | 1 |
| `Color_Overlay_Drop` | overlay | - | `editorGroup.dropBackground`, `list.dropBackground` | `transparent(@Color_Selection, 0.3)` | #4D4B6EAF | #2E2677CB | #8053595D | #4D000000 | 1 |
| `Color_Overlay_Marquee` | overlay | - | - | `withOpacity(@Color_Focus, 0.125)` | #206897BB | #20005FB8 | #203B82F6 | #20333333 | 2 |

### Outlines and shadow

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Outline` | outline | - | `contrastBorder` | `#00000000` | #00000000 | #00000000 | #00000000 | #00000000 | 10 |
| `Color_Outline_Active` | outline | - | `contrastActiveBorder` | `#00000000` | #00000000 | #00000000 | #00000000 | #00000000 | 10 |
| `Color_Outline_Focus` | outline | - | `list.focusOutline` | `#00000000` | #00000000 | #005FB8 | #00000000 | #00000000 | 4 |
| `Color_Outline_Hover` | outline | - | `toolbar.hoverOutline`, `menu.selectionBorder`, `menubar.selectionBorder` | `#00000000` | #00000000 | #00000000 | #00000000 | #00000000 | 16 |
| `Color_Shadow` | shadow | - | `widget.shadow` | `transparent(#000000, 0.3)` | #4D000000 | #29000000 | #5C000000 | #4D000000 | 5 |

### Status (validation, notices, rows)

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Status_Error_Background` | surface | `Color_Surface` | `inputValidation.errorBackground` | - | #6C2121 | #F2DEDE | #3A1616 | #E8B4B4 | 11 |
| `Color_Status_Error_Border` | border | - | `inputValidation.errorBorder` | - | #BE1100 | #BE1100 | #BE1100 | #B00000 | 5 |
| `Color_Status_Warning_Background` | surface | `Color_Surface` | `inputValidation.warningBackground` | - | #352A05 | #F6F5D2 | #2A2206 | #E8DCA0 | 7 |
| `Color_Status_Warning_Border` | border | - | `inputValidation.warningBorder` | - | #B89500 | #B89500 | #B89500 | #8A6A00 | 5 |
| `Color_Status_Info_Background` | surface | `Color_Surface` | `inputValidation.infoBackground` | - | #063B49 | #D6ECF2 | #052F3A | #B4D4E8 | 7 |
| `Color_Status_Info_Border` | border | - | `inputValidation.infoBorder` | - | #007ACC | #007ACC | #007ACC | #0060A0 | 5 |
| `Color_Status_Success_Background` | surface | `Color_Surface` | - | `mix(@Color_Surface, @Color_Status_Success_Border, 0.3)` | #356B35 | #D9EDD7 | #2C4535 | #A8D8A8 | 11 |
| `Color_Status_Success_Border` | border | - | `testing.iconPassed` | dark: `#73C991`; light: `#388A34`; hcDark: `#73C991`; hcLight: `#007100` | #73C991 | #388A34 | #73C991 | #004D00 | 6 |

### Badge

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Badge_Background` | surface | `Color_Surface` | `badge.background` | - | #45494A | #CCCCCC | #262626 | #404040 | 1 |
| `Color_Badge_Text` | text | - | `badge.foreground` | - | #DCDCDC | #3B3B3B | #D6D6D6 | #FFFFFF | 1 |

### Title bar

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_TitleBar_Background` | surface | `Color_Surface` | `titleBar.activeBackground` | - | #313335 | #E7E7E7 | #080808 | #7C7C7C | 1 |
| `Color_TitleBar_Foreground` | text | - | `titleBar.activeForeground` | - | #E2E2E2 | #3B3B3B | #D6D6D6 | #000000 | 1 |
| `Color_TitleBar_Background_Inactive` | surface | `Color_Surface` | `titleBar.inactiveBackground` | `@Color_TitleBar_Background` | #313335 | #E7E7E7 | #080808 | #7C7C7C | 1 |
| `Color_TitleBar_Foreground_Inactive` | text | - | `titleBar.inactiveForeground` | `@Color_TitleBar_Foreground` | #E2E2E2 | #3B3B3B | #D6D6D6 | #000000 | 1 |
| `Color_TitleBar_Border` | border | - | `titleBar.border` | `#00000000` | #00000000 | #00000000 | #00000000 | #00000000 | 1 |

### Button

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Button_Background` | surface | `Color_Surface` | `button.secondaryBackground` | `@Color_Control_Background` | #45494A | #E5E5E5 | #1F1F1F | #989898 | 2 |
| `Color_Button_Text` | text | - | `button.secondaryForeground` | `@Color_Text` | #DCDCDC | #3B3B3B | #D6D6D6 | #000000 | 4 |
| `Color_Button_Border` | border | - | `button.secondaryBorder` | `@Color_Border` | #4F5355 | #CECECE | #262626 | #000000 | 2 |
| `Color_Button_Border_Checked` | border | - | `inputOption.activeBorder` | `@Color_Focus` | #4B6EAF | #005FB8 | #007ACC | #000000 | 2 |
| `Color_Button_Overlay_Hover` | overlay | - | `button.secondaryHoverBackground` | `@Color_Overlay_Hover` | #1AFFFFFF | #CCCCCC | #0FFFFFFF | #4DFFFFFF | 2 |
| `Color_Button_Overlay_Pressed` | overlay | - | - | `@Color_Overlay_Pressed` | #80000000 | #40000000 | #80000000 | #FF7C7C7C | 4 |
| `Color_Button_Overlay_Checked` | overlay | - | `inputOption.activeBackground` | `@Color_Overlay_Checked` | #404B6EAF | #BED6ED | #663B82F6 | #FF7C7C7C | 3 |
| `Color_Button_Overlay_CheckedHover` | overlay | - | - | `@Color_Button_Overlay_Checked` | #404B6EAF | #BED6ED | #663B82F6 | #FF7C7C7C | 1 |
| `Color_Button_Default_Background` | surface | `Color_Surface` | `button.background` | `@Color_Control_Background` | #343942 | #005FB8 | #2F6FD1 | #646464 | 2 |
| `Color_Button_Default_Text` | text | - | `button.foreground` | `@Color_Button_Text` | #DCDCDC | #FFFFFF | #FFFFFF | #000000 | 2 |
| `Color_Button_Default_Overlay_Hover` | overlay | - | `button.hoverBackground` | `@Color_Button_Overlay_Hover` | #1AFFFFFF | #0258A8 | #3B7BE0 | #4DFFFFFF | 1 |

### Input, drop-down and check box

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Input_Background` | surface | `Color_Surface` | `input.background` | `@Color_Control_Background` | #45494A | #FFFFFF | #161616 | #FFFFFF | 6 |
| `Color_Input_Text` | text | - | `input.foreground` | `@Color_Text` | #DCDCDC | #3B3B3B | #D6D6D6 | #000000 | 4 |
| `Color_Input_Border` | border | - | `input.border` | `@Color_Border` | #4F5355 | #CECECE | #333333 | #000000 | 6 |
| `Color_Dropdown_Border` | border | - | `dropdown.border` | `@Color_Border` | #4F5355 | #CECECE | #333333 | #000000 | 2 |
| `Color_ComboBox_Background` | surface | `Color_Surface` | - | `@Color_Control_Background` | #45494A | #FFFFFF | #161616 | #FFFFFF | 2 |
| `Color_CheckBox_Border` | border | - | `checkbox.border` | `@Color_Border_Strong` | #B2B2B2 | #6A6A6A | #A3A3A3 | #000000 | 2 |
| `Color_CheckBox_Foreground` | text | - | `checkbox.foreground` | `@Color_Glyph` | #B2B2B2 | #6A6A6A | #A3A3A3 | #000000 | 2 |
| `Color_CheckBox_Background` | overlay | - | - | `ifDefinedThenElse(@checkbox.background, @checkbox.background, #00000000)` | #00000000 | #00000000 | #00000000 | #FFFFFF | 2 |

### List, tree and grid

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_List_Background_Alternate` | surface | `Color_Surface` | `tree.tableOddRowsBackground` | `@Color_Surface` | #393C3E | #F1F1F1 | #151515 | #989898 | 4 |
| `Color_List_Header_Background` | surface | `Color_Surface` | - | `@Color_Surface_Sunken` | #313335 | #E7E7E7 | #0D0D0D | #C0C0C0 | 2 |
| `Color_List_GridLine` | border | - | `tree.tableColumnsBorder` | `@Color_Border_Subtle` | #313335 | #20616161 | #20CCCCCC | #888888 | 1 |
| `Color_List_Overlay_Hover` | overlay | - | `list.hoverBackground` | `@Color_Overlay_Hover` | #1AFFFFFF | #E8E8E8 | #0FFFFFFF | #4DFFFFFF | 6 |

### Menu

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Menu_Overlay_Hover` | overlay | - | `menu.selectionBackground` | `@Color_Overlay_Hover` | #1AFFFFFF | #005FB8 | #1E3A5F | #4DFFFFFF | 1 |
| `Color_MenuBar_Overlay_Hover` | overlay | - | `menubar.selectionBackground` | `@Color_Overlay_Hover` | #1AFFFFFF | #50B8B8B8 | #14FFFFFF | #4DFFFFFF | 1 |
| `Color_Menu_Text_Highlight` | text | - | `menu.selectionForeground`, `menubar.selectionForeground` | `@Color_Selection_Text` | #FFFFFF | #FFFFFF | #FFFFFF | #000000 | 1 |
| `Color_Menu_Separator` | border | - | `menu.separatorBackground` | `@Color_Border` | #4F5355 | #333B3B3B | #33D6D6D6 | #000000 | 1 |

### Tab

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Tab_Background_Active` | surface | `Color_Surface_Sunken` | `tab.activeBackground` | `@Color_Surface` | #3C3F41 | #FFFFFF | #0D0D0D | #989898 | 2 |
| `Color_Tab_Background_Inactive` | surface | `Color_Surface_Sunken` | `tab.inactiveBackground` | `@Color_Surface_Sunken` | #313335 | #E7E7E7 | #080808 | #7C7C7C | 2 |
| `Color_Tab_Text_Active` | text | - | `tab.activeForeground` | `@Color_Text` | #DCDCDC | #3B3B3B | #FFFFFF | #000000 | 3 |
| `Color_Tab_Text_Inactive` | text | - | `tab.inactiveForeground` | `@Color_Text_Muted` | #B2B2B2 | #616161 | #80FFFFFF | #FFFFFF | 1 |
| `Color_Tab_Overlay_Hover` | overlay | - | `tab.hoverBackground` | `@Color_Overlay_Hover` | #FF393C3E | #FFFFFF | #26D6D6D6 | #FF989898 | 3 |

### Toolbar (flat buttons)

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Toolbar_Overlay_Hover` | overlay | - | `toolbar.hoverBackground` | `@Color_Overlay_Hover` | #FF5F6566 | #50B8B8B8 | #14FFFFFF | #FFFFFFFF | 3 |
| `Color_Toolbar_Overlay_Pressed` | overlay | - | `toolbar.activeBackground` | `@Color_Overlay_Pressed` | #FF313335 | #50A6A6A6 | #1FFFFFFF | #FF7C7C7C | 4 |
| `Color_Toolbar_Border_Overlay_Hover` | overlay | - | - | `@Color_Outline_Hover` | #FF4F5355 | #00000000 | #00000000 | #FF000000 | 2 |

### Scroll bar, progress bar and status bar

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_ScrollBar_Track` | surface | `Color_Surface` | `scrollbar.background` | `@Color_Surface_Sunken` | #313335 | #E7E7E7 | #0D0D0D | #7C7C7C | 1 |
| `Color_ScrollBar_Thumb` | surface | `Color_ScrollBar_Track` | `scrollbarSlider.background` | `@Color_Border` | #4F5355 | #B3B3B3 | #262626 | #000000 | 1 |
| `Color_ScrollBar_Thumb_Overlay_Hover` | overlay | - | `scrollbarSlider.hoverBackground` | `@Color_Border_Strong` | #FFB2B2B2 | #B3646464 | #2EFFFFFF | #FFFFFFFF | 1 |
| `Color_ScrollBar_Thumb_Overlay_Pressed` | overlay | - | `scrollbarSlider.activeBackground` | `@Color_Border_Strong` | #FFB2B2B2 | #99000000 | #40FFFFFF | #FFFFFFFF | 1 |
| `Color_ProgressBar_Fill` | surface | `Color_Surface_Sunken` | `progressBar.background` | `@Color_Focus` | #5F6566 | #005FB8 | #0E70C0 | #FFFFFF | 0 |
| `Color_StatusBar_Background` | surface | `Color_Surface` | `statusBar.background` | `@Color_Surface` | #3C3F41 | #F8F8F8 | #080808 | #989898 | 1 |
| `Color_StatusBar_Text` | text | - | `statusBar.foreground` | `@Color_Text` | #DCDCDC | #3B3B3B | #FFFFFF | #000000 | 1 |
| `Color_StatusBar_Border` | border | - | `statusBar.border` | `@Color_StatusBar_Background` | #4F5355 | #D4D4D4 | #262626 | #000000 | 1 |
| `Color_StatusBar_Item_Overlay_Hover` | overlay | - | `statusBarItem.hoverBackground` | `transparent(@Color_StatusBar_Text, 0.15)` | #1FFFFFFF | #111F1F1F | #1FFFFFFF | #4DFFFFFF | 3 |

### Window and Classic bevel

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Window_Frame` | border | - | `window.activeBorder` | `@Color_Surface_Sunken` | #313335 | #E7E7E7 | #0D0D0D | #7C7C7C | 1 |
| `Color_Edge_Highlight` | border | - | - | `#00000000` | #00000000 | #00000000 | #00000000 | #FFFFFF | 9 |
| `Color_Edge_Shadow` | border | - | - | `#00000000` | #00000000 | #00000000 | #00000000 | #000000 | 9 |

### Dock (AvalonDock)

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Dock_Tab_Background_Inactive` | surface | `Color_Surface_Sunken` | - | `@Color_Tab_Background_Inactive` | #2B2D2F | #DEDEDE | #080808 | #6D6D6D | 1 |
| `Color_Dock_Button_Overlay_Checked` | overlay | - | - | `@Color_Button_Border_Checked` | #FF4B6EAF | #005FB8 | #007ACC | #FF000000 | 1 |
| `Color_Dock_Overlay_Compass` | overlay | - | - | `transparent(@Color_Surface_Sunken, 0.7)` | #B3313335 | #B3E7E7E7 | #B30D0D0D | #B37C7C7C | 1 |
<!-- /generated:tokens -->

## Aliases

### Count per old prefix

<!-- generated:alias-counts -->
| Old key group | Aliases |
|---|---|
| AvalonDock `ResourceKeys` brushes (Theme.xaml) | 64 |
| DarkUI dock keys (`DarkUIAutoHideTab*`, `Dock_*`) | 13 |
| `Brush_` | 17 |
| `Color_` | 18 |
| `DropShadow_` | 1 |
| `Opacity_` | 3 |
| Total | 116 |
<!-- /generated:alias-counts -->

### Color, brush and opacity aliases

Rows marked "not 1:1" do not simply rename one old key to one token with the same value on every palette: they
read a Legacy token, resolve a twin disagreement, or turn a color into a number.

<!-- generated:aliases -->
| Old key | Token | Not 1:1 | Why |
|---|---|---|---|
| `Brush_Background` | `Color_Surface` |  |  |
| `Brush_Background_Alternative` | `Color_Surface_Header` |  |  |
| `Brush_Background_ClickableControl` | `Color_Control_Background` | yes | Classic reads Color_Background |
| `Brush_Background_Defaulted` | `Color_Button_Default_Background` |  |  |
| `Brush_Background_Disabled` | `Color_Control_Background_Disabled` |  |  |
| `Brush_Background_High` | `Color_Surface_Raised` |  |  |
| `Brush_Background_Low` | `Color_Surface_Sunken` |  |  |
| `Brush_Background_TextControl` | `Color_Input_Background` |  |  |
| `Brush_Border_High` | `Color_Border_Strong` |  |  |
| `Brush_Border_Low` | `Color_Border_Subtle` | yes | Light reads Color_Background_Low |
| `Brush_CheckedHighlight` | `Color_Button_Border_Checked` | yes | Light reads Color_Highlight; overlay readers pair it with Opacity_CheckedHighlight |
| `Brush_FocusHighlight` | `Color_Focus` |  |  |
| `Brush_HoverHighlight` | `Legacy_Overlay_Hover_Opaque` | yes | opaque until the readers drop Opacity_HoveredHighlight |
| `Brush_PressHighlight` | `Legacy_Overlay_Pressed_Opaque` | yes | opaque until the readers drop Opacity_PressedHighlight |
| `Brush_Selection_LostFocus` | `Color_Selection_Inactive` |  |  |
| `Brush_Text_OnHighlight` | `Color_Selection_Text` |  |  |
| `Brush_WindowBorder` | `Color_Surface_Accent` |  |  |
| `Color_Background` | `Color_Surface` |  |  |
| `Color_Background_Alternative` | `Color_Surface_Header` |  |  |
| `Color_Background_ColumnHeader` | `Color_List_Header_Background` |  |  |
| `Color_Background_Control` | `Legacy_Color_Background_Control` | yes | twin disagreement: Classic White |
| `Color_Background_Defaulted` | `Color_Button_Default_Background` |  |  |
| `Color_Background_Disabled` | `Color_Control_Background_Disabled` |  |  |
| `Color_Background_High` | `Color_Surface_Raised` |  |  |
| `Color_Background_Low` | `Color_Surface_Sunken` |  |  |
| `Color_Background_TextControl` | `Color_Input_Background` |  |  |
| `Color_Border_High` | `Color_Border_Strong` |  |  |
| `Color_Border_Low` | `Legacy_Color_Border_Low` | yes | twin disagreement: Light #B2B2B2 |
| `Color_Highlight` | `Color_Focus` |  |  |
| `Color_HoveredHighlight` | `Legacy_Overlay_Hover_Opaque` | yes | opaque until the readers drop Opacity_HoveredHighlight |
| `Color_PressedHighlight` | `Legacy_Overlay_Pressed_Opaque` | yes | opaque until the readers drop Opacity_PressedHighlight |
| `Color_Selection_LostFocus` | `Color_Selection_Inactive` |  |  |
| `Color_Tab_Unselected` | `Legacy_Color_Tab_Unselected` | yes | no token has Black, Black, White, Black; the unselected dock tab reads Color_Dock_Tab_Background_Inactive instead |
| `Color_Text_OnHighlight` | `Color_Selection_Text` |  |  |
| `Color_WindowBorder` | `Color_Surface_Accent` |  |  |
| `DropShadow_Opacity` | `Color_Shadow` | yes | number: alpha of the token / 255; no XAML reader left (Metric_DropShadow_Opacity) |
| `Opacity_CheckedHighlight` | `Color_Overlay_Checked` | yes | number: alpha of the token / 255 |
| `Opacity_HoveredHighlight` | `Color_Overlay_Hover` | yes | number: alpha of the token / 255 |
| `Opacity_PressedHighlight` | `Color_Overlay_Pressed` | yes | number: alpha of the token / 255 |
<!-- /generated:aliases -->

### AvalonDock and DarkUI dock keys

The aliased `ResourceKeys` brushes and the DarkUI dock keys (`DarkUIAutoHideTab*`, `Dock_*`), grouped by target. The translucent
document and caption button brushes map to the semantic overlays, whose color carries the same alpha.

<!-- generated:dock-aliases -->
| Token | Keys | Count |
|---|---|---|
| `Color_Border` | DarkUIAutoHideTabBorder, Dock_HeaderLight | 2 |
| `Color_Border_Strong` | DockingButtonStarBorderBrushKey | 1 |
| `Color_Dock_Overlay_Compass` | DockingButtonStarBackgroundBrushKey | 1 |
| `Color_Dock_Tab_Background_Inactive` | ToolWindowTabUnselectedBackground | 1 |
| `Color_Focus` | DarkUIAutoHideTabActiveBorder, DarkUIAutoHideTabHoveredBorder | 2 |
| `Color_Outline` | PanelBorderBrush | 1 |
| `Color_Overlay_Drop` | PreviewBoxBackgroundBrushKey | 1 |
| `Color_Overlay_Hover` | DocumentWellTabButtonSelectedActiveHoveredBackground, DocumentWellTabButtonSelectedActiveHoveredBorder, DocumentWellTabButtonSelectedInactiveHoveredBackground, DocumentWellTabButtonSelectedInactiveHoveredBorder, DocumentWellTabButtonUnselectedTabHoveredButtonHoveredBackground, DocumentWellTabButtonUnselectedTabHoveredButtonHoveredBorder, ToolWindowCaptionButtonActiveHoveredBackground, ToolWindowCaptionButtonActiveHoveredBorder, ToolWindowCaptionButtonInactiveHoveredBackground, ToolWindowCaptionButtonInactiveHoveredBorder | 10 |
| `Color_Overlay_Pressed` | DocumentWellTabButtonSelectedActivePressedBackground, DocumentWellTabButtonSelectedActivePressedBorder, DocumentWellTabButtonSelectedInactivePressedBackground, DocumentWellTabButtonSelectedInactivePressedBorder, DocumentWellTabButtonUnselectedTabHoveredButtonPressedBackground, DocumentWellTabButtonUnselectedTabHoveredButtonPressedBorder, ToolWindowCaptionButtonActivePressedBackground, ToolWindowCaptionButtonActivePressedBorder | 8 |
| `Color_Popup_Background` | NavigatorWindowBackground | 1 |
| `Color_Selection` | DarkUIAutoHideTabActiveBackground, DocumentWellTabSelectedActiveBackground, NavigatorWindowSelectedBackground, PreviewBoxBorderBrushKey | 4 |
| `Color_Selection_Text` | DarkUIAutoHideTabActiveText, DocumentWellTabButtonSelectedActiveGlyph, DocumentWellTabButtonSelectedActiveHoveredGlyph, DocumentWellTabButtonSelectedActivePressedGlyph, DocumentWellTabSelectedActiveText, NavigatorWindowSelectedText, ToolWindowCaptionButtonActiveGlyph, ToolWindowCaptionButtonActiveHoveredGlyph, ToolWindowCaptionButtonActivePressedGlyph | 9 |
| `Color_Surface` | Background, FloatingDocumentWindowBackground, FloatingToolWindowBackground | 3 |
| `Color_Surface_Accent` | FloatingDocumentWindowBorder, FloatingToolWindowBorder, ToolWindowCaptionActiveBackground | 3 |
| `Color_Surface_Header` | ToolWindowCaptionInactiveBackground | 1 |
| `Color_Surface_Raised` | DarkUIAutoHideTabHoveredBackground | 1 |
| `Color_Surface_Sunken` | Dock_Gap, Dock_TabStrip, TabBackground | 3 |
| `Color_Tab_Background_Active` | ToolWindowTabSelectedActiveBackground, ToolWindowTabSelectedInactiveBackground | 2 |
| `Color_Tab_Background_Inactive` | ToolWindowTabUnselectedHoveredBackground | 1 |
| `Color_Tab_Text_Active` | ToolWindowTabSelectedActiveText, ToolWindowTabSelectedInactiveText | 2 |
| `Color_Text` | DarkUIAutoHideTabHoveredText, DarkUIAutoHideTabText, DockingButtonForegroundArrowBrushKey, DockingButtonForegroundBrushKey, DocumentWellTabButtonSelectedInactiveGlyph, DocumentWellTabButtonSelectedInactiveHoveredGlyph, DocumentWellTabButtonSelectedInactivePressedGlyph, DocumentWellTabButtonUnselectedTabHoveredButtonHoveredGlyph, DocumentWellTabButtonUnselectedTabHoveredButtonPressedGlyph, DocumentWellTabButtonUnselectedTabHoveredGlyph, DocumentWellTabSelectedInactiveText, NavigatorWindowForeground, ToolWindowCaptionActiveText, ToolWindowCaptionButtonInactiveGlyph, ToolWindowCaptionButtonInactiveHoveredGlyph, ToolWindowCaptionInactiveText, ToolWindowTabUnselectedHoveredText, ToolWindowTabUnselectedText | 18 |
| `Legacy_Color_Background_Control` | DarkUIAutoHideTabBackground | 1 |
| `Legacy_Color_Border_Low` | Dock_HeaderDark | 1 |
<!-- /generated:dock-aliases -->

## Legacy tokens

<!-- generated:legacy -->
| Legacy token | Rule (user themes) | Dark | Light | Black | Classic | Differs from its base on | Reader files |
|---|---|---|---|---|---|---|---|
| `Legacy_Color_Background_Control` | `@Color_Control_Background` | #45494A | #FFFFFF | #161616 | #FFFFFF | Classic | 1 |
| `Legacy_Color_Border_Low` | `@Color_Border_Subtle` | #313335 | #E7E7E7 | #0D0D0D | #888888 | Light | 0 |
| `Legacy_Overlay_Hover_Opaque` | `withOpacity(@Color_Overlay_Hover, 1)` | #FFFFFF | #3B3B3B | #D6D6D6 | #FFFFFF | Dark, Light, Black, Classic | 0 |
| `Legacy_Overlay_Pressed_Opaque` | `withOpacity(@Color_Overlay_Pressed, 1)` | #000000 | #000000 | #000000 | #000000 | Dark, Light, Black, Classic | 0 |
| `Legacy_Color_Tab_Unselected` | `#000000` | #000000 | #000000 | #000000 | #000000 | Black | 0 |

Notes:

- `Legacy_Color_Background_Control`: Color_Background_Control is White on Classic, while the clickable face (Brush_Background_ClickableControl) is #989898. Read by the dock auto-hide tab and the bridge (ChangeReviewPanelButtonBackground). Readers: `DarkUI/DarkUI.WPF/Styles/AvalonDock/Theme.xaml`.
- `Legacy_Color_Border_Low`: Color_Border_Low is #B2B2B2 on Light, while Brush_Border_Low reads Color_Background_Low (#DEDEDE). Read by Dock_HeaderDark and the brightness code. No reader.
- `Legacy_Overlay_Hover_Opaque`: The old hover color without its opacity. Every old reader pairs it with Opacity_HoveredHighlight (element or brush opacity), so the alias stays opaque. No reader.
- `Legacy_Overlay_Pressed_Opaque`: The old pressed color without its opacity; paired with Opacity_PressedHighlight by every old reader. No reader.
- `Legacy_Color_Tab_Unselected`: The veil color of the unselected dock tool tab (Black, White on Black). The unselected dock tab of the AvalonDock Theme.xaml reads Color_Dock_Tab_Background_Inactive instead; the key is kept so that old references resolve. No reader.
<!-- /generated:legacy -->

## Non-color and dropped keys

Per-theme values that are not colors stay as they are and are listed under `nonColour` in the JSON: `Opacity_DisabledContent` (the
content opacity of a disabled control), `Opacity_Icon`, `Flag_MenuHeaderTextFollowsForeground` (true on Classic),
`DropShadow_Depth` (read through `Metric_DropShadow_Depth` instead) and the text rendering values `Text_RenderingMode`,
`Text_FormattingMode` and `Text_FontFamily`.

The `dropped` member of the JSON lists, with a reason each, the keys that no theme defines any more: the 21 WinForms-era color
names, the three Classic `Color_TitleBar_*` keys, the 24 AvalonDock keys and 13 menu brushes that only the former Classic dock
copy defined, and two literal `Transparent` dock grips. `KeyExistenceTests` accepts a referenced key only if it is a token, an
alias, a non-color value or one of the dropped keys.

## Brightness option

The Dark brightness option does not exist: the Black theme replaces it. No member of DarkUI.WPF names a brightness, and
`Dictionaries/DarkColors.xaml.cs` only loads its XAML. A stored brightness of 75 percent or less on Dark becomes Black once, when
the application reads its configuration (`LegacyThemeMigration` in TombLib.Theming.Wpf).

## Checks

The tests of `Tests/DarkUI.WPF.Tests` guard the table. Together they establish that:

- the JSON parses and is ASCII, and every token and Legacy token has all four values, as `#RRGGBB` or `#AARRGGBB`;
- no surface has alpha, and no token without `Overlay` in its name has alpha except the border, text, outline and shadow
  kinds (in the built-in values that leaves only the transparent Classic-bevel pair on flat themes, the outlines and the
  shadow);
- every VS Code key in a chain or a rule exists in `vscode-color-defaults.json`, and every `@Color_` reference names a token;
- every `Color_`, `Brush_`, `Opacity_`, `Flag_` and `DropShadow_` key, AvalonDock `ResourceKeys` brush and DarkUI dock key that the
  `.xaml`, `.cs`, `.csproj`, `.json`, `.resx` and `.config` files of the product refer to is a token, an alias, a non-color
  value or a dropped key (`KeyExistenceTests`).

## Design notes

1. **The semantic overlays carry no VS Code key.** VS Code's dark default for `list.hoverBackground` is an opaque `#2A2D2E`,
   darker than a DarkUI control face, so mapping it to the semantic hover overlay would make buttons, spinners and menus
   darker on hover under a sparse theme. The VS Code hover keys go to the family that VS Code means (`list.*` to List,
   `toolbar.*` to Toolbar, `button.*` to Button, `menu.*` and `menubar.*` to Menu); the semantic overlays serve only the
   families without a key (spinners, the toolbar overflow, the dock buttons, the menu check fill) and get DarkUI rules.
2. **State backgrounds are overlays; other state colors are not.** Four kinds of state color are not state layers, because
   forcing them into one would break VS Code's pairs or change the look:
   - text that pairs with a state background: `Color_Menu_Text_Highlight` (`menu.selectionForeground`) and
     `Color_Selection_Text`;
   - borders that mark a state: `Color_Button_Border_Checked` (`inputOption.activeBorder`) and the flat button's hover border,
     `Color_Toolbar_Border_Overlay_Hover`;
   - the disabled face, `Color_Control_Background_Disabled`, a variant that replaces the face;
   - the scroll thumb states, which replace the thumb fill as VS Code's `scrollbarSlider.*` do instead of stacking over it.
3. **The floating dock window is not a root token.** It draws `Color_Surface` on every palette and no VS Code key targets it,
   so it gets no component token; add `Color_Dock_FloatingWindow_Background` only if a palette needs a different value.
4. **A sparse user theme looks as it does in VS Code.** A theme that sets only a few keys gets VS Code's own defaults, including
   its blue `button.background` (default buttons), `statusBar.background`, `progressBar.background` and the blue opaque
   `menu.selectionBackground`.
5. **Check box fill.** `Color_CheckBox_Background` is built with `ifDefinedThenElse`, so `checkbox.background` fills the box only
   when a theme defines it: transparent on the flat themes, White on Classic. The radio ring and mark read
   `Color_CheckBox_Border` and `Color_CheckBox_Foreground` (Black on Classic).
6. **Status backgrounds.** The eight `Color_Status_*` tokens map to `inputValidation.*` and are read by `Status.Severity`.
7. **List hover.** `Color_List_Overlay_Hover` is the row hover of the list families, and it is suppressed on selected rows.
8. **`Color_Background_Alternative` aliases the header surface** (`Color_Surface_Header`). The old key served both header
   bands and alternating rows; the two have the same built-in values, so the choice matters only for old readers under a user
   theme.
9. **Literal colors that stay literals.** The window close button's reds (`#F01428`, `#940A14`) and the indeterminate progress
   gradient have no VS Code key and no palette dependence.
10. **One source.** `darkui-tokens.json` is embedded and builds the resolver table and the built-in dictionaries
    (`TokenTable`, `ThemeDictionaryBuilder`), so the tokens and the old-to-new key map have one home.
