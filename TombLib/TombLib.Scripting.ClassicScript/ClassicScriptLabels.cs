using System;

namespace TombLib.Scripting.ClassicScript;

/// <summary>
/// The user-visible texts that <see cref="ClassicScriptLanguage"/> produces itself, with English defaults.
/// </summary>
/// <remarks>
/// A language library has no localization service, so the application fills this record from its own (the same pattern as the labels
/// records of the Nickelony controls) and passes it to <see cref="ClassicScriptLanguage"/>. Compiler diagnostics keep the invariant
/// English of NG_Scripter.NET.
/// </remarks>
public sealed record ClassicScriptLabels
{
	private string _fileNotFoundTooltipFormat = "{0} (file not found)";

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
}
