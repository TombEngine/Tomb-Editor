using System;
using TombLib.Scripting.IrisScript;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages;

/// <summary>
/// Fills the labels records of the language libraries from the localization service (plan T3): a library has no localization service,
/// so the composition root translates the texts that the library produces itself.
/// </summary>
internal static class StudioLanguageLabels
{
	/// <summary>
	/// The key of the tooltip of a link to a missing <c>#INCLUDE</c> file.
	/// </summary>
	public const string FileNotFoundTooltipKey = "~TombIDE.Controls.IrisScriptFileNotFoundTooltip";

	/// <summary>
	/// The key of the description of an entry of the Variable Placeholders catalog.
	/// </summary>
	public const string VariablePlaceholderDescriptionKey = "~TombIDE.Controls.IrisScriptVariablePlaceholderDescription";

	/// <summary>
	/// Creates the labels of the IrisScript language.
	/// </summary>
	/// <param name="localization">The localization service.</param>
	/// <returns>The labels; a text that the string table lacks, or that is not usable as a format, keeps its English default.</returns>
	public static IrisScriptLabels CreateIrisScript(ILocalizationService localization)
	{
		ArgumentNullException.ThrowIfNull(localization);

		// The localizer answers the last segment of a key it cannot find; a format without its placeholders is not a translation.
		string tooltip = localization[FileNotFoundTooltipKey];
		string placeholder = localization[VariablePlaceholderDescriptionKey];
		var defaults = new IrisScriptLabels();

		return new IrisScriptLabels
		{
			FileNotFoundTooltipFormat = tooltip.Contains("{0}", StringComparison.Ordinal) ? tooltip : defaults.FileNotFoundTooltipFormat,
			VariablePlaceholderDescriptionFormat = placeholder.Contains("{0}", StringComparison.Ordinal) && placeholder.Contains("{1}", StringComparison.Ordinal)
				? placeholder
				: defaults.VariablePlaceholderDescriptionFormat
		};
	}
}
