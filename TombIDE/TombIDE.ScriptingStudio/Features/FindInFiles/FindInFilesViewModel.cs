using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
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
/// <see cref="ResultTreeModel"/> (a node for each file with its number of matches, a child for each match). A newer search cancels the one that runs, and its late
/// files never reach the list. The exclude globs start with <c>.tide</c> and <c>.API</c> (the state folder of the project and the stubs of the Lua server, T46).
/// The text of an open document with unsaved changes is searched as the editor holds it.
/// </para>
/// <para>
/// Replace All shows the number of files and matches and asks (there is no preview in release 1, T47g), refuses a search that stopped at its limit (the files it did
/// not reach would keep their text), and applies one workspace edit over every file through the document session: one undo step, the open documents stay unsaved
/// for the user to look at, and the files no tab shows are written.
/// </para>
/// </remarks>
internal sealed partial class FindInFilesViewModel : ObservableObject, IDisposable
{
	private static readonly char[] s_globSeparators = [',', ';', '\n', '\r'];

	private readonly ScriptWorkspace _workspace;
	private readonly DocumentSession _documents;
	private readonly DocumentAccess _access;
	private readonly INavigationService _navigation;
	private readonly IMessageBoxService _messages;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;

	private CancellationTokenSource? _search;
	private bool _isDisposed;

	[ObservableProperty]
	private string _findText = string.Empty;

	[ObservableProperty]
	private string _replaceText = string.Empty;

	[ObservableProperty]
	private string _includeText = string.Empty;

	[ObservableProperty]
	private string _excludeText = ".tide, .API";

	[ObservableProperty]
	private bool _useRegex;

	[ObservableProperty]
	private bool _matchCase;

	[ObservableProperty]
	private bool _matchWholeWord;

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
	/// <param name="documents">The documents, which a replacement changes.</param>
	/// <param name="access">The text of the open documents and of the files.</param>
	/// <param name="navigation">The navigation service, which a row goes through.</param>
	/// <param name="messages">The message boxes of the confirmation.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="logger">The logger.</param>
	public FindInFilesViewModel(
		ScriptWorkspace workspace,
		DocumentSession documents,
		DocumentAccess access,
		INavigationService navigation,
		IMessageBoxService messages,
		ILocalizationService localization,
		IUiDispatcher dispatcher,
		ILogger<FindInFilesViewModel> logger)
	{
		_workspace = workspace;
		_documents = documents;
		_access = access;
		_navigation = navigation;
		_messages = messages;
		_localization = localization;
		_logger = logger;

		Results = new ResultTreeModel(dispatcher, exception => logger.LogWarning(exception, "The Find in Files results contained a fault."));
		Results.Activated += HandleActivated;
	}

	/// <summary>
	/// Occurs when the pane should take the keyboard focus on its find box (a command opened it).
	/// </summary>
	public event EventHandler? FocusRequested;

	/// <summary>
	/// Gets the tree of the results.
	/// </summary>
	public ResultTreeModel Results { get; }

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
	/// review 8 and 9; the tests shorten it). The tree list of the toolkit has no change that adds roots, so every show reloads all rows and costs more the more files there are.
	/// </summary>
	internal TimeSpan ProgressInterval { get; set; } = TimeSpan.FromMilliseconds(300);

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
		TimeSpan interval = ProgressInterval;
		var sinceShown = Stopwatch.StartNew();

		try
		{
			FileSearchHandle handle = FileSearchOperations.StartSearch(_workspace.ScriptFolder, query, CreateOptions(), cancellation.Token);

			await foreach (FileSearchFileResult file in handle.Files.WithCancellation(cancellation.Token))
			{
				found.Add(file);

				// The list grows as files arrive, without a rebuild for each one. Each show makes only the nodes of the files that arrived since the last one, but the tree list reloads
				// every row (it has no change that adds roots), so the cost of a search that finds many files grows with the square of their number if each batch shows: the list is
				// shown at most every 300 ms and each wait is twice the one before (a stall of the UI thread over 100 ms in the performance pass of phase 10, with 500 files and 6000
				// matches), and the end of the search shows the whole list once.
				if (found.Count % 25 == 0 && sinceShown.Elapsed >= interval)
				{
					Show(found, nodes);
					Status = _localization.Format("~TombIDE.FindInFiles.Progress", handle.Progress.Matches, handle.Progress.MatchedFiles, handle.Progress.FilesSearched);
					interval *= 2;
					sinceShown.Restart();
				}
			}

			FileSearchResult result = await handle.Completion.ConfigureAwait(true);

			Show(found, nodes, final: true);
			await Results.ExpandRootsAsync().ConfigureAwait(true);

			HasResults = found.Count > 0;
			Status = found.Count == 0
				? _localization.Format("~TombIDE.FindInFiles.NoResults", FindText)
				: _localization.Format(result.Truncated ? "~TombIDE.FindInFiles.ResultsTruncated" : "~TombIDE.FindInFiles.Results", result.Progress.Matches, result.Progress.MatchedFiles);
		}
		catch (OperationCanceledException)
		{
			// A newer search or Cancel ended this one; the newer search owns the list.
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The search for {Text} failed.", FindText);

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
		_search?.Cancel();

		IsSearching = false;
		Status = _localization["~TombIDE.FindInFiles.Canceled"];
	}

	/// <summary>
	/// Replaces every match of the last search, after the user confirmed the counts.
	/// </summary>
	/// <returns>A task that completes when the files were changed or the user declined.</returns>
	/// <remarks>
	/// A search that runs is canceled first (it would overwrite the list after the replacement). The text of the closed files is read first, and the edits are planned in
	/// one step on the UI thread right after, from the editor text of the open documents, so no typing, reload or server edit can change a text between its reading and
	/// its planning; when the planned count differs from the confirmed one the replacement is not applied.
	/// </remarks>
	[RelayCommand]
	public async Task ReplaceAllAsync()
	{
		if (!TryCreateQuery(out FileSearchQuery? query) || query is null)
			return;

		_search?.Cancel();

		using var cancellation = new CancellationTokenSource();

		_search = cancellation;

		IsSearching = true;

		try
		{
			await ReplaceCoreAsync(query, cancellation.Token).ConfigureAwait(true);
		}
		catch (OperationCanceledException)
		{
			// The replacement was canceled before it changed anything.
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The replacement of {Text} failed.", FindText);

			Status = _localization.Format("~TombIDE.FindInFiles.ReplaceFailed", exception.Message);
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

	private async Task ReplaceCoreAsync(FileSearchQuery query, CancellationToken cancellationToken)
	{
		FileSearchHandle handle = FileSearchOperations.StartSearch(_workspace.ScriptFolder, query, CreateOptions(), cancellationToken);
		List<FileSearchFileResult> found = [];

		await foreach (FileSearchFileResult file in handle.Files.WithCancellation(cancellationToken))
			found.Add(file);

		FileSearchResult result = await handle.Completion.ConfigureAwait(true);

		// A search that stopped at its limit lists only the files it reached, so a replacement over them would leave the others as they were.
		if (result.Truncated)
		{
			Status = _localization.Format("~TombIDE.FindInFiles.ReplaceTruncated", query.MaxMatches, query.MaxMatchedFiles);

			return;
		}

		FileSearchFileResult[] files = [.. found.OrderBy(static file => file.FilePath, StringComparer.OrdinalIgnoreCase)];
		int matches = files.Sum(static file => file.Matches.Count);

		if (files.Length == 0)
		{
			Status = _localization.Format("~TombIDE.FindInFiles.NoResults", FindText);

			return;
		}

		MessageBoxOutcome answer = await _messages
			.ShowAsync(
				_localization.Format("~TombIDE.FindInFiles.ReplacePrompt", matches, files.Length, FindText, ReplaceText),
				_localization["~TombIDE.FindInFiles.ReplaceCaption"],
				MessageBoxButtons.YesNo,
				MessageBoxIcon.Question,
				MessageBoxDefaultButton.Button2)
			.ConfigureAwait(true);

		if (answer != MessageBoxOutcome.Yes)
			return;

		// The files no tab shows are read now (the awaits are here), the open documents in the planning step below.
		var closedTexts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		foreach (FileSearchFileResult file in files)
		{
			if (_access.TryGetOpenText(DocumentUri.FromLocalPath(file.FilePath)) is not null)
				continue;

			if (await _access.GetSnapshotAsync(file.FilePath, cancellationToken).ConfigureAwait(true) is { } snapshot)
				closedTexts[file.FilePath] = snapshot.GetText(0, snapshot.TextLength);
		}

		// One step with no await: the texts are the ones the edits are planned on, and the apply starts from them at once.
		var documentEdits = new List<TextDocumentEdit>();

		foreach (FileSearchFileResult file in files)
		{
			string? text = _access.TryGetOpenText(DocumentUri.FromLocalPath(file.FilePath)) ?? closedTexts.GetValueOrDefault(file.FilePath);

			if (text is null)
				continue;

			IReadOnlyList<FileSearchEdit> edits = FileSearchOperations.PlanReplacement(text, query, ReplaceText);

			if (edits.Count > 0)
			{
				documentEdits.Add(new TextDocumentEdit(
					DocumentUri.FromLocalPath(file.FilePath),
					[.. edits.Select(static edit => new TextEdit(new TextPositionRange(new TextPosition(edit.Line, edit.Character), new TextPosition(edit.EndLine, edit.EndCharacter)), edit.NewText))]));
			}
		}

		int replacements = documentEdits.Sum(static edit => edit.TextEdits.Count);

		// What the user confirmed is what is replaced: a text that changed since the search gives another count, and nothing is touched.
		if (replacements != matches)
		{
			Status = _localization.Format("~TombIDE.FindInFiles.ReplaceChanged", matches, replacements);

			return;
		}

		DocumentEditResult applied = await _documents.ApplyEditAsync(new WorkspaceEdit(documentEdits), _localization.Format("~TombIDE.FindInFiles.ReplaceDescription", FindText, ReplaceText), cancellationToken: CancellationToken.None).ConfigureAwait(true);

		string report = applied.Succeeded
			? _localization.Format("~TombIDE.FindInFiles.Replaced", replacements, applied.ChangedDocuments)
			: _localization.Format("~TombIDE.FindInFiles.ReplaceFailed", applied.Failure ?? string.Empty);

		// The matches are gone (or changed): the list is read again, and what the replacement did stays in the status line.
		if (applied.Succeeded)
		{
			_search = null;
			IsSearching = false;

			await FindAsync().ConfigureAwait(true);
		}

		Status = report;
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
		Results.Dispose();
	}

	// A search that cannot run leaves no list of the search before it, which no longer answers what the boxes say.
	private void ClearResults()
	{
		Results.SetRoots([]);

		HasResults = false;
	}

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

	// Makes the nodes of the files that came since the last show and sets the roots. The files come in the order of the walk; the end of the search sorts them by path.
	private void Show(IReadOnlyList<FileSearchFileResult> files, List<ResultNode> nodes, bool final = false)
	{
		string root = Path.GetFullPath(_workspace.ScriptFolder);

		for (int i = nodes.Count; i < files.Count; i++)
			nodes.Add(ToNode(files[i], root));

		Results.SetRoots(final ? [.. nodes.OrderBy(static node => node.Tooltip, StringComparer.OrdinalIgnoreCase)] : [.. nodes]);
	}

	private static ResultNode ToNode(FileSearchFileResult file, string root)
	{
		string key = "file:" + file.FilePath;
		string relative = Path.GetRelativePath(root, file.FilePath);

		return new ResultNode(
			key,
			relative.StartsWith("..", StringComparison.Ordinal) ? file.FilePath : relative,
			[.. file.Matches.Select(match => new ResultNode(
				key + ":" + match.Offset.ToString(CultureInfo.InvariantCulture),
				(match.Line + 1).ToString(CultureInfo.InvariantCulture) + ": " + match.Preview.Trim(),
				[])
			{
				Tooltip = match.Preview,
				Payload = NavigationTarget.ForFile(file.FilePath, new TextPositionRange(new TextPosition(match.Line, match.Character), new TextPosition(match.EndLine, match.EndCharacter)))
			})])
		{
			Tooltip = file.FilePath,
			IconKey = ResultIcons.ForFile(file.FilePath),
			Badge = file.Matches.Count.ToString(CultureInfo.CurrentCulture),
			Payload = NavigationTarget.ForFile(file.FilePath)
		};
	}

	private void HandleActivated(object? sender, ResultActivatedEventArgs e)
		=> _ = NavigateAsync(e.Nodes[0]);
}
