using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Hover;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Hover;
using Nickelony.CodeKit.Markdown;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The hover popup of one editor: the hover of the language and the diagnostic under the pointer, as one Markdown document,
/// with the quick fixes of the diagnostic.
/// </summary>
internal sealed class HoverFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly DocumentUri _documentUri;
	private readonly IHoverProvider? _provider;
	private readonly ILogger? _logger;
	private readonly ScriptEditorPresentation _presentation;
	private readonly Func<DefinitionLocation, CancellationToken, Task<bool>>? _navigateAsync;
	private readonly Func<int, Diagnostic?> _findDiagnostic;
	private readonly HoverPresenter _presenter;
	private readonly HoverController _controller;

	private CancellationTokenSource? _caretRequest;

	public HoverFeature(
		TextEditor editor,
		IHoverProvider? provider,
		DocumentUri documentUri,
		Func<int, Diagnostic?> findDiagnostic,
		ScriptEditorPresentation presentation,
		ScriptEditorSettings settings,
		ScriptEditorServices services,
		HoverQuickFixHooks? quickFixes)
	{
		_editor = editor;
		_documentUri = documentUri;
		_provider = provider;
		_logger = services.Logger;
		_findDiagnostic = findDiagnostic;
		_presentation = presentation;
		_navigateAsync = services.NavigateToLocationAsync;

		_presenter = new HoverPresenter(
			editor.TextArea,
			BuildContent,
			new HoverPresentationOptions { KeepOpenOverPopup = true, QuickFixLabel = services.Labels.QuickFix },
			quickFixes);

		HoverPointerOptions? pointer = settings.HoverDelay is { } delay ? new HoverPointerOptions { RestDelay = delay } : null;

		_controller = HoverControllerFactory.Create(
			editor.TextArea,
			provider,

			new HoverControllerHooks
			{
				// The diagnostic travels with the decision, so the controller can show it when the provider has no hover for the offset.
				BuildDecision = offset => HoverDecision.ForOffset(offset, _findDiagnostic(offset)),
				BuildRequest = provider is null ? null : offset => new HoverRequest(documentUri, editor.Text, offset),
				ShowHover = _presenter.Show
			},

			pointer,
			services.Logger);
	}

	/// <summary>
	/// Gets a value indicating whether the popup is open.
	/// </summary>
	public bool IsOpen => _presenter.IsOpen;

	/// <summary>
	/// Asks the provider for the hover at the caret and shows it with the diagnostic there, so the hover is reachable from the
	/// keyboard as well as from the pointer.
	/// </summary>
	/// <returns><see langword="true"/> when a hover or a diagnostic was shown.</returns>
	public async Task<bool> ShowAtCaretAsync()
	{
		_caretRequest?.Cancel();
		_caretRequest?.Dispose();

		CancellationTokenSource request = new();

		_caretRequest = request;

		int offset = _editor.CaretOffset;
		Diagnostic? diagnostic = _findDiagnostic(offset);
		HoverInformation? information = null;

		if (_provider is not null)
		{
			try
			{
				information = await _provider.GetHoverAsync(new HoverRequest(_documentUri, _editor.Text, offset), request.Token).ConfigureAwait(true);
			}
			catch (OperationCanceledException)
			{
				return false;
			}
			catch (Exception exception)
			{
				_logger?.LogWarning(exception, "The hover request of {Document} failed.", _documentUri);
			}
		}

		// A newer request, a disposal or a caret that moved on while the provider answered makes this answer stale.
		if (request.IsCancellationRequested || offset != _editor.CaretOffset)
			return false;

		if (information is null && diagnostic is null)
		{
			_presenter.Hide();

			return false;
		}

		_presenter.Show(information, diagnostic, offset);

		return _presenter.IsOpen;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_caretRequest?.Cancel();
		_caretRequest?.Dispose();
		_controller.Dispose();
		_presenter.Dispose();
	}

	// The hover and the diagnostic under the pointer render as one document, the diagnostic last, as editors commonly show them.
	internal UIElement BuildContent(HoverInformation? information, Diagnostic? diagnostic)
	{
		List<string> parts = [];

		if (information is not null)
			parts.Add(information.Content.Value);

		if (diagnostic is not null)
			parts.Add(DiagnosticHoverOperations.BuildMarkdown(diagnostic));

		return _presentation.RenderMarkdown(string.Join("\n\n", parts), diagnostic is null ? null : CreateLinkOptions(diagnostic));
	}

	// The related places of a diagnostic are links of their own scheme, which the renderer lists as openable so that a click reaches the callback.
	private MarkdownRenderOptions CreateLinkOptions(Diagnostic diagnostic)
	{
		return new MarkdownRenderOptions
		{
			SupportedHyperlinkSchemes = new HashSet<string>(MarkdownRenderOptions.Default.SupportedHyperlinkSchemes)
			{
				DiagnosticHoverOperations.RelatedInformationScheme
			},

			OpenHyperlink = link => OpenRelatedInformation(diagnostic, link),
			OpenExternalUri = OpenInBrowser
		};
	}

	private bool OpenRelatedInformation(Diagnostic diagnostic, Uri link)
	{
		if (!DiagnosticHoverOperations.TryGetRelatedInformation(diagnostic, link, out DiagnosticRelatedInformation? related))
			return false;

		_presenter.Hide();

		return _editor.GetCodeEditor().NavigateToRelatedInformation(
			_documentUri,
			related,

			navigateToOtherDocument: other =>
			{
				if (_navigateAsync is null)
					return false;

				_ = _navigateAsync(new DefinitionLocation(other.Range, other.DocumentUri), CancellationToken.None);

				return true;
			});
	}

	private static bool OpenInBrowser(Uri link)
	{
		_ = Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true });

		return true;
	}
}
