using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentHighlights;
using Nickelony.CodeKit.LanguageFeatures.DocumentHighlights;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The marks of the word at the caret for a language with no highlight provider of its own, which scan the text of the document only up to a size.
/// </summary>
/// <remarks>
/// The library provider runs the word pattern over the whole text after every pause of the caret (on a pool thread), so a very long script would keep a core busy at
/// each pause. Above <see cref="MaxTextLength"/> characters no word is marked, as the colours of the bracket pairs (<c>BracketPairColorizer</c>) stop at the same size. The
/// text itself is still read from the editor for the request: only the scan is skipped.
/// </remarks>
internal sealed class BoundedWordHighlightProvider : IDocumentHighlightProvider
{
	/// <summary>
	/// The longest text, in characters, whose words are marked; the size at which the bracket pairs stop being coloured.
	/// </summary>
	public const int MaxTextLength = 200_000;

	private readonly WordDocumentHighlightProvider _words;

	/// <summary>
	/// Initializes a new instance of the <see cref="BoundedWordHighlightProvider"/> class.
	/// </summary>
	/// <param name="wordPattern">The pattern of a word, or <see langword="null"/> for a run of letters, digits and underscores.</param>
	/// <param name="ignoreCase">Whether words that differ only in case are one word.</param>
	public BoundedWordHighlightProvider(Regex? wordPattern, bool ignoreCase)
		=> _words = new WordDocumentHighlightProvider(new WordDocumentHighlightOptions { WordPattern = wordPattern, IgnoreCase = ignoreCase });

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentHighlight>> GetDocumentHighlightsAsync(DocumentHighlightRequest request, CancellationToken cancellationToken = default)
		=> request is { DocumentText.Length: > MaxTextLength }
			? Task.FromResult<IReadOnlyList<DocumentHighlight>>([])
			: _words.GetDocumentHighlightsAsync(request, cancellationToken);
}
