These are the built-in Light and Black themes of DarkUI.WPF, as VS Code colour themes. Their resolved colours are the Light and
Black values of Theming/darkui-tokens.json; the test class BuiltInThemeValuesTests rewrites those values from these files
(set DARKUI_REGENERATE=1) and fails when they differ. Dark and Classic are not sourced from a theme file; their values are edited in the token table.

darkui-light-color-theme.json holds the colours of VS Code's Light Modern theme, unchanged (the "colors" of light_modern.json
merged over those of light_vs.json, its include chain). VS Code is copyright Microsoft Corporation and licensed under the MIT
License; see TombLib/TombLib.Scripting.Wpf/Themes/VSCode/LICENSE.txt.
Its "darkui" section (ignored by VS Code) darkens the error and warning text to 4.5:1 or more on the Light surfaces, gives the muted text
the grey of VS Code's own light default (#717171, because the descriptionForeground of Light Modern is the text colour, so muted text would
not be muted) and gives the plain button a visible border; the "colors" stay as they are in Light Modern, except the two current line keys (editor.lineHighlightBackground and
editor.lineHighlightBorder).

The status colours (the faces and frames of an input, a row or a button that reports a state) that VS Code has a key for are VS Code keys: Light takes the
defaults of VS Code (inputValidation.* and testing.iconPassed), Black sets them in "colors", so a user who edits them in a copy of the file sees the change
in VS Code and in DarkUI. The "darkui" section holds only what VS Code has no key for, such as Color_Status_Success_Background and Color_Overlay_Marquee.

darkui-black-color-theme.json is a soft true-black dark theme designed for DarkUI. Every key it does not set comes from VS Code's
dark defaults through the theme resolver.

darkui-dark-color-theme.json and darkui-classic-color-theme.json are exports of the built-in Dark and Classic themes (VsCodeThemeWriter), not
sources; the editor* keys and the code colours of an export come from the default script theme of its kind (VS15 for Dark, Light Modern for
Classic). darkui-dark-original-color-theme.json is the Dark theme as it was before the R7 refinement.

Every file carries the code colours of its script theme, so the theme colours the script editors too: "tokenColors", "semanticTokenColors" and
"semanticHighlighting" are copied from Light Modern (Light) and from VS15 (Black, the default dark script theme), and the editor* keys of that
script theme are in "colors", except the ones that the chrome of the theme defines itself (Black keeps its true black editor.background).
The current line has no border and a faint veil. The test class VsCodeThemeWriterTests guards all of this.
