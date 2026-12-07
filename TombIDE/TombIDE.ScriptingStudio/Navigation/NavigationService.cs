using ICSharpCode.AvalonEdit.Document;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// The navigation service of one project (plan 2.5): opens a target in a tab, puts the caret and selection there, and records the place the user
/// leaves in the navigation history before the jump. It also answers the jumps that start in an editor (a definition in another file, a document
/// link) for the editors of the <see cref="DocumentSession"/>.
/// </summary>
/// <remarks>
/// <para>
/// The history entry is a <see cref="NavigationStep"/> that is begun before the document opens and completed once the target is shown, so a file
/// that cannot be opened leaves the history as it was. The editors begin a step of their own around a go to definition; while one is pending
/// <see cref="NavigationHistory.BeginJump"/> answers <see langword="null"/>, so a jump that came from an editor is recorded once, by the editor.
/// </para>
/// <para>
/// It is a startup step that does nothing, only so the service exists (and sets itself on the session) before the first editor opens.
/// </para>
/// </remarks>
internal sealed class NavigationService : INavigationService, IEditorNavigationHandler, IStudioStartupStep
{
	private readonly DocumentSession _documents;
	private readonly ILogger _logger;

	/// <summary>
	/// Initializes a new instance of the <see cref="NavigationService"/> class and sets itself as the navigation handler of the session.
	/// </summary>
	/// <param name="documents">The documents the targets open in.</param>
	/// <param name="logger">The logger.</param>
	public NavigationService(DocumentSession documents, ILogger<NavigationService> logger)
	{
		_documents = documents;
		_logger = logger;

		documents.Navigation = this;
	}

	/// <inheritdoc/>
	public async Task<bool> GoToAsync(NavigationTarget target, NavigationOptions? options = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(target);

		options ??= NavigationOptions.Default;

		if (target.Document.LocalPath is not { } path || !File.Exists(path))
		{
			_logger.LogWarning("The navigation target {Document} does not exist, so no jump was made.", target.Document);

			return false;
		}

		// The place the user leaves joins the history once the target is shown.
		NavigationLocation? origin = _documents.ActiveView?.NavigationObserver?.CaptureLocation();
		using NavigationStep? step = origin is { } here ? _documents.History.BeginJump(here) : null;

		EditorTab? tab = await _documents.OpenAsync(path, options.Group, options.Activate, options.Preview, cancellationToken: cancellationToken).ConfigureAwait(true);

		if (DocumentSession.GetView(tab) is not { } view)
		{
			// An editor with no text view (the string table of a language file) shows the place itself: the row of the line.
			IStudioEditor? editor = DocumentSession.EditorOf(tab);

			if (editor is not null && target.Range is { } range && editor.Reveal(range.Start.Line, range.Start.Character, options.Activate))
				step?.Complete();

			if (editor is not null)
				Jumped?.Invoke(this, EventArgs.Empty);

			return editor is not null;
		}

		Show(view, target, options.Activate);
		step?.Complete();

		Jumped?.Invoke(this, EventArgs.Empty);

		return true;
	}

	/// <summary>
	/// Raised after a jump showed its target, so that a host with a history of its own can record the place at once (a definition, a search result, a symbol, a bookmark: each is a move
	/// that the user can go back from).
	/// </summary>
	public event EventHandler? Jumped;

	/// <inheritdoc/>
	public Task<bool> NavigateToLocationAsync(DefinitionLocation location, CancellationToken cancellationToken)
	{
		// A location with no document is in the document the user is in.
		DocumentUri? document = location.DocumentUri ?? _documents.ActiveView?.DocumentUri;

		return document is null
			? Task.FromResult(false)
			: GoToAsync(new NavigationTarget(document, location.SelectionRange ?? location.TargetRange), cancellationToken: cancellationToken);
	}

	/// <inheritdoc/>
	public Task<bool> OpenLinkAsync(DocumentUri target, CancellationToken cancellationToken)
		=> GoToAsync(new NavigationTarget(target), cancellationToken: cancellationToken);

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Services;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
		=> Task.CompletedTask;

	private static void Show(ScriptEditorView view, NavigationTarget target, bool focus)
	{
		TextDocument document = view.Editor.Document;
		int start = 0;
		int length = 0;

		if (target.Range is { } range)
		{
			start = ToOffset(document, range.Start);
			length = Math.Max(0, ToOffset(document, range.End) - start);
		}

		// The editor may have become visible only now, so its layout runs before the location scrolls it.
		view.UpdateLayout();
		view.ShowLocation(new NavigationLocation(target.Document, start, new TextRange(start, length), PreferredLineNumber: null), focus);
	}

	// Positions are zero-based and may name text that is gone, so they are clamped to the document.
	private static int ToOffset(TextDocument document, TextPosition position)
	{
		DocumentLine line = document.GetLineByNumber(Math.Clamp(position.Line + 1, 1, document.LineCount));

		return line.Offset + Math.Clamp(position.Character, 0, line.Length);
	}
}
