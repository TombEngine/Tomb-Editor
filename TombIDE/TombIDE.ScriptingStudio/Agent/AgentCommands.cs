using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Editor;
using Nickelony.CodeKit.Editor.Commands;
using Nickelony.CodeKit.Editor.Context;
using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.FileSearch;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Building;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The commands that an agent can reach (plan T7, phase 9): the editor commands of <c>Nickelony.CodeKit.Editor.Commands</c> over the documents of the studio, the build, and the search in
/// the files of the script folder. A project-scoped slice: a startup step that registers its commands with the command host and disposes the handle with the scope.
/// </summary>
/// <remarks>
/// <para>
/// The commands are in the catalog of the host like every other command, and the bridge reaches only the ones that the rule of <see cref="AgentSettings"/> names, so registering them
/// gives an agent nothing until the user turns the bridge on and allows them. They work on the files below the script folder: a path outside it is refused before any hook sees it.
/// </para>
/// <para>
/// Reading is from what the user sees: the text of an open document is the text of its editor (typing that was not published yet included), and the problems are those of the Problems
/// list. A build saves every modified document first, as the Build command does, so the permission says so.
/// </para>
/// </remarks>
internal sealed class AgentCommands(
	CommandHost host,
	DocumentSession documents,
	DocumentAccess access,
	ProblemsService problems,
	BuildService build,
	AgentChangeReview review,
	ScriptWorkspace workspace,
	IUiDispatcher dispatcher,
	ILogger<AgentCommands> logger) : IStudioStartupStep, IDisposable
{
	internal const int MaxSearchResults = 200;

	private readonly Dictionary<ScriptEditorView, EditorContextDocument> _contextDocuments = [];

	private EditorContextService? _context;
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_context = new EditorContextService(dispatcher);

		documents.ViewOpened += HandleViewsChanged;
		documents.ViewClosing += HandleViewClosing;
		documents.ActiveViewChanged += HandleViewsChanged;

		Synchronize();

		_registration = host.Register("studio.agent", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		documents.ViewOpened -= HandleViewsChanged;
		documents.ViewClosing -= HandleViewClosing;
		documents.ActiveViewChanged -= HandleViewsChanged;

		_registration?.Dispose();

		foreach (EditorContextDocument document in _contextDocuments.Values)
			document.Dispose();

		_contextDocuments.Clear();
		_context?.Dispose();
	}

	private List<CommandDescriptor> CreateCommands()
	{
		var hooks = new EditorCommandHooks
		{
			OpenDocumentAsync = OpenDocumentAsync,
			ReadTextAsync = ReadTextAsync,
			GetDocumentVersionAsync = GetDocumentVersionAsync,
			ReadDiagnosticsAsync = ReadDiagnosticsAsync,
			ReadWorkspaceDiagnosticsAsync = ReadWorkspaceDiagnosticsAsync,
			ReviewChangeAsync = (request, cancellationToken) => review.ReviewAsync(request, ReadTextAsync, cancellationToken)
		};

		List<CommandDescriptor> commands =
		[
			.. EditorCommandFactory.CreateCommands(_context!, hooks, documents.Identity, new EditorCommandOptions { WorkspaceRoots = [Path.GetFullPath(workspace.ScriptFolder)] })
		];

		commands.Add(CreateBuildCommand());
		commands.Add(CreateFindCommand());

		return commands;
	}

	// One document stands for each file, so a split that shows a file twice lists it once; the active view stands for its file when it is one of the two.
	private void Synchronize()
	{
		if (_context is null)
			return;

		List<ScriptEditorView> chosen = [];

		foreach (ScriptEditorView view in documents.Views.Where(static view => view.DocumentUri is not null))
		{
			int index = chosen.FindIndex(other => documents.Identity.Comparer.Equals(other.DocumentUri!, view.DocumentUri!));

			if (index < 0)
				chosen.Add(view);
			else if (view == documents.ActiveView)
				chosen[index] = view;
		}

		foreach (ScriptEditorView gone in _contextDocuments.Keys.Where(view => !chosen.Contains(view)).ToList())
		{
			_contextDocuments[gone].Dispose();
			_ = _contextDocuments.Remove(gone);
		}

		var list = new List<IEditorContextDocument>();

		foreach (ScriptEditorView view in chosen)
		{
			if (_contextDocuments.TryGetValue(view, out EditorContextDocument? existing) && !documents.Identity.Comparer.Equals(existing.DocumentUri, view.DocumentUri!))
			{
				// A rename gives the view another URI, and a context document keeps the one it was built with.
				existing.Dispose();
				_ = _contextDocuments.Remove(view);
			}

			if (!_contextDocuments.TryGetValue(view, out EditorContextDocument? document))
			{
				ScriptEditorView captured = view;
				DocumentUri uri = view.DocumentUri!;

				document = new EditorContextDocument(
					editor: view.Editor.GetCodeEditor(),
					documentUri: uri,
					isActive: () => captured == documents.ActiveView,
					languageId: documents.BindingOf(view)?.Language.Id.Value,
					isDirty: () => documents.IsModified(uri));

				_contextDocuments[view] = document;
			}

			list.Add(document);
		}

		_context.SetDocuments(list);
	}

	private void HandleViewsChanged(object? sender, EventArgs e)
		=> Synchronize();

	// The view is still in the layout while it closes, so the list is made after the close.
	private void HandleViewClosing(object? sender, DocumentViewEventArgs e)
		=> dispatcher.Post(Synchronize, UiDispatcherPriority.Background);

	private async Task<CodeEditor?> OpenDocumentAsync(DocumentUri uri, CancellationToken cancellationToken)
	{
		// A path that names no file would open as a new empty document, which an agent that mistyped a name does not mean; a link that leads out of the script folder is no file of it.
		if (uri.LocalPath is not { } path || !File.Exists(path) || !TryGetScriptFile(path, out string? openPath))
			return null;

		// The file that was checked is the file that opens: what the final path leads to, written below the folder as the workspace spells it, so a tab that is open or opens later
		// is found under the one URI that the explorer and the editor commands use.
		EditorTab? tab = await documents.OpenAsync(openPath, editorId: TextStudioEditor.Id, cancellationToken: cancellationToken).ConfigureAwait(true);

		if (DocumentSession.ViewOf(tab) is not { } view)
			return null;

		// The layout of the view runs before a position scrolls it.
		view.Editor.UpdateLayout();
		Synchronize();

		return view.Editor.GetCodeEditor();
	}

	// The text of an open document is the text of its editor, published to the store first, so a change that is proposed against it is diffed against what the store holds; a file that no
	// tab shows is read the way the studio opens it.
	private async Task<string?> ReadTextAsync(DocumentUri uri, CancellationToken cancellationToken)
	{
		if (uri.LocalPath is null)
			return null;

		// The library compares the text of a path with the script folder; a junction or a symbolic link inside the folder can lead out of it, and what is read or reviewed is the file it
		// leads to, so that is refused here (phase 9 review 8). The document is the one that the workspace knows by its own spelling, whatever spelling the caller used.
		if (!TryGetScriptDocument(uri, out DocumentUri? document, out string? readPath))
			throw new CommandUnavailableException("The path leads outside the script folder through a link.");

		if (documents.Layout.FindTab(document) is not null)
		{
			_ = await documents.Coordinator.PublishPendingEditsAsync(document, cancellationToken).ConfigureAwait(true);

			return await access.TryGetOpenTextAsync(document).ConfigureAwait(true);
		}

		if (!File.Exists(readPath))
			return null;

		ITextSnapshot? snapshot = await access.GetSnapshotAsync(readPath, cancellationToken).ConfigureAwait(true);

		return snapshot?.GetText(0, snapshot.TextLength);
	}

	private async Task<long?> GetDocumentVersionAsync(DocumentUri uri, CancellationToken cancellationToken)
	{
		if (!TryGetScriptDocument(uri, out DocumentUri? document, out _) || documents.Layout.FindTab(document) is null)
			return null;

		_ = await documents.Coordinator.PublishPendingEditsAsync(document, cancellationToken).ConfigureAwait(true);

		return documents.Store.TryGetSnapshot(document, out DocumentSnapshot? snapshot) ? snapshot.Version : null;
	}

	private async Task<DocumentDiagnostics?> ReadDiagnosticsAsync(DocumentUri uri, CancellationToken cancellationToken)
	{
		if (!TryGetScriptDocument(uri, out DocumentUri? document, out string? path) || !File.Exists(path))
			return null;

		long? version = await GetDocumentVersionAsync(document, cancellationToken).ConfigureAwait(true);

		return Describe(document, version, CollectProblems().Where(entry => documents.Identity.Comparer.Equals(entry.DocumentUri, document)));
	}

	private Task<IReadOnlyList<DocumentDiagnostics>> ReadWorkspaceDiagnosticsAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<DocumentDiagnostics> all =
		[
			.. CollectProblems()
				.GroupBy(static entry => entry.DocumentUri, documents.Identity.Comparer)
				.Select(group => Describe(group.Key, version: null, group))
		];

		return Task.FromResult(all);
	}

	private bool TryGetScriptFile(string path, [NotNullWhen(true)] out string? openPath)
		=> TryGetScriptFile(workspace.ScriptFolder, path, out openPath);

	private bool TryGetScriptDocument(DocumentUri uri, [NotNullWhen(true)] out DocumentUri? document, [NotNullWhen(true)] out string? openPath)
		=> TryGetScriptDocument(workspace.ScriptFolder, uri, out document, out openPath);

	// The document as the workspace knows it: the URI of the file that the path finally leads to, written below the script folder as the workspace spells it, so a tab, a buffer, a
	// version and a diagnostic are found whatever spelling the caller used (a junction, a mapped drive or a short name).
	internal static bool TryGetScriptDocument(string scriptFolder, DocumentUri uri, [NotNullWhen(true)] out DocumentUri? document, [NotNullWhen(true)] out string? openPath)
	{
		document = null;
		openPath = null;

		if (uri.LocalPath is not { } path || !TryGetScriptFile(scriptFolder, path, out openPath))
			return false;

		document = DocumentUri.FromLocalPath(openPath);

		return true;
	}

	// A link inside the script folder can lead out of it, so the folder and the path are resolved once each and the final paths decide. A caller that opens the file gets the part
	// below the final folder written below the folder as the workspace spells it (the folder may sit on a junction, a mapped drive or a short name); that path holds no link below the
	// folder, and it is the spelling that the tabs, the explorer and the editor commands know the file by.
	internal static bool TryGetScriptFile(string scriptFolder, string path, [NotNullWhen(true)] out string? openPath)
	{
		openPath = null;

		string fullPath;
		string folder;

		try
		{
			fullPath = Path.GetFullPath(path);
			folder = Path.GetFullPath(scriptFolder);
		}
		catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return false;
		}

		// The gate of the library never opens a path that is spelled on another volume, server or share than the folder; the answer is taken from the final paths below.
		if (!LocalPath.IsFolderOrDescendantThroughLinks(fullPath, folder, LocalPathComparisonPolicy.CaseInsensitive))
			return false;

		if (!LocalPath.TryGetFinalPath(folder, out string? finalFolder) || !LocalPath.TryGetFinalPath(fullPath, out string? finalPath))
			return false;

		if (!LocalPath.TryGetRelativePath(finalPath, finalFolder, LocalPathComparisonPolicy.CaseInsensitive, out string? relative))
			return false;

		openPath = relative.Length == 0 ? folder : Path.Combine(folder, relative);

		return true;
	}

	private DocumentDiagnostics Describe(DocumentUri uri, long? version, IEnumerable<ProblemEntry> entries)
		=> new(uri, documents.Layout.FindTab(uri) is not null, version, [.. entries.Select(static entry => new DiagnosticContext(entry.Severity, entry.Message, entry.Code, entry.Source, entry.Range))]);

	// The Problems list groups its entries by the choices of its view; the agent reads them all, flat.
	private List<ProblemEntry> CollectProblems()
	{
		var entries = new List<ProblemEntry>();

		Collect(problems.Tracker.Groups);

		return entries;

		void Collect(IReadOnlyList<ProblemGroup> groups)
		{
			foreach (ProblemGroup group in groups)
			{
				entries.AddRange(group.Entries);
				Collect(group.Children);
			}
		}
	}

	private CommandDescriptor CreateBuildCommand()
		=> CommandDescriptor
			.Create<string>(AgentCommandIds.Build, CommandKind.Action, async (_, cancellationToken) =>
			{
				if (!build.HasBuilders)
					throw new CommandUnavailableException("The engine of this project has no script build.");

				BuildOutcome? outcome = await build.BuildAsync(cancellationToken).ConfigureAwait(true);

				if (outcome is null)
					throw new CommandUnavailableException("The build did not run.");

				int errors = outcome.Problems.Count(static problem => problem.Severity == DiagnosticSeverity.Error);

				return outcome.Succeeded
					? $"Build succeeded in {outcome.Duration.TotalSeconds:0.0} s with {outcome.Problems.Count} problem(s). Read them with editor.getWorkspaceDiagnostics."
					: $"Build failed with {errors} error(s) and {outcome.Problems.Count - errors} other problem(s). Read them with editor.getWorkspaceDiagnostics.";
			})
			.WithTitle("Build the Script")
			.WithCategory("Build")
			.WithDescription("Builds the script of the project the way the Build command of the user does: every modified document is saved first, then the compiler runs. The answer says whether it succeeded; the problems are in editor.getWorkspaceDiagnostics.");

	private CommandDescriptor CreateFindCommand()
		=> CommandDescriptor
			.Create<FindInFilesArguments, FindInFilesResult>(AgentCommandIds.FindInFiles, CommandKind.Query, FindInFilesAsync)
			.WithTitle("Find in Files")
			.WithCategory("Search")
			.WithDescription($"Searches the files of the script folder for a text or a regular expression, the unsaved text of open documents included, and lists the matches with their file, line and character (zero-based). At most {MaxSearchResults} matches are returned; narrow the search with include globs when it says there are more.");

	private async Task<FindInFilesResult> FindInFilesAsync(FindInFilesArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		if (string.IsNullOrEmpty(arguments.Text))
			throw new CommandInvalidArgumentsException("The text to find is empty.");

		var query = new FileSearchQuery(arguments.Text)
		{
			UseRegex = arguments.UseRegex,
			MatchCase = arguments.MatchCase,
			MatchWholeWord = arguments.MatchWholeWord,
			IncludeGlobs = arguments.Include ?? [],
			ExcludeGlobs = arguments.Exclude ?? [],
			PathComparison = LocalPathComparisonPolicy.CaseInsensitive
		};

		if (query.Validate() is { } reason)
			throw new CommandInvalidArgumentsException(reason);

		// An editor gives its text on the UI thread only, so the unsaved text is copied before the search starts on a pool thread.
		IReadOnlyDictionary<string, string> buffers = access.GetOpenBuffers();
		FindInFilesResult result = await SearchAsync(Path.GetFullPath(workspace.ScriptFolder), query, path => buffers.GetValueOrDefault(path), cancellationToken).ConfigureAwait(true);

		logger.LogDebug("An agent searched for {Text}: {Count} match(es).", arguments.Text, result.Matches.Count);

		return result;
	}

	/// <summary>
	/// Searches a folder and stops at <see cref="MaxSearchResults"/> matches: the walk and the reading of the files end there, they do not run on to the last file of a large folder.
	/// </summary>
	/// <param name="root">The folder.</param>
	/// <param name="query">The query.</param>
	/// <param name="unsavedText">Gives the unsaved text of the open document that shows a file, or <see langword="null"/> to read the file; called once for each file the walk lists.</param>
	/// <param name="cancellationToken">A token of the caller; its cancellation propagates.</param>
	/// <returns>The matches, and whether there are more.</returns>
	internal static async Task<FindInFilesResult> SearchAsync(string root, FileSearchQuery query, Func<string, string?> unsavedText, CancellationToken cancellationToken)
	{
		var matches = new List<FindInFilesMatch>();
		bool more = false;

		// The search stops at the cap: the token that the operation reads is cancelled once there is one match more than the list holds, and that cancellation is the end of the search, not an
		// error (phase 9 review 15). A cancellation by the caller still propagates.
		using var capped = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		FileSearchHandle handle = FileSearchOperations.StartSearch(root, query, new FileSearchOptions { UnsavedText = unsavedText, NoBomEncodings = DocumentFormats.Candidates }, capped.Token);

		try
		{
			await foreach (FileSearchFileResult file in handle.Files.WithCancellation(capped.Token).ConfigureAwait(true))
			{
				foreach (FileSearchMatch match in file.Matches)
				{
					if (matches.Count >= MaxSearchResults)
					{
						more = true;

						break;
					}

					matches.Add(new FindInFilesMatch(Path.GetRelativePath(root, file.FilePath), match.Line, match.Character, match.Preview.Trim()));
				}

				if (more)
				{
					await capped.CancelAsync().ConfigureAwait(true);

					break;
				}
			}

			_ = await handle.Completion.ConfigureAwait(true);
		}
		catch (OperationCanceledException) when (more && !cancellationToken.IsCancellationRequested)
		{
			// The search that this call cancelled itself at the cap.
		}

		return new FindInFilesResult(matches, more);
	}
}

/// <summary>The arguments of <c>search.query</c>.</summary>
/// <param name="Text">The text, or the regular expression, to find.</param>
/// <param name="UseRegex">Whether the text is a regular expression.</param>
/// <param name="MatchCase">Whether the case of the letters counts.</param>
/// <param name="MatchWholeWord">Whether only whole words match.</param>
/// <param name="Include">Globs of the files to search, relative to the script folder, or none for all files.</param>
/// <param name="Exclude">Globs of the files to leave out.</param>
internal sealed record FindInFilesArguments(
	[property: Description("The text to find, or a regular expression when useRegex is true.")] string Text,
	[property: Description("True when text is a regular expression. False by default.")] bool UseRegex = false,
	[property: Description("True when the case of the letters counts. False by default.")] bool MatchCase = false,
	[property: Description("True when only whole words match. False by default.")] bool MatchWholeWord = false,
	[property: Description("Globs of the files to search, relative to the script folder, such as **/*.txt. Empty searches every file.")] string[]? Include = null,
	[property: Description("Globs of the files to leave out.")] string[]? Exclude = null);

/// <summary>One match of <c>search.query</c>.</summary>
/// <param name="File">The path of the file, relative to the script folder.</param>
/// <param name="Line">The line, counted from 0.</param>
/// <param name="Character">The character in the line, counted from 0 in UTF-16 code units.</param>
/// <param name="Preview">The text of the line.</param>
internal sealed record FindInFilesMatch(string File, int Line, int Character, string Preview);

/// <summary>The answer of <c>search.query</c>.</summary>
/// <param name="Matches">The matches, file by file.</param>
/// <param name="HasMore">Whether the search found more than it lists.</param>
internal sealed record FindInFilesResult(IReadOnlyList<FindInFilesMatch> Matches, bool HasMore);
