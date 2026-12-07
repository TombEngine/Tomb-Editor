# DarkUI.WPF colour token table (R3b)

Written 2026-12-05 by Opus for `DARKUI-WPF-REWORK-PLAN.md` step R3b, on `Nickelony/DarkUI-rework`. The
machine-readable source is `DarkUI/DarkUI.WPF/Theming/darkui-tokens.json` (embedded in DarkUI.WPF since R3c).

**The tables are generated** (2026-12-06, review 3, M3). Every block between `<!-- generated:name -->` and
`<!-- /generated:name -->` is written by `TokenTableDocument` from the JSON; the prose around the blocks is by hand. The
"Reader files" column is the number of files that read the token (its colour or brush key, or an old alias key that points to
it), found by scanning the sources of the product: it is the length of the token's `consumers` array, which the same scan
writes into the JSON (`TokenConsumers`). The tests of `TokenConsumersTests` fail when either file drifts. After a token or a
reader changes, run `TokenConsumersTests` with `DARKUI_REGENERATE=1` and commit the JSON and this file.

<!-- generated:summary -->
**Summary:** 96 tokens (29 surface, 24 overlay, 20 border, 18 text, 4 outline, 1 shadow), 116 aliases, 5 Legacy tokens.
<!-- /generated:summary -->

## Rules applied

### Sources

- Built-in values are today's resolved values per palette: `Tests/DarkUI.WPF.Tests/Goldens/palette-values.json`
  for Dark, Light and Black, and `ClassicRoomEdit/ClassicColors.xaml` plus the Classic templates for Classic. The
  Dark values are the defaults, with the brightness option unchanged (see "Brightness option" below).
- A component token takes the value that its template draws today on each palette, which is not always the value
  of the old key it replaces. Examples: the Classic check mark is Black (its own template), while the modern template
  draws `Color_Border_High`. The Classic button press is `Brush_Background_Low` at 1.0, not Black.
- AvalonDock: `DarkUIDockTheme` merges `Styles/AvalonDock/Theme.xaml` into every `DockingManager` and floating
  window. Its 66 brush keys therefore win over the application-level Classic copy (`ClassicColors.xaml:120-557`)
  wherever the dock draws, and its templates read none of the 24 keys that only the Classic copy defines. The
  Classic dock values in this table are Theme.xaml's mapping over the Classic palette.

### Kinds

| Kind | Meaning | Alpha in built-in themes | Alpha from user themes |
|---|---|---|---|
| surface | Opaque fill with a parent token | never (`#RRGGBB` only) | composed over the resolved parent; a root (parent null) over the base kind's root |
| overlay | State layer, alpha in the colour | allowed; the name contains `Overlay` | passed through |
| border | Strokes, separators, accent | only the transparent Classic-bevel pair on flat themes | passed through |
| text | Foregrounds and glyphs | never | passed through |
| outline | High-contrast outlines, R6 reserves the slot | transparent | passed through |
| shadow | Popup shadow colour | yes | passed through |

Roots: `Color_Surface` (window and floating dock windows), `Color_Popup_Background`, `Color_ToolTip_Background`.
The floating dock window has no token of its own: it is `Color_Surface` on every palette and no VS Code key
targets it (see "Disagreements").

### Names

- `Color_<Family>_<Part>[_<Variant>][_Overlay_<State>]`; each token has a `Brush_` twin with the same suffix.
- Semantic tokens come first (surfaces, borders with focus and accent, text, state overlays, outlines and shadow),
  then the families Button, Input (with drop-down and check box), List, Menu, Tab, Toolbar, ScrollBar (with the
  progress and status bars), Window with the Classic bevel, and Dock.
- Eight tokens keep their old names because their meaning holds: `Color_Text`, `_Text_Muted`, `_Text_Error`,
  `_Text_Warning`, `_Text_Info`, `_Text_Highlight`, `Color_Selection` and `Color_Border`. Their `Brush_` twins
  are the old brushes, with identical values.
- A component token exists only if a VS Code key targets it or a built-in palette needs a value that differs from
  its semantic default. Each component token's notes say which.
- State backgrounds exist only as `_Overlay_<State>` (Hover, Pressed, Checked, CheckedHover, plus Drop). There is
  no selected-hover token (S7). See "Disagreements" for the text, border and disabled cases.
- Buttons have a secondary (normal) variant, `Color_Button_*`, and a primary variant, `Color_Button_Default_*`,
  which follows `IsDefault`. The Default variant defines only what differs; it shares the pressed and checked layers.
  The IsDefault trigger of both Button templates sets the face (`Color_Button_Default_Background`) and the text
  (`Color_Button_Default_Text`, `button.foreground`; the content also takes `TextBlockForeground.Inherit`, because the implicit
  TextBlock style beats an inherited foreground); the built-in text values equal `Color_Text`.

### VS Code key chain and rule

Resolution order for a user theme (S3, refined for missing defaults):

1. The `darkui` overrides of mapped tokens are written back as the token's first chain key, then
   `VsCodeColorResolver` resolves all 462 keys.
2. A mapped token takes the first key of its chain that **the theme defines**. If the theme defines none, it takes
   the first key of its chain that **has a default for the theme's kind**. If none has one (typically the `hcDark`
   nulls), the token's **rule** applies.
3. DarkUI-only tokens (empty chain) take their rule, in table order (a rule reads only tokens above it or VS Code
   keys). Then the remaining `darkui` overrides apply.
4. Surfaces are composed over their parent (step 4 of the JSON's `resolution`).

Rules use the grammar of `vscode-color-defaults.json`: `@Color_X` names a token, `@a.b` a VS Code key, with
`transparent`, `mix`, `withOpacity`, `lighten`, `darken` and `oneOf`. A rule is one expression for every kind, or
one per kind (`dark`, `light`, `hcDark`, `hcLight`) where the old palettes differ by kind (the pressed overlay is
Black at 0.5 on dark themes and at 0.25 on light ones). The built-in themes never evaluate a rule: their values are
the table's literals (review "Later" 8: the built-in path must not load the VS Code defaults).

### Overlay values

- An overlay's built-in value is today's colour with today's opacity folded into the alpha byte:
  `round(opacity * 255)`, **half away from zero**. 0.15 gives `#26`, 0.2 `#33`, 0.25 `#40`, 0.3 `#4D`, 0.5 `#80`,
  0.7 `#B3`, 1.0 `#FF`. C#'s default `Math.Round` rounds to even and gives `#4C` for 0.3, so R3c must pass
  `MidpointRounding.AwayFromZero`.
- Classic's own opacities (hover 0.3, pressed and checked 1.0) and Light's black overlays are folded the same way.
  An overlay that is opaque today (flat button hover, scroll thumb states, sidebar tab hover, the dock tool button's
  checked fill) is written `#FFRRGGBB`.
- The unselected dock tool tab is a veil today (`Color_Tab_Unselected` at a literal 0.12 over the tab strip). It is
  a surface, so it is composed to an opaque value over its only background, the strip (`Color_Background_Low`).

### Aliases

- Every old key maps to the one token (or Legacy token) that reproduces its value on all four palettes. The applier
  adds the old key as a second key on the same frozen brush or colour (review B1).
- A `Brush_` old key aliases the token's brush; a `Color_` old key its colour.
- `Opacity_HoveredHighlight`, `_PressedHighlight` and `_CheckedHighlight` and `DropShadow_Opacity` map to a token
  as a number: the token's alpha divided by 255 (0.149 for 0.15; within the R3d tolerance of 1).
- Where no token reproduces a value on every palette, the alias reads a `Legacy_` token. A Legacy token has a rule
  over its base token for user themes and differs from that base only on the palettes named in its row.

## Token tables

<!-- generated:tokens -->
### Semantic surfaces

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Surface` | surface | root | `sideBar.background`, `panel.background`, `editor.background` | - | #3C3F41 | #F8F8F8 | #0D0D0D | #989898 | 105 |
| `Color_Surface_Header` | surface | `Color_Surface` | `sideBarSectionHeader.background`, `panelSectionHeader.background` | `@Color_Surface` | #393C3E | #F2F2F2 | #121212 | #989898 | 15 |
| `Color_Surface_Sunken` | surface | `Color_Surface` | `editorGroupHeader.tabsBackground` | `@Color_Surface` | #313335 | #E7E7E7 | #0D0D0D | #7C7C7C | 32 |
| `Color_Surface_Raised` | surface | `Color_Surface` | - | `mix(@Color_Surface, @Color_Text, 0.25)` | #5F6566 | #C8C8C8 | #3F3F3F | #FFFFFF | 9 |
| `Color_Surface_Accent` | surface | `Color_Surface` | - | `mix(@Color_Surface, @Color_Selection, 0.3)` | #424D5F | #EAF2F7 | #121A25 | #FFFFFF | 3 |
| `Color_Popup_Background` | surface | root | `menu.background`, `editorWidget.background`, `quickInput.background` | `@Color_Surface` | #3C3F41 | #F8F8F8 | #141414 | #989898 | 7 |
| `Color_ToolTip_Background` | surface | root | `editorHoverWidget.background` | `@Color_Popup_Background` | #313335 | #F8F8F8 | #141414 | #7C7C7C | 1 |
| `Color_Selection` | surface | `Color_Surface` | `list.activeSelectionBackground` | `@Color_Surface` | #4B6EAF | #CCE4F7 | #1E3A5F | #000000 | 11 |
| `Color_Selection_Inactive` | surface | `Color_Surface` | `list.inactiveSelectionBackground` | `@Color_Surface` | #5C5C5C | #E4E6F1 | #222222 | #888888 | 7 |
| `Color_Control_Background` | surface | `Color_Surface` | `dropdown.background` | `mix(@Color_Surface, @Color_Text, 0.08)` | #45494A | #FFFFFF | #161616 | #989898 | 4 |
| `Color_Control_Background_Disabled` | surface | `Color_Surface` | - | dark: `mix(@Color_Control_Background, @Color_Text, 0.1)`; light: `mix(@Color_Control_Background, @Color_Surface, 0.8)`; hcDark: `@Color_Control_Background`; hcLight: `@Color_Control_Background` | #525252 | #F9F9F9 | #292929 | #888888 | 13 |

### Semantic borders, focus and accent

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Border` | border | - | `panel.border`, `editorGroup.border` | `mix(@Color_Surface, @Color_Text, 0.25)` | #4F5355 | #D4D4D4 | #262626 | #000000 | 68 |
| `Color_Border_Strong` | border | - | - | `mix(@Color_Surface, @Color_Text, 0.75)` | #B2B2B2 | #6A6A6A | #A3A3A3 | #FFFFFF | 9 |
| `Color_Border_Subtle` | border | - | - | dark: `ifDefinedThenElse(@sideBar.border, @sideBar.border, ifDefinedThenElse(@editorGroup.border, @editorGroup.border, ifDefinedThenElse(@panel.border, @panel.border, mix(@Color_Surface_Sunken, @Color_Text, 0.12))))`; light: `ifDefinedThenElse(@sideBar.border, @sideBar.border, ifDefinedThenElse(@editorGroup.border, @editorGroup.border, ifDefinedThenElse(@panel.border, @panel.border, mix(@Color_Surface_Sunken, @Color_Text, 0.12))))`; hcDark: `@Color_Border`; hcLight: `@Color_Border` | #313335 | #E7E7E7 | #0D0D0D | #888888 | 21 |
| `Color_Focus` | border | - | `focusBorder` | - | #6897BB | #005FB8 | #3B82F6 | #333333 | 26 |
| `Color_Accent` | border | - | `tab.activeBorderTop`, `activityBarBadge.background` | `@Color_Focus` | #72AFEB | #005FB8 | #007ACC | #000080 | 0 |

### Semantic text

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Text` | text | - | `foreground` | - | #DCDCDC | #3B3B3B | #D6D6D6 | #000000 | 91 |
| `Color_Text_Muted` | text | - | `descriptionForeground` | - | #A9A9A9 | #646464 | #8C8C8C | #303030 | 46 |
| `Color_Text_Error` | text | - | `errorForeground` | - | #FF6B6B | #C02A0C | #F48771 | #700000 | 16 |
| `Color_Text_Warning` | text | - | `editorWarning.foreground`, `list.warningForeground` | - | #FFB200 | #855B00 | #CCA700 | #5A3000 | 14 |
| `Color_Text_Info` | text | - | `editorInfo.foreground` | - | #72AFEB | #0063D3 | #3794FF | #000080 | 9 |
| `Color_Text_Highlight` | text | - | `list.highlightForeground` | `@Color_Focus` | #FFFF00 | #0066BF | #2AAAFF | #000080 | 3 |
| `Color_Text_Link` | text | - | `textLink.foreground` | `@Color_Focus` | #6897BB | #005FB8 | #4C9AFF | #000080 | 3 |
| `Color_Selection_Text` | text | - | `list.activeSelectionForeground` | `@Color_Text` | #FFFFFF | #000000 | #FFFFFF | #FFFFFF | 12 |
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
| `Color_Outline` | outline | - | `contrastBorder` | `#00000000` | #00000000 | #00000000 | #00000000 | #00000000 | 9 |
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
| `Color_Button_Default_Background` | surface | `Color_Surface` | `button.background` | `@Color_Control_Background` | #343942 | #005FB8 | #2F6FD1 | #646464 | 1 |
| `Color_Button_Default_Text` | text | - | `button.foreground` | `@Color_Button_Text` | #DCDCDC | #FFFFFF | #FFFFFF | #000000 | 1 |
| `Color_Button_Default_Overlay_Hover` | overlay | - | `button.hoverBackground` | `@Color_Button_Overlay_Hover` | #1AFFFFFF | #0258A8 | #3B7BE0 | #4DFFFFFF | 1 |

### Input, drop-down and check box

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Input_Background` | surface | `Color_Surface` | `input.background` | `@Color_Control_Background` | #45494A | #FFFFFF | #161616 | #FFFFFF | 5 |
| `Color_Input_Text` | text | - | `input.foreground` | `@Color_Text` | #DCDCDC | #3B3B3B | #D6D6D6 | #000000 | 3 |
| `Color_Input_Border` | border | - | `input.border` | `@Color_Border` | #4F5355 | #CECECE | #333333 | #000000 | 5 |
| `Color_Dropdown_Border` | border | - | `dropdown.border` | `@Color_Border` | #4F5355 | #CECECE | #333333 | #000000 | 2 |
| `Color_ComboBox_Background` | surface | `Color_Surface` | - | `@Color_Control_Background` | #45494A | #FFFFFF | #161616 | #FFFFFF | 2 |
| `Color_CheckBox_Border` | border | - | `checkbox.border` | `@Color_Border_Strong` | #B2B2B2 | #6A6A6A | #A3A3A3 | #000000 | 2 |
| `Color_CheckBox_Foreground` | text | - | `checkbox.foreground` | `@Color_Glyph` | #B2B2B2 | #6A6A6A | #A3A3A3 | #000000 | 2 |
| `Color_CheckBox_Background` | overlay | - | - | `ifDefinedThenElse(@checkbox.background, @checkbox.background, #00000000)` | #00000000 | #00000000 | #00000000 | #FFFFFF | 2 |

### List, tree and grid

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_List_Background_Alternate` | surface | `Color_Surface` | `tree.tableOddRowsBackground` | `@Color_Surface` | #393C3E | #F1F1F1 | #151515 | #989898 | 4 |
| `Color_List_Header_Background` | surface | `Color_Surface` | - | `@Color_Surface_Sunken` | #313335 | #E7E7E7 | #0D0D0D | #C0C0C0 | 1 |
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
| `Color_Tab_Overlay_Hover` | overlay | - | `tab.hoverBackground` | `@Color_Overlay_Hover` | #FF393C3E | #FFFFFF | #26D6D6D6 | #FF989898 | 2 |

### Toolbar (flat buttons)

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Toolbar_Overlay_Hover` | overlay | - | `toolbar.hoverBackground` | `@Color_Overlay_Hover` | #FF5F6566 | #50B8B8B8 | #14FFFFFF | #FFFFFFFF | 2 |
| `Color_Toolbar_Overlay_Pressed` | overlay | - | `toolbar.activeBackground` | `@Color_Overlay_Pressed` | #FF313335 | #50A6A6A6 | #1FFFFFFF | #FF7C7C7C | 3 |
| `Color_Toolbar_Border_Overlay_Hover` | overlay | - | - | `@Color_Outline_Hover` | #FF4F5355 | #00000000 | #00000000 | #FF000000 | 2 |

### Scroll bar, progress bar and status bar

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_ScrollBar_Track` | surface | `Color_Surface` | `scrollbar.background` | `@Color_Surface_Sunken` | #313335 | #E7E7E7 | #0D0D0D | #7C7C7C | 1 |
| `Color_ScrollBar_Thumb` | surface | `Color_ScrollBar_Track` | `scrollbarSlider.background` | `@Color_Border` | #4F5355 | #B3B3B3 | #262626 | #000000 | 1 |
| `Color_ScrollBar_Thumb_Overlay_Hover` | overlay | - | `scrollbarSlider.hoverBackground` | `@Color_Border_Strong` | #FFB2B2B2 | #B3646464 | #2EFFFFFF | #FFFFFFFF | 1 |
| `Color_ScrollBar_Thumb_Overlay_Pressed` | overlay | - | `scrollbarSlider.activeBackground` | `@Color_Border_Strong` | #FFB2B2B2 | #99000000 | #40FFFFFF | #FFFFFFFF | 1 |
| `Color_ProgressBar_Fill` | surface | `Color_Surface_Sunken` | `progressBar.background` | `@Color_Focus` | #5F6566 | #005FB8 | #0E70C0 | #FFFFFF | 0 |
| `Color_StatusBar_Background` | surface | `Color_Surface` | `statusBar.background` | `@Color_Surface` | #3C3F41 | #F8F8F8 | #080808 | #989898 | 2 |
| `Color_StatusBar_Text` | text | - | `statusBar.foreground` | `@Color_Text` | #DCDCDC | #3B3B3B | #FFFFFF | #000000 | 1 |
| `Color_StatusBar_Border` | border | - | `statusBar.border` | `@Color_StatusBar_Background` | #4F5355 | #D4D4D4 | #262626 | #000000 | 1 |
| `Color_StatusBar_Item_Overlay_Hover` | overlay | - | `statusBarItem.hoverBackground` | `transparent(@Color_StatusBar_Text, 0.15)` | #1FFFFFFF | #111F1F1F | #1FFFFFFF | #4DFFFFFF | 1 |

### Window and Classic bevel

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Window_Frame` | border | - | `window.activeBorder` | `@Color_Surface_Sunken` | #313335 | #E7E7E7 | #0D0D0D | #7C7C7C | 1 |
| `Color_Edge_Highlight` | border | - | - | `#00000000` | #00000000 | #00000000 | #00000000 | #FFFFFF | 8 |
| `Color_Edge_Shadow` | border | - | - | `#00000000` | #00000000 | #00000000 | #00000000 | #000000 | 8 |

### Dock (AvalonDock)

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Dock_Tab_Background_Inactive` | surface | `Color_Surface_Sunken` | - | `@Color_Tab_Background_Inactive` | #2B2D2F | #DEDEDE | #080808 | #6D6D6D | 1 |
| `Color_Dock_Button_Overlay_Checked` | overlay | - | - | `@Color_Button_Border_Checked` | #FF4B6EAF | #005FB8 | #007ACC | #FF000000 | 1 |
| `Color_Dock_Overlay_Compass` | overlay | - | - | `transparent(@Color_Surface_Sunken, 0.7)` | #B3313335 | #B3E7E7E7 | #B30D0D0D | #B37C7C7C | 1 |
<!-- /generated:tokens -->

## Aliases

- Every old key maps to the one token (or Legacy token) that reproduces its value on all four palettes. The applier
  adds the old key as a second key on the same frozen brush or colour (review B1).
- A `Brush_` old key aliases the token's brush; a `Color_` old key its colour.
- `Opacity_HoveredHighlight`, `_PressedHighlight` and `_CheckedHighlight` and `DropShadow_Opacity` map to a token
  as a number: the token's alpha divided by 255 (0.149 for 0.15; within the R3d tolerance of 1).
- Where no token reproduces a value on every palette, the alias reads a `Legacy_` token. A Legacy token has a rule
  over its base token for user themes and differs from that base only on the palettes named in its row.

## Token tables

### Semantic surfaces

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Surface` | surface | root | `sideBar.background`, `panel.background`, `editor.background` | - | #3C3F41 | #FFFFFF | #000000 | #989898 | 102 |
| `Color_Surface_Header` | surface | `Color_Surface` | `sideBarSectionHeader.background`, `panelSectionHeader.background` | `@Color_Surface` | #393C3E | #F8F8F8 | #0A0A0A | #989898 | 19 |
| `Color_Surface_Sunken` | surface | `Color_Surface` | `editorGroupHeader.tabsBackground` | `@Color_Surface` | #313335 | #DEDEDE | #0A0A0A | #7C7C7C | 30 |
| `Color_Surface_Raised` | surface | `Color_Surface` | - | `mix(@Color_Surface, @Color_Text, 0.25)` | #5F6566 | #A0A0A0 | #444444 | #FFFFFF | 5 |
| `Color_Surface_Accent` | surface | `Color_Surface` | - | `mix(@Color_Surface, @Color_Selection, 0.3)` | #424D5F | #BCD4E6 | #141A25 | #FFFFFF | 4 |
| `Color_Popup_Background` | surface | root | `menu.background`, `editorWidget.background`, `quickInput.background` | `@Color_Surface` | #3C3F41 | #FFFFFF | #000000 | #989898 | 8 |
| `Color_ToolTip_Background` | surface | root | `editorHoverWidget.background` | `@Color_Popup_Background` | #313335 | #DEDEDE | #0A0A0A | #7C7C7C | 1 |
| `Color_Selection` | surface | `Color_Surface` | `list.activeSelectionBackground` | `@Color_Surface` | #4B6EAF | #B0C9E4 | #192F71 | #000000 | 18 |
| `Color_Selection_Inactive` | surface | `Color_Surface` | `list.inactiveSelectionBackground` | `@Color_Surface` | #5C5C5C | #CCCCCC | #232323 | #888888 | 9 |
| `Color_Control_Background` | surface | `Color_Surface` | `dropdown.background` | `mix(@Color_Surface, @Color_Text, 0.08)` | #45494A | #DDDDDD | #282828 | #989898 | 9 |
| `Color_Control_Background_Disabled` | surface | `Color_Surface` | - | dark: `mix(@Color_Control_Background, @Color_Text, 0.1)`; light: `mix(@Color_Control_Background, @Color_Surface, 0.8)`; hcDark: `@Color_Control_Background`; hcLight: `@Color_Control_Background` | #525252 | #F1EDED | #2F2C2C | #888888 | 17 |

### Semantic borders, focus and accent

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Border` | border | - | `panel.border`, `editorGroup.border` | `mix(@Color_Surface, @Color_Text, 0.25)` | #5C5C5C | #A0A0A0 | #444444 | #000000 | 73 |
| `Color_Border_Strong` | border | - | - | `mix(@Color_Surface, @Color_Text, 0.75)` | #B2B2B2 | #333333 | #CCCCCC | #FFFFFF | 10 |
| `Color_Border_Subtle` | border | - | - | `@Color_Surface_Sunken` | #313335 | #DEDEDE | #333333 | #888888 | 22 |
| `Color_Focus` | border | - | `focusBorder` | - | #6897BB | #3355AA | #2B5482 | #333333 | 23 |
| `Color_Accent` | border | - | `tab.activeBorderTop`, `activityBarBadge.background` | `@Color_Focus` | #72AFEB | #0B5CAD | #5AA0E8 | #000080 | 1 |

### Semantic text

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Text` | text | - | `foreground` | - | #DCDCDC | #000000 | #DCDCDC | #000000 | 93 |
| `Color_Text_Muted` | text | - | `descriptionForeground` | - | #A9A9A9 | #5F5F5F | #9A9A9A | #303030 | 42 |
| `Color_Text_Error` | text | - | `errorForeground` | - | #FF6B6B | #C42B31 | #FF6B6B | #700000 | 14 |
| `Color_Text_Warning` | text | - | `editorWarning.foreground`, `list.warningForeground` | - | #FFB200 | #C06800 | #FFB200 | #5A3000 | 10 |
| `Color_Text_Info` | text | - | `editorInfo.foreground` | - | #72AFEB | #0B5CAD | #5AA0E8 | #000080 | 7 |
| `Color_Text_Highlight` | text | - | `list.highlightForeground` | `@Color_Focus` | #FFFF00 | #0050C0 | #FFFF00 | #000080 | 3 |
| `Color_Text_Link` | text | - | `textLink.foreground` | `@Color_Focus` | #6897BB | #3355AA | #2B5482 | #333333 | 1 |
| `Color_Selection_Text` | text | - | `list.activeSelectionForeground` | `@Color_Text` | #FFFFFF | #000000 | #FFFFFF | #FFFFFF | 8 |
| `Color_Glyph` | text | - | `icon.foreground` | `@Color_Border_Strong` | #B2B2B2 | #333333 | #CCCCCC | #FFFFFF | 3 |

### Semantic state overlays

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Overlay_Hover` | overlay | - | - | `transparent(@Color_Text, 0.15)` | #26FFFFFF | #26000000 | #26FFFFFF | #4DFFFFFF | 7 |
| `Color_Overlay_Pressed` | overlay | - | - | dark: `transparent(#000000, 0.5)`; light: `transparent(#000000, 0.25)` | #80000000 | #40000000 | #80000000 | #FF000000 | 7 |
| `Color_Overlay_Checked` | overlay | - | - | dark: `transparent(@Color_Focus, 0.4)`; light: `transparent(@Color_Focus, 0.2)` | #404B6EAF | #333355AA | #40192F71 | #FF000000 | 5 |
| `Color_Overlay_CheckedHover` | overlay | - | - | `@Color_Overlay_Checked` | #404B6EAF | #333355AA | #40192F71 | #FF000000 | 0 |
| `Color_Overlay_Drop` | overlay | - | `editorGroup.dropBackground`, `list.dropBackground` | `transparent(@Color_Selection, 0.3)` | #4D4B6EAF | #4DB0C9E4 | #4D192F71 | #4D000000 | 1 |

### Outlines and shadow

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Outline` | outline | - | `contrastBorder` | `#00000000` | #00000000 | #00000000 | #00000000 | #00000000 | 1 |
| `Color_Outline_Active` | outline | - | `contrastActiveBorder` | `#00000000` | #00000000 | #00000000 | #00000000 | #00000000 | 0 |
| `Color_Outline_Focus` | outline | - | `list.focusOutline` | `#00000000` | #00000000 | #00000000 | #00000000 | #00000000 | 1 |
| `Color_Outline_Hover` | outline | - | `toolbar.hoverOutline`, `menu.selectionBorder`, `menubar.selectionBorder` | `#00000000` | #00000000 | #00000000 | #00000000 | #00000000 | 0 |
| `Color_Shadow` | shadow | - | `widget.shadow` | `transparent(#000000, 0.3)` | #4D000000 | #4D000000 | #4D000000 | #4D000000 | 7 |

### Button

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Button_Background` | surface | `Color_Surface` | `button.secondaryBackground` | `@Color_Control_Background` | #45494A | #DDDDDD | #282828 | #989898 | 2 |
| `Color_Button_Text` | text | - | `button.secondaryForeground` | `@Color_Text` | #DCDCDC | #000000 | #DCDCDC | #000000 | 2 |
| `Color_Button_Border` | border | - | `button.secondaryBorder` | `@Color_Border` | #5C5C5C | #A0A0A0 | #444444 | #000000 | 4 |
| `Color_Button_Border_Checked` | border | - | `inputOption.activeBorder` | `@Color_Focus` | #4B6EAF | #3355AA | #192F71 | #000000 | 5 |
| `Color_Button_Overlay_Hover` | overlay | - | `button.secondaryHoverBackground` | `@Color_Overlay_Hover` | #26FFFFFF | #26000000 | #26FFFFFF | #00000000 | 2 |
| `Color_Button_Overlay_Pressed` | overlay | - | - | `@Color_Overlay_Pressed` | #80000000 | #40000000 | #80000000 | #FF7C7C7C | 2 |
| `Color_Button_Overlay_Checked` | overlay | - | `inputOption.activeBackground` | `@Color_Overlay_Checked` | #404B6EAF | #333355AA | #40192F71 | #FF7C7C7C | 2 |
| `Color_Button_Overlay_CheckedHover` | overlay | - | - | `@Color_Button_Overlay_Checked` | #404B6EAF | #333355AA | #40192F71 | #FF7C7C7C | 1 |
| `Color_Button_Default_Background` | surface | `Color_Surface` | `button.background` | `@Color_Control_Background` | #343942 | #BCD4E6 | #16191F | #646464 | 2 |
| `Color_Button_Default_Text` | text | - | `button.foreground` | `@Color_Button_Text` | #DCDCDC | #000000 | #DCDCDC | #000000 | 2 |
| `Color_Button_Default_Overlay_Hover` | overlay | - | `button.hoverBackground` | `@Color_Button_Overlay_Hover` | #26FFFFFF | #26000000 | #26FFFFFF | #00000000 | 1 |

### Input, drop-down and check box

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Input_Background` | surface | `Color_Surface` | `input.background` | `@Color_Control_Background` | #45494A | #FFFFFF | #000000 | #FFFFFF | 7 |
| `Color_Input_Text` | text | - | `input.foreground` | `@Color_Text` | #DCDCDC | #000000 | #DCDCDC | #000000 | 2 |
| `Color_Input_Border` | border | - | `input.border` | `@Color_Border` | #5C5C5C | #A0A0A0 | #444444 | #000000 | 2 |
| `Color_Dropdown_Border` | border | - | `dropdown.border` | `@Color_Border` | #5C5C5C | #A0A0A0 | #444444 | #000000 | 3 |
| `Color_CheckBox_Border` | border | - | `checkbox.border` | `@Color_Border_Strong` | #B2B2B2 | #333333 | #CCCCCC | #000000 | 2 |
| `Color_CheckBox_Foreground` | text | - | `checkbox.foreground` | `@Color_Glyph` | #B2B2B2 | #333333 | #CCCCCC | #000000 | 2 |
| `Color_CheckBox_Background` | overlay | - | none (rule: `ifDefinedThenElse(@checkbox.background, @checkbox.background, #00000000)`) | transparent unless the theme defines `checkbox.background` | #00000000 | #00000000 | #00000000 | #FFFFFF | 2 |
| `Color_ComboBox_Background` | surface | `Color_Surface` | - | `@Color_Control_Background` | #45494A | #FFFFFF | #161616 | #FFFFFF | 2 |

Added 2026-12-06 (before R8 items 4 and 5): the check box and radio box fill, and the combo face (White on Classic beside its grey arrow box). Since then the check box and radio templates read `Color_CheckBox_Border` and `Color_CheckBox_Foreground` (the Light and Black files override them with `Color_Border_Strong`, today's colour, so no flat pixel moved; the Light and Black values in the rows above are the pre-override ones), and on Classic `Color_Button_Overlay_Hover` and `Color_Button_Default_Overlay_Hover` are #4DFFFFFF (their rule) instead of transparent.

### List, tree and grid

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_List_Background_Alternate` | surface | `Color_Surface` | `tree.tableOddRowsBackground` | `@Color_Surface` | #393C3E | #F8F8F8 | #0A0A0A | #989898 | 5 |
| `Color_List_Header_Background` | surface | `Color_Surface` | - | `@Color_Surface_Sunken` | #313335 | #DEDEDE | #0A0A0A | #C0C0C0 | 1 |
| `Color_List_GridLine` | border | - | `tree.tableColumnsBorder` | `@Color_Border_Subtle` | #313335 | #DEDEDE | #333333 | #888888 | 1 |
| `Color_List_Overlay_Hover` | overlay | - | `list.hoverBackground` | `@Color_Overlay_Hover` | #26FFFFFF | #26000000 | #26FFFFFF | #4DFFFFFF | 0 |

### Menu

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Menu_Overlay_Hover` | overlay | - | `menu.selectionBackground` | `@Color_Overlay_Hover` | #26FFFFFF | #26000000 | #26FFFFFF | #4DFFFFFF | 1 |
| `Color_MenuBar_Overlay_Hover` | overlay | - | `menubar.selectionBackground` | `@Color_Overlay_Hover` | #26FFFFFF | #26000000 | #26FFFFFF | #4DFFFFFF | 1 |
| `Color_Menu_Text_Highlight` | text | - | `menu.selectionForeground`, `menubar.selectionForeground` | `@Color_Selection_Text` | #FFFFFF | #FFFFFF | #FFFFFF | #000000 | 1 |
| `Color_Menu_Separator` | border | - | `menu.separatorBackground` | `@Color_Border` | #5C5C5C | #A0A0A0 | #444444 | #000000 | 1 |

### Tab

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Tab_Background_Active` | surface | `Color_Surface_Sunken` | `tab.activeBackground` | `@Color_Surface` | #3C3F41 | #FFFFFF | #000000 | #989898 | 2 |
| `Color_Tab_Background_Inactive` | surface | `Color_Surface_Sunken` | `tab.inactiveBackground` | `@Color_Surface_Sunken` | #313335 | #DEDEDE | #0A0A0A | #7C7C7C | 2 |
| `Color_Tab_Text_Active` | text | - | `tab.activeForeground` | `@Color_Text` | #DCDCDC | #000000 | #DCDCDC | #000000 | 2 |
| `Color_Tab_Text_Inactive` | text | - | `tab.inactiveForeground` | `@Color_Text_Muted` | #B2B2B2 | #333333 | #CCCCCC | #FFFFFF | 1 |
| `Color_Tab_Overlay_Hover` | overlay | - | `tab.hoverBackground` | `@Color_Overlay_Hover` | #FF393C3E | #FFF8F8F8 | #FF0A0A0A | #FF989898 | 1 |

### Toolbar (flat buttons)

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Toolbar_Overlay_Hover` | overlay | - | `toolbar.hoverBackground` | `@Color_Overlay_Hover` | #FF5F6566 | #FFA0A0A0 | #FF444444 | #FFFFFFFF | 1 |
| `Color_Toolbar_Overlay_Pressed` | overlay | - | `toolbar.activeBackground` | `@Color_Overlay_Pressed` | #FF313335 | #FFDEDEDE | #FF0A0A0A | #FF7C7C7C | 2 |
| `Color_Toolbar_Border_Overlay_Hover` | overlay | - | - | `@Color_Outline_Hover` | #FF5C5C5C | #FFA0A0A0 | #FF444444 | #FF000000 | 1 |

### Scroll bar, progress bar and status bar

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_ScrollBar_Track` | surface | `Color_Surface` | `scrollbar.background` | `@Color_Surface_Sunken` | #313335 | #DEDEDE | #0A0A0A | #7C7C7C | 1 |
| `Color_ScrollBar_Thumb` | surface | `Color_ScrollBar_Track` | `scrollbarSlider.background` | `@Color_Border` | #4F5355 | #A0A0A0 | #444444 | #000000 | 1 |
| `Color_ScrollBar_Thumb_Overlay_Hover` | overlay | - | `scrollbarSlider.hoverBackground` | `@Color_Border_Strong` | #FFB2B2B2 | #FF333333 | #FFCCCCCC | #FFFFFFFF | 1 |
| `Color_ScrollBar_Thumb_Overlay_Pressed` | overlay | - | `scrollbarSlider.activeBackground` | `@Color_Border_Strong` | #FFB2B2B2 | #FF333333 | #FFCCCCCC | #FFFFFFFF | 1 |
| `Color_ProgressBar_Fill` | surface | `Color_Surface_Sunken` | `progressBar.background` | `@Color_Focus` | #5F6566 | #A0A0A0 | #444444 | #FFFFFF | 1 |
| `Color_StatusBar_Background` | surface | `Color_Surface` | `statusBar.background` | `@Color_Surface` | #3C3F41 | #FFFFFF | #000000 | #989898 | 1 |
| `Color_StatusBar_Text` | text | - | `statusBar.foreground` | `@Color_Text` | #DCDCDC | #000000 | #DCDCDC | #000000 | 1 |

### Window and Classic bevel

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Window_Frame` | border | - | `window.activeBorder` | `@Color_Surface_Sunken` | #313335 | #DEDEDE | #0A0A0A | #7C7C7C | 1 |
| `Color_Edge_Highlight` | border | - | - | `#00000000` | #00000000 | #00000000 | #00000000 | #FFFFFF | 6 |
| `Color_Edge_Shadow` | border | - | - | `#00000000` | #00000000 | #00000000 | #00000000 | #000000 | 6 |

### Dock (AvalonDock)

| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Uses |
|---|---|---|---|---|---|---|---|---|---|
| `Color_Dock_Tab_Background_Inactive` | surface | `Color_Surface_Sunken` | - | `@Color_Tab_Background_Inactive` | #2B2D2F | #C3C3C3 | #272727 | #6D6D6D | 1 |
| `Color_Dock_Button_Overlay_Checked` | overlay | - | - | `@Color_Button_Border_Checked` | #FF4B6EAF | #FF3355AA | #FF192F71 | #FF000000 | 1 |
| `Color_Dock_Overlay_Compass` | overlay | - | - | `transparent(@Color_Surface_Sunken, 0.7)` | #B3313335 | #B3DEDEDE | #B30A0A0A | #B37C7C7C | 1 |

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

The 29 old `Color_` keys, the 25 old `Brush_` keys and the 5 `Opacity_` keys break down as: 8 colour names and 8
brush names that are tokens themselves (above); 18 colour and 17 brush aliases, 3 opacity aliases; `Opacity_DisabledContent` and
`Opacity_Icon` kept as non-colour values; and the three Classic `Color_TitleBar_*` keys dropped.

### Colour, brush and opacity aliases

Rows marked "not 1:1" do not simply rename one old key to one token with the same value on every palette: they
read a Legacy token, resolve a twin disagreement, or turn a colour into a number.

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
| `Color_Tab_Unselected` | `Legacy_Color_Tab_Unselected` | yes | no token has Black, Black, White, Black; its only reader moves to Color_Dock_Tab_Background_Inactive |
| `Color_Text_OnHighlight` | `Color_Selection_Text` |  |  |
| `Color_WindowBorder` | `Color_Surface_Accent` |  |  |
| `DropShadow_Opacity` | `Color_Shadow` | yes | number: alpha of the token / 255; no XAML reader left (Metric_DropShadow_Opacity) |
| `Opacity_CheckedHighlight` | `Color_Overlay_Checked` | yes | number: alpha of the token / 255 |
| `Opacity_HoveredHighlight` | `Color_Overlay_Hover` | yes | number: alpha of the token / 255 |
| `Opacity_PressedHighlight` | `Color_Overlay_Pressed` | yes | number: alpha of the token / 255 |
<!-- /generated:aliases -->

### AvalonDock and DarkUI dock keys

All 64 aliased `ResourceKeys` brushes and the 13 DarkUI dock keys (`DarkUIAutoHideTab*`, `Dock_*`), grouped by
target. The translucent document and caption button brushes (`Brush.Opacity` today) map to the semantic overlays,
whose colour carries the same alpha; the rendering is the same within one unit.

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

### Old keys whose readers split

An alias keeps every old reader working with one value. When R3d and R6 move the DarkUI templates to the tokens,
the readers of these old keys move to several tokens, according to their role. The other old keys move one to one.
**Done for DarkUI.WPF in batch 2 of the review 3 decisions (2026-12-06):** its templates read no old alias key any more
(`TokenReaderTests` holds the ceiling at 0). The readers outside DarkUI.WPF move in R8.

| Old key (alias target) | Its readers move to |
|---|---|
| `Color_Background` (`Color_Surface`) | `Color_Popup_Background`, `Color_Tab_Background_Active`, `Color_StatusBar_Background` |
| `Color_Background_Alternative` (`Color_Surface_Header`) | `Color_List_Background_Alternate`, `Color_Tab_Overlay_Hover` |
| `Color_Background_Low` (`Color_Surface_Sunken`) | `Color_ToolTip_Background`, `Color_Tab_Background_Inactive`, `Color_ScrollBar_Track`, `Color_Window_Frame`, `Color_Toolbar_Overlay_Pressed`, `Color_Button_Overlay_Pressed` and `_Checked` (Classic), `Color_Dock_Overlay_Compass`, `Color_Dock_Tab_Background_Inactive` |
| `Color_Background_High` (`Color_Surface_Raised`) | `Color_ProgressBar_Fill`, `Color_Toolbar_Overlay_Hover` |
| `Brush_Background_ClickableControl` (`Color_Control_Background`) | `Color_Button_Background` |
| `Color_Border` (token) | `Color_Popup_Border`, `Color_Input_Border`, `Color_Dropdown_Border`, `Color_Button_Border`, `Color_Menu_Separator`, `Color_ScrollBar_Thumb`, `Color_Toolbar_Border_Overlay_Hover`, `Color_Edge_Shadow` (Classic bevel) |
| `Color_Border_High` (`Color_Border_Strong`) | `Color_Glyph`, `Color_ToolTip_Border`, `Color_CheckBox_Border`, `Color_CheckBox_Foreground`, `Color_Tab_Text_Inactive`, `Color_ScrollBar_Thumb_Overlay_Hover` and `_Pressed`, `Color_Edge_Highlight` (Classic bevel) |
| `Brush_Border_Low` (`Color_Border_Subtle`) | `Color_List_GridLine` |
| `Color_Highlight` (`Color_Focus`) | `Color_Text_Link` |
| `Color_Text` (token) | `Color_Button_Text`, `Color_Button_Default_Text`, `Color_Input_Text`, `Color_Tab_Text_Active`, `Color_StatusBar_Text` |
| `Color_Text_OnHighlight` (`Color_Selection_Text`) | `Color_Menu_Text_Highlight` |
| `Brush_HoverHighlight` with `Opacity_HoveredHighlight` | `Color_Overlay_Hover`, `Color_Button_Overlay_Hover`, `Color_Button_Default_Overlay_Hover`, `Color_Menu_Overlay_Hover`, `Color_MenuBar_Overlay_Hover` |
| `Brush_PressHighlight` with `Opacity_PressedHighlight` | `Color_Overlay_Pressed`, `Color_Button_Overlay_Pressed` |
| `Brush_CheckedHighlight` (`Color_Button_Border_Checked`) | `Color_Overlay_Checked`, `Color_Button_Overlay_Checked`, `Color_Dock_Button_Overlay_Checked` |

### Readers outside DarkUI.WPF

The hosts (Tomb Editor, WadTool, SoundTool, TombIDE, TombLib) and the two bridges read only old keys, so the
aliases cover them unchanged. The overlay pairs among them move in R8, with these targets:

| Reader | Today | Target |
|---|---|---|
| `NickelonyThemeBridge.xaml` QuickPickBoxRowBackgroundHover | `Color_HoveredHighlight` at `Opacity_HoveredHighlight` | `Color_List_Overlay_Hover` |
| `NickelonyThemeBridge.xaml` FindBarButtonBackgroundHover, `FlatControls.xaml` Workbench_FlatHoverBrush | same | `Color_Overlay_Hover` |
| `NickelonyThemeBridge.xaml` FindBarButtonBackgroundPressed, `FlatControls.xaml` Workbench_FlatPressedBrush | `Color_PressedHighlight` at `Opacity_PressedHighlight` | `Color_Overlay_Pressed` |
| `NickelonyThemeBridge.xaml` FindBarToggleBackgroundChecked, `FlatControls.xaml` Workbench_FlatCheckedBrush | `Color_Selection` at `Opacity_CheckedHighlight` | `Color_Button_Overlay_Checked`; on Light this reads `Color_Highlight` instead of `Color_Selection`, a small visible change for R8 to list |
| `NickelonyThemeBridge.xaml` TreeListRowElementForegroundDimmed, EditorAvalonDockPresenterForegroundDisabled | `Color_Text` at `Opacity_DisabledContent` | unchanged (`Opacity_DisabledContent` stays a number) |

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

- `Legacy_Color_Background_Control`: Color_Background_Control is White on Classic, while the clickable face (Brush_Background_ClickableControl) is #989898. Read by the dock auto-hide tab and the bridge (ChangeReviewPanelButtonBackground, EditorAvalonDockPresenterTabBackgroundHover). Readers: `DarkUI/DarkUI.WPF/Styles/AvalonDock/Theme.xaml`.
- `Legacy_Color_Border_Low`: Color_Border_Low is #B2B2B2 on Light, while Brush_Border_Low reads Color_Background_Low (#DEDEDE). Read by Dock_HeaderDark and the brightness code. No reader.
- `Legacy_Overlay_Hover_Opaque`: The old hover colour without its opacity. Every old reader pairs it with Opacity_HoveredHighlight (element or brush opacity), so the alias must stay opaque until R3d moves the DarkUI templates and R8 moves the bridge and FlatControls. No reader.
- `Legacy_Overlay_Pressed_Opaque`: The old pressed colour without its opacity; paired with Opacity_PressedHighlight by every old reader. No reader.
- `Legacy_Color_Tab_Unselected`: The veil colour of the unselected dock tool tab (Black, White on Black). Its only reader (Theme.xaml:124) moves to Color_Dock_Tab_Background_Inactive in R3c; kept so the key does not vanish before R10. No reader.
<!-- /generated:legacy -->

## Dropped keys

- **legacyWinFormsColours** (21): No reader: only the palette files (Dark, Classic) and the KeyExistenceTests exemption list name them. `ActiveControlColor`, `ActiveTabTextColor`, `BlueBackgroundColor`, `BlueHighlightColor`, `BlueSelectionColor`, `DarkBackgroundColor`, `DarkBlueBackgroundColor`, `DarkBlueBorderColor`, `DarkBorderColor`, `DarkGreySelectionColor`, `DisabledTextColor`, `GreyBackgroundColor`, `GreyHighlightColor`, `GreySelectionColor`, `HighlightFillColor`, `LightBlueBorderColor`, `LightBorderColor`, `LighterBackgroundColor`, `LightestBackgroundColor`, `LightTextColor`, `MediumBackgroundColor`
- **classicTitleBar** (3): Read only by the Classic AvalonDock copy, which Theme.xaml shadows (below). `Color_TitleBar_Active`, `Color_TitleBar_Inactive`, `Color_TitleBar_Text`
- **classicDockCopy** (24): The 24 keys that only ClassicColors.xaml:120-557 defines; Theme.xaml's templates read none of them. The Classic copy's other 66 definitions go too, but those keys stay (aliased above): DarkUIDockTheme merges Styles/AvalonDock/Theme.xaml into every DockingManager and floating window, so Theme.xaml's definitions already win wherever the dock draws. `[ResourceKeys.AutoHideTabDefaultBackground]`, `[ResourceKeys.AutoHideTabDefaultBorder]`, `[ResourceKeys.AutoHideTabDefaultText]`, `[ResourceKeys.AutoHideTabHoveredBackground]`, `[ResourceKeys.AutoHideTabHoveredBorder]`, `[ResourceKeys.AutoHideTabHoveredText]`, `[ResourceKeys.ControlAccentBrushKey]`, `[ResourceKeys.ControlAccentColorKey]`, `[ResourceKeys.DockingButtonBackgroundBrushKey]`, `[ResourceKeys.DocumentWellOverflowButtonDefaultGlyph]`, `[ResourceKeys.DocumentWellOverflowButtonHoveredBackground]`, `[ResourceKeys.DocumentWellOverflowButtonHoveredBorder]`, `[ResourceKeys.DocumentWellOverflowButtonHoveredGlyph]`, `[ResourceKeys.DocumentWellOverflowButtonPressedBackground]`, `[ResourceKeys.DocumentWellOverflowButtonPressedBorder]`, `[ResourceKeys.DocumentWellOverflowButtonPressedGlyph]`, `[ResourceKeys.DocumentWellTabSelectedInactiveBackground]`, `[ResourceKeys.DocumentWellTabUnselectedBackground]`, `[ResourceKeys.DocumentWellTabUnselectedHoveredBackground]`, `[ResourceKeys.DocumentWellTabUnselectedHoveredText]`, `[ResourceKeys.DocumentWellTabUnselectedText]`, `[ResourceKeys.ToolWindowCaptionButtonInactivePressedBackground]`, `[ResourceKeys.ToolWindowCaptionButtonInactivePressedBorder]`, `[ResourceKeys.ToolWindowCaptionButtonInactivePressedGlyph]`
- **vs2013MenuBrushes** (13): Pulled into Classic only by its merge of AvalonDock.Themes.VS2013 Themes/Menu/DarkBrushs.xaml; DarkUI's menu styles read none of them. `[ResourceKeys.CheckMarkBackgroundBrushKey]`, `[ResourceKeys.CheckMarkBorderBrushKey]`, `[ResourceKeys.CheckMarkForegroundBrushKey]`, `[ResourceKeys.DisabledSubMenuItemBackgroundBrushKey]`, `[ResourceKeys.DisabledSubMenuItemBorderBrushKey]`, `[ResourceKeys.ItemBackgroundHoverKey]`, `[ResourceKeys.ItemBackgroundSelectedKey]`, `[ResourceKeys.ItemTextDisabledKey]`, `[ResourceKeys.MenuItemHighlightedBackgroundKey]`, `[ResourceKeys.MenuSeparatorBorderBrushKey]`, `[ResourceKeys.SubmenuItemBackgroundHighlightedKey]`, `[ResourceKeys.SubmenuItemBackgroundKey]`, `[ResourceKeys.TextBrushKey]`
- **dockLiterals** (2): Literal Transparent in Theme.xaml (caption grips); not a palette colour. They stay literals in the dock map. `[ResourceKeys.ToolWindowCaptionActiveGrip]`, `[ResourceKeys.ToolWindowCaptionInactiveGrip]`

Non-colour per-theme values, kept as they are: `Opacity_DisabledContent`, per-theme number, unchanged: the content opacity of a disabled control; `Opacity_Icon`, per-theme number, unchanged: the brightness option writes it on Dark; `Flag_MenuHeaderTextFollowsForeground`, per-theme flag, unchanged: true on Classic; `DropShadow_Depth`, per-theme number with no XAML reader left (Metric_DropShadow_Depth); kept until R10.

## Brightness option (Dark)

`Dictionaries/DarkColors.xaml.cs` overwrites 17 Dark colours when the shared brightness option has changed. R4
moves this into the resolver, which must then write every token whose Dark value comes from that colour:

| Brightness colour (old keys) | Tokens and Legacy tokens that follow it |
|---|---|
| LightText (`Color_Text`) | `Color_Text`, `Color_Button_Text`, `Color_Button_Default_Text`, `Color_Input_Text`, `Color_Tab_Text_Active`, `Color_StatusBar_Text` |
| GreyBackground (`Color_Background`) | `Color_Surface`, `Color_Popup_Background`, `Color_Tab_Background_Active`, `Color_StatusBar_Background` |
| HeaderBackground (`Color_Background_Alternative`) | `Color_Surface_Header`, `Color_List_Background_Alternate`, `Color_Tab_Overlay_Hover` |
| LightBackground (`Color_Background_Control`, `_TextControl`) | `Color_Control_Background`, `Color_Button_Background`, `Color_Input_Background`, `Legacy_Color_Background_Control` |
| DarkBlueBackground (`Color_Background_Defaulted`) | `Color_Button_Default_Background` |
| DarkGreySelection (`Color_Background_Disabled`) | `Color_Control_Background_Disabled` |
| LighterBackground (`Color_Background_High`) | `Color_Surface_Raised`, `Color_ProgressBar_Fill`, `Color_Toolbar_Overlay_Hover` |
| MediumBackground (`Color_Background_Low`, `_ColumnHeader`, `Color_Border_Low`) | `Color_Surface_Sunken`, `Color_ToolTip_Background`, `Color_Tab_Background_Inactive`, `Color_ScrollBar_Track`, `Color_Window_Frame`, `Color_Toolbar_Overlay_Pressed`, `Color_List_Header_Background`, `Color_Border_Subtle`, `Color_List_GridLine`, `Legacy_Color_Border_Low`, `Color_Dock_Overlay_Compass`, `Color_Dock_Tab_Background_Inactive` (recomposed) |
| GreySelection (`Color_Border`, `Color_Selection_LostFocus`) | `Color_Border`, `Color_Popup_Border`, `Color_Input_Border`, `Color_Dropdown_Border`, `Color_Button_Border`, `Color_Menu_Separator`, `Color_ScrollBar_Thumb`, `Color_Toolbar_Border_Overlay_Hover`, `Color_Selection_Inactive` |
| LightestBackground (`Color_Border_High`) | `Color_Border_Strong`, `Color_Glyph`, `Color_ToolTip_Border`, `Color_CheckBox_Border`, `Color_CheckBox_Foreground`, `Color_Tab_Text_Inactive`, `Color_ScrollBar_Thumb_Overlay_Hover`, `Color_ScrollBar_Thumb_Overlay_Pressed` |
| BlueHighlight (`Color_Highlight`) | `Color_Focus`, `Color_Text_Link` |
| BlueSelection (`Color_Selection`) | `Color_Selection`, `Color_Button_Border_Checked`, `Color_Dock_Button_Overlay_Checked`, and with their alpha kept: `Color_Overlay_Checked`, `Color_Overlay_CheckedHover`, `Color_Button_Overlay_Checked`, `Color_Button_Overlay_CheckedHover`, `Color_Overlay_Drop` |
| BlueBackground (`Color_WindowBorder`) | `Color_Surface_Accent` |

## Checks run

A script over the JSON and the repository (`git ls-files`, so `bin` and `obj` are excluded) confirmed:

- the JSON parses and is ASCII;
- every token and Legacy token has all four values, as `#RRGGBB` or `#AARRGGBB`;
- no surface has alpha, and no token without `Overlay` in its name has alpha except the border, text, outline and
  shadow kinds (the allow-list of S2); in the built-in values that leaves only the transparent Classic-bevel pair
  on flat themes, the outlines and the shadow;
- every VS Code key in a chain or a rule exists in `vscode-color-defaults.json`, and every `@Color_` reference
  names a token;
- each of the 170 `Color_`, `Brush_`, `Opacity_`, `Flag_` and `DropShadow_` keys, AvalonDock `ResourceKeys`
  brushes and DarkUI dock keys found in `.xaml`, `.cs`, `.csproj`, `.json`, `.resx` and `.config` files is a token,
  an alias, a non-colour value, or listed as dropped. The only names left over are the `Color_TitleBar` prefix
  string in two tests and the style keys `Dock_SplitterVertical` and `Dock_SplitterHorizontal`.

## Disagreements

1. **The semantic overlays carry no VS Code key.** The old plan (3.5) mapped `Brush_Overlay_Hover` to
   `list.hoverBackground` and `toolbar.hoverBackground`. VS Code's dark default for `list.hoverBackground` is an
   opaque `#2A2D2E`, darker than a DarkUI control face, so a sparse theme would make buttons, spinners and menus
   darker on hover. Here the VS Code hover keys go to the family that VS Code means (`list.*` to List,
   `toolbar.*` to Toolbar, `button.*` to Button, `menu.*` and `menubar.*` to Menu), and the semantic overlays,
   which serve only the families without a key (spinners, the toolbar overflow, the dock buttons, the menu check
   fill), get DarkUI rules. Recommendation: keep this.
2. **S3's fallback needs one more step.** "Otherwise the primary key's resolved default" fails when the primary key
   has no default for the kind: the `hcDark` nulls (`list.activeSelectionBackground`, `tab.inactiveBackground`,
   `statusBar.background`) and keys with no dark or light default (`input.border`, `menu.border`,
   `scrollbar.background`). Recommendation: take the first chain key with a default, then the token's rule, and
   use the base theme only for a token that has neither. Every token here has a rule or a chain key with a default
   in every kind, so the base-theme step is never reached; that also satisfies S3's "empty theme resolves without
   the base" test for `hc` kinds.
3. **"States exist only as overlays" fits backgrounds, not everything with a state.** Four kinds of state colour are
   not state layers, and forcing them into one would either break VS Code's pairs or change today's look:
   - text that pairs with a state background: `Color_Menu_Text_Highlight` (`menu.selectionForeground`) and
     `Color_Selection_Text`;
   - borders that mark a state: `Color_Button_Border_Checked` (`inputOption.activeBorder`) and the flat button's
     hover border, which is named `Color_Toolbar_Border_Overlay_Hover` because the state layer draws it;
   - the disabled face, `Color_Control_Background_Disabled`, a variant that replaces the face;
   - the scroll thumb states, which replace the thumb fill as VS Code's `scrollbarSlider.*` do, instead of
     stacking over it.

   Recommendation: word the rule as "state *backgrounds* exist only as `_Overlay_<State>`".
4. **The floating dock window is not a root token.** S2 lists it as a root. It draws `Color_Surface` on every
   palette and no VS Code key targets it, so S4's rule forbids a component token. It is still composed as a root,
   because `Color_Surface` is one. Recommendation: accept; add `Color_Dock_FloatingWindow_Background` only if a
   palette ever needs a different value.

## Questions for the owner (all 10 recommendations accepted on 2026-12-06)

Status of each, in the order below: 1 done (the deleted Classic copy, see its item); 2 accepted, nothing to build; 3 in the CheckBox and
RadioButton step before R8 (box-fill token); 4 in R8; 5 done in R6 (row hover); 6 and 7 in the R7 Classic pass; 8 accepted; 9 done in R3c;
10 accepted, nothing to build.

1. **Delete the Classic AvalonDock copy?** `ClassicColors.xaml:120-557` and its merge of AvalonDock.Themes.VS2013's
   `DarkBrushs.xaml` are shadowed by `Theme.xaml` wherever the dock draws (see "Sources"). Recommendation: delete
   both in R3c, after one Classic screenshot of a docked and a floating tool window to confirm. The palette
   snapshot then loses its 103 Classic `ResourceKeys` entries (the 90 copy definitions and the 13 VS2013 menu
   brushes); the Dark, Light and Black sections do not change.
   **Done 2026-12-06** (before R8, one commit): the copy and its merge are deleted from `ClassicColors.xaml` (which is itself only a parity
   reference since R3c and is not merged at run time, so no pixel golden changed; the Classic pixels were checked by the goldens instead of a screenshot). The 103 Classic `ResourceKeys` entries are
   gone from `palette-values.json`; the Dark, Light and Black sections did not change. The built dictionary still defines those keys from this table.
2. **VS Code's loud defaults in sparse user themes.** A theme that sets only a few keys gets VS Code's blue
   `button.background` (default buttons), `statusBar.background`, `progressBar.background` and the blue opaque
   `menu.selectionBackground`, as it would in VS Code. Recommendation: accept, because "a sparse theme looks as it
   does in VS Code" is the decided claim (S3). The alternative is to take `Color_StatusBar_Background` and
   `Color_ProgressBar_Fill` off the map.
3. **Check box fill.** (Done 2026-12-06: `Color_CheckBox_Background`, built with `ifDefinedThenElse` so that `checkbox.background` fills the box only when a theme defines it; White on Classic.) VS Code fills the box with `checkbox.background`; DarkUI's box is hollow, except on Classic,
   where its template fills it White. A hollow box cannot be a surface token (transparent), so the table has no
   `Color_CheckBox_Background`. Recommendation: in R6, when the Classic template merges, add it as an allow-listed
   translucent token: transparent on the flat themes, White on Classic, `checkbox.background` only when a theme
   defines it.
4. **Status backgrounds.** No DarkUI template draws an error, warning or info background today, so there are no
   `Color_Status_*` tokens. Recommendation: add them in R8 with the InfoBar and validation migration, mapped to
   `inputValidation.*Background`.
5. **List hover in R6.** `Color_List_Overlay_Hover` has no reader today. R6 adds row hover with it (White at 0.15,
   Black at 0.15 on Light), suppressed on selected rows (S7). Recommendation: approve it with R6's
   Button and ListBoxItem review images; it is the first visible change of the rework.
6. **The Legacy quirks.** On Light, the dock header line draws `#B2B2B2` (`Color_Border_Low`), while every other
   `Border_Low` reader draws `#DEDEDE`. On Classic, the auto-hide tab is White (`Color_Background_Control`), while
   every button is `#989898`. Recommendation: keep them through Legacy tokens until R7; there, the Light rebuild
   and the Classic tweak let both take the semantic value, and the two Legacy tokens go.
7. **The Classic radio mark.** (Done 2026-12-06: the radio ring and mark read `Color_CheckBox_Border` and `Color_CheckBox_Foreground`, Black on Classic.) The modern RadioButton template draws its ring and mark White on Classic
   (`Color_Border_High`), while the Classic CheckBox draws Black. Recommendation: keep both as they are through R6,
   and make the radio Black in R7's Classic tweak.
8. **`Color_Background_Alternative` aliases to the header surface.** That old key serves both header bands and
   alternating rows; its alias is `Color_Surface_Header`. The two have the same built-in values, so this matters
   only for old readers under a user theme. Recommendation: accept; the DarkUI templates move to the right token
   in R3d and R6.
9. **How the code reads this table.** Recommendation: R3c embeds `darkui-tokens.json` and builds the resolver table
   and the built-in dictionaries from it, with a test that checks its four value columns against
   `palette-values.json` through the aliases. That gives one source for the tokens and the old-to-new key map that
   review "Later" 10 asks for.
10. **Literal colours that stay literals.** The window close button's reds (`#F01428`, `#940A14`) and the
    indeterminate progress gradient have no VS Code key and no palette dependence. Recommendation: keep them as
    literals; revisit only if a theme needs to change them.
