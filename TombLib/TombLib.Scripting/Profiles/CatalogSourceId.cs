using System;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// Identifies a Script Catalog source reader, which turns the data of one catalog into rows.
/// </summary>
/// <remarks>
/// <para>
/// Identifiers compare ordinally and are case-sensitive. An engine profile names its catalog sources by identifier and
/// the catalog loader resolves the reader.
/// </para>
/// <para>
/// Like <see cref="Languages.ScriptLanguageId"/> this is a sealed record class, so there is no usable
/// <see langword="default"/> value: an identifier always has a non-empty <see cref="Value"/>.
/// </para>
/// </remarks>
public sealed record CatalogSourceId
{
	/// <summary>
	/// Initializes a new instance of the <see cref="CatalogSourceId"/> class.
	/// </summary>
	/// <param name="value">The identifier text; it must not be empty or white space.</param>
	/// <exception cref="ArgumentException"><paramref name="value"/> is empty or white space.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
	public CatalogSourceId(string value)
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
