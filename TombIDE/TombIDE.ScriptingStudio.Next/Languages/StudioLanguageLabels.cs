using System;
using TombLib.Scripting.ClassicScript;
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
	public const string FileNotFoundTooltipKey = "~TombIDE.Controls.ClassicScriptFileNotFoundTooltip";

	/// <summary>
	/// Creates the labels of the ClassicScript language.
	/// </summary>
	/// <param name="localization">The localization service.</param>
	/// <returns>The labels; a text that the string table lacks, or that is not usable as a format, keeps its English default.</returns>
	public static ClassicScriptLabels CreateClassicScript(ILocalizationService localization)
	{
		ArgumentNullException.ThrowIfNull(localization);

		// The localizer answers the last segment of a key it cannot find; a format without the placeholder is not a translation.
		string tooltip = localization[FileNotFoundTooltipKey];

		return tooltip.Contains("{0}", StringComparison.Ordinal)
			? new ClassicScriptLabels { FileNotFoundTooltipFormat = tooltip }
			: new ClassicScriptLabels();
	}
}
