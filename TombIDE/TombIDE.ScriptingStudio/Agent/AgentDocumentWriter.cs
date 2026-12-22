using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Views.Coordination;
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
internal sealed class AgentDocumentWriter(DocumentSession documents, DocumentAccess access, ScriptWorkspace workspace, ExplorerFileOperations explorer, ILogger<AgentDocumentWriter> logger)
{
	/// <summary>The most characters (UTF-16 units) that a document may have before or after a write; about 2 MB, as for a reviewed change.</summary>
	public const int MaxCharactersPerDocument = AgentChangeReview.MaxCharactersPerDocument;

	private string ScriptFolder => Path.GetFullPath(workspace.ScriptFolder);

	/// <summary>
	/// Resolves a path argument to a file below the script folder.
	/// </summary>
	/// <param name="path">A path relative to the script folder, or a full path.</param>
	/// <returns>The full path of the file as the workspace spells it.</returns>
	/// <exception cref="CommandInvalidArgumentsException">The path is empty, invalid, the script folder itself, or outside the folder.</exception>
	public string Resolve(string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
			throw new CommandInvalidArgumentsException("Name the file with its path, relative to the script folder.");

		string full;

		try
		{
			full = Path.IsPathFullyQualified(path) ? Path.GetFullPath(path) : Path.GetFullPath(path, ScriptFolder);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			throw new CommandInvalidArgumentsException($"{path} is not a valid path.", exception);
		}

		if (!ScriptFolderPaths.TryResolve(workspace.ScriptFolder, full, out string? openPath))
			throw new CommandInvalidArgumentsException($"{path} is outside the script folder or leads out of it through a link. Name a file below the script folder.");

		if (string.Equals(Path.TrimEndingDirectorySeparator(openPath), Path.TrimEndingDirectorySeparator(ScriptFolder), StringComparison.OrdinalIgnoreCase))
			throw new CommandInvalidArgumentsException($"{path} is the script folder itself. Name a file below it.");

		return openPath;
	}

	/// <summary>
	/// Writes the path of a file as an agent names it: relative to the script folder.
	/// </summary>
	/// <param name="fullPath">The full path.</param>
	/// <returns>The relative path.</returns>
	public string Relative(string fullPath)
		=> Path.GetRelativePath(ScriptFolder, fullPath);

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
			List<(DocumentUri Uri, long Version, AgentDocumentChange? Change)> changes = [];

			foreach (DocumentWrite write in writes)
			{
				DocumentUri uri = await OpenAsync(write.FilePath, opened, cancellationToken).ConfigureAwait(true);
				DocumentSnapshot snapshot = await ReadOpenSnapshotAsync(uri, cancellationToken).ConfigureAwait(true);
				string current = snapshot.Content;
				string next = write.MakeText(current);

				if (next.Length > MaxCharactersPerDocument)
					throw new CommandUnavailableException($"The new text of {Relative(write.FilePath)} is longer than {MaxCharactersPerDocument} characters. Split the file.");

				AgentDocumentChange? change = string.Equals(current, next, StringComparison.Ordinal)
					? null
					: await Task.Run(() => AgentDocumentChange.Create(uri, Relative(write.FilePath), current, next, static (_, _, _) => string.Empty), cancellationToken).ConfigureAwait(true);

				changes.Add((uri, snapshot.Version, change));
			}

			// The diffs and the opening of the other files let the UI run, so the user may have typed into a document since its text was read: the edits would land at the wrong places.
			// Such a document refuses the whole write here, and each edit states the version it was made for, so the applier refuses a document that changes after this check too.
			List<WorkspaceChange> edits = [];

			foreach ((DocumentUri uri, long version, AgentDocumentChange? change) in changes)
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

			foreach ((DocumentUri uri, _, AgentDocumentChange? change) in changes)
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
		RefuseIfHidden(filePath);

		if (File.Exists(filePath) || Directory.Exists(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} exists already. Change it with files.write or editor.applyChange.");

		if (documents.IsReadOnlyPath(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} is in a library folder of the language, which is read-only.");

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
		RefuseIfHidden(filePath);
		RefuseIfHidden(newFilePath);

		if (!File.Exists(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} is not a file. List the files with files.list.");

		if (File.Exists(newFilePath) || Directory.Exists(newFilePath))
			throw new CommandUnavailableException($"{Relative(newFilePath)} exists already. Choose another name.");

		if (workspace.Profile.RequiredFiles.Any(required => string.Equals(Path.GetFullPath(Path.Combine(ScriptFolder, required)), filePath, StringComparison.OrdinalIgnoreCase)))
			throw new CommandUnavailableException($"The engine needs {Relative(filePath)} under its name, so an agent does not rename it. Ask the user.");

		if (documents.IsReadOnlyPath(filePath) || documents.IsReadOnlyPath(newFilePath))
			throw new CommandUnavailableException("A library folder of the language is read-only, so no file goes into it or out of it.");

		DocumentUri uri = DocumentUri.FromLocalPath(filePath);

		if (documents.IsModified(uri))
			throw new CommandUnavailableException($"{Relative(filePath)} has unsaved text. Ask the user to save or revert it first.");

		CreateFolderOf(newFilePath);

		await ApplyAsync(new WorkspaceEdit([new RenameFile(uri, DocumentUri.FromLocalPath(newFilePath))]), undoName, saveOpenCleanDocuments: false, cancellationToken).ConfigureAwait(true);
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
		RefuseIfHidden(filePath);

		if (!File.Exists(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} is not a file. List the files with files.list; a folder is not deleted.");

		if (explorer.FindRequiredFiles([filePath]).Count > 0)
			throw new CommandUnavailableException($"The engine needs {Relative(filePath)}, so an agent does not delete it. Ask the user.");

		if (documents.IsReadOnlyPath(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} is in a library folder of the language, which is read-only.");

		if (documents.IsModified(DocumentUri.FromLocalPath(filePath)))
			throw new CommandUnavailableException($"{Relative(filePath)} has unsaved text. Ask the user to save or revert it first.");

		if (!explorer.CanRecycle(filePath))
			throw new CommandUnavailableException($"The drive of {Relative(filePath)} has no recycle bin, so the file would be gone for good. Ask the user to delete it.");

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
	public async Task<StudioFileText> ReadAsync(string filePath, CancellationToken cancellationToken)
	{
		if (IsHidden(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} is, or is in, an entry whose name starts with a dot, which holds files of the studio and not of the script. Read the API stubs with api.list and api.read.");

		DocumentUri uri = DocumentUri.FromLocalPath(filePath);
		bool isOpen = documents.Layout.FindTab(uri) is not null;
		bool isModified = isOpen && documents.IsModified(uri);

		if (isOpen)
		{
			// The typing of the editors goes to the document first, so the text and its version are the ones that the user sees.
			DocumentViewCoordinatorPublicationResult published = await documents.PublishPendingEditsAsync(uri, cancellationToken).ConfigureAwait(true);

			if (published.Snapshot is { } snapshot)
				return new StudioFileText(snapshot.Content, IsOpen: true, documents.IsModified(uri), snapshot.Version);

			if (isModified)
				throw new CommandUnavailableException($"The unsaved text of {Relative(filePath)} could not be read. Try again.");
		}

		if (!File.Exists(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} is not a file. List the files with files.list.");

		try
		{
			// A character takes at most three bytes in UTF-8 (a pair of surrogates, two characters, takes four) and one in a code page, so a longer file has too many characters without
			// reading it.
			if (new FileInfo(filePath).Length / 3 > MaxCharactersPerDocument)
				throw new CommandUnavailableException($"{Relative(filePath)} is longer than {MaxCharactersPerDocument} characters, more than a script of the studio.");

			// The file is decoded as the studio opens it (UTF-8, else Windows-1252 or 1250), so the text, and the old text an agent copies from it, match the document that a write opens.
			if (await access.GetSnapshotAsync(filePath, cancellationToken).ConfigureAwait(true) is not { } snapshot)
				throw new CommandUnavailableException($"{Relative(filePath)} is missing, or no encoding of the studio decodes it.");

			string text = snapshot.GetText(0, snapshot.TextLength);

			if (text.Length > MaxCharactersPerDocument)
				throw new CommandUnavailableException($"{Relative(filePath)} is longer than {MaxCharactersPerDocument} characters, more than a script of the studio.");

			return new StudioFileText(text, isOpen, IsModified: false, Version: null);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"{Relative(filePath)} could not be read: {exception.Message}", exception);
		}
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
		RefuseIfHidden(filePath);

		if (!File.Exists(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} does not exist. Create it with files.create.");

		if (documents.IsReadOnlyPath(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} is in a library folder of the language, which is read-only.");
	}

	// An entry whose name starts with a dot, or anything below one, belongs to the studio or the tools rather than to the script: the state folder (.tide), the language settings
	// (.luarc.json, which say which folders are the read-only library) and the API stubs (.API). files.list leaves them out, and no write reaches them.
	private void RefuseIfHidden(string filePath)
	{
		if (IsHidden(filePath))
			throw new CommandUnavailableException($"{Relative(filePath)} is, or is in, an entry whose name starts with a dot, which holds files of the studio and not of the script. An agent does not write it.");
	}

	private bool IsHidden(string filePath)
		=> Relative(filePath).Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries).Any(static segment => segment.StartsWith('.'));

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

	// The text and the version of an open document after its editors handed their typing over, read together, so the version names exactly that text.
	private async Task<DocumentSnapshot> ReadOpenSnapshotAsync(DocumentUri uri, CancellationToken cancellationToken)
	{
		DocumentViewCoordinatorPublicationResult published = await documents.PublishPendingEditsAsync(uri, cancellationToken).ConfigureAwait(true);

		return published.Snapshot ?? throw new CommandUnavailableException($"The text of {Relative(uri.LocalPath ?? string.Empty)} could not be read, so nothing was written.");
	}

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

	private async Task<WrittenFile> DescribeAsync(DocumentUri uri, AgentDocumentChange? change, CancellationToken cancellationToken)
	{
		string path = uri.LocalPath ?? string.Empty;
		bool isOpen = documents.Layout.FindTab(uri) is not null;
		string text = isOpen ? await ReadOpenTextAsync(uri, cancellationToken).ConfigureAwait(true) : await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(true);
		long? version = isOpen && documents.Store.TryGetSnapshot(uri, out DocumentSnapshot? snapshot) ? snapshot.Version : null;
		List<WrittenHunk> hunks = change is null ? [] : [.. change.Hunks.Select(static hunk => new WrittenHunk(hunk.FirstLine - 1, CountLines(hunk, AgentHunkLineKind.Removed), CountLines(hunk, AgentHunkLineKind.Added)))];

		return new WrittenFile(Relative(path), change is not null, IsSaved: !documents.IsModified(uri), version, TextFingerprint.Of(text), TextLineMap.Build(text).LineCount, hunks);
	}

	private static int CountLines(AgentHunk hunk, AgentHunkLineKind kind)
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

/// <summary>The text of a file that <see cref="AgentDocumentWriter.ReadAsync"/> read.</summary>
/// <param name="Text">The whole text.</param>
/// <param name="IsOpen">Whether a tab of the studio shows the file.</param>
/// <param name="IsModified">Whether the text is the unsaved text of the open document, which the file on the disk does not hold.</param>
/// <param name="Version">The version of the text in the editor, or <see langword="null"/> when the text was read from the disk.</param>
internal sealed record StudioFileText(string Text, bool IsOpen, bool IsModified, long? Version);
