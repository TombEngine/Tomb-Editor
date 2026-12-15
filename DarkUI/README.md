# DarkUI

DarkUI.WPF is the dark-themed control, theme and docking library of the Tomb Editor suite for WPF. Tomb Editor, WadTool, SoundTool and
TombIDE draw all of their chrome with it.

## DarkUI.WPF

`DarkUI.WPF` holds:

- the control templates and styles for the standard WPF controls, one template per control for every theme;
- a few generic controls (search box, badge, info bar, number box, color picker button, searchable combo box, section header, dialog footer, empty
  state) and attached properties such as `Status.Severity`;
- the AvalonDock dock theme with flyout sizing and floating-window helpers;
- the theme model: color tokens, the built-in themes Dark, Light, Black, Classic and Dark (Original), and a resolver that turns a Visual Studio Code
  color theme into a complete theme;
- the metrics (sizes and radii) as `Metric_*` resources, which are the same on every theme.

Use it from XAML with the one namespace `xmlns:darkUI="http://schemas.darkui.wpf/xaml"`. An application merges
`pack://application:,,,/DarkUI.WPF;component/Generic.xaml` and applies a theme through `ThemeManager`. The suite applications go through
`WPFInitializer` and `AppThemeService`, which also add the theme picker, user themes and the shared suite theme.

How the library is built and tested is described in `docs/darkui-wpf.md`. The color tokens are listed in
`DarkUI.WPF/Theming/darkui-token-table.md`, and the built-in theme files are in `DarkUI.WPF/Themes`.

## DarkUI.WPF.Demo

`DarkUI.WPF.Demo` is a small application that shows the controls of DarkUI.WPF in their states, with a button that switches between the Dark and the
Light theme. Run it to look at a control, or to check a change to a template by eye.

## WinForms DarkUI

`DarkUI/DarkUI` (the WinForms controls library) and `DarkUI/Example` (its sample application) are the WinForms fork of the original DarkUI by Robin
Perris, kept for now until the remaining WinForms code is gone. DarkUI.WPF does not use them; only the comparison page of the Demo does. The original is released under the MIT license,
and `DarkUI/LICENSE` stays in place.
