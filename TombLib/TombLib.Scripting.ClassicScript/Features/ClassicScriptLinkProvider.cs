using Nickelony.CodeKit.LanguageFeatures.DocumentLinks;
using Nickelony.Toolkit.LocalPaths;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// Links each <c>#INCLUDE</c> line of a script to the file it opens, with the include path rules of the compiler.
/// </summary>
/// <remarks>
/// The link covers the file name of the line. When the file does not exist the link still points at the path beside
/// the including file, as the links of a Visual Studio Code language service do, and its tooltip (<see cref="ClassicScriptLabels.FileNotFoundTooltipFormat"/>) says that the file was not found; the
/// application that opens the link reports the failure, and the diagnostics of the compiler already mark the missing include. The TR4
/// dialect has no includes, so it has no links.
/// </remarks>
internal sealed class ClassicScriptLinkProvider : IDocumentLinkProvider
{
	private readonly ClassicScriptProjectContext _context;
	private readonly ClassicScriptLabels _labels;

	public ClassicScriptLinkProvider(ClassicScriptProjectContext context, ClassicScriptLabels? labels = null)
	{
		_context = context;
		_labels = labels ?? new ClassicScriptLabels();
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentLink>?> GetDocumentLinksAsync(DocumentLinkRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return Task.FromResult(GetDocumentLinks(request.DocumentUri, request.DocumentText));
	}

	/// <summary>
	/// Gets the links of a document.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <returns>The links, or <see langword="null"/> when the document is not a file of the project.</returns>
	public IReadOnlyList<DocumentLink>? GetDocumentLinks(DocumentUri documentUri, string text)
	{
		if (documentUri.LocalPath is not { } path || _context.GetDocument(documentUri, text) is not { } parsed)
			return null;

		IReadOnlyList<ClassicScriptDocumentLink> links = _context.GetLinks(parsed, path);
		var result = new List<DocumentLink>(links.Count);

		foreach (ClassicScriptDocumentLink link in links)
		{
			var range = parsed.GetRange(link.Range);

			if (range.IsEmpty)
				continue;

			result.Add(new DocumentLink(range, DocumentUri.FromLocalPath(link.TargetPath))
			{
				Tooltip = link.TargetExists ? link.TargetPath : string.Format(CultureInfo.CurrentCulture, _labels.FileNotFoundTooltipFormat, link.TargetPath)
			});
		}

		return result;
	}
}
