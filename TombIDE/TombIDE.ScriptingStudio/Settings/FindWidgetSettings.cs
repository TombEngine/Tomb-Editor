using System.Collections.Generic;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// What the find widget of the editors remembers for the user: the last search texts, the last replacement texts and the width that the user gave the widget.
/// </summary>
/// <remarks>
/// The values belong to the user and never to a project. They sit in the page <see cref="PageId"/>, which the Options window does not show, because a list of texts
/// is no choice that a person makes there.
/// </remarks>
public static class FindWidgetSettings
{
	/// <summary>
	/// Gets the page of the settings that the Options window leaves out.
	/// </summary>
	public static string PageId => "State";

	/// <summary>
	/// Gets the last search texts, the newest first.
	/// </summary>
	public static SettingDescriptor<string[]> SearchHistory { get; } = new(
		"find.searchHistory",
		"State/Find",
		defaultValue: [],
		new LocalizedText("~TombIDE.Settings.find.searchHistory.Title", "Recent searches"),
		new LocalizedText("~TombIDE.Settings.find.searchHistory.Description", "The last texts that the find widget searched for."),
		SettingScopes.User);

	/// <summary>
	/// Gets the last replacement texts, the newest first.
	/// </summary>
	public static SettingDescriptor<string[]> ReplaceHistory { get; } = new(
		"find.replaceHistory",
		"State/Find",
		defaultValue: [],
		new LocalizedText("~TombIDE.Settings.find.replaceHistory.Title", "Recent replacements"),
		new LocalizedText("~TombIDE.Settings.find.replaceHistory.Description", "The last texts that the find widget replaced with."),
		SettingScopes.User);

	/// <summary>
	/// Gets the width that the user gave the find widget, or zero while the widget has its narrowest width.
	/// </summary>
	public static SettingDescriptor<double> Width { get; } = new(
		"find.width",
		"State/Find",
		defaultValue: 0.0,
		new LocalizedText("~TombIDE.Settings.find.width.Title", "Width of the find widget"),
		new LocalizedText("~TombIDE.Settings.find.width.Description", "The width that the find widget of the editors had when it was last resized."),
		SettingScopes.User,
		editor: null,
		static value => value >= 0.0 && double.IsFinite(value) ? null : "The width is not negative.");

	/// <summary>
	/// Gets every setting of the find widget.
	/// </summary>
	public static IReadOnlyList<SettingDescriptor> All { get; } = [SearchHistory, ReplaceHistory, Width];
}
