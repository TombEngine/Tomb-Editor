using System;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Identifies a script language, for example <c>classicScript</c>, <c>gameFlow</c>, <c>trx</c> or <c>lua</c>.
/// </summary>
/// <remarks>
/// <para>
/// Identifiers compare ordinally and are case-sensitive. They appear in the JSON engine profiles, so a language
/// keeps its identifier stable.
/// </para>
/// <para>
/// This is a sealed record class, not a struct, so there is no usable <see langword="default"/> value: an identifier
/// always has a non-empty <see cref="Value"/>, and a missing identifier is <see langword="null"/>, which the nullable
/// annotations track. The same shape is used by every identifier of the scripting libraries.
/// </para>
/// </remarks>
public sealed record ScriptLanguageId
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptLanguageId"/> class.
	/// </summary>
	/// <param name="value">The identifier text; it must not be empty or white space.</param>
	/// <exception cref="ArgumentException"><paramref name="value"/> is empty or white space.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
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
