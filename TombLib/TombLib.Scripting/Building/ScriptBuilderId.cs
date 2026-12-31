using System;

namespace TombLib.Scripting.Building;

/// <summary>
/// Identifies a script builder, for example <c>ngScripter</c>, <c>ngCenter</c>, <c>tr4Script</c> or <c>gameFlow3</c>.
/// </summary>
/// <remarks>
/// <para>
/// Identifiers compare ordinally and are case-sensitive. An engine profile names its builders by identifier and the builder registry resolves them.
/// </para>
/// <para>
/// Like <see cref="Languages.ScriptLanguageId"/> this is a sealed record class, so there is no usable
/// <see langword="default"/> value: an identifier always has a non-empty <see cref="Value"/>.
/// </para>
/// </remarks>
public sealed record ScriptBuilderId
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptBuilderId"/> class.
	/// </summary>
	/// <param name="value">The identifier text; it must not be empty or white space.</param>
	/// <exception cref="ArgumentException"><paramref name="value"/> is empty or white space.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
	public ScriptBuilderId(string value)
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
