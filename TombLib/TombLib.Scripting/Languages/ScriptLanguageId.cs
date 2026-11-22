using System;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Identifies a script language, for example <c>classicScript</c>, <c>gameFlow</c>, <c>trx</c> or <c>lua</c>.
/// </summary>
/// <remarks>
/// Identifiers compare ordinally and are case-sensitive. They appear in the JSON engine profiles, so a language
/// keeps its identifier stable.
/// </remarks>
public readonly record struct ScriptLanguageId
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptLanguageId"/> struct.
	/// </summary>
	/// <param name="value">The identifier text; it must not be empty or white space.</param>
	/// <exception cref="ArgumentException"><paramref name="value"/> is empty or white space.</exception>
	public ScriptLanguageId(string value)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(value);

		Value = value;
	}

	/// <summary>
	/// Gets the identifier text.
	/// </summary>
	public string Value { get; }

	/// <inheritdoc/>
	public override string ToString() => Value;
}
