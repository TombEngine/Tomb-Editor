using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.FileEnumeration;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting;
using TombLib.Scripting.Editing;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The commands that let an agent read and write the files of the script folder without a review: a change of the text, the whole text of a file, a new file and a rename, each as
/// one undo step named after the command, a delete to the recycle bin, the list of the files and a page of the text of one file. A project-scoped slice that registers its commands with the command host and disposes the handle with the scope.
/// </summary>
/// <remarks>
/// <para>
/// <c>editor.proposeChange</c> shows a change for the user to review; these commands write at once, so they are what an agent uses when the user lets it work alone (Auto or Full control).
/// Every write is one undo step of the studio, so the user takes any of them back with Undo; a delete is the exception, and the recycle bin holds the file. The writing itself is <see cref="AgentDocumentWriter"/>.
/// </para>
/// </remarks>
internal sealed class AgentFileCommands(
	CommandHost host,
	AgentDocumentWriter writer,
	DocumentSession documents,
	ScriptWorkspace workspace,
	ILocalizationService localization,
	ILogger<AgentFileCommands> logger) : IStudioStartupStep, IDisposable
{
	/// <summary>The most files that one page of <c>files.list</c> answers.</summary>
	internal const int MaxListedFiles = 500;

	/// <summary>The lines that one page of <c>files.read</c> answers when the agent names no number.</summary>
	internal const int DefaultReadLines = 400;

	/// <summary>The most lines that one page of <c>files.read</c> answers.</summary>
	internal const int MaxReadLines = 2000;

	/// <summary>The most characters that one page of <c>files.read</c> answers, so a page with long lines stays a small answer.</summary>
	internal const int MaxReadCharacters = 100_000;

	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.agent.files", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _registration?.Dispose();

	/// <summary>
	/// Creates the commands; it reads none of the services, so the command reference makes them without a studio.
	/// </summary>
	/// <returns>The commands.</returns>
	internal IReadOnlyList<CommandDescriptor> CreateCommands()
		=> [CreateApplyChangeCommand(), CreateWriteCommand(), CreateCreateCommand(), CreateRenameCommand(), CreateDeleteCommand(), CreateListCommand(), CreateReadCommand()];

	private CommandDescriptor CreateApplyChangeCommand()
		=> CommandDescriptor
			.Create<ApplyChangeArguments, WriteResult>(AgentCommandIds.ApplyChange, CommandKind.Action, ApplyChangeAsync)
			.WithTitle("Apply Change")
			.WithCategory("Editor")
			.WithDescription(
				"Applies replacements to one or more files of the script folder at once, without a review: each replacement finds its old text, which must occur exactly once. "
				+ "The whole change is one undo step of the studio. Each file opens in a tab without taking the focus and is saved, unless the user has unsaved text in it, which the "
				+ "change then joins unsaved. All or nothing: a replacement that cannot be placed changes no file. The answer lists the changed regions of each file and the version "
				+ "that script.check waits for. Use editor.proposeChange instead when the user should see the change before it happens.");

	private CommandDescriptor CreateWriteCommand()
		=> CommandDescriptor
			.Create<WriteFileArguments, WriteResult>(AgentCommandIds.WriteFile, CommandKind.Action, WriteFileAsync)
			.WithTitle("Write File")
			.WithCategory("Files")
			.WithDescription(
				"Replaces the whole text of an existing file of the script folder, as one undo step of the studio. The file opens in a tab without taking the focus and is saved, "
				+ "unless the user has unsaved text in it, which the new text then replaces unsaved. Prefer editor.applyChange for a change of a part of a large file. The answer "
				+ "lists the changed regions.");

	private CommandDescriptor CreateCreateCommand()
		=> CommandDescriptor
			.Create<CreateFileArguments, CreateFileResult>(AgentCommandIds.CreateFile, CommandKind.Action, CreateFileAsync)
			.WithTitle("Create File")
			.WithCategory("Files")
			.WithDescription(
				"Creates a new file in the script folder with a text, and the folders above it that are missing, as one undo step of the studio (Undo deletes the file again; the "
				+ "folders stay). The file opens in a tab without taking the focus, so the language analysis checks it. Refused when the file exists already.");

	private CommandDescriptor CreateRenameCommand()
		=> CommandDescriptor
			.Create<RenameFileArguments, RenameFileResult>(AgentCommandIds.RenameFile, CommandKind.Action, RenameFileAsync)
			.WithTitle("Rename File")
			.WithCategory("Files")
			.WithDescription(
				"Renames or moves a file of the script folder, as one undo step of the studio; its tabs follow it. Refused for a file that the engine needs under its name, a file "
				+ "with unsaved text, and a new path that exists already. A reference to the file in other scripts is not changed: find them with search.query and change them with "
				+ "editor.applyChange.");

	private CommandDescriptor CreateDeleteCommand()
		=> CommandDescriptor
			.Create<DeleteFileArguments, DeleteFileResult>(AgentCommandIds.DeleteFile, CommandKind.Action, DeleteFileAsync)
			.WithTitle("Delete File")
			.WithCategory("Files")
			.WithDescription(
				"Sends one file of the script folder to the recycle bin of Windows, as the File Explorer deletes one; its tabs close and its bookmarks go. This is no undo step: the user "
				+ "restores the file from the recycle bin. Refused for a file that the engine needs, a file with unsaved text, a file of the read-only library, a folder, and a drive "
				+ "without a recycle bin. A reference to the file in other scripts is not changed: find them with search.query first.");

	private CommandDescriptor CreateListCommand()
		=> CommandDescriptor
			.Create<ListFilesArguments, ListFilesResult>(AgentCommandIds.ListFiles, CommandKind.Query, ListFilesAsync)
			.WithTitle("List Files")
			.WithCategory("Files")
			.WithDescription(
				$"Lists the files of the script folder with their size and state, ordered by path, at most {MaxListedFiles} at a time. Files and folders whose name starts with a dot "
				+ "(the state folder .tide, the API stubs in .API, .luarc.json) are left out; read the API stubs with api.list and api.read.");

	private CommandDescriptor CreateReadCommand()
		=> CommandDescriptor
			.Create<ReadFileArguments, ReadFileResult>(AgentCommandIds.ReadFile, CommandKind.Query, ReadFileAsync)
			.WithTitle("Read File")
			.WithCategory("Files")
			.WithDescription(
				$"Reads a page of the lines of a file of the script folder, at most {MaxReadLines} lines and {MaxReadCharacters} characters at a time; the answer says where the next page "
				+ "starts. When a tab of the studio shows the file, the text is the one of the tab, with the unsaved typing of the user (isUnsaved says so); otherwise it is the file on "
				+ "the disk. Nothing opens, and no editor of the user changes. Files and folders whose name starts with a dot are not read; read the API stubs with api.read.");

	private async Task<WriteResult> ApplyChangeAsync(ApplyChangeArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		if (arguments.Edits is not { Count: > 0 })
			throw new CommandInvalidArgumentsException("A change needs at least one edit.");

		// The edits of one file are applied in order to its text, so two spellings of one file are one file.
		List<DocumentWrite> writes = [];

		foreach (IGrouping<string, AppliedEdit> group in arguments.Edits.GroupBy(edit => writer.Resolve(edit.Path), StringComparer.OrdinalIgnoreCase))
		{
			string name = writer.Relative(group.Key);
			TextReplacement[] replacements = [.. group.Select(static edit => new TextReplacement(edit.OldText ?? string.Empty, edit.NewText ?? string.Empty))];

			writes.Add(new DocumentWrite(group.Key, text => Replace(text, replacements, name)));
		}

		string undoName = localization["~TombIDE.Agent.Steps.ApplyChange"];
		IReadOnlyList<WrittenFile> files = await writer.WriteAsync(writes, undoName, cancellationToken).ConfigureAwait(true);

		return Report(files, undoName);
	}

	private async Task<WriteResult> WriteFileAsync(WriteFileArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		string path = writer.Resolve(arguments.Path);
		string text = arguments.Text ?? string.Empty;
		string undoName = localization.Format("~TombIDE.Agent.Steps.WriteFile", writer.Relative(path));

		IReadOnlyList<WrittenFile> files = await writer.WriteAsync([new DocumentWrite(path, current => TextReplacements.WithLineTerminatorsOf(current, text))], undoName, cancellationToken).ConfigureAwait(true);

		return Report(files, undoName);
	}

	private async Task<CreateFileResult> CreateFileAsync(CreateFileArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		string path = writer.Resolve(arguments.Path);
		string undoName = localization.Format("~TombIDE.Agent.Steps.CreateFile", writer.Relative(path));

		WrittenFile file = await writer.CreateAsync(path, arguments.Text ?? string.Empty, undoName, cancellationToken).ConfigureAwait(true);

		logger.LogInformation("An agent created {Path}.", path);

		return new CreateFileResult(file, undoName);
	}

	private async Task<RenameFileResult> RenameFileAsync(RenameFileArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		string path = writer.Resolve(arguments.Path);
		string newPath = writer.Resolve(arguments.NewPath);
		string undoName = localization.Format("~TombIDE.Agent.Steps.RenameFile", writer.Relative(path), writer.Relative(newPath));

		await writer.RenameAsync(path, newPath, undoName, cancellationToken).ConfigureAwait(true);

		logger.LogInformation("An agent renamed {Path} to {NewPath}.", path, newPath);

		return new RenameFileResult(writer.Relative(path), writer.Relative(newPath), undoName);
	}

	private async Task<DeleteFileResult> DeleteFileAsync(DeleteFileArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		string path = writer.Resolve(arguments.Path);

		await writer.RecycleAsync(path, cancellationToken).ConfigureAwait(true);

		logger.LogInformation("An agent sent {Path} to the recycle bin.", path);

		return new DeleteFileResult(writer.Relative(path));
	}

	private Task<ListFilesResult> ListFilesAsync(ListFilesArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		if (arguments.Offset < 0)
			throw new CommandInvalidArgumentsException("The offset must not be negative.");

		string root = Path.GetFullPath(workspace.ScriptFolder);
		var filter = new PathGlobFilter(arguments.Include ?? [], LocalPathComparisonPolicy.CaseInsensitive);
		bool selectsAll = arguments.Include is not { Length: > 0 };

		List<string> matched;

		try
		{
			matched = [.. ListVisibleFiles(root).Where(file => selectsAll || filter.Matches(Path.GetRelativePath(root, file).Replace('\\', '/'))).Order(StringComparer.OrdinalIgnoreCase)];
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The script folder could not be listed: {exception.Message}", exception);
		}

		HashSet<string> required = new(workspace.Profile.RequiredFiles.Select(file => Path.GetFullPath(Path.Combine(root, file))), StringComparer.OrdinalIgnoreCase);
		List<ListedFile> page = [.. matched.Skip(arguments.Offset).Take(MaxListedFiles).Select(file => Describe(root, file, required))];

		return Task.FromResult(new ListFilesResult(root, page, matched.Count, arguments.Offset + page.Count < matched.Count));
	}

	private async Task<ReadFileResult> ReadFileAsync(ReadFileArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		if (arguments.StartLine < 0)
			throw new CommandInvalidArgumentsException("startLine must not be negative.");

		if (arguments.MaxLines is < 1 or > MaxReadLines)
			throw new CommandInvalidArgumentsException($"maxLines must be from 1 to {MaxReadLines}.");

		string path = writer.Resolve(arguments.Path);
		StudioFileText file = await writer.ReadAsync(path, cancellationToken).ConfigureAwait(true);
		TextPage page = TextPages.Read(file.Text, arguments.StartLine, arguments.MaxLines, MaxReadCharacters);

		return new ReadFileResult(
			writer.Relative(path),
			page.Text,
			page.StartLine,
			page.LineCount,
			page.TotalLines,
			page.NextLine,
			page.IsCut,
			file.IsOpen,
			file.IsModified,
			file.Version,
			TextFingerprint.Of(file.Text));
	}

	// The files below the folder, without the entries whose name starts with a dot and without what is below such a folder.
	private static IEnumerable<string> ListVisibleFiles(string folder)
	{
		foreach (string file in Directory.EnumerateFiles(folder))
		{
			if (!Path.GetFileName(file).StartsWith('.'))
				yield return file;
		}

		foreach (string child in Directory.EnumerateDirectories(folder))
		{
			if (Path.GetFileName(child).StartsWith('.') || new DirectoryInfo(child).LinkTarget is not null)
				continue;

			foreach (string file in ListVisibleFiles(child))
				yield return file;
		}
	}

	private ListedFile Describe(string root, string file, HashSet<string> required)
	{
		var uri = DocumentUri.FromLocalPath(documents.InWorkspaceSpelling(file));
		long bytes = File.Exists(file) ? new FileInfo(file).Length : 0;

		return new ListedFile(Path.GetRelativePath(root, file), bytes, documents.Layout.FindTab(uri) is not null, documents.IsModified(uri), documents.IsReadOnlyPath(file), required.Contains(file));
	}

	private static string Replace(string text, TextReplacement[] replacements, string name)
	{
		TextReplacementResult result = TextReplacements.Apply(text, replacements);

		return result.Failure switch
		{
			TextReplacementFailure.None => result.Text ?? text,
			TextReplacementFailure.EmptyOldText => throw new CommandInvalidArgumentsException($"Edit {result.FailedIndex + 1} of {name} has an empty old text. Pass the text to find, with enough of its surroundings to occur once."),
			TextReplacementFailure.NotFound => throw new CommandUnavailableException($"{name} does not contain the old text of its edit {result.FailedIndex + 1}. Read the file again; nothing was changed."),
			_ => throw new CommandUnavailableException($"{name} contains the old text of its edit {result.FailedIndex + 1} more than once. Include more of its surroundings; nothing was changed.")
		};
	}

	private static WriteResult Report(IReadOnlyList<WrittenFile> files, string undoName)
	{
		int changed = files.Count(static file => file.Changed);

		if (changed == 0)
			return new WriteResult(files, null, "The text of every file is already what was asked, so nothing was changed.");

		int unsaved = files.Count(static file => file.Changed && !file.IsSaved);
		string saved = unsaved == 0 ? "and saved" : $"and saved, except {unsaved} file(s) where the user has unsaved text, which the change joined unsaved";

		return new WriteResult(files, undoName, $"Changed {changed} file(s) in one undo step, \"{undoName}\", {saved}. Check them with script.check.");
	}
}
