using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.FileSearch;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// The scopes of the find widget of an editor that reach past its document: the open documents and the files of the project (plan owner feedback 3, F4 and F5).
/// </summary>
/// <remarks>
/// <para>
/// The widget of one editor knows its own text. This service answers for the rest: it finds the next or the previous document that has a match and opens it, lists the matches of any
/// scope in the Find in Files pane, and replaces them through the pane, which asks first and edits the open documents and the closed files as Replace in Files does. The files of
/// the project are the files that the pane searches, with the folders that it leaves out by default, whatever its filter fields hold now.
/// </para>
/// <para>
/// A document that has no file (a new one that was never saved) is not part of a scope that spans documents, because a result row opens a file.
/// </para>
/// </remarks>
internal sealed class FindScopeService(
	DocumentSession documents,
	FindInFilesViewModel search,
	StudioLayoutService layouts,
	ILogger<FindScopeService> logger)
{
	/// <summary>
	/// Tells whether a scope that spans documents is offered.
	/// </summary>
	/// <param name="kind">The scope.</param>
	/// <returns><see langword="true"/> for the open documents and the project.</returns>
	public static bool Supports(FindScopeKind kind)
		=> kind is FindScopeKind.OpenDocuments or FindScopeKind.Project;

	/// <summary>
	/// Opens the next or the previous document that has a match and hands the state of the widget to its bar.
	/// </summary>
	/// <param name="from">The editor whose widget has no match left in its direction.</param>
	/// <param name="kind">The scope that spans documents.</param>
	/// <param name="state">The state of the widget.</param>
	/// <param name="forward">Whether the search goes toward the end of the documents.</param>
	/// <param name="cancellationToken">A token that cancels the search.</param>
	/// <returns><see langword="true"/> when another document was opened with a match selected.</returns>
	public async Task<bool> TryContinueInOtherDocumentAsync(ScriptEditorView from, FindScopeKind kind, FindBarState state, bool forward, CancellationToken cancellationToken)
	{
		if (from.DocumentUri?.LocalPath is not { } current || search.CreateScopeQuery(state.Query) is not { } query)
			return false;

		List<FileSearchFileMatch> files = (await CollectAsync(from, kind, query, range: null, cancellationToken).ConfigureAwait(true)).Files;
		List<string> ordered = [.. files.Select(static file => file.FilePath)];

		if (PickNeighbor(ordered, current, forward) is not { } target)
			return false;

		bool queryBoxHadFocus = from.FindBar.IsKeyboardFocusWithin;

		EditorTab? tab = await documents.OpenAsync(target, editorId: TextStudioEditor.Id).ConfigureAwait(true);

		if (DocumentSession.GetView(tab) is not { } view || ReferenceEquals(view, from))
			return false;

		from.FindBar.Close();
		view.FindBar.Open(state, fromEnd: !forward, focusQueryBox: queryBoxHadFocus);

		return true;
	}

	/// <summary>
	/// Lists the matches of a scope in the Find in Files pane and focuses its results.
	/// </summary>
	/// <param name="from">The editor whose widget asks.</param>
	/// <param name="kind">The scope.</param>
	/// <param name="state">The state of the widget.</param>
	/// <param name="range">The range of the document for the block and the selection, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token that cancels the search.</param>
	/// <returns>A task that completes when the results are listed.</returns>
	public async Task FindAllAsync(ScriptEditorView from, FindScopeKind kind, FindBarState state, TextRange? range, CancellationToken cancellationToken)
	{
		if (search.CreateScopeQuery(state.Query) is not { } query)
			return;

		(List<FileSearchFileMatch> files, bool truncated, int filesTimedOut) = await CollectAsync(from, kind, query, range, cancellationToken).ConfigureAwait(true);

		if (layouts.Dock is { } dock)
			dock.ShowAndFocusPane(StudioPaneIds.FindInFiles);

		search.ShowResults(state, files, truncated, filesTimedOut, focusResults: files.Count > 0);
	}

	/// <summary>
	/// Replaces the matches of a scope that spans documents, after the user confirmed the counts.
	/// </summary>
	/// <param name="from">The editor whose widget asks.</param>
	/// <param name="kind">The scope that spans documents.</param>
	/// <param name="state">The state of the widget, whose replacement and preserve-case switch decide the new text.</param>
	/// <param name="cancellationToken">A token that cancels the search.</param>
	/// <returns>A task whose result is the number of matches that were replaced; zero when the user declined.</returns>
	public async Task<int> ReplaceAllAsync(ScriptEditorView from, FindScopeKind kind, FindBarState state, CancellationToken cancellationToken)
	{
		if (search.CreateScopeQuery(state.Query) is not { } query)
			return 0;

		(List<FileSearchFileMatch> files, bool truncated, int filesTimedOut) = await CollectAsync(from, kind, query, range: null, cancellationToken).ConfigureAwait(true);

		if (files.Count == 0)
			return 0;

		search.ShowResults(state, files, truncated, filesTimedOut, focusResults: false);

		return await search.ReplaceListedAsync(state.PreserveCase).ConfigureAwait(true);
	}

	// The file after (or before) the current one in a cyclic order, which is never the current one; with no file that has a match, nothing.
	internal static string? PickNeighbor(IReadOnlyList<string> ordered, string current, bool forward)
	{
		if (ordered.Count == 0)
			return null;

		int index = ordered.ToList().FindIndex(path => string.Equals(path, current, StringComparison.OrdinalIgnoreCase));
		int next = forward ? (index + 1) % ordered.Count : index <= 0 ? ordered.Count - 1 : index - 1;

		return string.Equals(ordered[next], current, StringComparison.OrdinalIgnoreCase) ? null : ordered[next];
	}

	// The files of a scope that have a match, with the matches that the scope keeps: the open documents from their editors, the project from the search of the pane.
	private async Task<ScopeSearchResult> CollectAsync(
		ScriptEditorView from,
		FindScopeKind kind,
		FileSearchQuery query,
		TextRange? range,
		CancellationToken cancellationToken)
	{
		if (kind == FindScopeKind.Project)
			return await search.SearchProjectAsync(query, cancellationToken).ConfigureAwait(true);

		IEnumerable<ScriptEditorView> views = kind == FindScopeKind.OpenDocuments ? documents.Views : [from];
		List<FileSearchFileMatch> found = [];
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		bool truncated = false;
		int filesTimedOut = 0;

		foreach (ScriptEditorView view in views)
		{
			if (view.DocumentUri?.LocalPath is not { } path || !seen.Add(path))
				continue;

			IReadOnlyList<FileSearchMatch> matches;

			try
			{
				matches = FileSearchOperations.FindMatches(view.Editor.Document.Text, query);
			}
			catch (System.Text.RegularExpressions.RegexMatchTimeoutException)
			{
				logger.LogWarning("The search for {Text} in {Path} took too long.", query.Text, path);
				filesTimedOut++;

				continue;
			}

			// A list that reaches the limit of the query may have been cut there. The limit belongs to the list of one document: the scope does not cut its own list, so a scope of
			// several documents that together hold more matches than the limit is complete, and no replacement over it is refused.
			truncated |= matches.Count >= query.MaxMatches;

			if (range is { } limit)
				matches = [.. matches.Where(match => match.Offset >= limit.Offset && match.Offset + match.Length <= limit.EndOffset)];

			if (matches.Count > 0)
				found.Add(new FileSearchFileMatch(path, matches, FromUnsavedText: documents.IsModified(DocumentUri.FromLocalPath(path))));
		}

		return new ScopeSearchResult(found, truncated, filesTimedOut);
	}
}
