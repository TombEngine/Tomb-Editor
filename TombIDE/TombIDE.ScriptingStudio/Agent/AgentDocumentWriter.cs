using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.FileOperations;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ChangeReview;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombLib.Scripting;
using TombLib.Scripting.Editing;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// Writes the files of the script folder for an agent without a review: a change of the text, a new file and a rename, each as one undo step of the studio that is named after the
/// command, and answers what changed; and a delete, which goes to the recycle bin.
/// </summary>
/// <remarks>
/// <para>
/// Every path is resolved below the script folder as the workspace spells it; a path outside it, or one that leads out of it through a link, is refused before anything changes. A
/// library file of a language (the API stubs) is read-only for an agent as it is for the user.
/// </para>
/// <para>
/// A document that is written is opened in a tab first, without taking the focus, so the user sees which files the agent writes and the language analysis checks the new text at once.
/// The text goes into the tab and is saved to the file in the same step, unless the document had unsaved text of the user: then the change stays unsaved with it, because an automation
/// never writes the work of the user. Undo takes the whole step back, the file included.
/// </para>
/// </remarks>
internal sealed class AgentDocumentWriter(DocumentSession documents, DocumentAccess access, ScriptFileRules files, ExplorerFileOperations explorer, ILogger<AgentDocumentWriter> logger)
{
	/// <summary>The most characters (UTF-16 units) that a document may have before or after a write; about 2 MB, as for a reviewed change.</summary>
	public const int MaxCharactersPerDocument = ScriptFileRules.MaxCharacters;

	/// <summary>
	/// Resolves a path argument to a file below the script folder.
	/// </summary>
	/// <param name="path">A path relative to the script folder, or a full path.</param>
	/// <returns>The full path of the file as the workspace spells it.</returns>
	/// <exception cref="CommandInvalidArgumentsException">The path is empty, invalid, the script folder itself, or outside the folder.</exception>
	public string Resolve(string? path)
	{
		ScriptFilePath resolved = files.Resolve(path);

		return resolved.FullPath ?? throw new CommandInvalidArgumentsException(resolved.Problem switch
		{
			ScriptFilePathProblem.Empty => "Name the file with its path, relative to the script folder.",
			ScriptFilePathProblem.Invalid => $"{path} is not a valid path.",
			ScriptFilePathProblem.ScriptFolder => $"{path} is the script folder itself. Name a file below it.",
			_ => $"{path} is outside the script folder or leads out of it through a link. Name a file below the script folder."
		}, resolved.Failure);
	}

	/// <summary>
	/// Writes the path of a file as an agent names it: relative to the script folder.
	/// </summary>
	/// <param name="fullPath">The full path.</param>
	/// <returns>The relative path.</returns>
	public string Relative(string fullPath)
		=> files.Relative(fullPath);

	/// <summary>
	/// Changes the text of existing files as one undo step.
	/// </summary>
	/// <param name="writes">The files, each with the function that makes its new text from the text it has now (the unsaved text of an open document included).</param>
	/// <param name="undoName">The name of the undo step.</param>
	/// <param name="cancellationToken">A token that cancels the write.</param>
	/// <returns>What changed in each file, in the order of <paramref name="writes"/>.</returns>
	/// <exception cref="CommandUnavailableException">A file is missing, read-only or too large, cannot be opened, its new text cannot be made, or the edit failed.</exception>
	public async Task<IReadOnlyList<WrittenFile>> WriteAsync(IReadOnlyList<DocumentWrite> writes, string undoName, CancellationToken cancellationToken)
	{
		foreach (DocumentWrite write in writes)
			RefuseUnlessWritable(write.FilePath);

		List<EditorTab> opened = [];

		try
		{
			List<(DocumentUri Uri, long Version, DocumentChange? Change)> changes = [];

			foreach (DocumentWrite write in writes)
			{
				DocumentUri uri = await OpenAsync(write.FilePath, opened, cancellationToken).ConfigureAwait(true);
				DocumentSnapshot snapshot = await ReadOpenSnapshotAsync(uri, cancellationToken).ConfigureAwait(true);
				string current = snapshot.Content;
				string next = write.MakeText(current);

				if (next.Length > MaxCharactersPerDocument)
					throw new CommandUnavailableException($"The new text of {Relative(write.FilePath)} is longer than {MaxCharactersPerDocument} characters. Split the file.");

				DocumentChange? change = string.Equals(current, next, StringComparison.Ordinal)
					? null
					: await Task.Run(() => DocumentChange.Create(uri, Relative(write.FilePath), current, next, static (_, _, _) => string.Empty), cancellationToken).ConfigureAwait(true);

				changes.Add((uri, snapshot.Version, change));
			}

			// The diffs and the opening of the other files let the UI run, so the user may have typed into a document since its text was read: the edits would land at the wrong places.
			// Such a document refuses the whole write here, and each edit states the version it was made for, so the applier refuses a document that changes after this check too.
			List<WorkspaceChange> edits = [];

			foreach ((DocumentUri uri, long version, DocumentChange? change) in changes)
			{
				if (change is null)
					continue;

				DocumentSnapshot now = await ReadOpenSnapshotAsync(uri, cancellationToken).ConfigureAwait(true);

				if (now.Version != version)
					throw new CommandUnavailableException($"{Relative(uri.LocalPath ?? string.Empty)} changed while the write was prepared (the user typed in it), so nothing was written. Read the file again and retry.");

				edits.Add(new TextDocumentEdit(uri, [.. change.GetAcceptedEdits()]) { Version = version });
			}

			if (edits.Count > 0)
				await ApplyAsync(new WorkspaceEdit(edits), undoName, saveOpenCleanDocuments: true, cancellationToken, "If a file changed meanwhile, read it again and retry.").ConfigureAwait(true);

			List<WrittenFile> written = [];

			foreach ((DocumentUri uri, _, DocumentChange? change) in changes)
				written.Add(await DescribeAsync(uri, change, cancellationToken).ConfigureAwait(true));

			return written;
		}
		catch (Exception)
		{
			await CloseUntouchedAsync(opened).ConfigureAwait(true);

			throw;
		}
	}

	/// <summary>
	/// Creates a file with a text as one undo step, the missing folders above it first, and opens it in a tab without taking the focus.
	/// </summary>
	/// <param name="filePath">The full path of the new file, from <see cref="Resolve"/>.</param>
	/// <param name="text">The text of the file; its line terminators become those of a new file of the studio.</param>
	/// <param name="undoName">The name of the undo step.</param>
	/// <param name="cancellationToken">A token that cancels the create.</param>
	/// <returns>The new file.</returns>
	/// <exception cref="CommandUnavailableException">The file exists, is read-only or too large, or the edit failed.</exception>
	public async Task<WrittenFile> CreateAsync(string filePath, string text, string undoName, CancellationToken cancellationToken)
	{
		switch (files.CheckCreate(filePath))
		{
			case ScriptFileProblem.Hidden:
				throw Hidden(filePath);

			case ScriptFileProblem.Taken:
				throw new CommandUnavailableException($"{Relative(filePath)} exists already. Change it with files.write or editor.applyChange.");

			case ScriptFileProblem.Library:
				throw InLibrary(filePath);
		}

		string content = InTerminatorsOf(documents.OpenOptionsFor(filePath).NewFileFormat.LineTerminatorStyle, text);

		if (content.Length > MaxCharactersPerDocument)
			throw new CommandUnavailableException($"The text is longer than {MaxCharactersPerDocument} characters. Split the file.");

		CreateFolderOf(filePath);

		DocumentUri uri = DocumentUri.FromLocalPath(filePath);
		List<WorkspaceChange> steps = [new CreateFile(uri)];

		if (content.Length > 0)
			steps.Add(new TextDocumentEdit(uri, [new TextEdit(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0)), content)]));

		await ApplyAsync(new WorkspaceEdit(steps), undoName, saveOpenCleanDocuments: false, cancellationToken).ConfigureAwait(true);

		// The file is written; a tab that cannot be opened only means that the analysis checks it when it is opened.
		if (await documents.OpenAsync(filePath, activate: false, editorId: TextStudioEditor.Id, cancellationToken: cancellationToken).ConfigureAwait(true) is null)
			logger.LogWarning("The file {Path} that an agent created could not be opened in a tab.", filePath);

		return await DescribeAsync(uri, change: null, cancellationToken).ConfigureAwait(true);
	}

	/// <summary>
	/// Renames or moves a file as one undo step, the missing folders above the new path first; its tabs follow it.
	/// </summary>
	/// <param name="filePath">The full path of the file, from <see cref="Resolve"/>.</param>
	/// <param name="newFilePath">The full new path, from <see cref="Resolve"/>.</param>
	/// <param name="undoName">The name of the undo step.</param>
	/// <param name="cancellationToken">A token that cancels the rename.</param>
	/// <returns>A task that completes when the file was renamed.</returns>
	/// <exception cref="CommandUnavailableException">
	/// The file is missing, is a file the engine needs, is read-only or has unsaved text, the new path is taken or read-only, or the edit failed.
	/// </exception>
	public async Task RenameAsync(string filePath, string newFilePath, string undoName, CancellationToken cancellationToken)
	{
		switch (files.CheckRename(filePath, newFilePath))
		{
			case ScriptFileProblem.Hidden:
				throw Hidden(files.IsHidden(filePath) ? filePath : newFilePath);

			case ScriptFileProblem.Missing:
				throw new CommandUnavailableException($"{Relative(filePath)} is not a file. List the files with files.list.");

			case ScriptFileProblem.Taken:
				throw new CommandUnavailableException($"{Relative(newFilePath)} exists already. Choose another name.");

			case ScriptFileProblem.RequiredByEngine:
				throw new CommandUnavailableException($"The engine needs {Relative(filePath)} under its name, so an agent does not rename it. Ask the user.");

			case ScriptFileProblem.Library:
				throw new CommandUnavailableException("A library folder of the language is read-only, so no file goes into it or out of it.");

			case ScriptFileProblem.Unsaved:
				throw Unsaved(filePath);
		}

		CreateFolderOf(newFilePath);

		await ApplyAsync(new WorkspaceEdit([new RenameFile(DocumentUri.FromLocalPath(filePath), DocumentUri.FromLocalPath(newFilePath))]), undoName, saveOpenCleanDocuments: false, cancellationToken).ConfigureAwait(true);
	}

	/// <summary>
	/// Sends a file to the recycle bin, as the File Explorer deletes one: its tabs close and its bookmarks go. No undo step of the studio brings it back, the recycle bin does.
	/// </summary>
	/// <param name="filePath">The full path of the file, from <see cref="Resolve"/>.</param>
	/// <param name="cancellationToken">A token that cancels the delete.</param>
	/// <returns>A task that completes when the file is in the recycle bin.</returns>
	/// <exception cref="CommandUnavailableException">
	/// The file is missing, is a file the engine needs, is read-only or has unsaved text, its drive has no recycle bin, or the delete failed.
	/// </exception>
	public async Task RecycleAsync(string filePath, CancellationToken cancellationToken)
	{
		switch (files.CheckRecycle(filePath))
		{
			case ScriptFileProblem.Hidden:
				throw Hidden(filePath);

			case ScriptFileProblem.Missing:
				throw new CommandUnavailableException($"{Relative(filePath)} is not a file. List the files with files.list; a folder is not deleted.");

			case ScriptFileProblem.RequiredByEngine:
				throw new CommandUnavailableException($"The engine needs {Relative(filePath)}, so an agent does not delete it. Ask the user.");

			case ScriptFileProblem.Library:
				throw InLibrary(filePath);

			case ScriptFileProblem.Unsaved:
				throw Unsaved(filePath);

			case ScriptFileProblem.NoRecycleBin:
				throw new CommandUnavailableException($"The drive of {Relative(filePath)} has no recycle bin, so the file would be gone for good. Ask the user to delete it.");
		}

		FileOperationResult result = await explorer.RecycleAsync(filePath, cancellationToken).ConfigureAwait(true);

		if (result.Outcome != FileOperationOutcome.Completed)
			throw new CommandUnavailableException($"{Relative(filePath)} was not deleted: {result.Message ?? explorer.Messages.OperationIncomplete}");
	}

	/// <summary>
	/// Reads the whole text of a file as the studio has it, without opening a tab or changing an editor: the text of its open document, the unsaved typing of the user included, or
	/// else the file on the disk.
	/// </summary>
	/// <param name="filePath">The full path of the file, from <see cref="Resolve"/>.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The text and where it came from.</returns>
	/// <exception cref="CommandUnavailableException">
	/// The file is, or is in, an entry whose name starts with a dot, is missing, is longer than <see cref="MaxCharactersPerDocument"/> characters, or could not be read.
	/// </exception>
	public async Task<ScriptFileText> ReadAsync(string filePath, CancellationToken cancellationToken)
	{
		ScriptFileReading reading = await files.ReadAsync(filePath, cancellationToken).ConfigureAwait(true);

		return reading.File ?? throw new CommandUnavailableException(reading.Problem switch
		{
			ScriptFileReadProblem.Hidden => $"{Relative(filePath)} is, or is in, an entry whose name starts with a dot, which holds files of the studio and not of the script. Read the API stubs with api.list and api.read.",
			ScriptFileReadProblem.UnsavedTextUnreadable => $"The unsaved text of {Relative(filePath)} could not be read. Try again.",
			ScriptFileReadProblem.Missing => $"{Relative(filePath)} is not a file. List the files with files.list.",
			ScriptFileReadProblem.TooLong => $"{Relative(filePath)} is longer than {MaxCharactersPerDocument} characters, more than a script of the studio.",
			ScriptFileReadProblem.NotDecoded => $"{Relative(filePath)} is missing, or no encoding of the studio decodes it.",
			_ => $"{Relative(filePath)} could not be read: {reading.Failure?.Message}"
		}, reading.Failure);
	}

	// The new text of a new file takes the terminators of the format that the studio gives a new file at that path; one of mixed terminators keeps what the agent wrote.
	private static string InTerminatorsOf(LineTerminatorStyle style, string text)
		=> style switch
		{
			LineTerminatorStyle.CrLf => TextReplacements.WithLineTerminatorsOf("\r\n", text),
			LineTerminatorStyle.Lf => TextReplacements.WithLineTerminatorsOf("\n", text),
			_ => text
		};

	private void RefuseUnlessWritable(string filePath)
	{
		switch (files.CheckChange(filePath))
		{
			case ScriptFileProblem.Hidden:
				throw Hidden(filePath);

			case ScriptFileProblem.Missing:
				throw new CommandUnavailableException($"{Relative(filePath)} does not exist. Create it with files.create.");

			case ScriptFileProblem.Library:
				throw InLibrary(filePath);
		}
	}

	private CommandUnavailableException Hidden(string filePath)
		=> new($"{Relative(filePath)} is, or is in, an entry whose name starts with a dot, which holds files of the studio and not of the script. An agent does not write it.");

	private CommandUnavailableException InLibrary(string filePath)
		=> new($"{Relative(filePath)} is in a library folder of the language, which is read-only.");

	private CommandUnavailableException Unsaved(string filePath)
		=> new($"{Relative(filePath)} has unsaved text. Ask the user to save or revert it first.");

	// The folder of a new path is below the script folder: the resolver checked the folders of the path that exist, and the ones that do not exist hold no link.
	private void CreateFolderOf(string filePath)
	{
		if (Path.GetDirectoryName(filePath) is not { } folder || Directory.Exists(folder))
			return;

		try
		{
			_ = Directory.CreateDirectory(folder);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The folder {Relative(folder)} could not be created: {exception.Message}", exception);
		}
	}

	private async Task<DocumentUri> OpenAsync(string filePath, List<EditorTab> opened, CancellationToken cancellationToken)
	{
		DocumentUri uri = DocumentUri.FromLocalPath(filePath);
		bool wasOpen = documents.Layout.FindTab(uri) is not null;
		EditorTab? tab = await documents.OpenAsync(filePath, activate: false, editorId: TextStudioEditor.Id, cancellationToken: cancellationToken).ConfigureAwait(true);

		if (tab is not null && !wasOpen)
			opened.Add(tab);

		if (tab is null || documents.Layout.FindTab(uri) is null)
			throw new CommandUnavailableException($"{Relative(filePath)} could not be opened, so nothing was written.");

		return uri;
	}

	private async Task<DocumentSnapshot> ReadOpenSnapshotAsync(DocumentUri uri, CancellationToken cancellationToken)
		=> await files.ReadOpenAsync(uri, cancellationToken).ConfigureAwait(true)
			?? throw new CommandUnavailableException($"The text of {Relative(uri.LocalPath ?? string.Empty)} could not be read, so nothing was written.");

	private async Task<string> ReadOpenTextAsync(DocumentUri uri, CancellationToken cancellationToken)
	{
		_ = await documents.PublishPendingEditsAsync(uri, cancellationToken).ConfigureAwait(true);

		return await access.TryGetOpenTextAsync(uri).ConfigureAwait(true) ?? throw new CommandUnavailableException($"The text of {uri.LocalPath} could not be read, so nothing was written.");
	}

	// The hint follows the failure in the refusal, to tell the agent what to do about it.
	private async Task ApplyAsync(WorkspaceEdit edit, string undoName, bool saveOpenCleanDocuments, CancellationToken cancellationToken, string? failureHint = null)
	{
		DocumentEditResult result = await documents.ApplyEditAsync(edit, undoName, saveOpenCleanDocuments, cancellationToken).ConfigureAwait(true);

		if (result.Succeeded)
			return;

		logger.LogWarning("A write of an agent failed: {Failure}", result.Failure);

		string failure = result.Failure ?? "The files could not be written.";

		throw new CommandUnavailableException(failureHint is null ? failure : $"{failure} {failureHint}");
	}

	private async Task<WrittenFile> DescribeAsync(DocumentUri uri, DocumentChange? change, CancellationToken cancellationToken)
	{
		string path = uri.LocalPath ?? string.Empty;
		bool isOpen = documents.Layout.FindTab(uri) is not null;
		string text = isOpen ? await ReadOpenTextAsync(uri, cancellationToken).ConfigureAwait(true) : await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(true);
		long? version = isOpen && documents.Store.TryGetSnapshot(uri, out DocumentSnapshot? snapshot) ? snapshot.Version : null;
		List<WrittenHunk> hunks = change is null ? [] : [.. change.Hunks.Select(static hunk => new WrittenHunk(hunk.FirstLine - 1, CountLines(hunk, ChangeHunkLineKind.Removed), CountLines(hunk, ChangeHunkLineKind.Added)))];

		return new WrittenFile(Relative(path), change is not null, IsSaved: !documents.IsModified(uri), version, TextFingerprint.Of(text), TextLineMap.Build(text).LineCount, hunks);
	}

	private static int CountLines(ChangeHunk hunk, ChangeHunkLineKind kind)
		=> hunk.Lines.Count(line => line.Kind == kind);

	// A tab that this write opened and that nothing changed goes again; one that holds a change stays, because the user would lose it.
	private async Task CloseUntouchedAsync(List<EditorTab> opened)
	{
		List<EditorTab> untouched = [.. opened.Where(tab => documents.Layout.FindTab(tab.DocumentUri) is not null && !documents.IsModified(tab.DocumentUri))];

		if (untouched.Count > 0)
			_ = await documents.Closer.CloseAsync(untouched).ConfigureAwait(true);
	}
}

/// <summary>One file that <see cref="AgentDocumentWriter.WriteAsync"/> changes.</summary>
/// <param name="FilePath">The full path of the file, from <see cref="AgentDocumentWriter.Resolve"/>.</param>
/// <param name="MakeText">Makes the new text from the text the document has now; throws <see cref="CommandUnavailableException"/> when it cannot.</param>
internal sealed record DocumentWrite(string FilePath, Func<string, string> MakeText);
