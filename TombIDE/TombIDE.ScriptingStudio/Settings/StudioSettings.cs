using System;
using System.Collections.Generic;
using System.Linq;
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
	/// <summary>The value of <see cref="CatalogItemsOpenIn"/> that shows every item of the Script Catalog in one preview tab, which the next item replaces.</summary>
	public const string CatalogOnePreviewTab = "preview";

	/// <summary>The value of <see cref="CatalogItemsOpenIn"/> that gives each item the user opens a tab of its own.</summary>
	public const string CatalogOwnTabs = "tabs";

	private static readonly string[] s_catalogOpenModes = [CatalogOnePreviewTab, CatalogOwnTabs];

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
	/// Where the items of the Script Catalog open: in one preview tab that the next item replaces (the default), or each item that the user opens in a tab of its own (the preview model
	/// of VS Code, which keeps a tab that was opened twice). A change applies to the next item that opens; tabs that are open stay as they are.
	/// </summary>
	public static SettingDescriptor<string> CatalogItemsOpenIn { get; } = new(
		"catalog.itemsOpenIn",
		"Documents",
		CatalogOnePreviewTab,
		new LocalizedText("~TombIDE.Settings.catalog.itemsOpenIn.Title", "Script catalog items open in"),
		new LocalizedText("~TombIDE.Settings.catalog.itemsOpenIn.Description", "One preview tab shows one item of the Script Catalog at a time, and the next item replaces it. Their own tabs shows an item you click or look up in a preview tab, and keeps the tab of an item you open with a double click, Enter or the menu, or with Keep Open on the tab, so the next item opens beside it."),
		SettingScopes.User,
		new SettingEditorHint.Choice(s_catalogOpenModes, [new LocalizedText("~TombIDE.Settings.catalog.itemsOpenIn.Choice.preview", "One preview tab"), new LocalizedText("~TombIDE.Settings.catalog.itemsOpenIn.Choice.tabs", "Their own tabs")]),
		static value => s_catalogOpenModes.Contains(value, StringComparer.Ordinal) ? null : "The items of the Script Catalog open in one preview tab or in their own tabs.");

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
	/// Gets every setting of the studio core, in the order of the Options window.
	/// </summary>
	public static IReadOnlyList<SettingDescriptor> All { get; } = [DocumentsAutoSave, CatalogItemsOpenIn, WorkbenchToolbarVisible, WorkbenchStatusBarVisible, BuildShowOutput];
}
