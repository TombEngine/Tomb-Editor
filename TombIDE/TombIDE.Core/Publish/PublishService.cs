using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.Publish;

/// <summary>
/// Makes the release archive of a project. What an engine ships is data of its record (<see cref="ReleaseLayout"/>: the folders, the files, the patterns of the files in the engine
/// folder and the empty saves folder), so nothing here knows which engine it is. The archive holds the shipped files below <c>Engine/</c>, the launcher at its root, and the README at its root.
/// </summary>
public sealed class PublishService : IPublishService
{
	private const string EnginePrefix = "Engine/";
	private const string ReadmeName = "README.txt";
	private const string SavesPlaceholder = EnginePrefix + "saves/keep.me";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string SuggestFileName(Project project)
	{
		// Spaces become underscores and the characters that a file cannot have are removed; the sanitizer of the project file names then makes sure that what is left is a name that
		// Windows accepts (never a device such as CON, never a dot or a blank at its end, and it is not too long).
		return ProjectFileNames.Sanitize(ProjectFileNames.RemoveInvalidCharacters(project.Name.Replace(' ', '_'))) + ".zip";
	}

	/// <inheritdoc/>
	public Task<PublishPlan> PlanAsync(Project project, CancellationToken cancellationToken = default)
		=> Task.Run(() => new PublishPlan(Plan(project, excluded: null, cancellationToken)), cancellationToken);

	/// <inheritdoc/>
	public async Task<PublishResult> PublishAsync(Project project, PublishRequest request, IProgress<PublishProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		string output = Path.GetFullPath(request.OutputPath);
		string folder = Path.GetDirectoryName(output) ?? string.Empty;

		if (!Directory.Exists(folder))
			throw new PublishException(PublishProblem.OutputFolderMissing, folder, "The folder " + folder + " of the archive is not there.");

		cancellationToken.ThrowIfCancellationRequested();

		string? readme = string.IsNullOrWhiteSpace(request.ReadmeText) ? null : request.ReadmeText;
		string partial = output + ".part-" + Guid.NewGuid().ToString("N");

		try
		{
			return await Task.Run(() => Write(project, output, partial, readme, progress, cancellationToken), cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			// A canceled or failed publish leaves no partial archive; an archive that was there is not touched.
			DeleteQuietly(partial);

			if (exception is OperationCanceledException or PublishException)
				throw;

			s_logger.Error(exception, "The archive \"" + output + "\" could not be written.");

			throw new PublishException(PublishProblem.WriteFailed, output, "The archive " + Path.GetFileName(output) + " cannot be written: " + exception.Message, exception);
		}
	}

	private static PublishResult Write(Project project, string output, string partial, string? readme, IProgress<PublishProgress>? progress, CancellationToken cancellationToken)
	{
		List<PublishEntry> entries = Plan(project, output, cancellationToken);

		// A launcher and a README are not a game: the archive needs a file of the engine.
		if (!entries.Any(static entry => entry.SourcePath is not null && entry.ArchivePath.StartsWith(EnginePrefix, StringComparison.Ordinal)))
			throw new PublishException(PublishProblem.NothingToPublish, project.EngineRoot, "The project has no file that the engine ships.");

		byte[]? readmeBytes = readme is null ? null : new UTF8Encoding(false).GetBytes(readme);

		if (readmeBytes is not null)
			entries.Add(new PublishEntry(ReadmeName, null, readmeBytes.Length));

		progress?.Report(new PublishProgress(null, 0, entries.Count));

		using (var archive = ZipFile.Open(partial, ZipArchiveMode.Create))
		{
			int done = 0;

			foreach (PublishEntry entry in entries)
			{
				cancellationToken.ThrowIfCancellationRequested();

				AddEntry(archive, entry, readmeBytes);
				progress?.Report(new PublishProgress(entry.ArchivePath, ++done, entries.Count));
			}
		}

		cancellationToken.ThrowIfCancellationRequested();
		File.Move(partial, output, overwrite: true);

		return new PublishResult(output, entries.Count, new FileInfo(output).Length);
	}

	private static void AddEntry(ZipArchive archive, PublishEntry entry, byte[]? readmeBytes)
	{
		if (entry.SourcePath is { } source)
		{
			_ = archive.CreateEntryFromFile(source, entry.ArchivePath, CompressionLevel.Optimal);

			return;
		}

		ZipArchiveEntry generated = archive.CreateEntry(entry.ArchivePath, CompressionLevel.Optimal);

		if (entry.ArchivePath == ReadmeName && readmeBytes is not null)
		{
			using Stream stream = generated.Open();
			stream.Write(readmeBytes);
		}
	}

	// The files of the engine that the record ships, in the order of the record, then the launcher. A file is in the list once, under the first rule that has it.
	private static List<PublishEntry> Plan(Project project, string? excluded, CancellationToken cancellationToken)
	{
		string engineRoot = project.EngineRoot;
		ReleaseLayout release = project.Engine.Release;
		var entries = new List<PublishEntry>();
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		void Add(string archivePath, string source)
		{
			if (IsProjectState(Path.GetRelativePath(engineRoot, source)) || (excluded is not null && Path.GetFullPath(source).Equals(excluded, StringComparison.OrdinalIgnoreCase)))
				return;

			if (seen.Add(archivePath))
				entries.Add(new PublishEntry(archivePath, source, new FileInfo(source).Length));
		}

		foreach (string folder in release.Folders)
		{
			string path = Path.Combine(engineRoot, folder);

			if (!Directory.Exists(path))
				continue;

			cancellationToken.ThrowIfCancellationRequested();

			foreach (string file in FolderReader.GetFiles(path, "*", includeSubfolders: true).Order(StringComparer.OrdinalIgnoreCase))
				Add(EnginePrefix + ToArchivePath(Path.GetRelativePath(engineRoot, file)), file);
		}

		if (release.EmptySavesFolder && seen.Add(SavesPlaceholder))
			entries.Add(new PublishEntry(SavesPlaceholder, null, 0));

		foreach (string file in release.Files)
		{
			string path = Path.Combine(engineRoot, file);

			if (File.Exists(path))
				Add(EnginePrefix + ToArchivePath(file), path);
		}

		foreach (string pattern in release.Globs)
		{
			cancellationToken.ThrowIfCancellationRequested();

			foreach (string file in FolderReader.GetFiles(engineRoot, pattern).Order(StringComparer.OrdinalIgnoreCase))
				Add(EnginePrefix + Path.GetFileName(file), file);
		}

		if (project.FindLauncher() is { } launcher && File.Exists(launcher))
			Add(Path.GetFileName(launcher), launcher);

		return entries;
	}

	// The per-project state folder of the Scripting Studio never ships, at any depth.
	private static bool IsProjectState(string relativePath)
		=> relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(static segment => string.Equals(segment, ProjectFolderNames.State, StringComparison.OrdinalIgnoreCase));

	private static string ToArchivePath(string relativePath)
		=> relativePath.Replace('\\', '/');

	private static void DeleteQuietly(string file)
	{
		try
		{
			File.Delete(file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The partial archive \"" + file + "\" could not be deleted.");
		}
	}
}
