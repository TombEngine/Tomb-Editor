using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.ClassicScript.Descriptions;

/// <summary>
/// Reads the help text of the commands, the sections, the constants and the OCBs from the reference data of NG_Scripter.NET.
/// </summary>
public sealed class ClassicScriptDescriptionCatalogService
{
	private readonly ClassicScriptReferenceSource _source;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptDescriptionCatalogService"/> class over the default reference source.
	/// </summary>
	public ClassicScriptDescriptionCatalogService()
		: this(ClassicScriptReferenceSource.Default)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptDescriptionCatalogService"/> class.
	/// </summary>
	/// <param name="source">The reference source of the binding.</param>
	public ClassicScriptDescriptionCatalogService(ClassicScriptReferenceSource source)
		=> _source = source;

	/// <summary>
	/// Gets the description of a mnemonic constant of <c>scripter_constants.txt</c>.
	/// </summary>
	/// <param name="keyword">The keyword to look up.</param>
	/// <returns>The description, or an empty string when the keyword is unknown or has no remark.</returns>
	public string GetMnemonicConstantDescription(string keyword)
	{
		ClassicScriptReference reference = _source.Reference;

		if (reference.TryGetConstant(keyword, out ReferenceConstant? constant) || reference.TryGetConstant(NormalizeKeyword(keyword), out constant))
			return constant.Description ?? string.Empty;

		return string.Empty;
	}

	/// <summary>
	/// Gets the description of an old command, a section or a topic of the classic help.
	/// </summary>
	/// <param name="keyword">The keyword to look up; a section is written with its brackets.</param>
	/// <returns>The description, or an empty string when the keyword is unknown.</returns>
	public string GetOldCommandDescription(string keyword)
	{
		ClassicScriptReference reference = _source.Reference;

		if (TryGetSectionDescription(reference, keyword) is { } sectionDescription)
			return sectionDescription;

		if (TryGetCommand(reference, keyword, out ReferenceCommand? command) && command.Kind == ReferenceCommandKind.Classic)
			return command.Description ?? string.Empty;

		return reference.Topics.FirstOrDefault(topic => topic.Kind == ReferenceCommandKind.Classic && IsSameName(topic.Name, keyword))?.Description ?? string.Empty;
	}

	/// <summary>
	/// Gets the description of a new command: an NG command or a directive.
	/// </summary>
	/// <param name="keyword">The keyword to look up.</param>
	/// <returns>The description, or an empty string when the keyword is unknown.</returns>
	public string GetNewCommandDescription(string keyword)
	{
		if (TryGetCommand(_source.Reference, keyword, out ReferenceCommand? command) && command.Kind != ReferenceCommandKind.Classic)
			return command.Description ?? string.Empty;

		return string.Empty;
	}

	/// <summary>
	/// Gets the description of an OCB.
	/// </summary>
	/// <param name="keyword">The keyword to look up; the name of the OCB entry, such as <c>_NEW Animating</c>.</param>
	/// <returns>The description, or an empty string when the keyword is unknown.</returns>
	public string GetOcbDescription(string keyword)
	{
		string normalized = NormalizeKeyword(keyword);

		foreach (ReferenceOcb ocb in _source.Reference.Ocbs)
		{
			if (IsSameName(ocb.Name, keyword) || NormalizeKeyword(ocb.Name).Equals(normalized, StringComparison.OrdinalIgnoreCase))
				return ocb.Description;
		}

		return string.Empty;
	}

	private static string? TryGetSectionDescription(ClassicScriptReference reference, string keyword)
	{
		if (!keyword.StartsWith('[') || !keyword.EndsWith(']'))
			return null;

		string name = keyword[1..^1];

		foreach (ReferenceSection section in reference.Sections)
		{
			if (IsSameName(section.Name, name))
				return section.Description ?? string.Empty;
		}

		return null;
	}

	private static bool TryGetCommand(ClassicScriptReference reference, string keyword, [NotNullWhen(true)] out ReferenceCommand? command)
		=> reference.TryGetCommand(keyword, out command) || reference.TryGetCommand(NormalizeKeyword(keyword), out command);

	private static bool IsSameName(string name, string keyword)
		=> name.Equals(keyword, StringComparison.OrdinalIgnoreCase);

	// A lookup also takes the key of the archive that the old help files were named after: leading underscores trimmed, spaces turned
	// into underscores and slashes removed, so the OCB entry '_NEW Animating' is also found as 'NEW_Animating'.
	private static string NormalizeKeyword(string keyword)
		=> keyword.TrimStart('_').Replace(" ", "_").Replace("/", string.Empty);
}
