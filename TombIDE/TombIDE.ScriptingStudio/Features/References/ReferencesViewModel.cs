using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Navigation;
using TombLib.Scripting;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.References;

/// <summary>
/// Find All References and Rename Symbol (plan phase 7, T47g): the references of the name at the caret in the shared grouped results tree, and a rename that asks for
/// the new name and, when it reaches other files, for confirmation with the counts.
/// </summary>
/// <remarks>
/// <para>
/// The references come from the <c>IReferenceProvider</c> of the language features of the active editor (Lua through the language server today; a language with
/// none says so in the pane). A row is a file with its number of references and a row for each place with the text of the line; Enter or a double-click goes
/// there through the navigation service. Rename takes the name with a prompt that refuses an empty name or the same one, asks the provider for the edits, and
/// applies them as one workspace edit (one undo step). There is no preview in release 1 (T47g): an edit that touches only the active document is applied at once
/// (one Undo takes it back), and an edit that reaches other files is described first (the number of places and files) and confirmed.
/// </para>
/// </remarks>
internal sealed partial class ReferencesViewModel : ObservableObject, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly DocumentAccess _access;
	private readonly INavigationService _navigation;
	private readonly IMessageBoxService _messages;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;
	private readonly string _scriptFolder;
	private readonly ResultNavigator _navigator;

	private bool _isDisposed;

	[ObservableProperty]
	private string _status = string.Empty;

	[ObservableProperty]
	private bool _isEmpty = true;

	[ObservableProperty]
	private string _symbol = string.Empty;

	/// <summary>
	/// Initializes a new instance of the <see cref="ReferencesViewModel"/> class.
	/// </summary>
	/// <param name="workspace">The workspace, whose script folder the file names are relative to.</param>
	/// <param name="documents">The documents, which a rename changes.</param>
	/// <param name="access">The text of the files, which gives a reference its line.</param>
	/// <param name="navigation">The navigation service, which a row goes through.</param>
	/// <param name="messages">The message boxes of the rename.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="navigator">Tells the next-result commands which list to walk.</param>
	/// <param name="logger">The logger.</param>
	public ReferencesViewModel(
		ScriptWorkspace workspace,
		DocumentSession documents,
		DocumentAccess access,
		INavigationService navigation,
		IMessageBoxService messages,
		ILocalizationService localization,
		ResultNavigator navigator,
		ILogger<ReferencesViewModel> logger)
	{
		_documents = documents;
		_access = access;
		_navigation = navigation;
		_messages = messages;
		_localization = localization;
		_logger = logger;
		_scriptFolder = workspace.ScriptFolder;
		_navigator = navigator;

		Tree = new ResultListModel();
		Tree.Activated += HandleActivated;
		Tree.Dismissed += HandleDismissed;
	}

	/// <summary>
	/// Occurs when the pane should be shown (a search found references or has something to say).
	/// </summary>
	public event EventHandler? ShowRequested;

	/// <summary>
	/// Gets the tree of the references.
	/// </summary>
	public ResultListModel Tree { get; }

	/// <summary>
	/// Gets the text of the empty state.
	/// </summary>
	public string EmptyText
		=> _documents.HoverActionShortcut?.Invoke(ScriptHoverAction.FindReferences) is { Length: > 0 } keys
			? _localization.Format("~TombIDE.References.Empty", keys)
			: _localization["~TombIDE.References.EmptyUnbound"];

	/// <summary>
	/// Tells the pane that the keys of the command changed, so its empty text names the keys that are bound now.
	/// </summary>
	public void RefreshEmptyText()
		=> OnPropertyChanged(nameof(EmptyText));

	/// <summary>
	/// Finds every reference to the name at the caret of an editor and lists them.
	/// </summary>
	/// <param name="view">The editor.</param>
	/// <returns>A task that completes when the list shows the answer.</returns>
	public Task FindAsync(ScriptEditorView view)
		=> FindAtAsync(view, view.Editor.CaretOffset);

	/// <summary>
	/// Finds every reference to the name at an offset of an editor and lists them: what the link of the hover card asks for the item under the pointer, which the caret does not address.
	/// </summary>
	/// <param name="view">The editor.</param>
	/// <param name="offset">The offset of the name.</param>
	/// <returns>A task that completes when the list shows the answer.</returns>
	public Task FindAtAsync(ScriptEditorView view, int offset)
		=> ListAsync(WordAt(view, offset), () => view.FindReferencesAtAsync(offset), _ => Summarize(), "The references of {Word} could not be read.");

	/// <summary>
	/// Lists the implementations that a Go to Implementation found but did not go to (several, or one that could not be reached), in the list of the pane.
	/// </summary>
	/// <param name="view">The editor whose caret asked.</param>
	/// <param name="implementations">The implementations, with the document of each (none for the document of the editor).</param>
	/// <returns>A task that completes when the list shows them.</returns>
	public Task ShowImplementationsAsync(ScriptEditorView view, IReadOnlyList<DefinitionLocation> implementations)
	{
		List<ReferenceLocation> places = [];

		foreach (DefinitionLocation implementation in implementations)
		{
			if ((implementation.DocumentUri ?? view.DocumentUri) is { } uri)
				places.Add(new ReferenceLocation(uri, implementation.SelectionRange ?? implementation.TargetRange));
		}

		string word = WordAt(view, view.Editor.CaretOffset);

		return ListAsync(
			word,
			() => Task.FromResult<IReadOnlyList<ReferenceLocation>>(places),
			count => count == 1 ? _localization.Format("~TombIDE.References.ImplementationsOne", word) : _localization.Format("~TombIDE.References.Implementations", count, word),
			"The implementations of {Word} could not be listed.");
	}

	// Shows a list of places in the tree, with the line that says what it holds, and asks for the pane.
	private async Task ListAsync(string word, Func<Task<IReadOnlyList<ReferenceLocation>>> readAsync, Func<int, string> describe, string failureMessage)
	{
		try
		{
			IReadOnlyList<ReferenceLocation> places = await readAsync().ConfigureAwait(true);

			Symbol = word;
			Tree.SetRoots(await BuildAsync(places).ConfigureAwait(true));

			IsEmpty = places.Count == 0;
			Status = places.Count == 0 ? _localization.Format("~TombIDE.References.None", word) : describe(places.Count);

			if (!IsEmpty)
				_navigator.Use(Tree);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, failureMessage, word);

			Status = _localization.Format("~TombIDE.References.Failed", exception.Message);
		}

		ShowRequested?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Renames the symbol at the caret of an editor: asks for the name, gets the edits of the language, asks when they reach other files, and applies them as one step.
	/// </summary>
	/// <param name="view">The editor.</param>
	/// <returns>A task that completes when the rename was applied or given up.</returns>
	public async Task RenameAsync(ScriptEditorView view)
	{
		ArgumentNullException.ThrowIfNull(view);

		RenamePreparationResult prepared = await view.PrepareRenameAsync().ConfigureAwait(true);

		if (prepared.Outcome != RenamePreparationOutcome.Renameable || prepared.Preparation is not { } preparation)
		{
			await _messages.ShowAsync(prepared.Message ?? _localization["~TombIDE.References.NotRenameable"], _localization["~TombIDE.References.RenameCaption"], MessageBoxButtons.OK, MessageBoxIcon.Information).ConfigureAwait(true);

			return;
		}

		MessageBoxPromptResult answer = await _messages
			.PromptAsync(
				_localization.Format("~TombIDE.References.RenamePrompt", preparation.Placeholder),
				_localization["~TombIDE.References.RenameCaption"],
				new MessageBoxPromptOptions
				{
					InitialValue = preparation.Placeholder,
					Validate = text => string.IsNullOrWhiteSpace(text) ? _localization["~TombIDE.References.NameRequired"] : text == preparation.Placeholder ? _localization["~TombIDE.References.NameUnchanged"] : null
				})
			.ConfigureAwait(true);

		if (answer.Outcome != MessageBoxOutcome.OK || answer.Text is not { Length: > 0 } newName)
			return;

		RenameResult renamed = await view.GetRenameEditsAsync(newName).ConfigureAwait(true);

		if (renamed.Outcome == RenameOutcome.Canceled)
			return;

		if (renamed.Outcome != RenameOutcome.Edited || renamed.Edit is not { DocumentEdits.Count: > 0 } edit)
		{
			await _messages.ShowAsync(DescribeFailedRename(renamed), _localization["~TombIDE.References.RenameCaption"], MessageBoxButtons.OK, MessageBoxIcon.Information).ConfigureAwait(true);

			return;
		}

		int places = edit.DocumentEdits.Sum(static documentEdit => documentEdit.TextEdits.Count);
		bool reachesOtherFiles = edit.DocumentEdits.Any(documentEdit => view.DocumentUri is not { } own || !_documents.IdentityPolicy.Comparer.Equals(documentEdit.DocumentUri, own));

		if (reachesOtherFiles)
		{
			MessageBoxOutcome confirmed = await _messages
				.ShowAsync(
					_localization.Format("~TombIDE.References.RenameConfirm", preparation.Placeholder, newName, places, edit.DocumentEdits.Count),
					_localization["~TombIDE.References.RenameCaption"],
					MessageBoxButtons.YesNo,
					MessageBoxIcon.Question,
					MessageBoxDefaultButton.Button1)
				.ConfigureAwait(true);

			if (confirmed != MessageBoxOutcome.Yes)
				return;
		}

		DocumentEditResult applied = await _documents.ApplyEditAsync(edit, _localization.Format("~TombIDE.References.RenameDescription", preparation.Placeholder, newName)).ConfigureAwait(true);

		Status = applied.Succeeded
			? _localization.Format("~TombIDE.References.Renamed", places, applied.ChangedDocuments)
			: _localization.Format("~TombIDE.References.RenameFailed", applied.Failure ?? string.Empty);
	}

	/// <summary>
	/// Removes the references from the pane, as they were before the first search.
	/// </summary>
	[RelayCommand]
	public void Clear()
	{
		Tree.SetRoots([]);

		Symbol = string.Empty;
		Status = string.Empty;
		IsEmpty = true;
	}

	/// <summary>
	/// Goes to the place of a reference.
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

		Tree.Activated -= HandleActivated;
		Tree.Dismissed -= HandleDismissed;
	}

	// The text for a rename that produced no edit to apply; the message of a rejection is the language server's own, and a server that gave no answer is told apart from a rename that
	// changes nothing.
	private string DescribeFailedRename(RenameResult renamed)
		=> renamed.Outcome switch
		{
			RenameOutcome.Rejected when !string.IsNullOrWhiteSpace(renamed.Message) => renamed.Message,
			RenameOutcome.Unsupported => _localization["~TombIDE.References.NotRenameable"],
			RenameOutcome.FileOperationsWithheld => _localization["~TombIDE.References.RenameFileOperations"],
			RenameOutcome.Failed => _localization["~TombIDE.References.RenameUnavailable"],
			_ => _localization["~TombIDE.References.NoEdits"]
		};

	// "3 references in 2 files", with the singular where it applies; the symbol is shown beside it.
	private string Summarize()
	{
		int count = Tree.MatchCount;
		int files = Tree.GroupCount;

		return count == 1
			? _localization["~TombIDE.References.FoundOne"]
			: files == 1 ? _localization.Format("~TombIDE.References.FoundInOneFile", count) : _localization.Format("~TombIDE.References.Found", count, files);
	}

	private static string WordAt(ScriptEditorView view, int offset)
	{
		string text = view.Editor.Text;
		int position = Math.Clamp(offset, 0, text.Length);
		int start = position;
		int end = position;

		while (start > 0 && IsWordCharacter(text[start - 1]))
			start--;

		while (end < text.Length && IsWordCharacter(text[end]))
			end++;

		return text[start..end];
	}

	private static bool IsWordCharacter(char c)
		=> char.IsLetterOrDigit(c) || c == '_';

	// One row for each file with a row for each place; the line of a place is read from the open text or the file, once for each file.
	private async Task<IReadOnlyList<ResultNode>> BuildAsync(IReadOnlyList<ReferenceLocation> references)
	{
		string root = Path.GetFullPath(_scriptFolder);
		var files = new List<ResultNode>();

		foreach (IGrouping<string, ReferenceLocation> group in references.GroupBy(static reference => reference.DocumentUri.LocalPath ?? string.Empty, StringComparer.OrdinalIgnoreCase).Where(static group => group.Key.Length > 0).OrderBy(static group => group.Key, StringComparer.OrdinalIgnoreCase))
		{
			string[] lines = await ReadLinesAsync(group.Key).ConfigureAwait(true);
			string relative = Path.GetRelativePath(root, group.Key);
			string label = relative.StartsWith("..", StringComparison.Ordinal) ? group.Key : relative;
			string key = "file:" + group.Key;
			var places = new List<ResultNode>();

			foreach (ReferenceLocation reference in group.OrderBy(static reference => reference.Range.Start.Line).ThenBy(static reference => reference.Range.Start.Character))
			{
				int line = reference.Range.Start.Line;
				string text = line < lines.Length ? lines[line] : string.Empty;

				// A reference that spans lines marks the rest of its first line.
				int length = reference.Range.End.Line == line ? reference.Range.End.Character - reference.Range.Start.Character : text.Length - reference.Range.Start.Character;
				var match = ResultMatchText.Create(line + 1, text, reference.Range.Start.Character, length);

				places.Add(new ResultNode(key + ":" + line.ToString(CultureInfo.InvariantCulture) + ":" + reference.Range.Start.Character.ToString(CultureInfo.InvariantCulture), (line + 1).ToString(CultureInfo.InvariantCulture) + ": " + text.Trim(), [])
				{
					Tooltip = text.Trim(),
					AccessibleName = _localization.Format("~TombIDE.Results.MatchName", label, line + 1, match.Text),
					MatchText = match,
					Payload = new NavigationTarget(reference.DocumentUri, reference.Range)
				});
			}

			files.Add(new ResultNode(key, label, places)
			{
				Badge = places.Count.ToString(CultureInfo.CurrentCulture),
				AccessibleName = _localization.Format("~TombIDE.Results.GroupName", label, places.Count),
				Tooltip = group.Key,
				IconKey = ResultIcons.ForFile(group.Key),
				Payload = NavigationTarget.ForFile(group.Key)
			});
		}

		return files;
	}

	private async Task<string[]> ReadLinesAsync(string path)
	{
		try
		{
			if (await _access.GetSnapshotAsync(path).ConfigureAwait(true) is { } snapshot)
				return snapshot.GetText(0, snapshot.TextLength).Split('\n').Select(static line => line.TrimEnd('\r')).ToArray();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.LogDebug(exception, "The file {Path} could not be read for the References list.", path);
		}

		return [];
	}

	// The user removed a reference or a file from the list: the summary counts what is left.
	private void HandleDismissed(object? sender, EventArgs e)
	{
		IsEmpty = !Tree.HasResults;
		Status = IsEmpty ? _localization.Format("~TombIDE.References.None", Symbol) : Summarize();
	}

	private void HandleActivated(object? sender, ResultActivatedEventArgs e)
		=> _ = NavigateAsync(e.Nodes[0]);
}
