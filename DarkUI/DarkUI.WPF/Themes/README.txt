These are the built-in Light and Black themes of DarkUI.WPF, as VS Code colour themes. Their resolved colours are the Light and
Black values of Theming/darkui-tokens.json; the test class BuiltInThemeValuesTests rewrites those values from these files
(set DARKUI_REGENERATE=1) and fails when they differ. Dark and Classic are not sourced from a theme file; their values are edited in the token table.

darkui-light-color-theme.json holds the colours of VS Code's Light Modern theme, unchanged (the "colors" of light_modern.json
merged over those of light_vs.json, its include chain). VS Code is copyright Microsoft Corporation and licensed under the MIT
License; see TombLib/TombLib.Scripting.Wpf/Themes/VSCode/LICENSE.txt.
Its "darkui" section (ignored by VS Code) darkens the error and warning text to 4.5:1 or more on the Light surfaces and gives the
plain button a visible border; the "colors" stay as they are in Light Modern.

darkui-black-color-theme.json is a soft true-black dark theme designed for DarkUI. Every key it does not set comes from VS Code's
dark defaults through the theme resolver.

darkui-dark-color-theme.json is the export of the built-in Dark theme (VsCodeThemeWriter), not a source.
