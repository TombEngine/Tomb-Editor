using ICSharpCode.AvalonEdit.Document;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents.ViewSwitch;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents;

// The designers of a file: a custom editor that a language offers beside the text editor (the string table of a language file). This is the one place that tells whether a file has
// a designer and that switches a file between its designer and its code, so the File Explorer, the View menu, the tab menu and the buttons of the editors all ask the same question.
internal sealed partial class DocumentSession
{
	// The answers are kept for the version of the text: the menus ask on every change of state, and the check reads the text.
	private const int MaxDesignerAnswers = 32;

	// A language file is some kilobytes; a bigger .txt is a log or a document and is never read to find a designer.
	private const long MaxDesignerFileLength = 4 * 1024 * 1024;

	private readonly HashSet<string> _pendingDesignerReads = new(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, DesignerAnswer> _designerAnswers = new(StringComparer.OrdinalIgnoreCase);

	// The answer for the last text editor that was asked about (the availability of a command is queried on every change of state, and the check copies the text of the editor).
	private (ScriptEditorView View, string Path, ITextSourceVersion Version, CustomEditorContribution? Designer)? _liveDesignerAnswer;

	/// <summary>
	/// Raised, on the UI thread, when a file that was read in the background has an answer, so a menu that asked before it was known asks again.
	/// </summary>
	public event EventHandler? DesignerAnswersChanged;

	/// <summary>
	/// Finds the designer of a file: the custom editor of its language that matches its name and, when the editor checks the text, its content.
	/// </summary>
	/// <param name="path">The full path of the file; it need not be open.</param>
	/// <returns>
	/// The contribution of the designer, or <see langword="null"/> when the file has none (a plain file, or a language whose designer is not loaded), or while the answer for a file that is
	/// not open is not known yet: that file is read off the UI thread, and <see cref="DesignerAnswersChanged"/> tells when the answer is there.
	/// </returns>
	public CustomEditorContribution? FindDesigner(string path)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(path);

		if (TryAnswer(path, out CustomEditorContribution? designer, out DesignerQuery query))
			return designer;

		StartDesignerRead(query);

		return null;
	}

	/// <summary>
	/// Finds the designer of a file like <see cref="FindDesigner(string)"/>, and waits for the answer of a file that is not open: the file is read off the UI thread.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns>The contribution of the designer, or <see langword="null"/> when the file has none.</returns>
	public async Task<CustomEditorContribution?> FindDesignerAsync(string path)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(path);

		return TryAnswer(path, out CustomEditorContribution? designer, out DesignerQuery query) ? designer : await ReadAndClassifyAsync(query).ConfigureAwait(true);
	}

	// The answer from the name, the open document or what was kept; false when the file has to be read first (the query says which).
	private bool TryAnswer(string path, out CustomEditorContribution? designer, out DesignerQuery query)
	{
		string fileName = Path.GetFileName(path);

		designer = null;
		query = default;

		if (DesignerCandidates(path, fileName) is not { Candidates: { Length: > 0 } candidates, Binding: { } binding })
			return true;

		// An editor that goes by the name alone needs no text.
		if (candidates.FirstOrDefault(static contribution => !contribution.RequiresContent) is { } byName)
		{
			designer = byName;

			return true;
		}

		(string key, long version, long length, ITextSnapshot? openText) = Stamp(path);

		// A file that is not there, or too big to be a table, has no designer; the check never reads it.
		if (length < 0 || length > MaxDesignerFileLength)
			return true;

		if (_designerAnswers.TryGetValue(key, out DesignerAnswer known) && known.Version == version && known.Length == length && ReferenceEquals(known.Binding, binding))
		{
			designer = known.Designer;

			return true;
		}

		query = new DesignerQuery(key, fileName, version, length, binding, candidates);

		if (openText is null)
			return false;

		designer = Classify(query, openText);

		return true;
	}

	private CustomEditorContribution? Classify(DesignerQuery query, ITextSnapshot text)
	{
		CustomEditorContribution? found = query.Candidates.FirstOrDefault(contribution => contribution.Matches(query.FileName, text));

		if (_designerAnswers.Count >= MaxDesignerAnswers)
			_designerAnswers.Clear();

		_designerAnswers[query.Key] = new DesignerAnswer(query.Version, query.Length, query.Binding, found);

		return found;
	}

	// The file is read and classified on a pool thread, so a menu that asks about a big file never waits for the disk; the answer is kept for the stamp of the file.
	private async Task<CustomEditorContribution?> ReadAndClassifyAsync(DesignerQuery query)
	{
		ITextSnapshot? text = await Task.Run(() => ReadFile(query.Key)).ConfigureAwait(true);

		return text is null ? null : Classify(query, text);
	}

	private void StartDesignerRead(DesignerQuery query)
	{
		if (!_pendingDesignerReads.Add(query.Key + "|" + query.Version + "|" + query.Length))
			return;

		_ = RunDesignerReadAsync(query);
	}

	private async Task RunDesignerReadAsync(DesignerQuery query)
	{
		try
		{
			_ = await ReadAndClassifyAsync(query).ConfigureAwait(true);

			if (!_isDisposed)
				DesignerAnswersChanged?.Invoke(this, EventArgs.Empty);
		}
		finally
		{
			_ = _pendingDesignerReads.Remove(query.Key + "|" + query.Version + "|" + query.Length);
		}
	}

	/// <summary>
	/// Finds the designer of the file of a text editor, by the text that the editor shows now (the document in the store can be a moment behind it).
	/// </summary>
	/// <param name="view">The text editor.</param>
	/// <returns>The contribution of the designer, or <see langword="null"/> when the file has none.</returns>
	public CustomEditorContribution? FindDesigner(ScriptEditorView view)
	{
		ArgumentNullException.ThrowIfNull(view);

		if (view.DocumentUri?.LocalPath is not { } path)
			return null;

		string fileName = Path.GetFileName(path);

		if (DesignerCandidates(path, fileName) is not { Candidates: { Length: > 0 } candidates })
			return null;

		if (candidates.FirstOrDefault(static contribution => !contribution.RequiresContent) is { } byName)
			return byName;

		// Every change of the text gives the document a new version object.
		ITextSourceVersion version = view.Editor.Document.Version;

		if (_liveDesignerAnswer is { } known && ReferenceEquals(known.View, view) && ReferenceEquals(known.Version, version) && known.Path == path)
			return known.Designer;

		var text = new StringTextSnapshot(view.Editor.Document.Text);
		CustomEditorContribution? found = candidates.FirstOrDefault(contribution => contribution.Matches(fileName, text));

		_liveDesignerAnswer = (view, path, version, found);

		return found;
	}

	/// <summary>
	/// Tells whether an editor is a designer: a custom editor that a module registered, as opposed to the text editor.
	/// </summary>
	/// <param name="editor">The editor, or <see langword="null"/>.</param>
	/// <returns><see langword="true"/> when the editor is a designer.</returns>
	internal bool IsDesigner(IStudioEditor? editor)
		=> editor is not null && editor.EditorId != TextStudioEditor.Id && _editors.Find(editor.EditorId) is not null;

	/// <summary>
	/// Shows a file in its text editor (a tab, or the tab that has it), beside its designer when the designer is open: a group shows a file once.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <param name="cancellationToken">A token that cancels the open.</param>
	/// <returns>The tab, or <see langword="null"/> when the file could not be opened.</returns>
	public Task<EditorTab?> ViewCodeAsync(string path, CancellationToken cancellationToken = default)
		=> OpenAsync(path, editorId: TextStudioEditor.Id, cancellationToken: cancellationToken);

	/// <summary>
	/// Shows a file in its designer (a tab, or the tab that has it), beside its text editor when the text editor is open.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <param name="cancellationToken">A token that cancels the open.</param>
	/// <returns>The tab, or <see langword="null"/> when the file has no designer or could not be opened.</returns>
	public async Task<EditorTab?> ViewDesignerAsync(string path, CancellationToken cancellationToken = default)
		=> await FindDesignerAsync(path).ConfigureAwait(true) is { } designer ? await OpenAsync(path, editorId: designer.EditorId, cancellationToken: cancellationToken).ConfigureAwait(true) : null;

	// The binding of a file and the contributions of its language that a module registered and whose pattern matches the name; the binding is null when no binding owns the file.
	private (CustomEditorContribution[] Candidates, ActiveBinding? Binding) DesignerCandidates(string path, string fileName)
	{
		if (_languages.FindBinding(path) is not { } binding)
			return ([], null);

		return ([.. binding.Language.CustomEditors.Where(contribution => _editors.Find(contribution.EditorId) is not null && contribution.MatchesFileName(fileName))], binding);
	}

	// What tells a changed text from a known one: the version of the open document, else the stamp of the file (a length of -1 for a file that is not there). The text comes along
	// for an open document only; a file is read when the check has to run.
	private (string Key, long Version, long Length, ITextSnapshot? Text) Stamp(string path)
	{
		string fullPath = Path.GetFullPath(path);
		var documentUri = DocumentUri.FromLocalPath(InWorkspaceSpelling(fullPath));

		if (Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot))
			return (fullPath, snapshot.Version, snapshot.Text.TextLength, snapshot.Text);

		var info = new FileInfo(fullPath);

		return info.Exists ? (fullPath, info.LastWriteTimeUtc.Ticks, info.Length, null) : (fullPath, 0, -1, null);
	}

	// The whole file is read, not its head: the check of the string table decides at the first section header it knows, and a header can follow any amount of comments and blank lines, so a
	// check of the first kilobytes would call a language file with a long comment block a plain text. The size limit above and the pool thread keep the read cheap, and a file that is
	// too big is never read.
	private ITextSnapshot? ReadFile(string fullPath)
	{
		try
		{
			return new StringTextSnapshot(File.ReadAllText(fullPath));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A file that cannot be read has no designer for now; the menus ask again on the next change of state.
			_logger.LogDebug(exception, "The file {Path} could not be read to find its designer.", fullPath);

			return null;
		}
	}

	// The text editor of a file, under the strip with the way into the designer. Every text editor has the host, collapsed while its file has no designer, because a rename can move a file into
	// a language that has one; RefreshSwitchHosts asks again then.
	private TextStudioEditor CreateTextEditor(ScriptEditorView view)
		=> new(view, new EditorViewSwitchHost(view, new EditorViewSwitchViewModel(this, view)));

	// Asks the strip of every text editor of a document whether the file has a designer now, after a rename or a change of binding.
	private void RefreshSwitchHosts(DocumentUri documentUri)
	{
		foreach (EditorTab tab in Layout.FindTabs(documentUri))
		{
			if (EditorOf(tab) is TextStudioEditor { Host: { } host })
				host.ViewModel.Refresh();
		}
	}

	private readonly record struct DesignerAnswer(long Version, long Length, ActiveBinding Binding, CustomEditorContribution? Designer);

	private readonly record struct DesignerQuery(string Key, string FileName, long Version, long Length, ActiveBinding Binding, CustomEditorContribution[] Candidates);
}
