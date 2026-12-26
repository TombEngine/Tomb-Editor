using System;

namespace TombLib.Scripting.Integration;

/// <summary>
/// Identifies an engine script integration, which an engine profile selects by this identifier.
/// </summary>
/// <remarks>
/// <para>
/// Identifiers compare ordinally and are case-sensitive. The integration registry resolves the identifier that an engine profile names.
/// </para>
/// <para>
/// Like <see cref="Languages.ScriptLanguageId"/> this is a sealed record class, so there is no usable
/// <see langword="default"/> value: an identifier always has a non-empty <see cref="Value"/>.
/// </para>
/// </remarks>
public sealed record ScriptIntegrationId
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptIntegrationId"/> class.
	/// </summary>
	/// <param name="value">The identifier text; it must not be empty or white space.</param>
	/// <exception cref="ArgumentException"><paramref name="value"/> is empty or white space.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
	public ScriptIntegrationId(string value)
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
