using TombLib.Scripting.ClassicScript.Resources;

namespace TombLib.Scripting.ClassicScript.Cleaning;

/// <summary>
/// The spacing that the ClassicScript formatter gives a script (plan phase 8, the <c>Tidy_*</c> options of the old studio): around the equals sign and the commas, and whether
/// runs of spaces are collapsed.
/// </summary>
/// <param name="SpaceBeforeEquals">Whether a space goes before <c>=</c>.</param>
/// <param name="SpaceAfterEquals">Whether a space goes after <c>=</c>.</param>
/// <param name="SpaceBeforeComma">Whether a space goes before each comma.</param>
/// <param name="SpaceAfterComma">Whether a space goes after each comma.</param>
/// <param name="CollapseMultipleSpaces">Whether several spaces in a row become one.</param>
public sealed record ClassicScriptFormatOptions(
	bool SpaceBeforeEquals = ClassicScriptConfigurationDefaults.SpaceBeforeEquals,
	bool SpaceAfterEquals = ClassicScriptConfigurationDefaults.SpaceAfterEquals,
	bool SpaceBeforeComma = ClassicScriptConfigurationDefaults.SpaceBeforeComma,
	bool SpaceAfterComma = ClassicScriptConfigurationDefaults.SpaceAfterComma,
	bool CollapseMultipleSpaces = ClassicScriptConfigurationDefaults.CollapseMultipleSpaces);
