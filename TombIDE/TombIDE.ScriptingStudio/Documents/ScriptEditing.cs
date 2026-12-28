using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Makes edits of script files as one undo step, completely or not at all: an edit is checked first, and one that fails on the way is taken back.
/// </summary>
/// <param name="documents">The documents of the project.</param>
/// <param name="files">Says which files can be changed.</param>
/// <param name="logger">The logger.</param>
internal sealed class ScriptEditing(DocumentSession documents, ScriptFileRules files, ILogger<ScriptEditing> logger) : IDisposable
{
	// An edit is planned with the texts that the one before it leaves.
	private readonly SemaphoreSlim _gate = new(1, 1);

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

		try
		{
			ScriptEditPlan plan = await planner.PlanAsync(cancellationToken).ConfigureAwait(true);

			if (plan.Refusal is { } refusal)
				return (refusal, []);

			if (plan.Changes.Count == 0)
				return (new StudioScriptEditReport(StudioScriptEditProblem.None), []);

			cancellationToken.ThrowIfCancellationRequested();

			foreach ((string path, string text) in plan.Texts)
				noteWrite(path, text);

			StudioScriptEditReport report = await MakeAsync(edit.Title, plan).ConfigureAwait(true);

			if (report.Problem == StudioScriptEditProblem.None)
				return (report, [.. plan.Texts.Keys.Union(plan.MovedFiles, StringComparer.OrdinalIgnoreCase)]);

			foreach (string path in plan.Texts.Keys)
				noteWrite(path, null);

			return (report, []);
		}
		finally
		{
			// A file that no tab shows is not kept as a document, as it was not before.
			foreach (string path in planner.OpenedFiles)
				await LetGoAsync(path).ConfigureAwait(true);

			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _gate.Dispose();

	private async Task<StudioScriptEditReport> MakeAsync(string title, ScriptEditPlan plan)
	{
		List<string> folders = [];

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

		using UndoGroup group = documents.Undo.UndoTracker.BeginGroup(title);

		DocumentEditResult result = await documents.ApplyEditAsync(new WorkspaceEdit(plan.Changes), description: null, saveOpenCleanDocuments: true, CancellationToken.None, keepFailedDocuments: true).ConfigureAwait(true);

		if (result.Succeeded)
			return new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = true };

		logger.LogWarning("The edit {Title} was not made: {Failure}", title, result.Failure);

		bool isTakenBack = await TakeBackAsync(group, plan).ConfigureAwait(true);

		DeleteFolders(folders);

		if (!isTakenBack)
			return new StudioScriptEditReport(StudioScriptEditProblem.Broken) { Detail = result.Failure };

		return new StudioScriptEditReport(result.IsOutdated ? StudioScriptEditProblem.Changed : StudioScriptEditProblem.Failed) { Detail = result.Failure };
	}

	private async Task<bool> TakeBackAsync(UndoGroup group, ScriptEditPlan plan)
	{
		UndoResult reverted = await group.RevertAsync(CancellationToken.None).ConfigureAwait(true);

		await documents.SettleViewsAsync().ConfigureAwait(true);

		bool isTakenBack = reverted.Outcome is UndoOutcome.Applied or UndoOutcome.NothingToApply;

		// The texts are back; the files that the edit had saved get them again.
		foreach ((string path, SavedScript before) in plan.SavedFiles)
		{
			var uri = DocumentUri.FromLocalPath(path);

			// What the user typed meanwhile is neither saved nor dropped here.
			if (!documents.IsModified(uri) || (await files.ReadOpenAsync(uri, CancellationToken.None).ConfigureAwait(true))?.Content != before.Text)
				continue;

			isTakenBack &= File.GetLastWriteTimeUtc(path) == before.WrittenAt
				? await documents.DiscardAsync(uri, CancellationToken.None).ConfigureAwait(true)
				: (await documents.SaveAsync(uri, DocumentSaveOrigin.Program, CancellationToken.None).ConfigureAwait(true)).Succeeded;
		}

		if (!isTakenBack)
			logger.LogError("An edit that failed could not be taken back completely: {Result}.", reverted);

		return isTakenBack;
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
