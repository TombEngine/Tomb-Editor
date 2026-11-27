using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Imports a level that was made elsewhere (plan step 3.4a): its <c>.prj2</c> files are copied into a new folder of the levels folder, or its folder is listed in place as an
/// external level. The copy reports its progress, can be canceled (the folder that it made is removed then), and sets the game settings of the files to those of the project.
/// </summary>
public sealed class LevelImporter : ILevelImporter
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectFileWriter _writer = new();

	/// <inheritdoc/>
	public async Task<LevelImportResult> ImportAsync(Project project, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default)
	{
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
			return await ImportCoreAsync(project, request, new Names(name, dataFileName), source, copies, folder, progress, cancellationToken).ConfigureAwait(false);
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
		bool updates = request.Mode != LevelImportMode.KeepInPlace || request.UpdateGameSettings;
		string[] toUpdate = request.Mode == LevelImportMode.KeepInPlace ? [.. updates ? Prj2Files.ListLevelFiles(folder) : []] : [.. copies.Select(file => Path.Combine(folder, Path.GetFileName(file)))];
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
				foreach (string file in toUpdate)
				{
					cancellationToken.ThrowIfCancellationRequested();

					try
					{
						_ = Prj2GameSettings.Update(file, project, names.DataFileName, cancellationToken);
					}
					catch (Exception exception) when (exception is not OperationCanceledException)
					{
						s_logger.Warn(exception, "The game settings of {0} could not be updated.", file);
						failures.Add(new Prj2UpdateFailure(file, exception.Message));
					}

					progress?.Report(new LevelImportProgress(++processed, total, file));
				}
			},
			cancellationToken).ConfigureAwait(false);

		LevelRecords.WriteLevelFile(folder, names.Name, startupFile);

		var entry = new LevelEntry(names.Name, StoredPath.From(folder, project.Root), startupFile);
		ProjectDocument document = project.Document with { Levels = [.. project.Document.Levels, entry] };

		await _writer.WriteAsync(project.FilePath, document, cancellationToken).ConfigureAwait(false);

		Project changed = project.WithDocument(document);
		ScriptRegistration? registration = request.GenerateScript
			? LevelScriptSection.For(project.Engine).Register(names.Name, names.DataFileName, request.AmbientSoundId, request.EnableHorizon)
			: null;

		return new LevelImportResult(changed, LevelRecords.ToLevel(changed, entry), registration, failures);
	}

	private static void CheckSource(Project project, string source)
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
