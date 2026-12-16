These five files are embedded in DarkUI.WPF (DarkUI.WPF.csproj, logical name DarkUI.WPF.Themes.<file name>) and listed by BuiltInThemes with the ids
darkui.dark, darkui.light, darkui.black, darkui.classic and darkui.dark-original. The files on disk stay the sources: the embedded text is the file.
BuiltInTheme.ReadText reads it; BuiltInThemesTests checks that the two are equal. Dark, Light, Black and Classic are applied from the token table
(ThemeManager.Apply(BuiltInTheme)); Dark (Original) has no palette and is resolved from its file.

These are the built-in Light and Black themes of DarkUI.WPF, as VS Code color themes. Their resolved colors are the Light and
Black values of Theming/darkui-tokens.json; the test class BuiltInThemeValuesTests rewrites those values from these files
(set DARKUI_REGENERATE=1) and fails when they differ. Dark and Classic are not sourced from a theme file; their values are edited in the token table.

darkui-light-color-theme.json holds the colors of VS Code's Light Modern theme (the "colors" of light_modern.json merged over those
of light_vs.json, its include chain). VS Code is copyright Microsoft Corporation and licensed under the MIT License; see
TombLib/TombLib.Theming.Wpf/Themes/VSCode/LICENSE.txt.
Its "darkui" section (ignored by VS Code) darkens the error and warning text to 4.5:1 or more on the Light surfaces, gives the muted text
a gray of its own (#646464, because the descriptionForeground of Light Modern is the text color, so muted text would not be muted; dark
enough for 4.5:1 on the sunken tone and on a selected row), gives the plain button a visible border and gives the inactive dock tool tab a
tone below its strip (#DEDEDE), as Dark has.
The "colors" stay as they are in Light Modern, except the two current line keys (editor.lineHighlightBackground and
editor.lineHighlightBorder) and the keys of the tone ladder. Light Modern is flat by design (side bar, panel, section header, tab strip
and inactive tab are all #F8F8F8), which leaves DarkUI's dock without the two tones of Dark between its panes, so the Light file keeps
the panes at #F8F8F8 and sets: sideBarSectionHeader.background #F2F2F2 (headers), editorGroupHeader.tabsBackground and
tab.inactiveBackground #E7E7E7 (the sunken tone of the splitters, tab strips and inactive tabs), panel.border #D4D4D4
(1.4:1 on the panes, softer than the #A0A0A0 of the old Light), list.activeSelectionBackground #CCE4F7 (a selection that reads apart
from the hover and from the inactive selection) and list.hoverBackground #E8E8E8. editorGroupHeader.tabsBackground is the one editor
key of the file that differs from Light Modern (VsCodeThemeWriterTests lists it as a chrome key).
The title bar keys of the file (titleBar.activeBackground, activeForeground, inactiveBackground and inactiveForeground) are the other chrome keys that differ: Light Modern draws the bar at #F8F8F8 with #1E1E1E text and a dimmed inactive bar (#8B949E, 2.9:1), and the Light file keeps the #E7E7E7 bar and the #3B3B3B text that the window had before the bar took its own tokens, active or not.

The status colors (the faces and frames of an input, a row or a button that reports a state) that VS Code has a key for are VS Code keys: Light takes the
defaults of VS Code (inputValidation.* and testing.iconPassed), Black sets them in "colors", so a user who edits them in a copy of the file sees the change
in VS Code and in DarkUI. The "darkui" section holds only what VS Code has no key for, such as Color_Status_Success_Background and Color_Overlay_Marquee.

Both files pin Color_Border_Subtle to the pane edge that they had before the theme resolver gave that token a rule (a theme file takes it from sideBar.border, editorGroup.border or panel.border, else mixes the text color into the sunken tone, and keeps 1.2:1 over the surface); the built-in Light and Black keep the edge they were drawn with, and the imported VS Code themes get the rule.

darkui-black-color-theme.json is a soft true-black dark theme designed for DarkUI. Every key it does not set comes from VS Code's
dark defaults through the theme resolver.

darkui-dark-color-theme.json and darkui-classic-color-theme.json are exports of the built-in Dark and Classic themes (VsCodeThemeWriter), not
sources; the editor* keys and the code colors of an export come from the default script theme of its kind (VS15 for Dark, Light Modern for
Classic). darkui-dark-original-color-theme.json is the Dark theme as it was before the refinement of its border and hover tokens.

The "darkui" section of a theme file can also hold "textRendering": "auto" (the default), "grayscale", "cleartype" or "aliased". It is not a token
and VS Code ignores it. The root styles of DarkUI.WPF (windows, popups, context menus, tool tips, the dock windows) set it as TextOptions on their
roots, and "aliased" also selects display text formatting, so a theme can render its text pixelated as Windows XP did. An invalid value is reported
as a ThemeIssue and renders as "auto".

Every file carries the code colors of its script theme, so the theme colors the script editors too: "tokenColors", "semanticTokenColors" and
"semanticHighlighting" are copied from Light Modern (Light) and from VS15 (Black, the default dark script theme), and the editor* keys of that
script theme are in "colors", except the ones that the chrome of the theme defines itself (Black keeps its true black editor.background).
The current line has no border and a faint veil. The test class VsCodeThemeWriterTests guards all of this.
