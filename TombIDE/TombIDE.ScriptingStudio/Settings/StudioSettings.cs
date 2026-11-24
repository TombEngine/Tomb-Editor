using System.Collections.Generic;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The settings of the studio core (plan T43): the declarations, once, with the text the Options window shows.
/// </summary>
/// <remarks>
/// Modules and languages declare their own settings and register them with the <see cref="ISettingsRegistry"/> while they are bound. The
/// Options window of phase 8 is generated from the registry, so adding a setting here adds it to the window.
/// </remarks>
public static class StudioSettings
{
	/// <summary>
	/// Saving files without being asked (plan T36). Off by default, as in the old studio, which only wrote backup sidecars. It never triggers build on save.
	/// </summary>
	public static SettingDescriptor<bool> DocumentsAutoSave { get; } = new(
		"documents.autoSave",
		"Documents",
		defaultValue: false,
		new LocalizedText("~TombIDE.Settings.documents.autoSave.Title", "Save files automatically"),
		new LocalizedText("~TombIDE.Settings.documents.autoSave.Description", "Saves a changed file shortly after you stop typing and when the window loses the focus. It never starts a build on save."));

	/// <summary>
	/// Whether the toolbar row is shown under the menu (plan T8). On by default.
	/// </summary>
	public static SettingDescriptor<bool> WorkbenchToolbarVisible { get; } = new(
		"workbench.toolbar.visible",
		"Workbench",
		defaultValue: true,
		new LocalizedText("~TombIDE.Settings.workbench.toolbar.visible.Title", "Show the toolbar"),
		new LocalizedText("~TombIDE.Settings.workbench.toolbar.visible.Description", "Shows the toolbar row under the menu. View > Toolbar changes it too."));

	/// <summary>
	/// Whether the status bar is shown under the docked content (the Status Strip of the WinForms View menu). On by default.
	/// </summary>
	public static SettingDescriptor<bool> WorkbenchStatusBarVisible { get; } = new(
		"workbench.statusBar.visible",
		"Workbench",
		defaultValue: true,
		new LocalizedText("~TombIDE.Settings.workbench.statusBar.visible.Title", "Show the status bar"),
		new LocalizedText("~TombIDE.Settings.workbench.statusBar.visible.Description", "Shows the status bar at the bottom of the window. View > Status Bar changes it too."));

	/// <summary>
	/// Whether the Compiler Output is shown after every build, as the option Show Logs After Build of WinForms did (on by default). A build that failed shows it whatever this says.
	/// </summary>
	public static SettingDescriptor<bool> BuildShowOutput { get; } = new(
		"build.showOutput",
		"Build",
		defaultValue: true,
		new LocalizedText("~TombIDE.Settings.build.showOutput.Title", "Show the output after a build"),
		new LocalizedText("~TombIDE.Settings.build.showOutput.Description", "Shows the Compiler Output pane after every build. A build that failed always shows it."));

	/// <summary>
	/// Gets the colour theme of the editors: the id of a theme, or an empty text for the default of the palette (a dark theme on the dark palettes, a light one on the light ones).
	/// The Options window sets it on its own page of themes, not as a text box.
	/// </summary>
	public static SettingDescriptor<string> EditorTheme { get; } = new(
		"editor.theme",
		"Editor/Theme",
		defaultValue: string.Empty,
		new LocalizedText("~TombIDE.Settings.editor.theme.Title", "Colour theme"),
		new LocalizedText("~TombIDE.Settings.editor.theme.Description", "The colours of the text of the script editors. Empty takes the theme that goes with the palette of the window."));

	/// <summary>
	/// Gets every setting of the studio core, in the order of the Options window.
	/// </summary>
	public static IReadOnlyList<SettingDescriptor> All { get; } = [DocumentsAutoSave, WorkbenchToolbarVisible, WorkbenchStatusBarVisible, BuildShowOutput, EditorTheme];
}
