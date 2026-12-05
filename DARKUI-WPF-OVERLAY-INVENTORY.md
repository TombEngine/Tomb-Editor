# DarkUI.WPF translucent overlay inventory

Scope: DarkUI/DarkUI.WPF (Styles, Styles/AvalonDock, ClassicRoomEdit). Palette files not counted as uses
(Dictionaries/DarkColors.xaml etc. define the tokens). Blending: result = round(over*a + under*(1-a)) per channel.

Palette values used (Dark / Light / Black):
- Color_Background_Control: #45494A / #DDDDDD / #282828
- Color_Background: #3C3F41 / #FFFFFF / #000000
- Color_Background_Alternative: #393C3E / #F8F8F8 / #0A0A0A
- Color_Background_Low: #313335 / #DEDEDE / #0A0A0A
- Color_WindowBorder: #424D5F / #BCD4E6 / #141A25
- Color_Selection: #4B6EAF / #B0C9E4 / #192F71
- Overlay colour hover / press / checked: Dark White, Black, Selection #4B6EAF. Light Black, Black, Color_Highlight #3355AA
  (Light Brush_CheckedHighlight maps to Color_Highlight, not Selection). Black palette White, Black, Selection #192F71.
- Opacity hover / press / checked: Dark and Black 0.15 / 0.5 / 0.25; Light 0.15 / 0.25 / 0.2; Classic 0.3 / 1.0 / 1.0.
- Color_Tab_Unselected: Dark Black, Light Black, Black-palette White, Classic Black.

## 1. Uses inside DarkUI.WPF

"Element" = Opacity on the Rectangle/Border; "Brush" = Opacity on the SolidColorBrush. Beneath = background drawn directly under the overlay.
Stack column: which overlays can be visible together in the same template.

| # | file:line | Control / state | Opacity applied | Stacking | Beneath (resource key) |
|---|-----------|-----------------|-----------------|----------|------------------------|
| 1 | Styles/Button.xaml:49-50 | Button hover (hoverRect) | Element | none (hover needs IsPressed False) | Brush_Background_ClickableControl (Color_Background_Control); IsDefault gives Brush_Background_Defaulted, disabled gives Brush_Background_Disabled |
| 2 | Styles/Button.xaml:55-56 | Button pressed (pressRect) | Element | none | same as 1 |
| 3 | Styles/ToggleButton.xaml:49-50 | ToggleButton hover | Element | none (needs IsChecked False and IsPressed False) | Brush_Background_ClickableControl |
| 4 | Styles/ToggleButton.xaml:55-56 | ToggleButton checked and pressed (same checkedRect for both) | Element | none (hover hidden while checked or pressed) | Brush_Background_ClickableControl |
| 5 | Styles/ToggleButton.xaml:87 | ToggleButton checked border colour (BorderBrush = Brush_CheckedHighlight, opaque colour, no overlay) | none | n/a | n/a |
| 6 | Styles/NumericUpDown.xaml:33-34 | NumericUpDown spinner RepeatButton hover | Element | none | Brush_Background_ClickableControl |
| 7 | Styles/NumericUpDown.xaml:39-40 | NumericUpDown spinner pressed | Element | none | Brush_Background_ClickableControl |
| 8 | Styles/ToolBar.xaml:97-98 | ToolBar vertical overflow ToggleButton hover (hoverRect also shown when IsChecked) | Element | none (single rect for hover and checked) | Transparent (style Background setter line 53); host is ToolBar, whose Background is Transparent (line 226) |
| 9 | Styles/ToolBar.xaml:169-170 | ToolBar horizontal overflow ToggleButton hover and checked | Element | none | Transparent (line 125); host ToolBar Transparent |
| 10 | Styles/GroupBox.xaml:128-129 | SectionGroupBox header, keyboard focus within (checkedRect) | Element | none | Brush_Background_Alternative (headerBorder, line 111) |
| 11 | Styles/Menu.xaml:205-206 | MenuItem top-level header, IsHighlighted (hover) | Element | YES with 12: IsHighlighted and IsSubmenuOpen both true while a menu is open and hovered; press border drawn after hover | Brush_Background (MenuItem style line 510 via TemplateBinding Background on the outer Border) |
| 12 | Styles/Menu.xaml:211-212 | MenuItem top-level header, IsSubmenuOpen (press) | Element | stacks over 11 | Brush_Background |
| 13 | Styles/Menu.xaml:280-281 | MenuItem top-level item (no submenu), IsFocused (hover) | Element | YES with 14 (focused and pressed) | Brush_Background |
| 14 | Styles/Menu.xaml:286-287 | MenuItem top-level item, IsPressed | Element | stacks over 13 | Brush_Background |
| 15 | Styles/Menu.xaml:338-339 | MenuItem submenu item, IsHighlighted (hover) | Element | YES with 16 (checked item that is hovered: checkFill drawn after the hover border) | Brush_Background |
| 16 | Styles/Menu.xaml:351-352 | MenuItem submenu item, checkable and checked (checkFill inside checkBorder) | Element | stacks over 15 | hover layer 15 if highlighted, else Brush_Background |
| 17 | Styles/Menu.xaml:406 | submenu item check border colour (BorderBrush = Brush_CheckedHighlight, opaque) | none | n/a | n/a |
| 18 | Styles/Menu.xaml:434-435 | MenuItem submenu header, IsHighlighted (hover) | Element | none | Brush_Background |
| 19 | Styles/AvalonDock/Theme.xaml:164-165 | AvalonDockThemeVs2013ToolButtonStyle (ToggleButton) hover | Element | YES with 20 (hover, then checked rect drawn over it) | Transparent (style Background and Grid Background); host varies (tool window caption, tab strip) |
| 20 | Styles/AvalonDock/Theme.xaml:169 | same style, checked and pressed (checkedRect) | NONE: Fill Brush_CheckedHighlight at full opacity (opaque Color_Selection) | covers 19 completely | Transparent |
| 21 | Styles/AvalonDock/Theme.xaml:206-207 | AvalonDockThemeVs2013ButtonStyle (Button) hover | Element | YES with 22 (IsMouseOver stays true while pressed, so hover + press both visible) | Transparent; host varies (document tab, tool caption, pin buttons) |
| 22 | Styles/AvalonDock/Theme.xaml:211-212 | same style, pressed | Element | stacks over 21 | Transparent |
| 23 | Styles/AvalonDock/Theme.xaml:63,64 | DocumentWellTabButtonSelectedActiveHovered Background and Border brushes | Brush | n/a (colour keys) | tab Header Border = Color_Selection (DocumentWellTabSelectedActiveBackground, line 59) |
| 24 | Styles/AvalonDock/Theme.xaml:66,67 | DocumentWellTabButtonSelectedActivePressed Background and Border | Brush | n/a | Color_Selection |
| 25 | Styles/AvalonDock/Theme.xaml:70,71 | DocumentWellTabButtonSelectedInactiveHovered Background and Border | Brush | n/a | not set in Theme.xaml (AvalonDock default for the inactive tab; unverified) |
| 26 | Styles/AvalonDock/Theme.xaml:73,74 | DocumentWellTabButtonSelectedInactivePressed Background and Border | Brush | n/a | same as 25 |
| 27 | Styles/AvalonDock/Theme.xaml:76,77 | DocumentWellTabButtonUnselectedTabHoveredButtonHovered Background and Border | Brush | n/a | unselected document tab Background (not set here, unverified) |
| 28 | Styles/AvalonDock/Theme.xaml:79,80 | DocumentWellTabButtonUnselectedTabHoveredButtonPressed Background and Border | Brush | n/a | same as 27 |
| 29 | Styles/AvalonDock/Theme.xaml:105,106 | ToolWindowCaptionButtonActiveHovered Background and Border | Brush | n/a | ToolWindowCaptionActiveBackground = Color_WindowBorder |
| 30 | Styles/AvalonDock/Theme.xaml:108,109 | ToolWindowCaptionButtonActivePressed Background and Border | Brush | n/a | Color_WindowBorder |
| 31 | Styles/AvalonDock/Theme.xaml:112,113 | ToolWindowCaptionButtonInactiveHovered Background and Border | Brush | n/a | ToolWindowCaptionInactiveBackground = Color_Background_Alternative |
| 32 | Styles/AvalonDock/Theme.xaml:124 | ToolWindowTabUnselectedBackground: Color_Tab_Unselected at literal Opacity 0.12 (not tokenised) | Brush | n/a | Dock_TabStrip = Color_Background_Low (HeaderPanel Background line 386, Theme.xaml:497) |
| 33 | ClassicRoomEdit/Button.xaml:51 | Classic Button pressed: Fill Brush_Background_Low (NOT Brush_PressHighlight) at Opacity_PressedHighlight (1.0 in Classic) | Element | none | Brush_Background_ClickableControl |
| 34 | ClassicRoomEdit/ToggleButton.xaml:51 | Classic ToggleButton checked/pressed: Fill Brush_Background_Low at Opacity_CheckedHighlight (1.0 in Classic) | Element | none | Brush_Background_ClickableControl |
| 35 | ClassicRoomEdit/ToggleButton.xaml:72 | Classic ToggleButton checked border colour (Brush_CheckedHighlight, opaque) | none | n/a | n/a |

Notes on rows 23-31: the keys are consumed through the Background/BorderBrush of AvalonDock buttons
(Theme.xaml lines 1512-1974, 2208-2331: DocumentCloseButton, PART_PinClose, PART_PinMaximize, PART_PinRestore,
SinglePaneContextMenu). The template of AvalonDockThemeVs2013ButtonStyle (rows 21-22) never reads Background or
BorderBrush (Grid Background="Transparent"), so for DocumentCloseButton the Background/Border keys look inert; the
visible hover/press there is rows 21-22. Whether the Pin* and SinglePaneContextMenu elements use another style that
does read Background was not verified.

Counts (35 rows): 21 Rectangle/Border overlays drawn with element Opacity (rows 1-4, 6-16, 18, 19, 21, 22, 33, 34),
1 opaque Rectangle (row 20, no Opacity), 19 translucent SolidColorBrush keys using Brush.Opacity (rows 23-31 = 18 keys,
row 32 = 1 key), 3 opaque BorderBrush colour uses (rows 5, 17, 35) that need no change.

## 2. Uses outside DarkUI.WPF (file:line only)

- Tests/TombIDE.ScriptingStudio.Tests/Features/HoverFillTests.cs:15 (comment)
- Tests/TombLib.Workbench.Tests/Theming/PaletteTokenTests.cs:113, 114 (assert Color_HoveredHighlight / Opacity_HoveredHighlight of Classic)
- Tests/TombLib.Workbench.Tests/Theming/ThemeBridgeCoverageTests.cs:303 (comment), 337, 340 (Brush_HoverHighlight must stay translucent-or-flagged)
- TombIDE/TombIDE.ScriptingStudio/Workbench/CommandCenterBox.xaml:73 (Background = Brush_PressHighlight, OPAQUE black used directly, no opacity)
- TombLib/TombLib.Workbench.Wpf/Theming/FlatControls.xaml:10 (Workbench_FlatHoverBrush, Brush.Opacity hover), :11 (Workbench_FlatPressedBrush), :12 (Workbench_FlatCheckedBrush: Color_Selection + Opacity_CheckedHighlight)
- TombLib/TombLib.Workbench.Wpf/Theming/NickelonyThemeBridge.xaml:82 (FindBarButtonBackgroundHover), :84 (FindBarButtonBackgroundPressed), :86 (FindBarToggleBackgroundChecked)

No use of Color_Tab_Unselected outside DarkUI.WPF. No ListBoxItem, TreeViewItem, DataGrid row or ComboBox template in
DarkUI.WPF uses any of these tokens (grep over all xaml/cs); the "List" family is only the MenuItem templates.

## 3. Computed colours (source-over, per channel, rounded)

Surface codes: CTL = Color_Background_Control, BG = Color_Background, ALT = Color_Background_Alternative,
LOW = Color_Background_Low, WB = Color_WindowBorder, SEL = Color_Selection.
"H+P" = hover then press drawn over it (press over hover). "C+H" = checked fill drawn over hover. "Ck" = checked overlay.

| Beneath | Dark under | Dark hover (white .15) | Dark press (black .5) | Dark checked (SEL .25) | Dark H+P | Dark C+H |
|---------|-----------|------------------------|-----------------------|------------------------|----------|----------|
| CTL | #45494A | #616465 | #232525 | #475263 | #313233 | #5C6778 |
| BG | #3C3F41 | #595C5E | #1E2021 | #404B5D | #2D2E2F | #566172 |
| ALT | #393C3E | #57595B | #1D1E1F | #3E495A | #2C2D2E | #545E70 |
| LOW | #313335 | #505253 | #191A1B | #384254 | #28292A | #4F596A |
| WB | #424D5F | #5E6877 | #212730 | #445573 | #2F343C | #596A85 |
| SEL | #4B6EAF | #6684BB | #263758 | #4B6EAF (same colour) | #33425E | #5F7FB8 |

Tab: ToolWindowTabUnselected, Black at 0.12 over LOW #313335 gives Dark #2B2D2F.

Light (hover Black .15, press Black .25, checked Color_Highlight #3355AA .2) and Black palette
(hover White .15, press Black .5, checked #192F71 .25):

| Beneath | Light under | Light hover | Light press | Light checked | Black under | Black hover | Black press | Black checked |
|---------|------------|-------------|-------------|---------------|-------------|-------------|-------------|---------------|
| CTL | #DDDDDD | #BCBCBC | #A6A6A6 | #BBC2D3 | #282828 | #484848 | #141414 | #242A3A |
| BG | #FFFFFF | #D9D9D9 | #BFBFBF | #D6DDEE | #000000 | #262626 | #000000 | #060C1C |
| ALT | #F8F8F8 | #D3D3D3 | #BABABA | #D1D7E8 | #0A0A0A | #2F2F2F | #050505 | #0E1324 |
| LOW | #DEDEDE | #BDBDBD | #A7A7A7 | #BCC3D4 | #0A0A0A | #2F2F2F | #050505 | #0E1324 |
| WB | #BCD4E6 | #A0B4C4 | #8D9FAD | #A1BBDA | #141A25 | #373C46 | #0A0D13 | #151F38 |
| SEL | #B0C9E4 | #96ABC2 | #8497AB | #97B2D8 | #192F71 | #3C4E86 | #0D1839 | #192F71 |

Light/Black stacked (H+P, C+H) and tab: Light tab unselected #C3C3C3, Black-palette tab unselected #272727 (White .12 over LOW).
Light H+P: CTL #8D8D8D, BG #A3A3A3; Light C+H: CTL #A1A7B8, BG #B8BFD0. Black H+P: CTL #242424, BG #131313; Black C+H: CTL #3C4252, BG #232839.

Classic palette (opacity 0.3 hover, 1.0 press and checked) not computed: its press/checked overlay is Brush_Background_Low
(#7C7C7C) at 1.0, i.e. already opaque, and hover is White at 0.3 over the beneath surface.

## 4. Proposed opaque tokens (Dark values; Light and Black derive from section 3)

| Token | Replaces | Beneath | Dark value | Used by (table rows) |
|-------|----------|---------|-----------|----------------------|
| Color_Control_Hover | hover over CTL | CTL | #616465 | 1, 3, 6 |
| Color_Control_Pressed | press over CTL | CTL | #232525 | 2, 7 |
| Color_Control_Checked | checked/pressed toggle over CTL | CTL | #475263 | 4 (also toggle pressed) |
| Color_List_Hover | hover over BG | BG | #595C5E | 11, 13, 15, 18 |
| Color_List_Pressed | press over BG | BG | #1E2021 | 12, 14 (top-level menu items) |
| Color_List_Checked | check-box fill over BG | BG | #404B5D | 16 (not highlighted) |
| Color_List_CheckedHover | check fill over hover | BG | #566172 | 16 with 15 |
| Color_List_HoverPressed | open header while hovered (hover then press) | BG | #2D2E2F | 11 + 12 stacked, 13 + 14 stacked |
| Color_Tab_Unselected | Black at 0.12 over LOW (redefine as opaque) | LOW | #2B2D2F | 32 |
| Color_Toolbar_Hover | overflow button hover/checked over transparent toolbar | BG (assumed host) | #595C5E | 8, 9 |
| Color_Other_GroupHeaderFocused | focused section header | ALT | #3E495A | 10 |
| Color_Other_DockCaption_Hover | active tool caption button hover | WB | #5E6877 | 29 |
| Color_Other_DockCaption_Pressed | active tool caption button press | WB | #212730 | 30 |
| Color_Other_DockCaptionInactive_Hover | inactive caption button hover | ALT | #57595B | 31 |
| Color_Other_DockTab_Hover | button on selected-active document tab, hover | SEL | #6684BB | 23 |
| Color_Other_DockTab_Pressed | button on selected-active document tab, press | SEL | #263758 | 24 |
| Color_Other_DockButton_Hover | AvalonDock plain Button/ToggleButton over unknown host | transparent | none (see anomalies) | 19, 21 |

Rows 25-28 (selected-inactive and unselected document tabs) need the beneath surface of AvalonDock's default tab colour;
if those tabs sit on LOW (#313335) the values are hover #505253 and press #191A1B, same as LOW in section 3.

## 5. Anomalies and flags

1. Same family and state with two colours (surfaces differ). Hover: Control #616465 (CTL) versus List #595C5E (BG) versus
   Toolbar #595C5E. Pressed: Control #232525 versus List #1E2021. Checked: Control #475263 versus List #404B5D.
   One token per family-state will shift one of the two by a few levels (about 8 to 9 per channel for hover); either keep
   separate Control and List tokens (as proposed) or accept the shift.
2. Translucent over transparent: AvalonDock ToolButtonStyle and ButtonStyle (Theme.xaml:153-232, rows 19-22) have a
   Transparent background and Grid Background Transparent; ToolBar overflow ToggleButtons (ToolBar.xaml:53,125) are
   Transparent. The visible result depends on the host (tool-window caption WB, tab strip LOW, document tab SEL, toolbar
   host window BG). Any opaque token here needs one value per host or a transparent-aware token.
3. Stacking: Button, ToggleButton, NumericUpDown, ToolBar overflow and Classic never stack. Stacks exist in the top-level
   MenuItem (hover+press, #2D2E2F on BG in Dark), the submenu check box (checked over hover, #566172 on BG), and the
   AvalonDock Button style (press drawn over hover, because IsMouseOver stays true while pressed).
4. Pressed ToggleButton shows the checked look, not a press look (ToggleButton.xaml:91-94, Theme.xaml:182-184), so
   Color_Control_Pressed is not used by toggles.
5. AvalonDock ToolButton checkedRect (Theme.xaml:167-170) has no Opacity: opaque Color_Selection already.
6. Opacity is applied as element Opacity everywhere except the AvalonDock keys (Theme.xaml:63-113 and 124), which use
   Brush.Opacity; ToolWindowTabUnselectedBackground uses a hard-coded 0.12 not tied to any Opacity_ token.
7. AvalonDock document close/pin Background and Border keys (rows 23-31) appear inert for DocumentCloseButton because
   AvalonDockThemeVs2013ButtonStyle never reads Background or BorderBrush; also the Border keys duplicate the Background
   colour. Verify the other consumers before converting.
8. Menu.xaml hoverIndicatingBorder/pressIndicatingBorder use Margin="{TemplateBinding BorderBrush}" (lines 204, 209,
   278, 284, 336, 432): a Brush bound to a Thickness, so the Margin binding does not apply (likely a typo for a thickness).
9. Palette-dependent differences: Light Brush_CheckedHighlight maps to Color_Highlight (#3355AA), Dark and Black map to
   Color_Selection; Light hover and press overlays are Black (darkening) while Dark hover is White (lightening); Black
   palette Color_Tab_Unselected is White (lightening) while Dark and Light use Black. Press opacity differs (Light 0.25).
10. Classic: opacities 0.3 / 1.0 / 1.0, and its Button/ToggleButton overlay fill is Brush_Background_Low, not the
    PressHighlight/CheckedHighlight brush (ClassicRoomEdit/Button.xaml:50, ToggleButton.xaml:50), so Classic needs its own
    opaque tokens (Brush_Background_Low is already opaque at 1.0, so the overlay equals #7C7C7C).
11. CommandCenterBox.xaml:73 uses Brush_PressHighlight as an opaque Background (solid Black, ignoring Opacity_PressedHighlight);
    it would change meaning if the brush becomes a per-state token.
12. Workbench (outside DarkUI.WPF) builds translucent brushes from the same tokens: FlatControls.xaml:10-12 and
    NickelonyThemeBridge.xaml:82-86 (Brush.Opacity over unknown hosts, same transparent-host problem).
13. No ListBoxItem, TreeViewItem, DataGrid row, TabItem (outside AvalonDock) or ComboBox in DarkUI.WPF uses these tokens;
    the List family is menu-only here.
