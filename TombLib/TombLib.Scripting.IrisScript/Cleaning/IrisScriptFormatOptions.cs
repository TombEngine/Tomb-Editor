using TombLib.Scripting.IrisScript.Resources;

namespace TombLib.Scripting.IrisScript.Cleaning;

/// <summary>
/// The spacing that the IrisScript formatter gives a script (plan phase 8, the <c>Tidy_*</c> options of the old studio): around the equals sign and the commas, and whether
/// runs of spaces are collapsed.
/// </summary>
/// <param name="SpaceBeforeEquals">Whether a space goes before <c>=</c>.</param>
/// <param name="SpaceAfterEquals">Whether a space goes after <c>=</c>.</param>
/// <param name="SpaceBeforeComma">Whether a space goes before each comma.</param>
/// <param name="SpaceAfterComma">Whether a space goes after each comma.</param>
/// <param name="CollapseMultipleSpaces">Whether several spaces in a row become one.</param>
public sealed record IrisScriptFormatOptions(
	bool SpaceBeforeEquals = IrisScriptConfigurationDefaults.SpaceBeforeEquals,
	bool SpaceAfterEquals = IrisScriptConfigurationDefaults.SpaceAfterEquals,
	bool SpaceBeforeComma = IrisScriptConfigurationDefaults.SpaceBeforeComma,
	bool SpaceAfterComma = IrisScriptConfigurationDefaults.SpaceAfterComma,
	bool CollapseMultipleSpaces = IrisScriptConfigurationDefaults.CollapseMultipleSpaces);
