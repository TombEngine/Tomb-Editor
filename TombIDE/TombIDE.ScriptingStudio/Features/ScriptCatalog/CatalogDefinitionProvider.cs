using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Answers the definition of an item that the language only describes (an IrisScript command or constant, which no file defines) with its entry of the Script Catalog,
/// and leaves every other definition to the provider of the language.
/// </summary>
/// <remarks>
/// <para>
/// The editor asks for the definition at an offset the same way for F12 and for a Ctrl+click, so both gestures show the same: the place the language finds (a define,
/// an included file, a definition of the server of Lua), else the entry of the catalog for the symbol of the hover. The entry is a location that names the link of the
/// catalog (<see cref="ReferenceDescriptionService.LinkScheme"/>), which the application opens in the reference split beside the code, the way a library definition
/// opens as a peek rather than as a file. A word the catalog has no entry for has no definition, and the editor stays as it was.
/// </para>
/// </remarks>
/// <param name="inner">The provider of the language, or <see langword="null"/> when it has none.</param>
/// <param name="hover">The hover provider of the language, which names the symbol at an offset.</param>
/// <param name="descriptions">The Script Catalog service, which finds the entry of a symbol.</param>
/// <param name="catalog">The Script Catalog, which is loaded before the first lookup.</param>
internal sealed class CatalogDefinitionProvider(IDefinitionProvider? inner, IHoverProvider hover, ReferenceDescriptionService descriptions, ScriptCatalogViewModel catalog) : IDefinitionProvider
{
	/// <inheritdoc/>
	public async Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
	{
		if (inner is not null && await inner.GetDefinitionAsync(request, cancellationToken).ConfigureAwait(true) is { } location)
			return location;

		if (request.SymbolOffset is not { } offset)
			return null;

		HoverInformation? information = await hover.GetHoverAsync(new HoverRequest(request.DocumentUri, request.DocumentText, offset), cancellationToken).ConfigureAwait(true);

		if (information is null || ReferenceDescriptionService.KeywordOf(information, string.Empty) is not { } keyword)
			return null;

		if (!catalog.IsLoaded)
			await catalog.LoadAsync().ConfigureAwait(true);

		if (descriptions.FindEntry(keyword) is null)
			return null;

		return DocumentUri.TryParse($"{ReferenceDescriptionService.LinkScheme}://lookup/{Uri.EscapeDataString(keyword)}", FileUriAuthorityPolicy.LocalOnly, out DocumentUri? entry)
			? new DefinitionLocation(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0)), entry)
			: null;
	}
}
