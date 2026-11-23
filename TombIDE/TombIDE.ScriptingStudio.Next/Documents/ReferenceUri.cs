using Nickelony.Toolkit.LocalPaths;
using System;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The URI of a reference tab: <c>reference:&lt;catalog&gt;/&lt;key&gt;</c>, both parts percent-encoded (plan 2.6). A <see cref="DocumentUri"/> keeps a
/// URI that is not a file as opaque text and refuses spaces, backslashes and control characters, so the parts are encoded.
/// </summary>
internal static class ReferenceUri
{
	/// <summary>The scheme of a reference URI.</summary>
	public const string Scheme = "reference";

	/// <summary>
	/// Makes the URI of a reference.
	/// </summary>
	/// <param name="catalog">The catalog the reference is in, such as <c>Mnemonic Constants</c>.</param>
	/// <param name="key">The key in the catalog, such as the name of a constant.</param>
	/// <returns>The URI.</returns>
	public static DocumentUri Create(string catalog, string key)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(catalog);
		ArgumentException.ThrowIfNullOrWhiteSpace(key);

		string text = $"{Scheme}:{Uri.EscapeDataString(catalog)}/{Uri.EscapeDataString(key)}";

		return DocumentUri.TryParse(text, FileUriAuthorityPolicy.LocalOnly, out DocumentUri? uri)
			? uri
			: throw new ArgumentException($"'{catalog}/{key}' cannot be made into a reference URI.", nameof(key));
	}

	/// <summary>
	/// Tells whether a URI is a reference URI.
	/// </summary>
	/// <param name="uri">The URI.</param>
	/// <returns><see langword="true"/> for a reference.</returns>
	public static bool IsReference(DocumentUri uri)
		=> uri.ToString().StartsWith(Scheme + ":", StringComparison.Ordinal);
}
