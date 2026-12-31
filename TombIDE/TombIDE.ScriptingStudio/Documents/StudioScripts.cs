using ICSharpCode.AvalonEdit.Document;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Navigation;
using TombLib.Scripting;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Gives the host the script files of the project as the documents of the studio have them.
/// </summary>
/// <remarks>
/// A scoped service: one for each opened project. A file that a tab shows tells of its changes itself; of any other file, the watcher of the script folder does.
/// </remarks>
internal sealed class StudioScripts : IStudioScripts, IProjectFilesListener, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly ScriptFileRules _files;
	private readonly ScriptEditing _editing;
	private readonly ScriptReviewing _reviewing;
	private readonly LanguageBindingRegistry _languages;
	private readonly ScriptWorkspace _workspace;
	private readonly INavigationService _navigation;
	private readonly ProjectScope _projectScope;
	private readonly ILogger<StudioScripts> _logger;

	// What an edit of the host left in the files, so the change that it raises names who made it.
	private readonly Dictionary<string, (long Revision, object Origin)> _written = new(StringComparer.OrdinalIgnoreCase);

	// The files that an edit of the host is renaming.
	private readonly Dictionary<string, object?> _renamed = new(StringComparer.OrdinalIgnoreCase);

	// The files that the host deletes or has deleted, until there is a new one under the name.
	private readonly HashSet<string> _deleted = new(StringComparer.OrdinalIgnoreCase);

	// The files of the edit that is being made.
	private HashSet<string>? _writing;

	private ScriptEditorView? _active;

	/// <summary>
	/// Initializes a new instance of the <see cref="StudioScripts"/> class.
	/// </summary>
	/// <param name="documents">The documents of the project.</param>
	/// <param name="files">Says which files are script files, and reads them.</param>
	/// <param name="editing">Makes the edits.</param>
	/// <param name="reviewing">Shows the edits to the user.</param>
	/// <param name="languages">The languages of the files.</param>
	/// <param name="workspace">The script folder.</param>
	/// <param name="navigation">Shows a place in a file.</param>
	/// <param name="projectScope">Tells the host that files are different which nobody was working in.</param>
	/// <param name="logger">The logger.</param>
	public StudioScripts(
		DocumentSession documents,
		ScriptFileRules files,
		ScriptEditing editing,
		ScriptReviewing reviewing,
		LanguageBindingRegistry languages,
		ScriptWorkspace workspace,
		INavigationService navigation,
		ProjectScope projectScope,
		ILogger<StudioScripts> logger)
	{
		_documents = documents;
		_files = files;
		_editing = editing;
		_reviewing = reviewing;
		_languages = languages;
		_workspace = workspace;
		_navigation = navigation;
		_projectScope = projectScope;
		_logger = logger;

		documents.Coordinator.AttachedDocumentChanged += HandleDocumentChanged;
		documents.Saved += HandleSaved;
		documents.ActiveViewChanged += HandleActiveViewChanged;

		Follow(documents.ActiveView);
	}

	/// <inheritdoc/>
	public event EventHandler<StudioScriptEventArgs>? Changed;

	/// <inheritdoc/>
	public event EventHandler<StudioScriptEventArgs>? Saved;

	/// <inheritdoc/>
	public event EventHandler? OpenFilesChanged;

	/// <inheritdoc/>
	public event EventHandler? ActiveChanged;

	/// <inheritdoc/>
	public async Task<IReadOnlyList<StudioScriptFile>> GetFilesAsync(CancellationToken cancellationToken = default)
	{
		string folder = _workspace.ScriptFolder;

		string[] paths = await Task.Run(() => FindFiles(folder, cancellationToken), cancellationToken).ConfigureAwait(true);

		return [.. paths.Select(path => Describe(_documents.InWorkspaceSpelling(path)))];
	}

	/// <inheritdoc/>
	public async Task<StudioScriptText?> ReadAsync(string path, CancellationToken cancellationToken = default)
	{
		if (_files.FindScript(path) is not { } filePath)
			return null;

		ScriptFileReading reading = await _files.ReadAsync(filePath, cancellationToken).ConfigureAwait(true);

		if (reading.File is { } file)
			return new StudioScriptText(Describe(filePath), file.Text, TextRevision.Of(file.Text));

		_logger.LogInformation(reading.Failure, "The script file {Path} was not read: {Problem}.", filePath, reading.Problem);

		// The file can have gone while it was read.
		return File.Exists(filePath) ? throw new IOException($"The script file {filePath} cannot be read: {reading.Failure?.Message ?? reading.Problem.ToString()}", reading.Failure) : null;
	}

	/// <inheritdoc/>
	public StudioScriptFile? Find(string path)
		=> _files.FindScript(path) is { } filePath && File.Exists(filePath) ? Describe(filePath) : null;

	/// <inheritdoc/>
	public StudioActiveScript? GetActive()
	{
		if (_documents.ActiveView is { DocumentUri.LocalPath: { } path } view)
			return IsScriptFile(path) ? Describe(path, view) : null;

		return _documents.ActiveEditor?.DocumentUri?.LocalPath is { } file && IsScriptFile(file) ? new StudioActiveScript(Describe(file), null) : null;
	}

	/// <inheritdoc/>
	public async Task<bool> ShowAsync(string path, TextPositionRange? range, CancellationToken cancellationToken = default)
	{
		if (_files.FindScript(path) is not { } filePath || !File.Exists(filePath))
			return false;

		return range is null
			? await _documents.OpenAsync(filePath, cancellationToken: cancellationToken).ConfigureAwait(true) is not null
			: await _navigation.GoToAsync(NavigationTarget.ForFile(filePath, range), cancellationToken: cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public async Task<bool> ShowLineAsync(string path, int line, CancellationToken cancellationToken = default)
	{
		if (_files.FindScript(path) is not { } filePath || !File.Exists(filePath))
			return false;

		EditorTab? tab = await _documents.OpenAsync(filePath, cancellationToken: cancellationToken).ConfigureAwait(true);

		if (DocumentSession.GetView(tab) is { } view)
			view.ShowLine(line + 1);
		else if (DocumentSession.EditorOf(tab) is { } editor)
			_ = editor.Reveal(line, 0, activate: false);

		return tab is not null;
	}

	/// <inheritdoc/>
	public Task<StudioScriptEditReport> CheckEditAsync(StudioScriptEdit edit, CancellationToken cancellationToken = default)
		=> _editing.CheckAsync(edit, cancellationToken);

	/// <inheritdoc/>
	public Task<StudioScriptEditReport> CheckReviewAsync(StudioScriptEdit edit, CancellationToken cancellationToken = default)
		=> _reviewing.CheckAsync(edit, cancellationToken);

	/// <inheritdoc/>
	public Task<StudioScriptReview> AskToReviewAsync(StudioScriptEdit edit, string proposer, bool offersToSave, Func<bool>? mayShow = null, Func<StudioScriptReview, Task>? makeEdit = null, CancellationToken cancellationToken = default)
		=> _reviewing.AskAsync(edit, proposer, offersToSave, mayShow, makeEdit, cancellationToken);

	/// <inheritdoc/>
	public StudioScriptEditReport CheckDelete(string path)
		=> _editing.CheckDelete(path);

	/// <inheritdoc/>
	public Task<StudioScriptEditReport> AskToDeleteAsync(string path, CancellationToken cancellationToken = default)
		=> _editing.AskToDeleteAsync(path, cancellationToken);

	/// <inheritdoc/>
	public async Task<StudioScriptEditReport> DeleteAsync(string path, object? origin, CancellationToken cancellationToken = default)
	{
		string filePath = _files.FindScript(path) ?? path;
		bool isDeleted = false;

		// The watcher can report the delete before the answer is here.
		_ = _deleted.Add(filePath);

		try
		{
			StudioScriptEditReport report = await _editing.DeleteAsync(path, cancellationToken).ConfigureAwait(true);

			isDeleted = report.IsChanged;

			if (isDeleted)
			{
				Changed?.Invoke(this, new StudioScriptEventArgs(filePath, origin));
				_projectScope.IndicateExternalChange();
			}

			return report;
		}
		finally
		{
			if (!isDeleted)
				_ = _deleted.Remove(filePath);
		}
	}

	/// <inheritdoc/>
	public async Task<StudioScriptEditReport> EditAsync(StudioScriptEdit edit, CancellationToken cancellationToken = default)
	{
		string[] renamed = [.. edit.Changes.OfType<StudioRenameScript>().SelectMany(static rename => new[] { rename.Path, rename.NewPath }).Select(_files.FindScript).OfType<string>()];

		foreach (string path in renamed)
			_renamed[path] = edit.Origin;

		HashSet<string> writing = new(StringComparer.OrdinalIgnoreCase);
		StudioScriptEditReport report;
		IReadOnlyList<string> changed;

		try
		{
			(report, changed) = await _editing.ApplyAsync(edit, NoteWrite, cancellationToken).ConfigureAwait(true);
		}
		finally
		{
			foreach (string path in renamed)
				_ = _renamed.Remove(path);

			// The next edit can have begun already.
			if (ReferenceEquals(_writing, writing))
				_writing = null;
		}

		// A file that a tab shows told of its change by itself.
		foreach (string path in changed.Where(path => !IsShown(path)))
			Changed?.Invoke(this, new StudioScriptEventArgs(path, edit.Origin));

		if (changed.Count > 0)
			_projectScope.IndicateExternalChange();

		return report;

		// The change that follows a write names who made it.
		void NoteWrite(string path, string? text)
		{
			_writing = writing;
			_ = writing.Add(path);

			if (text is null || edit.Origin is not { } origin)
				_ = _written.Remove(path);
			else
				_written[path] = (TextRevision.Of(text), origin);
		}
	}

	/// <inheritdoc/>
	public void OnFilesChanged(IReadOnlyList<string> paths)
	{
		foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase).Where(path => IsScriptFile(path) && !IsShown(path)))
		{
			// DeleteAsync tells of its delete itself.
			if (_deleted.Contains(path) && !File.Exists(path))
				continue;

			_ = _deleted.Remove(path);

			if (_written.TryGetValue(path, out (long Revision, object Origin) written))
				_ = TellUnlessWrittenAsync(path, written.Revision);
			else
				Changed?.Invoke(this, new StudioScriptEventArgs(path));
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_documents.Coordinator.AttachedDocumentChanged -= HandleDocumentChanged;
		_documents.Saved -= HandleSaved;
		_documents.ActiveViewChanged -= HandleActiveViewChanged;

		Follow(null);
	}

	// The watcher reports the write of an edit too, which TellChanged told of already.
	private async Task TellUnlessWrittenAsync(string path, long revision)
	{
		try
		{
			ScriptFileReading reading = await _files.ReadAsync(path, CancellationToken.None).ConfigureAwait(true);

			if (reading.File is { } file && TextRevision.Of(file.Text) == revision)
				return;

			_written.Remove(path);
			Changed?.Invoke(this, new StudioScriptEventArgs(path));
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The change of {Path} could not be told.", path);
		}
	}

	private void HandleDocumentChanged(object? sender, AttachedDocumentChangedEventArgs e)
	{
		if (e.Kind is AttachedDocumentChangeKind.Opened or AttachedDocumentChangeKind.Closed or AttachedDocumentChangeKind.Renamed)
			OpenFilesChanged?.Invoke(this, EventArgs.Empty);

		if (e.Kind == AttachedDocumentChangeKind.Renamed && e.OldDocumentUri?.LocalPath is { } oldPath)
			TellText(oldPath, null);

		if (e.Kind is AttachedDocumentChangeKind.ContentChanged or AttachedDocumentChangeKind.Renamed && e.Snapshot.DocumentUri.LocalPath is { } path)
			TellText(path, e.Snapshot.Content);
	}

	private void TellText(string path, string? text)
	{
		if (!IsScriptFile(path))
			return;

		object? origin = _renamed.GetValueOrDefault(path);

		if (_written.TryGetValue(path, out (long Revision, object Origin) written))
		{
			if (text is not null && TextRevision.Of(text) == written.Revision)
				origin = written.Origin;
			else
				_written.Remove(path);
		}

		Changed?.Invoke(this, new StudioScriptEventArgs(path, origin));
	}

	private void HandleSaved(object? sender, DocumentSavedEventArgs e)
	{
		if (e.DocumentUri.LocalPath is not { } path || !IsScriptFile(path))
			return;

		// The own saves of an edit are those that the program makes while the edit is being made. A later one can have more in it than the edit.
		bool isOfTheEdit = e.Origin == DocumentSaveOrigin.Program && _writing?.Contains(path) == true;
		object? origin = isOfTheEdit && _written.TryGetValue(path, out (long Revision, object Origin) written) ? written.Origin : null;

		Saved?.Invoke(this, new StudioScriptEventArgs(path, origin));
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
	{
		Follow(_documents.ActiveView);
		ActiveChanged?.Invoke(this, EventArgs.Empty);
	}

	private void Follow(ScriptEditorView? view)
	{
		if (ReferenceEquals(view, _active))
			return;

		if (_active is not null)
		{
			_active.Editor.TextArea.Caret.PositionChanged -= HandleSelectionChanged;
			_active.Editor.TextArea.SelectionChanged -= HandleSelectionChanged;
		}

		_active = view;

		if (view is not null)
		{
			view.Editor.TextArea.Caret.PositionChanged += HandleSelectionChanged;
			view.Editor.TextArea.SelectionChanged += HandleSelectionChanged;
		}
	}

	private void HandleSelectionChanged(object? sender, EventArgs e)
		=> ActiveChanged?.Invoke(this, EventArgs.Empty);

	private StudioActiveScript Describe(string path, ScriptEditorView view)
		=> new(Describe(path), GetSelection(view))
		{
			Caret = ToPosition(view.Editor.Document, view.Editor.CaretOffset),
			VisibleLines = view.GetVisibleLines() is { } lines ? (lines.First - 1, lines.Last - 1) : null
		};

	private static TextPositionRange GetSelection(ScriptEditorView view)
	{
		TextDocument text = view.Editor.Document;
		int start = view.Editor.SelectionLength > 0 ? view.Editor.SelectionStart : view.Editor.CaretOffset;

		return new TextPositionRange(ToPosition(text, start), ToPosition(text, start + view.Editor.SelectionLength));
	}

	private static TextPosition ToPosition(TextDocument text, int offset)
	{
		DocumentLine line = text.GetLineByOffset(offset);

		return new TextPosition(line.LineNumber - 1, offset - line.Offset);
	}

	private bool IsShown(string path)
		=> _documents.Coordinator.GetAttachedViews(DocumentUri.FromLocalPath(path)).Count > 0;

	// A file that has another extension can be open too: the user opened it, and it is no script.
	private bool IsScriptFile(string path)
		=> _files.FindScript(path) is not null;

	private StudioScriptFile Describe(string path)
	{
		DocumentUri uri = DocumentUri.FromLocalPath(path);

		return new StudioScriptFile(path, _languages.FindBinding(path)?.Language.Id.Value ?? string.Empty, IsShown(path), _documents.IsModified(uri), _documents.IsReadOnlyPath(path));
	}

	// The folders that the File Explorer leaves out, and links that could lead out of the script folder or round in a circle, are left out here too.
	private string[] FindFiles(string folder, CancellationToken cancellationToken)
	{
		List<string> found = [];
		Stack<string> folders = new([folder]);
		EnumerationOptions options = new() { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };

		while (folders.TryPop(out string? current))
		{
			cancellationToken.ThrowIfCancellationRequested();

			found.AddRange(Directory.EnumerateFiles(current, "*", options).Where(file => !Path.GetFileName(file).StartsWith('.') && _languages.FindBinding(file) is not null));

			foreach (string child in Directory.EnumerateDirectories(current, "*", options))
			{
				if (!Path.GetFileName(child).StartsWith('.') && !_languages.Matcher.IsFolderExcluded(child))
					folders.Push(child);
			}
		}

		return [.. found.Order(StringComparer.OrdinalIgnoreCase)];
	}
}
