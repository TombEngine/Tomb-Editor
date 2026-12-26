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
using System.Windows.Controls;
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
	private readonly Func<DocumentUri, HoverInformation, ScriptHoverLink?>? _createLink;
	private readonly Func<Uri, CancellationToken, Task<bool>>? _openLinkAsync;
	private readonly Func<int, Diagnostic?> _findDiagnostic;
	private readonly Func<NavigationFeature> _navigation;
	private readonly Func<ScriptHoverAction, string?>? _getShortcut;
	private readonly Func<DocumentUri, int, CancellationToken, Task>? _findReferencesAtAsync;
	private readonly HoverPresenter _presenter;

	private readonly HoverController _controller;
	private TimeSpan? _restDelay;
	private CancellationTokenSource? _caretRequest;
	private bool? _lastShowHadContent;

	// The offset that the popup on show addresses (the pointer, or the caret for a request of the keyboard), which the links of the card act on.
	private int? _hoveredOffset;

	public HoverFeature(
		TextEditor editor,
		IHoverProvider? provider,
		DocumentUri documentUri,
		Func<int, Diagnostic?> findDiagnostic,
		Func<NavigationFeature> navigation,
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
		_navigation = navigation;
		_presentation = presentation;
		_navigateAsync = services.NavigateToLocationAsync;
		_createLink = services.CreateHoverLink;
		_openLinkAsync = services.OpenHoverLinkAsync;
		_getShortcut = services.GetHoverActionShortcut;
		_findReferencesAtAsync = services.FindReferencesAtAsync;

		_presenter = new HoverPresenter(
			editor.TextArea,
			BuildContent,
			new HoverPresentationOptions { KeepOpenOverPopup = true, QuickFixLabel = services.Labels.QuickFix },
			quickFixes);

		_restDelay = settings.HoverDelay;
		_controller = CreateController(_restDelay);
	}

	/// <summary>
	/// Gets a value indicating whether the popup is open.
	/// </summary>
	public bool IsOpen => _presenter.IsOpen;

	/// <summary>
	/// Gets how long the pointer rests before the popup shows, or <see langword="null"/> for the library default.
	/// </summary>
	internal TimeSpan? RestDelay => _restDelay;

	/// <summary>
	/// Gets the controller that watches the pointer; a new rest delay is assigned to it and keeps it.
	/// </summary>
	internal HoverController PointerController => _controller;

	/// <summary>
	/// Applies the settings that the hover follows: how long the pointer rests before the popup shows, which the controller takes while it lives.
	/// </summary>
	/// <param name="settings">The settings to apply.</param>
	public void Apply(ScriptEditorSettings settings)
	{
		if (settings.HoverDelay == _restDelay)
			return;

		_restDelay = settings.HoverDelay;
		_controller.RestDelay = _restDelay ?? HoverPointerOptions.Default.RestDelay;
	}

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

		_lastShowHadContent = null;

		try
		{
			// The controller runs the decision, the request and the fallback of the pointer for the offset of the caret, and drops an answer that a newer request,
			// a change of the text or a disposal made stale.
			await _controller.RequestAsync(_editor.CaretOffset, request.Token).ConfigureAwait(true);
		}
		catch (OperationCanceledException)
		{
			return false;
		}

		if (request.IsCancellationRequested || _lastShowHadContent is null)
			return false;

		// The popup of the pointer closes after a grace period, but a command of the user that found nothing closes what was open at once.
		if (_lastShowHadContent == false)
		{
			_presenter.Hide();

			return false;
		}

		return _presenter.IsOpen;
	}

	private void ShowHover(HoverInformation? information, Diagnostic? diagnostic, int? offset)
	{
		_lastShowHadContent = information is not null || diagnostic is not null;
		_hoveredOffset = offset;

		_presenter.Show(information, diagnostic, offset);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_caretRequest?.Cancel();
		_caretRequest?.Dispose();
		_controller.Dispose();
		_presenter.Dispose();
	}

	// The hover and the diagnostic under the pointer render as one document, the diagnostic last, as editors commonly show them; the links that act on the hovered item stand under it.
	internal UIElement BuildContent(HoverInformation? information, Diagnostic? diagnostic)
		=> BuildContent(information, diagnostic, _hoveredOffset ?? _editor.CaretOffset);

	internal UIElement BuildContent(HoverInformation? information, Diagnostic? diagnostic, int offset)
	{
		FrameworkElement document = RenderDocument(information, diagnostic);
		IReadOnlyList<HoverActionRow.Entry> actions = information is null ? [] : CreateActions(offset);

		if (actions.Count == 0)
			return document;

		var panel = new StackPanel();

		_ = panel.Children.Add(document);
		_ = panel.Children.Add(HoverActionRow.Create(actions, _presentation.MarkdownTheme));

		return panel;
	}

	private FrameworkElement RenderDocument(HoverInformation? information, Diagnostic? diagnostic)
	{
		List<string> parts = [];

		if (information is not null)
			parts.Add(information.Content.Value);

		// The host's link (Open in Script Catalog) goes under the text of the language, above the diagnostic.
		ScriptHoverLink? link = information is null ? null : _createLink?.Invoke(_documentUri, information);

		if (link is not null)
			parts.Add($"[{link.Text}]({link.Target.AbsoluteUri})");

		if (diagnostic is not null)
			parts.Add(DiagnosticHoverOperations.BuildMarkdown(diagnostic));

		return _presentation.RenderMarkdown(string.Join("\n\n", parts), CreateLinkOptions(diagnostic, link));
	}

	// The links act on the item at the offset that the card was asked for, never on the caret: the keyboard commands keep the caret, the links are for the pointer. A link is offered where the language
	// answers the request, and (for the references) where the application can show the answer.
	private List<HoverActionRow.Entry> CreateActions(int offset)
	{
		NavigationFeature navigation = _navigation();
		ScriptEditorLabels labels = _presentation.Labels;
		List<HoverActionRow.Entry> actions = [];

		if (navigation.CanGoToDefinition)
		{
			actions.Add(new HoverActionRow.Entry(
				labels.GoToDefinition,
				_getShortcut?.Invoke(ScriptHoverAction.GoToDefinition),
				() => RunAction(() => navigation.GoToDefinitionAtAsync(offset))));
		}

		if (navigation.CanFindReferences && _findReferencesAtAsync is { } findReferences)
		{
			actions.Add(new HoverActionRow.Entry(
				labels.FindReferences,
				_getShortcut?.Invoke(ScriptHoverAction.FindReferences),
				() => RunAction(() => findReferences(_documentUri, offset, CancellationToken.None))));
		}

		return actions;
	}

	// The popup closes first, as it does for a link of the card; the action runs on, and a fault of it is logged rather than lost.
	private void RunAction(Func<Task> action)
	{
		_presenter.Hide();

		_ = RunActionAsync(action);
	}

	private async Task RunActionAsync(Func<Task> action)
	{
		try
		{
			await action().ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger?.LogWarning(exception, "A link of the hover card of {Document} failed.", _documentUri);
		}
	}

	private HoverController CreateController(TimeSpan? restDelay)
	{
		HoverPointerOptions? pointer = restDelay is { } delay ? new HoverPointerOptions { RestDelay = delay } : null;

		return HoverControllerFactory.Create(
			_editor.TextArea,
			_provider,

			new HoverControllerHooks
			{
				// The diagnostic travels with the decision, so the controller can show it when the provider has no hover for the offset.
				BuildDecision = offset => HoverDecision.ForOffset(offset, _findDiagnostic(offset)),
				BuildRequest = _provider is null ? null : offset => new HoverRequest(_documentUri, _editor.Text, offset),
				ShowHover = ShowHover
			},

			pointer,
			_logger);
	}

	// A link of any hover opens in the browser. The related places of a diagnostic are links of their own scheme, which the renderer lists
	// as openable so that a click reaches the callback.
	private MarkdownRenderOptions CreateLinkOptions(Diagnostic? diagnostic, ScriptHoverLink? hostLink)
	{
		if (diagnostic is null && hostLink is null)
			return MarkdownRenderOptions.Default with { TryOpenLinkFallback = OpenInBrowser };

		var schemes = new HashSet<string>(MarkdownRenderOptions.Default.SupportedLinkSchemes);

		if (diagnostic is not null)
			_ = schemes.Add(DiagnosticHoverOperations.RelatedInformationScheme);

		if (hostLink is not null)
			_ = schemes.Add(hostLink.Target.Scheme);

		return new MarkdownRenderOptions
		{
			SupportedLinkSchemes = schemes,
			TryOpenLink = link => OpenLink(diagnostic, hostLink, link),
			TryOpenLinkFallback = OpenInBrowser
		};
	}

	private bool OpenLink(Diagnostic? diagnostic, ScriptHoverLink? hostLink, Uri link)
	{
		if (hostLink is not null && link == hostLink.Target)
		{
			_presenter.Hide();

			if (_openLinkAsync is null)
				return false;

			_ = _openLinkAsync(link, CancellationToken.None);

			return true;
		}

		return diagnostic is not null && OpenRelatedInformation(diagnostic, link);
	}

	private bool OpenRelatedInformation(Diagnostic diagnostic, Uri link)
	{
		if (!DiagnosticHoverOperations.TryGetRelatedInformation(diagnostic, link, out DiagnosticRelatedInformation? related))
			return false;

		_presenter.Hide();

		return _editor.GetCodeEditor().NavigateToRelatedInformation(
			_documentUri,
			related,

			tryNavigateToOtherDocument: other =>
			{
				if (_navigateAsync is null)
					return false;

				_ = _navigateAsync(new DefinitionLocation(other.Range, other.DocumentUri), CancellationToken.None);

				return true;
			});
	}

	/// <summary>
	/// Opens a web link in the browser. A link of any other scheme (a custom scheme of the host that no handler above took) is left alone, because the shell would start
	/// whatever application is registered for it or ask the user to pick one.
	/// </summary>
	/// <param name="link">The link.</param>
	/// <returns><see langword="true"/> when the link was handed to the browser.</returns>
	internal static bool OpenInBrowser(Uri link)
	{
		if (link.Scheme != Uri.UriSchemeHttp && link.Scheme != Uri.UriSchemeHttps)
			return false;

		_ = Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true });

		return true;
	}
}
