using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.FileSearch;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Navigation;
using TombLib.Scripting;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// Find in Files and Replace in Files (plan phase 7, T46, T47g): a search over the script folder with include and exclude globs, the unsaved text of the open
/// documents, grouped results, and a replacement that is one undo step.
/// </summary>
/// <remarks>
/// <para>
/// The search is the <see cref="FileSearchOperations"/> of the toolkit on a pool thread; the results arrive here on the UI thread and fill a
/// <see cref="ResultListModel"/> (a node for each file with its number of matches, a child for each match). A newer search cancels the one that runs, and its late
/// files never reach the list. The exclude globs start with <c>.tide</c> and <c>.API</c> (the state folder of the project and the stubs of the Lua server, T46).
/// The text of an open document with unsaved changes is searched as the editor holds it. A file in a folder that the profile leaves out in full (the <c>Engine</c> folder of a
/// TombEngine script folder, the engine's own Lua files) is not the user's script and never reaches the list, as it is not listed in the Explorer.
/// </para>
/// <para>
/// Replace All replaces the results that the list shows now, and only those: a result that the user removed with Delete keeps its text, and the search is not run again
/// behind the user (a list that is not the result of the fields, because none was made or the text changed, is made first by the same search as Find). It shows the number of
/// files and results and asks (there is no preview in release 1, T47g), refuses a search that stopped at its limit (the files it did not reach would keep their text), and
/// applies one workspace edit over every file through the document session: one undo step, the open documents stay unsaved for the user to look at, and the files no tab shows
/// are written. The places are planned again on the current text, so a place that moved or went since the search stops the replacement.
/// </para>
/// </remarks>
internal sealed partial class FindInFilesViewModel : ObservableObject, IDisposable
{
	private const string DefaultExcludeText = ".tide, .API";

	private static readonly char[] s_globSeparators = [',', ';', '\n', '\r'];

	private readonly ScriptWorkspace _workspace;
	private readonly LanguageBindingRegistry _bindings;
	private readonly DocumentSession _documents;
	private readonly DocumentAccess _access;
	private readonly INavigationService _navigation;
	private readonly IMessageBoxService _messages;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;
	private readonly ResultNavigator _navigator;

	private CancellationTokenSource? _search;
	private SearchSignature? _listSignature;
	private bool _isTruncated;
	private bool _isDisposed;

	[ObservableProperty]
	private string _findText = string.Empty;

	[ObservableProperty]
	private string _replaceText = string.Empty;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasActiveFilters))]
	private string _includeText = string.Empty;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasActiveFilters))]
	private string _excludeText = DefaultExcludeText;

	[ObservableProperty]
	private bool _useRegex;

	[ObservableProperty]
	private bool _matchCase;

	[ObservableProperty]
	private bool _matchWholeWord;

	[ObservableProperty]
	private bool _showFilters;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanReplace))]
	private bool _showReplace;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsEmpty))]
	private string _status = string.Empty;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanReplace))]
	private bool _isSearching;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsEmpty))]
	private bool _hasResults;

	/// <summary>
	/// Initializes a new instance of the <see cref="FindInFilesViewModel"/> class.
	/// </summary>
	/// <param name="workspace">The workspace, whose script folder is searched.</param>
	/// <param name="bindings">The language bindings, whose profile says which folders the search leaves out.</param>
	/// <param name="documents">The documents, which a replacement changes.</param>
	/// <param name="access">The text of the open documents and of the files.</param>
	/// <param name="navigation">The navigation service, which a row goes through.</param>
	/// <param name="messages">The message boxes of the confirmation.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="navigator">Tells the next-result commands which list to walk.</param>
	/// <param name="logger">The logger.</param>
	public FindInFilesViewModel(
		ScriptWorkspace workspace,
		LanguageBindingRegistry bindings,
		DocumentSession documents,
		DocumentAccess access,
		INavigationService navigation,
		IMessageBoxService messages,
		ILocalizationService localization,
		ResultNavigator navigator,
		ILogger<FindInFilesViewModel> logger)
	{
		_workspace = workspace;
		_bindings = bindings;
		_documents = documents;
		_access = access;
		_navigation = navigation;
		_messages = messages;
		_localization = localization;
		_logger = logger;
		_navigator = navigator;

		Results = new ResultListModel();
		Results.Activated += HandleActivated;
		Results.Dismissed += HandleDismissed;
	}

	/// <summary>
	/// Occurs when the pane should take the keyboard focus on its find box (a command opened it).
	/// </summary>
	public event EventHandler? FocusRequested;

	/// <summary>
	/// Occurs when the pane should take the keyboard focus on its results (the list of a Find All of the find widget of an editor).
	/// </summary>
	public event EventHandler? ResultsFocusRequested;

	/// <summary>
	/// Gets the tree of the results.
	/// </summary>
	public ResultListModel Results { get; }

	/// <summary>
	/// Gets a value indicating whether the files to include or to leave out are not the defaults, so a closed details row still says that the search is narrowed.
	/// </summary>
	public bool HasActiveFilters => !string.IsNullOrWhiteSpace(IncludeText) || !string.Equals(ExcludeText.Trim(), DefaultExcludeText, StringComparison.Ordinal);

	/// <summary>
	/// Gets a value indicating whether Replace All can run: the replace row is shown and no search runs.
	/// </summary>
	public bool CanReplace => ShowReplace && !IsSearching;

	/// <summary>
	/// Gets a value indicating whether nothing was searched yet, so the pane says what it is for (a search with no result says so in the status line).
	/// </summary>
	public bool IsEmpty => !HasResults && Status.Length == 0;

	/// <summary>
	/// Gets the text of the empty state.
	/// </summary>
	public string EmptyText => _localization["~TombIDE.FindInFiles.Empty"];

	/// <summary>
	/// Gets or sets how long a search that runs waits before it shows the files found so far for the first time; each later show waits twice as long as the one before (phase 10 part A
	/// review 8 and 9; the tests shorten it). A show appends the rows of the files that arrived since the last one to the list and leaves the rows in view alone, so it costs what
	/// the new files cost; the wait still bounds how much layout work the UI thread takes while the search runs.
	/// </summary>
	internal TimeSpan ProgressInterval { get; set; } = TimeSpan.FromMilliseconds(300);

	/// <summary>
	/// Occurs after the list took the files of a show (every progressive show and the last one), on the UI thread; the tests act between the shows of a search that runs.
	/// </summary>
	internal event EventHandler? ListShown;

	/// <summary>
	/// Prepares a search: takes the text to look for (the selection of the editor, when there is one) and asks the pane for the focus.
	/// </summary>
	/// <param name="seed">The text to look for, or <see langword="null"/> to keep what the box holds.</param>
	/// <param name="replace">Whether the replace row is shown.</param>
	public void Begin(string? seed, bool replace)
	{
		if (!string.IsNullOrEmpty(seed) && !seed.Contains('\n', StringComparison.Ordinal))
			FindText = seed;

		ShowReplace = replace;

		FocusRequested?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Searches the files and lists the matches.
	/// </summary>
	/// <returns>A task that completes when the list is complete (or the search was replaced by a newer one).</returns>
	[RelayCommand]
	public async Task FindAsync()
	{
		if (!TryCreateQuery(out FileSearchQuery? query) || query is null)
			return;

		_search?.Cancel();

		using var cancellation = new CancellationTokenSource();

		_search = cancellation;

		IsSearching = true;
		HasResults = false;
		Status = _localization.Format("~TombIDE.FindInFiles.Searching", FindText);

		List<FileSearchFileResult> found = [];
		List<ResultNode> nodes = [];
		int shown = 0;
		TimeSpan interval = ProgressInterval;
		var sinceShown = Stopwatch.StartNew();

		try
		{
			FileSearchHandle handle = FileSearchOperations.StartSearch(_workspace.ScriptFolder, query, CreateOptions(), cancellation.Token);

			await foreach (FileSearchFileResult file in handle.Files.WithCancellation(cancellation.Token))
			{
				// A canceled search shows nothing more: a file that was already on its way does not bring the list back.
				cancellation.Token.ThrowIfCancellationRequested();

				if (Path.GetDirectoryName(file.FilePath) is { } folder && _bindings.Matcher.IsFolderExcluded(folder))
					continue;

				found.Add(file);

				// The list grows as files arrive. Each show makes the nodes of the files that arrived since the last one and appends their rows (the first show replaces the list of the
				// search before), so it costs what the new files cost and the rows in view stay put. It is still limited: the list is shown at most every 300 ms and each wait is twice
				// the one before, so the layout of the new rows does not hold the UI thread while a search of thousands of files runs (a stall over 100 ms in the performance pass of
				// phase 10, when every show reset every row). The end of the search sorts the files by path, which resets the rows once, and only when the order of arrival was not it.
				if (found.Count % 25 == 0 && sinceShown.Elapsed >= interval)
				{
					Show(found, nodes, ref shown);
					Status = _localization.Format("~TombIDE.FindInFiles.Progress", handle.Progress.Matches, handle.Progress.MatchedFiles, handle.Progress.FilesSearched);
					interval *= 2;
					sinceShown.Restart();
				}
			}

			FileSearchResult result = await handle.Completion.ConfigureAwait(true);

			cancellation.Token.ThrowIfCancellationRequested();

			Show(found, nodes, ref shown, final: true);

			_isTruncated = result.Truncated;
			_listSignature = Signature();
			HasResults = found.Count > 0;
			Status = found.Count == 0 ? _localization.Format("~TombIDE.FindInFiles.NoResults", FindText) : Summarize();

			if (HasResults)
				_navigator.Use(Results);
		}
		catch (OperationCanceledException)
		{
			// A newer search or Cancel ended this one; the newer search owns the list.
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The search for {Text} failed.", FindText);

			// What arrived before the failure is part of an answer, not the answer: no key walks it and no replacement acts on it.
			EmptyList();
			Status = _localization.Format("~TombIDE.FindInFiles.Failed", exception.Message);
		}
		finally
		{
			if (ReferenceEquals(_search, cancellation))
			{
				_search = null;
				IsSearching = false;
			}
		}
	}

	/// <summary>
	/// Stops the search that runs.
	/// </summary>
	[RelayCommand]
	public void Cancel()
	{
		// The files that arrived are part of an answer that was not finished: the list is emptied, so no key walks it and no replacement acts on it.
		if (_search is not null)
			EmptyList();

		_search?.Cancel();

		IsSearching = false;
		Status = _localization["~TombIDE.FindInFiles.Canceled"];
	}

	/// <summary>
	/// Replaces the results that the list shows, after the user confirmed the counts.
	/// </summary>
	/// <returns>A task that completes when the files were changed or the user declined.</returns>
	/// <remarks>
	/// A result that the user removed from the list keeps its text. A list that is not the result of the fields (no search was made, or a field changed since) is made first
	/// by the search of Find; a search that runs is left alone. The text of the closed files is read first, and the edits are planned in one step on the UI thread right
	/// after, from the editor text of the open documents, so no typing, reload or server edit can change a text between its reading and its planning; when the planned count
	/// differs from the confirmed one the replacement is not applied.
	/// </remarks>
	[RelayCommand]
	public async Task ReplaceAllAsync()
	{
		if (IsSearching || !TryCreateQuery(out FileSearchQuery? query) || query is null)
			return;

		if (!Results.HasResults || _listSignature != Signature())
		{
			await FindAsync().ConfigureAwait(true);

			if (!Results.HasResults || _listSignature != Signature())
				return;
		}

		using var cancellation = new CancellationTokenSource();

		_search = cancellation;

		IsSearching = true;

		_ = await RunReplacementAsync(query, preserveCase: false, cancellation).ConfigureAwait(true);
	}

	/// <summary>
	/// Replaces the results that the list shows, as the find widget of an editor asks for a scope past its document: the list is what <see cref="ShowResults"/> put there, and the
	/// replacement is the one that Replace All makes, with the same question and the same way of editing the open documents and the closed files.
	/// </summary>
	/// <param name="preserveCase">Whether each replacement takes the case shape of the match that it replaces.</param>
	/// <returns>A task whose result is the number of matches that were replaced; zero when the user declined or nothing could be replaced.</returns>
	internal async Task<int> ReplaceListedAsync(bool preserveCase)
	{
		if (IsSearching || !Results.HasResults || !TryCreateQuery(out FileSearchQuery? query) || query is null)
			return 0;

		using var cancellation = new CancellationTokenSource();

		_search = cancellation;

		IsSearching = true;

		return await RunReplacementAsync(query, preserveCase, cancellation).ConfigureAwait(true);
	}

	private async Task<int> RunReplacementAsync(FileSearchQuery query, bool preserveCase, CancellationTokenSource cancellation)
	{
		try
		{
			return await ReplaceCoreAsync(query, preserveCase, cancellation.Token).ConfigureAwait(true);
		}
		catch (OperationCanceledException)
		{
			// The replacement was canceled before it changed anything.
			return 0;
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The replacement of {Text} failed.", FindText);

			Status = _localization.Format("~TombIDE.FindInFiles.ReplaceFailed", exception.Message);

			return 0;
		}
		finally
		{
			if (ReferenceEquals(_search, cancellation))
			{
				_search = null;
				IsSearching = false;
			}
		}
	}

	private async Task<int> ReplaceCoreAsync(FileSearchQuery query, bool preserveCase, CancellationToken cancellationToken)
	{
		// A search that stopped at its limit lists only the files it reached, so a replacement over them would leave the others as they were.
		if (_isTruncated)
		{
			Status = _localization.Format("~TombIDE.FindInFiles.ReplaceTruncated", query.MaxMatches, query.MaxMatchedFiles);

			return 0;
		}

		// The places of the results that the list holds now, for each file.
		var wanted = new Dictionary<string, HashSet<(int Line, int Character)>>(StringComparer.OrdinalIgnoreCase);

		foreach (ResultNode file in Results.Roots)
			wanted[PathOf(file)] = [.. file.Children.Select(StartOf)];

		string[] paths = [.. wanted.Keys.OrderBy(static path => path, StringComparer.OrdinalIgnoreCase)];
		int matches = Results.MatchCount;

		MessageBoxOutcome answer = await _messages
			.ShowAsync(
				_localization.Format("~TombIDE.FindInFiles.ReplacePrompt", matches, paths.Length, query.Text, ReplaceText),
				_localization["~TombIDE.FindInFiles.ReplaceCaption"],
				MessageBoxButtons.YesNo,
				MessageBoxIcon.Question,
				MessageBoxDefaultButton.Button2)
			.ConfigureAwait(true);

		if (answer != MessageBoxOutcome.Yes)
			return 0;

		// The files no tab shows are read now (the awaits are here), the open documents in the planning step below.
		var closedTexts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		foreach (string path in paths)
		{
			if (_access.TryGetOpenText(DocumentUri.FromLocalPath(path)) is not null)
				continue;

			if (await _access.GetSnapshotAsync(path, cancellationToken).ConfigureAwait(true) is { } snapshot)
				closedTexts[path] = snapshot.GetText(0, snapshot.TextLength);
		}

		// One step with no await: the texts are the ones the edits are planned on, and the apply starts from them at once.
		var documentEdits = new List<TextDocumentEdit>();

		foreach (string path in paths)
		{
			string? text = _access.TryGetOpenText(DocumentUri.FromLocalPath(path)) ?? closedTexts.GetValueOrDefault(path);

			if (text is null)
				continue;

			// Only the places of the list: the edit of a match that the user removed from it is left out.
			FileSearchEdit[] edits = [.. PlanEdits(text, query, ReplaceText, preserveCase).Where(edit => wanted[path].Contains((edit.Line, edit.Character)))];

			if (edits.Length > 0)
			{
				documentEdits.Add(new TextDocumentEdit(
					DocumentUri.FromLocalPath(path),
					[.. edits.Select(static edit => new TextEdit(new TextPositionRange(new TextPosition(edit.Line, edit.Character), new TextPosition(edit.EndLine, edit.EndCharacter)), edit.NewText))]));
			}
		}

		int replacements = documentEdits.Sum(static edit => edit.TextEdits.Count);

		// What the user confirmed is what is replaced: a text that changed since the search gives another count, and nothing is touched.
		if (replacements != matches)
		{
			Status = _localization.Format("~TombIDE.FindInFiles.ReplaceChanged", matches, replacements);

			return 0;
		}

		DocumentEditResult applied = await _documents.ApplyEditAsync(new WorkspaceEdit(documentEdits), _localization.Format("~TombIDE.FindInFiles.ReplaceDescription", query.Text, ReplaceText), cancellationToken: CancellationToken.None).ConfigureAwait(true);

		string report = applied.Succeeded
			? _localization.Format("~TombIDE.FindInFiles.Replaced", replacements, applied.ChangedDocuments)
			: _localization.Format("~TombIDE.FindInFiles.ReplaceFailed", applied.Failure ?? string.Empty);

		// The results that were replaced are no results any more; the ones the user removed were never changed and are not searched for again. The report stays in the status line.
		if (applied.Succeeded)
			EmptyList();

		Status = report;

		return applied.Succeeded ? replacements : 0;
	}

	// The edits that replace the matches of a text. The case shape of a match is the matching of the find widget of the editors, so a replacement that keeps it plans with that matcher.
	private static IReadOnlyList<FileSearchEdit> PlanEdits(string text, FileSearchQuery query, string replacement, bool preserveCase)
	{
		if (!preserveCase)
			return FileSearchOperations.PlanReplacement(text, query, replacement);

		var controller = new FindController { Text = text, Query = new FindQuery(query.Text, query.MatchCase, query.MatchWholeWord, query.UseRegex) };
		var lines = TextLineMap.Build(text);

		return
		[
			.. controller.GetReplaceAllEdits(replacement, preserveCase: true).Select(edit =>
			{
				TextPositionRange range = lines.GetPositionRange(edit.Range);

				return new FileSearchEdit(range.Start.Line, range.Start.Character, range.End.Line, range.End.Character, edit.NewText);
			}),
		];
	}

	/// <summary>
	/// Makes the query of a scope that is not the folder of the pane: the options of the find widget, no include globs, and the folders that the pane leaves out by default.
	/// </summary>
	/// <param name="query">The query of the find widget.</param>
	/// <returns>The query, or <see langword="null"/> when it has no text or is not a valid pattern.</returns>
	internal FileSearchQuery? CreateScopeQuery(FindQuery query)
	{
		var candidate = new FileSearchQuery(query.Text)
		{
			UseRegex = query.UseRegex,
			MatchCase = query.MatchCase,
			MatchWholeWord = query.MatchWholeWord,
			ExcludeGlobs = ParseGlobs(DefaultExcludeText),
			PathComparison = LocalPathComparisonPolicy.CaseInsensitive
		};

		return candidate.Validate() is null ? candidate : null;
	}

	/// <summary>
	/// Searches the files of the project as the pane does, with the unsaved text of the open documents and the folders that the language bindings leave out, and returns every file
	/// that has a match, sorted by path.
	/// </summary>
	/// <param name="query">The query, made by <see cref="CreateScopeQuery"/>.</param>
	/// <param name="cancellationToken">A token that ends the search.</param>
	/// <returns>The files, and whether the search stopped at its limit.</returns>
	internal async Task<(List<FileSearchFileResult> Files, bool Truncated)> SearchProjectAsync(FileSearchQuery query, CancellationToken cancellationToken)
	{
		FileSearchHandle handle = FileSearchOperations.StartSearch(_workspace.ScriptFolder, query, CreateOptions(), cancellationToken);
		List<FileSearchFileResult> found = [];

		await foreach (FileSearchFileResult file in handle.Files.WithCancellation(cancellationToken))
		{
			if (Path.GetDirectoryName(file.FilePath) is { } folder && _bindings.Matcher.IsFolderExcluded(folder))
				continue;

			found.Add(file);
		}

		FileSearchResult result = await handle.Completion.ConfigureAwait(true);

		found.Sort(static (left, right) => string.Compare(left.FilePath, right.FilePath, StringComparison.OrdinalIgnoreCase));

		return (found, result.Truncated);
	}

	/// <summary>
	/// Puts the matches that the find widget of an editor found into the list of the pane, as a search of the pane would, and gives the fields of the pane the query of the widget, so the
	/// pane shows what was searched for. The list is the result of those fields, so a Replace All of the pane acts on it.
	/// </summary>
	/// <param name="state">The state of the find widget: the query, the replacement and the switches.</param>
	/// <param name="files">The files with their matches, sorted by path.</param>
	/// <param name="truncated">Whether the search stopped at its limit, which a replacement refuses.</param>
	/// <param name="focusResults">Whether the pane takes the keyboard focus on its results.</param>
	internal void ShowResults(FindBarState state, IReadOnlyList<FileSearchFileResult> files, bool truncated, bool focusResults)
	{
		_search?.Cancel();

		FindText = state.Query.Text;
		UseRegex = state.Query.UseRegex;
		MatchCase = state.Query.MatchCase;
		MatchWholeWord = state.Query.MatchWholeWord;
		ReplaceText = state.ReplaceText;

		string root = Path.GetFullPath(_workspace.ScriptFolder);

		Results.SetRoots([.. files.Select(file => ToNode(file, root))]);

		_isTruncated = truncated;
		_listSignature = Signature();
		HasResults = files.Count > 0;
		IsSearching = false;
		Status = HasResults ? Summarize() : _localization.Format("~TombIDE.FindInFiles.NoResults", FindText);

		if (HasResults)
			_navigator.Use(Results);

		if (focusResults)
			ResultsFocusRequested?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Goes to the place of a match, or opens the file of a file row.
	/// </summary>
	/// <param name="node">The row.</param>
	/// <returns>A task that completes when the place is shown.</returns>
	public async Task NavigateAsync(ResultNode node)
	{
		if (node.Payload is NavigationTarget target)
			_ = await _navigation.GoToAsync(target).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_search?.Cancel();

		Results.Activated -= HandleActivated;
		Results.Dismissed -= HandleDismissed;
	}

	/// <summary>
	/// Removes the results and the summary, as they were before the first search.
	/// </summary>
	[RelayCommand]
	public void ClearResults()
	{
		_search?.Cancel();

		EmptyList();

		IsSearching = false;
		Status = string.Empty;
	}

	// The list holds nothing, and no search made it.
	private void EmptyList()
	{
		Results.SetRoots([]);

		_listSignature = null;
		HasResults = false;
	}

	// What the fields ask now: the list is the result of a search that had the same.
	private SearchSignature Signature()
		=> new(FindText, UseRegex, MatchCase, MatchWholeWord, IncludeText, ExcludeText);

	// The key of a file row is "file:" and its full path.
	private static string PathOf(ResultNode file)
		=> file.Key["file:".Length..];

	private static (int Line, int Character) StartOf(ResultNode match)
		=> match.Payload is NavigationTarget { Range: { } range } ? (range.Start.Line, range.Start.Character) : (-1, -1);

	private static string[] ParseGlobs(string text)
		=> [.. text.Split(s_globSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

	private bool TryCreateQuery(out FileSearchQuery? query)
	{
		query = null;

		if (string.IsNullOrEmpty(FindText))
		{
			ClearResults();
			Status = _localization["~TombIDE.FindInFiles.NothingToFind"];

			return false;
		}

		var candidate = new FileSearchQuery(FindText)
		{
			UseRegex = UseRegex,
			MatchCase = MatchCase,
			MatchWholeWord = MatchWholeWord,
			IncludeGlobs = ParseGlobs(IncludeText),
			ExcludeGlobs = ParseGlobs(ExcludeText),
			PathComparison = LocalPathComparisonPolicy.CaseInsensitive
		};

		if (candidate.Validate() is { } reason)
		{
			ClearResults();
			Status = _localization.Format("~TombIDE.FindInFiles.InvalidPattern", reason);

			return false;
		}

		query = candidate;

		return true;
	}

	// An editor allows its text on the UI thread only, so the unsaved text of every open document is copied before the search starts on a pool thread.
	private FileSearchOptions CreateOptions()
	{
		IReadOnlyDictionary<string, string> buffers = _access.GetOpenBuffers();

		return new FileSearchOptions { UnsavedText = path => buffers.GetValueOrDefault(path), NoBomEncodings = DocumentFormats.Candidates };
	}

	// Makes the nodes of the files that came since the last show and puts them in the list: the first show replaces the list that was there, a later one appends. The files come in the
	// order of the walk; the end of the search sorts them by path, which replaces the list only when that is not the order that they came in.
	private void Show(IReadOnlyList<FileSearchFileResult> files, List<ResultNode> nodes, ref int shown, bool final = false)
	{
		string root = Path.GetFullPath(_workspace.ScriptFolder);

		for (int i = nodes.Count; i < files.Count; i++)
			nodes.Add(ToNode(files[i], root));

		if (final && !IsSortedByPath(nodes))
		{
			// The sort starts from what the list holds, so a result that the user dismissed while the search ran stays dismissed; the list of a search that showed nothing yet still
			// holds the one before it, which is not part of this answer.
			IEnumerable<ResultNode> held = shown == 0 ? [] : Results.Roots;

			Results.SetRoots([.. held.Concat(nodes.Skip(shown)).OrderBy(static node => node.Tooltip, StringComparer.OrdinalIgnoreCase)]);
		}
		else if (shown == 0)
			Results.SetRoots([.. nodes]);
		else if (shown < nodes.Count)
			Results.AppendRoots([.. nodes.Skip(shown)]);

		// The rows of a search that still runs are walked by F4 as they arrive, as in Visual Studio Code: the walk is computed from the rows that the list holds and the selected key on
		// every press, so it stays valid while rows are appended and after the sort at the end. A search that is canceled or fails empties the list, so its rows are never kept.
		if (shown == 0 && nodes.Count > 0)
			_navigator.Use(Results);

		shown = nodes.Count;
		ListShown?.Invoke(this, EventArgs.Empty);
	}

	private static bool IsSortedByPath(List<ResultNode> nodes)
	{
		for (int i = 1; i < nodes.Count; i++)
		{
			if (string.Compare(nodes[i - 1].Tooltip, nodes[i].Tooltip, StringComparison.OrdinalIgnoreCase) > 0)
				return false;
		}

		return true;
	}

	private ResultNode ToNode(FileSearchFileResult file, string root)
	{
		string key = "file:" + file.FilePath;
		string relative = Path.GetRelativePath(root, file.FilePath);
		string label = relative.StartsWith("..", StringComparison.Ordinal) ? file.FilePath : relative;

		return new ResultNode(
			key,
			label,
			[.. file.Matches.Select(match => ToMatchNode(key, label, file.FilePath, match))])
		{
			Tooltip = file.FilePath,
			IconKey = ResultIcons.ForFile(file.FilePath),
			Badge = file.Matches.Count.ToString(CultureInfo.CurrentCulture),
			AccessibleName = _localization.Format("~TombIDE.Results.GroupName", label, file.Matches.Count),
			Payload = NavigationTarget.ForFile(file.FilePath)
		};
	}

	private ResultNode ToMatchNode(string fileKey, string fileLabel, string filePath, FileSearchMatch match)
	{
		var text = ResultMatchText.Create(match.Line + 1, match.Preview, match.PreviewMatchStart, match.PreviewMatchLength);

		return new ResultNode(fileKey + ":" + match.Offset.ToString(CultureInfo.InvariantCulture), text.Line.ToString(CultureInfo.InvariantCulture) + ": " + match.Preview.Trim(), [])
		{
			Tooltip = match.Preview,
			AccessibleName = _localization.Format("~TombIDE.Results.MatchName", fileLabel, text.Line, text.Text),
			MatchText = text,
			Payload = NavigationTarget.ForFile(filePath, new TextPositionRange(new TextPosition(match.Line, match.Character), new TextPosition(match.EndLine, match.EndCharacter)))
		};
	}

	// "12 results in 3 files", with the singular where it applies; a search that stopped at its limit says so.
	private string Summarize()
	{
		int matches = Results.MatchCount;
		int files = Results.GroupCount;
		string key = matches == 1 ? "~TombIDE.FindInFiles.SummaryOne" : files == 1 ? "~TombIDE.FindInFiles.SummaryOneFile" : "~TombIDE.FindInFiles.Summary";
		string text = matches == 1 ? _localization[key] : files == 1 ? _localization.Format(key, matches) : _localization.Format(key, matches, files);

		return _isTruncated ? _localization.Format("~TombIDE.FindInFiles.Truncated", text) : text;
	}

	private void HandleActivated(object? sender, ResultActivatedEventArgs e)
		=> _ = NavigateAsync(e.Nodes[0]);

	// The user removed a result or a file from the list: the summary counts what is left.
	private void HandleDismissed(object? sender, EventArgs e)
	{
		HasResults = Results.HasResults;
		Status = HasResults ? Summarize() : _localization.Format("~TombIDE.FindInFiles.NoResults", FindText);
	}

	// The fields that decide what a search finds.
	private readonly record struct SearchSignature(string Find, bool UseRegex, bool MatchCase, bool MatchWholeWord, string Include, string Exclude);
}
