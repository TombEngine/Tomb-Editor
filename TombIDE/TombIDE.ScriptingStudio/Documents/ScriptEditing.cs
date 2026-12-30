using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.FileOperations;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Wpf.Editor;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Makes edits of script files as one undo step, completely or not at all: an edit is checked first, and one that fails on the way is taken back.
/// </summary>
/// <param name="documents">The documents of the project.</param>
/// <param name="files">Says which files can be changed.</param>
/// <param name="explorer">Deletes files, and asks before it.</param>
/// <param name="localization">Names the undo step that sets texts back.</param>
/// <param name="logger">The logger.</param>
internal sealed class ScriptEditing(DocumentSession documents, ScriptFileRules files, ExplorerFileOperations explorer, ILocalizationService localization, ILogger<ScriptEditing> logger) : IStudioStopStep
{
	// How long an edit that failed waits for another program to let go of a new file.
	private static readonly TimeSpan s_newFileWait = TimeSpan.FromSeconds(5);

	// An edit is planned with the texts that the one before it leaves.
	private readonly SemaphoreSlim _gate = new(1, 1);

	private bool _isClosed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Load;

	/// <summary>Gets a value indicating whether an edit is being made or taken back. Only a part of it can be on the disk then, also in the moments in which no document is unsaved.</summary>
	public bool IsRunning { get; private set; }

	/// <summary>
	/// Makes an edit.
	/// </summary>
	/// <param name="edit">The edit.</param>
	/// <param name="noteWrite">Is called with each path and its new text before the edit is made, and with <see langword="null"/> when it was not made.</param>
	/// <param name="cancellationToken">A token that cancels the edit before it is made.</param>
	/// <returns>What became of the edit, and the paths of the files that are different.</returns>
	public async Task<(StudioScriptEditReport Report, IReadOnlyList<string> Files)> ApplyAsync(StudioScriptEdit edit, Action<string, string?> noteWrite, CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(true);

		var planner = new ScriptEditPlanner(documents, files, edit);

		IsRunning = true;

		try
		{
			if (_isClosed)
				return (new StudioScriptEditReport(StudioScriptEditProblem.Closed), []);

			ScriptEditPlan plan = await planner.PlanAsync(cancellationToken).ConfigureAwait(true);

			if (plan.Refusal is { } refusal)
				return (refusal, []);

			if (plan.Changes.Count == 0)
				return (new StudioScriptEditReport(StudioScriptEditProblem.None), []);

			cancellationToken.ThrowIfCancellationRequested();

			foreach ((string path, string text) in plan.Texts)
				noteWrite(path, text);

			StudioScriptEditReport report = await MakeAsync(edit, plan).ConfigureAwait(true);

			if (report.Problem == StudioScriptEditProblem.None)
				return (report, [.. plan.Texts.Keys.Union(plan.MovedFiles, StringComparer.OrdinalIgnoreCase)]);

			foreach (string path in plan.Texts.Keys)
				noteWrite(path, null);

			return (report, []);
		}
		finally
		{
			await EndAsync(planner).ConfigureAwait(true);
		}
	}

	/// <summary>
	/// Checks an edit as <see cref="ApplyAsync"/> does, and does not make it.
	/// </summary>
	/// <param name="edit">The edit.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>What would become of the edit.</returns>
	public async Task<StudioScriptEditReport> CheckAsync(StudioScriptEdit edit, CancellationToken cancellationToken)
	{
		ScriptEditPlan plan = await PlanAsync(edit, cancellationToken).ConfigureAwait(true);

		return plan.Refusal ?? new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = plan.Changes.Count > 0 };
	}

	/// <summary>
	/// Works out what an edit would do, and does not make it.
	/// </summary>
	/// <param name="edit">The edit.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The plan, for the texts as they are now.</returns>
	public async Task<ScriptEditPlan> PlanAsync(StudioScriptEdit edit, CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(true);

		var planner = new ScriptEditPlanner(documents, files, edit);

		try
		{
			if (_isClosed)
				return new ScriptEditPlan { Refusal = new StudioScriptEditReport(StudioScriptEditProblem.Closed) };

			return await planner.PlanAsync(cancellationToken).ConfigureAwait(true);
		}
		finally
		{
			await EndAsync(planner).ConfigureAwait(true);
		}
	}

	/// <summary>
	/// Tells what keeps a file from being deleted.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <returns>The report.</returns>
	public StudioScriptEditReport CheckDelete(string path)
		=> FindDeleteProblem(path, out _) ?? new StudioScriptEditReport(StudioScriptEditProblem.None);

	/// <summary>
	/// Sends a file to the recycle bin when no edit is being made.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <param name="cancellationToken">A token that cancels the delete before it is made.</param>
	/// <returns>What became of it.</returns>
	public async Task<StudioScriptEditReport> DeleteAsync(string path, CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(true);

		try
		{
			if (_isClosed)
				return new StudioScriptEditReport(StudioScriptEditProblem.Closed);

			if (FindDeleteProblem(path, out string filePath) is { } problem)
				return problem;

			// The drive cannot be asked about a file that is gone.
			bool isRecycled = explorer.CanRecycle(filePath);
			FileOperationResult result = await explorer.RecycleAsync(filePath, cancellationToken).ConfigureAwait(true);

			if (result.Outcome == FileOperationOutcome.Completed)
				return new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = true, IsRecycled = isRecycled };

			logger.LogWarning("The script file {Path} was not deleted: {Outcome} {Failure}", filePath, result.Outcome, result.Message);
			cancellationToken.ThrowIfCancellationRequested();

			return new StudioScriptEditReport(StudioScriptEditProblem.Failed) { Path = files.Relative(filePath), Detail = result.Message };
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <summary>
	/// Asks the user whether to delete a file that can be deleted.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>The answer.</returns>
	public async Task<StudioScriptEditReport> AskToDeleteAsync(string path, CancellationToken cancellationToken)
	{
		if (FindDeleteProblem(path, out string filePath) is { } problem)
			return problem;

		return await explorer.ConfirmDeleteAsync([filePath], cancellationToken).ConfigureAwait(true)
			? new StudioScriptEditReport(StudioScriptEditProblem.None)
			: new StudioScriptEditReport(StudioScriptEditProblem.Declined) { Path = files.Relative(filePath) };
	}

	/// <summary>
	/// Waits until the edits that were asked for so far are made, or taken back.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>A task that ends with the last of them.</returns>
	public async Task WaitAsync(CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(true);
		_ = _gate.Release();
	}

	/// <summary>
	/// Waits for the edit that is being made, before the documents go. Those that wait behind it, and any later one, are refused.
	/// </summary>
	/// <param name="cancellationToken">Not used, because half an edit is worse than a late stop.</param>
	/// <returns>A task that ends with the edit.</returns>
	public Task StopAsync(CancellationToken cancellationToken)
	{
		_isClosed = true;

		return WaitAsync(CancellationToken.None);
	}

	private async Task EndAsync(ScriptEditPlanner planner)
	{
		// A file that no tab shows is not kept as a document, as it was not before.
		foreach (string path in planner.OpenedFiles)
			await LetGoAsync(path).ConfigureAwait(true);

		IsRunning = false;
		_ = _gate.Release();
	}

	// A drive without a recycle bin is no problem here, because the question says that the file would be gone for good.
	private StudioScriptEditReport? FindDeleteProblem(string path, out string filePath)
	{
		filePath = files.FindScript(path) ?? string.Empty;

		if (filePath.Length == 0)
			return new StudioScriptEditReport(StudioScriptEditProblem.NoScript) { Path = path };

		return files.CheckRecycle(filePath) is not (ScriptFileProblem.None or ScriptFileProblem.NoRecycleBin) and var problem
			? new StudioScriptEditReport(ScriptEditPlanner.ToProblem(problem)) { Path = files.Relative(filePath) }
			: null;
	}

	private async Task<StudioScriptEditReport> MakeAsync(StudioScriptEdit edit, ScriptEditPlan plan)
	{
		string title = edit.Title;
		List<string> folders = [];
		string[] filesBefore = [.. plan.MovedFiles.Where(File.Exists)];

		try
		{
			foreach (string path in plan.MovedFiles)
				CreateFolders(path, folders);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			DeleteFolders(folders);

			return new StudioScriptEditReport(StudioScriptEditProblem.Failed) { Detail = exception.Message };
		}

		List<EditorTab> tabs = [];

		if (edit.LeavesUnsaved && await OpenTabsAsync(plan.FormerScripts.Keys, tabs).ConfigureAwait(true) is { } unopened)
		{
			await CloseUntouchedAsync(tabs).ConfigureAwait(true);
			DeleteFolders(folders);

			return new StudioScriptEditReport(StudioScriptEditProblem.Unreadable) { Path = files.Relative(unopened) };
		}

		using UndoGroup group = documents.Undo.UndoTracker.BeginGroup(title);

		DocumentEditResult result = await documents.ApplyEditAsync(new WorkspaceEdit(plan.Changes), description: null, saveOpenCleanDocuments: !edit.LeavesUnsaved, CancellationToken.None, keepFailedDocuments: true).ConfigureAwait(true);

		if (result.Succeeded)
			return new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = true };

		logger.LogWarning("The edit {Title} was not made: {Failure}", title, result.Failure);

		bool isTakenBack = await TakeBackAsync(group, title, plan, filesBefore).ConfigureAwait(true);

		await CloseUntouchedAsync(tabs).ConfigureAwait(true);
		DeleteFolders(folders);

		if (!isTakenBack)
			return new StudioScriptEditReport(StudioScriptEditProblem.Broken) { Detail = result.Failure };

		return new StudioScriptEditReport(result.IsOutdated ? StudioScriptEditProblem.Changed : StudioScriptEditProblem.Failed) { Detail = result.Failure };
	}

	// A text that is left unsaved needs a tab, or nobody would see that it is not saved. The path of a file that has none in the end is the answer.
	private async Task<string?> OpenTabsAsync(IEnumerable<string> paths, List<EditorTab> opened)
	{
		foreach (string path in paths)
		{
			var uri = DocumentUri.FromLocalPath(path);

			if (documents.Layout.FindTab(uri) is not null)
				continue;

			if (await documents.OpenAsync(path, activate: false, editorId: TextStudioEditor.Id).ConfigureAwait(true) is { } tab)
				opened.Add(tab);

			if (documents.Layout.FindTab(uri) is null)
				return path;
		}

		return null;
	}

	private async Task CloseUntouchedAsync(List<EditorTab> opened)
	{
		List<EditorTab> untouched = [.. opened.Where(tab => documents.Layout.FindTab(tab.DocumentUri) is not null && !documents.IsModified(tab.DocumentUri))];

		if (untouched.Count > 0)
			_ = await documents.Closer.CloseAsync(untouched).ConfigureAwait(true);
	}

	private async Task<bool> TakeBackAsync(UndoGroup group, string title, ScriptEditPlan plan, string[] filesBefore)
	{
		await WaitForNewFilesAsync(plan.MovedFiles).ConfigureAwait(true);

		UndoResult reverted = await group.RevertAsync(CancellationToken.None).ConfigureAwait(true);

		await documents.SettleViewsAsync().ConfigureAwait(true);

		bool isTakenBack = reverted.Outcome is UndoOutcome.Applied or UndoOutcome.NothingToApply;

		if (!isTakenBack)
		{
			await SetTextsBackAsync(title, plan, filesBefore).ConfigureAwait(true);

			isTakenBack = plan.MovedFiles.All(path => File.Exists(path) == filesBefore.Contains(path)) && await HasFormerTextsAsync(plan).ConfigureAwait(true);
		}

		// The texts are back; the files that the edit had saved get them again.
		foreach ((string path, FormerScript before) in plan.FormerScripts)
		{
			var uri = DocumentUri.FromLocalPath(path);

			if (before.WrittenAt is not { } writtenAt || !documents.IsModified(uri))
				continue;

			// What the user typed meanwhile is neither dropped nor saved here. A file that the edit had not written has nothing of it either way.
			if (File.GetLastWriteTimeUtc(path) == writtenAt)
				_ = await documents.DiscardAsync(uri, CancellationToken.None, before.Text).ConfigureAwait(true);
			else
				isTakenBack &= await SaveBackAsync(uri, before.Text).ConfigureAwait(true);
		}

		if (!isTakenBack)
			logger.LogError("An edit that failed could not be taken back completely: {Result}.", reverted);

		return isTakenBack;
	}

	// A virus scanner or a sync tool reads a file as soon as it is there. The step is taken back as a whole, so one file that cannot be deleted would keep all others from it.
	private static async Task WaitForNewFilesAsync(IReadOnlyList<string> paths)
	{
		var clock = Stopwatch.StartNew();

		while (clock.Elapsed < s_newFileWait && paths.Any(static path => File.Exists(path) && ScriptFileRules.FindWriteFailure(path) is not null))
			await Task.Delay(StoreRetries.Delay).ConfigureAwait(true);
	}

	// Another operation, such as a read of the file that another program changed, can hold the document for a moment.
	private async Task<bool> SaveBackAsync(DocumentUri uri, string text)
	{
		RetryResult result = await StoreRetries.RunAsync(
			static () => true,
			async token => (await documents.SaveAsync(uri, DocumentSaveOrigin.Program, token, text).ConfigureAwait(true)).Outcome switch
			{
				DocumentSessionSaveOutcome.Saved => RetryAnswer.Done,
				DocumentSessionSaveOutcome.Failed or DocumentSessionSaveOutcome.HeldBack => RetryAnswer.Busy,
				_ => RetryAnswer.Failed
			},
			Task.Delay,
			CancellationToken.None).ConfigureAwait(true);

		// What another program wrote meanwhile stays, and the user is not asked about a file that no tab shows.
		if (result == RetryResult.Abandoned && documents.Coordinator.GetAttachedViews(uri).Count == 0)
			_ = await documents.DiscardAsync(uri, CancellationToken.None, text).ConfigureAwait(true);

		return result == RetryResult.Done;
	}

	// The step could not be taken back as a whole, so each text goes back by itself, and only the files that are in the way stay as they are.
	private async Task SetTextsBackAsync(string title, ScriptEditPlan plan, string[] filesBefore)
	{
		foreach ((string path, FormerScript before) in plan.FormerScripts)
		{
			// The user can have typed in it meanwhile.
			if (await files.ReadOpenAsync(DocumentUri.FromLocalPath(path), CancellationToken.None).ConfigureAwait(true) is not { } snapshot || snapshot.Content != plan.Texts[path])
				continue;

			var text = new StringTextSnapshot(snapshot.Content);
			var whole = new TextPositionRange(new TextPosition(0, 0), SnapshotEdits.GetPosition(text, snapshot.Content.Length));

			_ = await documents.ApplyEditAsync(
				new WorkspaceEdit([new TextDocumentEdit(snapshot.DocumentUri, [new TextEdit(whole, before.Text)]) { Version = snapshot.Version }]),
				localization.Format("~TombIDE.Documents.TakeBackDescription", title),
				saveOpenCleanDocuments: true,
				CancellationToken.None,
				keepFailedDocuments: true).ConfigureAwait(true);
		}

		// The user knows nothing of a new file that no tab shows, and is not asked about its text.
		foreach (DocumentUri uri in plan.Changes.OfType<CreateFile>().Select(static create => create.DocumentUri).Where(uri => documents.Coordinator.GetAttachedViews(uri).Count == 0))
		{
			_ = await documents.DiscardAsync(uri, CancellationToken.None).ConfigureAwait(true);
			_ = await documents.CloseAsync(uri, CancellationToken.None).ConfigureAwait(true);

			// As long as the studio has the document, a read gives its text and not the one of the file, which another program can have written meanwhile.
			if (documents.Store.TryGetSnapshot(uri, out _))
				continue;

			if (uri.LocalPath is { } path && !filesBefore.Contains(path, StringComparer.OrdinalIgnoreCase))
				await DeleteNewFileAsync(path, plan.Texts[path]).ConfigureAwait(true);
		}
	}

	private async Task DeleteNewFileAsync(string path, string text)
	{
		// What another program wrote into it meanwhile stays.
		if ((await files.ReadAsync(path, CancellationToken.None).ConfigureAwait(true)).File is not { } file || (file.Text.Length > 0 && file.Text != text))
			return;

		try
		{
			File.Delete(path);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			logger.LogWarning(exception, "The file {Path} that an edit made could not be deleted.", path);
		}
	}

	private async Task<bool> HasFormerTextsAsync(ScriptEditPlan plan)
	{
		foreach ((string path, FormerScript before) in plan.FormerScripts)
		{
			if ((await files.ReadOpenAsync(DocumentUri.FromLocalPath(path), CancellationToken.None).ConfigureAwait(true))?.Content != before.Text)
				return false;
		}

		return true;
	}

	private async Task LetGoAsync(string path)
	{
		var uri = DocumentUri.FromLocalPath(path);

		// The user can have opened the file meanwhile, and a text that could not be written is not dropped.
		if (documents.Coordinator.GetAttachedViews(uri).Count == 0 && !documents.IsModified(uri))
			_ = await documents.CloseAsync(uri, CancellationToken.None).ConfigureAwait(true);
	}

	private static void CreateFolders(string path, List<string> created)
	{
		Stack<string> missing = new();

		for (string? folder = Path.GetDirectoryName(path); folder is not null && !Directory.Exists(folder); folder = Path.GetDirectoryName(folder))
			missing.Push(folder);

		foreach (string folder in missing)
		{
			_ = Directory.CreateDirectory(folder);
			created.Add(folder);
		}
	}

	private void DeleteFolders(List<string> created)
	{
		foreach (string folder in Enumerable.Reverse(created))
		{
			try
			{
				Directory.Delete(folder);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				logger.LogWarning(exception, "The folder {Folder} that an edit made could not be deleted.", folder);
			}
		}
	}
}
