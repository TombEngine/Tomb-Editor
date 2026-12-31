using IrisScript.LanguageService;
using Nickelony.CodeKit.LanguageFeatures.DocumentLinks;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.IrisScript.Features;

/// <summary>
/// Links each <c>#INCLUDE</c> line of a script to the file it opens, with the include path rules of the compiler.
/// </summary>
/// <remarks>
/// The link covers the file name of the line. When the file does not exist the link still points at the path beside
/// the including file, as the links of a Visual Studio Code language service do, and its tooltip (<see cref="IrisScriptLabels.FileNotFoundTooltipFormat"/>) says that the file was not found; the
/// application that opens the link reports the failure, and the diagnostics of the compiler already mark the missing include. The TR4
/// dialect has no includes, so it has no links.
/// </remarks>
internal sealed class IrisScriptLinkProvider : IDocumentLinkProvider
{
	private readonly IrisScriptProjectContext _context;
	private readonly IrisScriptLabels _labels;

	public IrisScriptLinkProvider(IrisScriptProjectContext context, IrisScriptLabels? labels = null)
	{
		_context = context;
		_labels = labels ?? new IrisScriptLabels();
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentLink>?> GetDocumentLinksAsync(DocumentLinkRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		// The context reads the files of the project and parses them: on the pool, not on the UI thread that asks.
		return Task.Run(() => GetDocumentLinks(request.DocumentUri, request.DocumentText, cancellationToken), cancellationToken);
	}

	/// <summary>
	/// Gets the links of a document.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <param name="cancellationToken">A token that ends the work between its steps (a request that a newer one replaced).</param>
	/// <returns>The links, or <see langword="null"/> when the document is not a file of the project.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	public IReadOnlyList<DocumentLink>? GetDocumentLinks(DocumentUri documentUri, string text, CancellationToken cancellationToken = default)
	{
		if (documentUri.LocalPath is not { } path || _context.GetDocument(documentUri, text) is not { } parsed)
			return null;

		// The parse is done and the link targets are resolved against the disk next: a request that was replaced meanwhile stops here.
		cancellationToken.ThrowIfCancellationRequested();

		IReadOnlyList<IrisScriptDocumentLink> links = _context.GetLinks(parsed, path);
		var result = new List<DocumentLink>(links.Count);

		foreach (IrisScriptDocumentLink link in links)
		{
			cancellationToken.ThrowIfCancellationRequested();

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
