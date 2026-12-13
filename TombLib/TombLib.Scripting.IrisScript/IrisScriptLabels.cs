using System;

namespace TombLib.Scripting.IrisScript;

/// <summary>
/// The user-visible texts that <see cref="IrisScriptLanguage"/> produces itself, with English defaults.
/// </summary>
/// <remarks>
/// A language library has no localization service, so the application fills this record from its own (the same pattern as the labels
/// records of the Nickelony controls) and passes it to <see cref="IrisScriptLanguage"/>. Compiler diagnostics keep the invariant
/// English of IrisScript.
/// </remarks>
public sealed record IrisScriptLabels
{
	private string _fileNotFoundTooltipFormat = "{0} (file not found)";
	private string _variablePlaceholderDescriptionFormat = "Variable placeholder {0}. Its code is {1}: a script writes the code where it uses the placeholder.";

	/// <summary>
	/// Gets the format of the tooltip of a link to an <c>#INCLUDE</c> file that does not exist; <c>{0}</c> is the path of the file.
	/// </summary>
	/// <exception cref="ArgumentException">The value has no <c>{0}</c> placeholder.</exception>
	public string FileNotFoundTooltipFormat
	{
		get => _fileNotFoundTooltipFormat;
		init
		{
			ArgumentException.ThrowIfNullOrWhiteSpace(value);

			if (!value.Contains("{0}", StringComparison.Ordinal))
				throw new ArgumentException("The format needs the {0} placeholder for the path.", nameof(value));

			_fileNotFoundTooltipFormat = value;
		}
	}

	/// <summary>
	/// Gets the format of the description of an entry of the Variable Placeholders catalog; <c>{0}</c> is the text of the placeholder and <c>{1}</c> its code.
	/// </summary>
	/// <exception cref="ArgumentException">The value lacks the <c>{0}</c> or the <c>{1}</c> placeholder.</exception>
	public string VariablePlaceholderDescriptionFormat
	{
		get => _variablePlaceholderDescriptionFormat;
		init
		{
			ArgumentException.ThrowIfNullOrWhiteSpace(value);

			if (!value.Contains("{0}", StringComparison.Ordinal) || !value.Contains("{1}", StringComparison.Ordinal))
				throw new ArgumentException("The format needs the {0} placeholder for the text and the {1} placeholder for the code.", nameof(value));

			_variablePlaceholderDescriptionFormat = value;
		}
	}
}
