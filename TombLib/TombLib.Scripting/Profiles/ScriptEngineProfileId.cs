using System;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// Identifies an engine profile, for example <c>tr4</c>, <c>trng</c>, <c>trx</c> or <c>ten</c>.
/// </summary>
/// <remarks>
/// <para>
/// Identifiers compare ordinally and are case-sensitive. They appear in the JSON engine profile files and in the project
/// override file, so an engine keeps its identifier stable.
/// </para>
/// <para>
/// Like <see cref="Languages.ScriptLanguageId"/> this is a sealed record class, so there is no usable
/// <see langword="default"/> value: an identifier always has a non-empty <see cref="Value"/>.
/// </para>
/// </remarks>
public sealed record ScriptEngineProfileId
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptEngineProfileId"/> class.
	/// </summary>
	/// <param name="value">The identifier text; it must not be empty or white space.</param>
	/// <exception cref="ArgumentException"><paramref name="value"/> is empty or white space.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
	public ScriptEngineProfileId(string value)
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
