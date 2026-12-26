using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentLinks;
using Nickelony.CodeKit.LanguageFeatures.DocumentLinks;
using Nickelony.CodeKit.LanguageFeatures.Wpf.DocumentLinks;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The document links of one editor: the ranges that open a file (an <c>#INCLUDE</c> line, a <c>require</c> path) are underlined,
/// and a Ctrl+click on one hands its target to the application.
/// </summary>
internal sealed class DocumentLinkFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly DocumentLinkController _controller;
	private readonly DocumentLinkColorizer _colorizer;

	public DocumentLinkFeature(
		TextEditor editor,
		IDocumentLinkProvider provider,
		DocumentUri documentUri,
		Func<DocumentUri, CancellationToken, Task<bool>>? openAsync,
		ILogger? logger)
	{
		_editor = editor;

		DocumentLinkColorizer? colorizer = null;

		_controller = DocumentLinkControllerFactory.Create(
			editor.TextArea,
			documentUri,
			provider,
			tryOpenAsync: openAsync ?? NotOpened,
			configureColorizer: created => colorizer = created,
			logger: logger);

		// The factory runs the callback exactly once, synchronously, before Create returns, so the colorizer is set; the compiler cannot see through the closure.
		_colorizer = colorizer!;
	}

	/// <summary>
	/// Gets the links that are underlined now.
	/// </summary>
	public IReadOnlyList<DocumentLink> Links => _colorizer.Links;

	/// <summary>
	/// Opens the link under the caret.
	/// </summary>
	/// <returns><see langword="true"/> when a link was under the caret and was opened.</returns>
	public async Task<bool> OpenAtCaretAsync()
		=> _colorizer.FindAt(_editor.CaretOffset) is { } link && await _controller.OpenAsync(link).ConfigureAwait(true);

	/// <inheritdoc/>
	public void Dispose()
		=> _controller.Dispose();

	private static Task<bool> NotOpened(DocumentUri target, CancellationToken cancellationToken)
		=> Task.FromResult(false);
}
