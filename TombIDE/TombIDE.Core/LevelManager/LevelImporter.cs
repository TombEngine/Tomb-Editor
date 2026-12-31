using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Imports a level that was made elsewhere: its <c>.prj2</c> files are copied into a new folder of the levels folder, or its folder is listed in place as an
/// external level. The copy reports its progress, can be canceled (the folder that it made is removed then), and sets the game settings of the files to those of the project.
/// </summary>
public sealed class LevelImporter : ILevelImporter
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IProjectDocumentWriter _documents;

	// Two imports take turns, so that an import that fails cannot remove the folder of another one that made it first.
	private readonly SemaphoreSlim _importing = new(1, 1);

	/// <summary>
	/// Creates the service with a write gate of its own. The dependency injection container gives every service the same gate instead.
	/// </summary>
	public LevelImporter()
		: this(new ProjectDocumentWriter(EngineCatalog.BuiltIn))
	{ }

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="documents">The writer that every change of a project file goes through.</param>
	public LevelImporter(IProjectDocumentWriter documents)
		=> _documents = documents;

	/// <inheritdoc/>
	public Task<LevelImportResult> ImportAsync(Project project, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default)
		=> ImportAsync(() => project, request, progress, cancellationToken);

	/// <inheritdoc/>
	public async Task<LevelImportResult> ImportAsync(Func<Project> currentProject, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		await _importing.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			return await ImportCoreAsync(currentProject, request, progress, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_ = _importing.Release();
		}
	}

	private async Task<LevelImportResult> ImportCoreAsync(Func<Project> currentProject, ImportLevelRequest request, IProgress<LevelImportProgress>? progress, CancellationToken cancellationToken)
	{
		Project project = currentProject();
		(string name, string dataFileName) = LevelRecords.RequireNames(project, request.Name, request.DataFileName);
		string source = Path.GetFullPath(request.SourcePrj2File);
		string sourceFolder = Path.GetDirectoryName(source) ?? string.Empty;

		CheckSource(project, source);

		string[] copies = [.. SelectFiles(request, source)];
		string folder = request.Mode == LevelImportMode.KeepInPlace ? sourceFolder : Path.Combine(project.LevelsDirectory, name);

		if (request.Mode == LevelImportMode.KeepInPlace)
			CheckNotListed(project, folder);
		else if (!FolderOperations.IsMissingOrEmpty(folder))
			throw new LevelOperationException(LevelProblem.FolderNotEmpty, folder, "A folder called " + name + " is in the levels folder and has files in it.");

		cancellationToken.ThrowIfCancellationRequested();

		bool createdFolder = request.Mode != LevelImportMode.KeepInPlace && !Directory.Exists(folder);

		try
		{
			return await ImportCoreAsync(currentProject, project, request, new Names(name, dataFileName), source, copies, folder, progress, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			// A copy that does not finish leaves nothing behind. Files of a level that stays in place are never removed.
			if (request.Mode != LevelImportMode.KeepInPlace)
			{
				if (createdFolder)
					FolderOperations.TryDeleteFolder(folder);
				else
					FolderOperations.TryDeleteContents(folder);
			}

			if (exception is OperationCanceledException or LevelOperationException)
				throw;

			s_logger.Error(exception, "Importing the level {0} failed.", name);

			throw new LevelOperationException(LevelProblem.Failed, folder, "The level could not be imported: " + exception.Message, exception);
		}
	}

	private async Task<LevelImportResult> ImportCoreAsync(
		Func<Project> currentProject,
		Project project,
		ImportLevelRequest request,
		Names names,
		string source,
		string[] copies,
		string folder,
		IProgress<LevelImportProgress>? progress,
		CancellationToken cancellationToken)
	{
		var failures = new List<Prj2UpdateFailure>();
		var repairs = new List<Prj2Repair>();
		bool updates = request.Mode != LevelImportMode.KeepInPlace || request.UpdateGameSettings;
		(string File, string? CopiedFrom)[] toUpdate = request.Mode == LevelImportMode.KeepInPlace
			? [.. (updates ? Prj2Files.ListLevelFiles(folder) : []).Select(static file => (file, (string?)null))]
			: [.. copies.Select(file => (Path.Combine(folder, Path.GetFileName(file)), (string?)file))];

		int total = (request.Mode == LevelImportMode.KeepInPlace ? 0 : copies.Length) + toUpdate.Length;
		int processed = 0;

		progress?.Report(new LevelImportProgress(0, total, null));

		string? startupFile = Path.GetFileName(source);

		if (request.Mode != LevelImportMode.KeepInPlace)
		{
			await Task.Run(
				() =>
				{
					_ = Directory.CreateDirectory(folder);

					foreach (string file in copies)
					{
						cancellationToken.ThrowIfCancellationRequested();

						string target = Path.Combine(folder, Path.GetFileName(file));

						File.Copy(file, target);
						progress?.Report(new LevelImportProgress(++processed, total, file));
					}
				},
				cancellationToken).ConfigureAwait(false);

			// The level opens the file that was named, unless it is one of the files that was not copied.
			startupFile = copies.Any(file => string.Equals(Path.GetFileName(file), startupFile, StringComparison.OrdinalIgnoreCase)) ? startupFile : null;
		}

		await Task.Run(
			() =>
			{
				foreach ((string file, string? copiedFrom) in toUpdate)
				{
					cancellationToken.ThrowIfCancellationRequested();

					bool wasUpdated = false;

					try
					{
						Prj2UpdateResult result = Prj2GameSettings.Update(file, project, names.DataFileName, copiedFrom, cancellationToken);

						wasUpdated = result.IsWritten;

						if (result.Repair is { } repair)
							repairs.Add(repair);
					}
					catch (Exception exception) when (exception is not OperationCanceledException)
					{
						s_logger.Warn(exception, "The game settings of {0} could not be updated.", file);
						failures.Add(new Prj2UpdateFailure(file, exception.Message + DescribeLostFiles(file, copiedFrom)));
					}

					progress?.Report(new LevelImportProgress(++processed, total, file) { WasUpdated = wasUpdated });
				}
			},
			cancellationToken).ConfigureAwait(false);

		var entry = new LevelEntry(names.Name, StoredPath.From(folder, project.Root), startupFile);
		ProjectDocument document = await _documents.UpdateAsync(currentProject, current => LevelRecords.AddEntry(current, project.Root, entry), cancellationToken).ConfigureAwait(false);

		Project changed = currentProject().WithDocument(document);
		ScriptRegistration? registration = request.GenerateScript
			? LevelScriptSection.For(project.Engine).Register(names.Name, names.DataFileName, request.AmbientSoundId, request.EnableHorizon)
			: null;

		return new LevelImportResult(changed, LevelRecords.ToLevel(changed, entry), registration, failures, repairs);
	}

	// A copy that could not be updated keeps the paths of the original, which lead to other places from its folder.
	private static string DescribeLostFiles(string file, string? copiedFrom)
	{
		if (copiedFrom is null)
			return string.Empty;

		try
		{
			IReadOnlyList<string> lost = Prj2GameSettings.ListLostFiles(file, copiedFrom);

			return lost.Count == 0 ? string.Empty : " From its new folder the level does not find: " + string.Join(", ", lost);
		}
		catch (Exception exception)
		{
			s_logger.Warn(exception, "The files of {0} could not be listed.", file);

			return string.Empty;
		}
	}

	/// <summary>
	/// Checks that a file can be imported into a project: it is there, it is a <c>.prj2</c> file, not a backup of the level editor, and not in the levels folder of the project already. The Import
	/// Level page asks it before it opens, so that a file that cannot be imported never gets a page.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="source">The path of the <c>.prj2</c> file.</param>
	/// <exception cref="LevelOperationException">The file cannot be imported.</exception>
	public static void CheckSource(Project project, string source)
	{
		if (!File.Exists(source))
			throw new LevelOperationException(LevelProblem.SourceMissing, source, "The file " + source + " is not there.");

		if (!string.Equals(Path.GetExtension(source), Prj2Files.Extension, StringComparison.OrdinalIgnoreCase))
			throw new LevelOperationException(LevelProblem.NotAPrj2File, source, "The file " + Path.GetFileName(source) + " is not a .prj2 file.");

		if (Prj2Files.IsBackup(source))
			throw new LevelOperationException(LevelProblem.BackupFile, source, "The file " + Path.GetFileName(source) + " is a backup of the level editor.");

		if (source.StartsWith(project.LevelsDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
			throw new LevelOperationException(LevelProblem.AlreadyInLevelsFolder, source, "The file is in the levels folder of the project already.");
	}

	private static void CheckNotListed(Project project, string folder)
	{
		bool listed = project.Document.Levels.Any(level => string.Equals(StoredPath.Resolve(level.Folder, project.Root), folder, StringComparison.OrdinalIgnoreCase));

		if (listed)
			throw new LevelOperationException(LevelProblem.AlreadyListed, folder, "The project lists a level in the folder " + folder + " already.");
	}

	// The files to copy: the file that was named, or the selected ones. A file that is not a level file, or is not in the folder of the named file, is not a choice.
	private static IEnumerable<string> SelectFiles(ImportLevelRequest request, string source)
	{
		if (request.Mode == LevelImportMode.KeepInPlace)
			return [];

		if (request.Mode == LevelImportMode.CopySpecifiedFile)
			return [source];

		string sourceFolder = Path.GetDirectoryName(source) ?? string.Empty;
		string[] selected = [.. request.SelectedFiles.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase)];

		if (selected.Length == 0)
			throw new LevelOperationException(LevelProblem.NothingSelected, null, "No .prj2 file was chosen to be copied.");

		foreach (string file in selected)
		{
			if (!File.Exists(file))
				throw new LevelOperationException(LevelProblem.SourceMissing, file, "The file " + file + " is not there.");

			if (Prj2Files.IsBackup(file) || !string.Equals(Path.GetExtension(file), Prj2Files.Extension, StringComparison.OrdinalIgnoreCase))
				throw new LevelOperationException(LevelProblem.BackupFile, file, "The file " + Path.GetFileName(file) + " is not a level file.");

			if (!string.Equals(Path.GetDirectoryName(file), sourceFolder, StringComparison.OrdinalIgnoreCase))
				throw new LevelOperationException(LevelProblem.FileNotInLevel, file, "The file " + Path.GetFileName(file) + " is not in the folder of " + Path.GetFileName(source) + ".");
		}

		return selected;
	}

	private sealed record Names(string Name, string DataFileName);
}
