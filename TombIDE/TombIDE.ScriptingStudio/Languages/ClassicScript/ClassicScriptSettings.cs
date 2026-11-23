using System.Collections.Generic;
using TombLib.Scripting.ClassicScript.Cleaning;
using TombLib.Scripting.ClassicScript.Resources;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript;

/// <summary>
/// The settings of the ClassicScript module (plan T13, T36, T43), declared once; the module registers them while a ClassicScript binding is active.
/// </summary>
/// <remarks>
/// The ids follow the convention <c>&lt;language&gt;.&lt;name&gt;</c>. Build on save is <c>&lt;language&gt;.build.onSave</c> for every language that offers it: the build
/// on save service looks the setting of the language of the saved file up by that id, so it names no language.
/// </remarks>
public static class ClassicScriptSettings
{
	/// <summary>
	/// Draws a thin line above each section header (parity inventory section 5). On by default.
	/// </summary>
	public static SettingDescriptor<bool> SectionSeparators { get; } = new(
		"classicScript.sectionSeparators",
		"ClassicScript",
		defaultValue: true,
		new LocalizedText("~TombIDE.Settings.classicScript.sectionSeparators.Title", "Show section separators"),
		new LocalizedText("~TombIDE.Settings.classicScript.sectionSeparators.Description", "Draws a thin line above each [Section] header."));

	/// <summary>
	/// Builds after a script file is saved by the user. Off until the owner has signed off the NG_Scripter.NET parity (T13); it has no effect while the build
	/// uses NG_Center.
	/// </summary>
	public static SettingDescriptor<bool> BuildOnSave { get; } = new(
		"classicScript.build.onSave",
		"ClassicScript",
		defaultValue: false,
		new LocalizedText("~TombIDE.Settings.classicScript.build.onSave.Title", "Build when a script file is saved"),
		new LocalizedText("~TombIDE.Settings.classicScript.build.onSave.Description", "Builds the script after you save a script, include or language file, without taking the focus. Not available while the build uses NG_Center."),
		SettingScopes.User | SettingScopes.Project);

	/// <summary>
	/// The temporary option that builds with the old NG_Center compiler instead of NG_Scripter.NET (T13). Removed after the parity sign-off.
	/// </summary>
	public static SettingDescriptor<bool> UseNgCenter { get; } = new(
		"classicScript.build.useNgCenter",
		"ClassicScript",
		defaultValue: false,
		new LocalizedText("~TombIDE.Settings.classicScript.build.useNgCenter.Title", "Build with NG_Center (old compiler)"),
		new LocalizedText("~TombIDE.Settings.classicScript.build.useNgCenter.Description", "Builds with the old NG_Center compiler instead of NG_Scripter.NET. The errors shown while you type still come from NG_Scripter.NET. Build on save is off while this is selected."));

	/// <summary>
	/// The "Use New #INCLUDE Method" flag of NG_Center. It applies to NG_Center only.
	/// </summary>
	public static SettingDescriptor<bool> UseNewIncludeMethod { get; } = new(
		"classicScript.build.useNewIncludeMethod",
		"ClassicScript",
		defaultValue: false,
		new LocalizedText("~TombIDE.Settings.classicScript.build.useNewIncludeMethod.Title", "Use the new #INCLUDE method (NG_Center only)"),
		new LocalizedText("~TombIDE.Settings.classicScript.build.useNewIncludeMethod.Description", "Expands the #INCLUDE lines of Script.txt before NG_Center compiles. It has no effect with NG_Scripter.NET."));

	/// <summary>
	/// Gets every setting of the module, in the order of its page.
	/// </summary>
	public static SettingDescriptor<bool> SpaceBeforeEquals { get; } = Format("spaceBeforeEquals", ClassicScriptConfigurationDefaults.SpaceBeforeEquals, "Space before =", "Puts a space before the equals sign when a script is reindented.");

	public static SettingDescriptor<bool> SpaceAfterEquals { get; } = Format("spaceAfterEquals", ClassicScriptConfigurationDefaults.SpaceAfterEquals, "Space after =", "Puts a space after the equals sign when a script is reindented.");

	public static SettingDescriptor<bool> SpaceBeforeComma { get; } = Format("spaceBeforeComma", ClassicScriptConfigurationDefaults.SpaceBeforeComma, "Space before commas", "Puts a space before each comma when a script is reindented.");

	public static SettingDescriptor<bool> SpaceAfterComma { get; } = Format("spaceAfterComma", ClassicScriptConfigurationDefaults.SpaceAfterComma, "Space after commas", "Puts a space after each comma when a script is reindented.");

	public static SettingDescriptor<bool> CollapseSpaces { get; } = Format("collapseSpaces", ClassicScriptConfigurationDefaults.CollapseMultipleSpaces, "Reduce the amount of spaces", "Turns several spaces in a row into one when a script is reindented.");

	public static IReadOnlyList<SettingDescriptor> All { get; } = [SectionSeparators, BuildOnSave, UseNgCenter, UseNewIncludeMethod, SpaceBeforeEquals, SpaceAfterEquals, SpaceBeforeComma, SpaceAfterComma, CollapseSpaces];

	/// <summary>
	/// Reads the spacing that the formatter gives a script from the settings.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <returns>The options of the formatter.</returns>
	public static ClassicScriptFormatOptions ReadFormatOptions(ISettings settings)
		=> new(settings.Get(SpaceBeforeEquals), settings.Get(SpaceAfterEquals), settings.Get(SpaceBeforeComma), settings.Get(SpaceAfterComma), settings.Get(CollapseSpaces));

	private static SettingDescriptor<bool> Format(string name, bool defaultValue, string title, string description)
		=> new("classicScript.format." + name, "ClassicScript/Formatting", defaultValue, new LocalizedText("~TombIDE.Settings.classicScript.format." + name + ".Title", title), new LocalizedText("~TombIDE.Settings.classicScript.format." + name + ".Description", description), SettingScopes.UserAndProject);
}
