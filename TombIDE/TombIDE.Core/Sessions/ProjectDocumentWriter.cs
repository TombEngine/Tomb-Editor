using NLog;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.Sessions;

/// <summary>
/// The write gate of the project files (<see cref="IProjectDocumentWriter"/>): a turn for each project file, a fresh read inside the turn, an atomic write.
/// </summary>
/// <remarks>
/// The turns are kept by this object, not by the process: services that share one writer (the dependency injection container makes one) take turns, and a writer of another
/// container has its own turns. The cross-process side is the lock file of the project (<see cref="IProjectLockService"/>).
/// </remarks>
public sealed class ProjectDocumentWriter : IProjectDocumentWriter
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectFileReader _reader;
	private readonly ProjectFileWriter _writer = new();
	private readonly ConcurrentDictionary<string, SemaphoreSlim> _turns = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Creates the writer.
	/// </summary>
	/// <param name="catalog">The engines that a project can name.</param>
	public ProjectDocumentWriter(IEngineCatalog catalog)
		=> _reader = new ProjectFileReader(catalog);

	/// <inheritdoc/>
	public event EventHandler<ProjectDocumentChangedEventArgs>? DocumentChanged;

	/// <inheritdoc/>
	public async Task<ProjectDocument> UpdateAsync(Project project, Func<ProjectDocument, ProjectDocument> change, CancellationToken cancellationToken = default)
	{
		SemaphoreSlim turn = TurnOf(project.FilePath);

		await turn.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			ProjectDocument current = ReadCurrent(project);
			ProjectDocument updated = change(current);

			if (updated.Equals(current) && File.Exists(project.FilePath))
				return current;

			await _writer.WriteAsync(project.FilePath, updated, cancellationToken).ConfigureAwait(false);

			Raise(project.FilePath, updated);

			return updated;
		}
		finally
		{
			_ = turn.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<ProjectDiskCheck> CheckDiskAsync(Project project, CancellationToken cancellationToken = default)
	{
		SemaphoreSlim turn = TurnOf(project.FilePath);

		await turn.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			if (!File.Exists(project.FilePath))
				return new ProjectDiskCheck(ProjectDiskStatus.Missing, null);

			try
			{
				ProjectFileContent content = _reader.Read(project.FilePath);

				// A file of the XML format of the older releases is not an edit of this project: the next write replaces it.
				if (content.Format != ProjectFileFormat.Json)
					return new ProjectDiskCheck(ProjectDiskStatus.Unreadable, null);

				return content.Document.Equals(project.Document)
					? new ProjectDiskCheck(ProjectDiskStatus.Unchanged, null)
					: new ProjectDiskCheck(ProjectDiskStatus.Changed, content.Document);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ProjectFileException)
			{
				s_logger.Warn(exception, "The project file {0} could not be read to compare it with the open project.", project.FilePath);

				return new ProjectDiskCheck(ProjectDiskStatus.Unreadable, null);
			}
		}
		finally
		{
			_ = turn.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<T> RunExclusiveAsync<T>(Project project, Func<Project, Task<T>> operation, CancellationToken cancellationToken = default)
	{
		SemaphoreSlim turn = TurnOf(project.FilePath);

		await turn.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			return await operation(project.WithDocument(ReadCurrent(project))).ConfigureAwait(false);
		}
		finally
		{
			_ = turn.Release();
		}
	}

	private SemaphoreSlim TurnOf(string projectFile)
		=> _turns.GetOrAdd(Path.GetFullPath(projectFile), static _ => new SemaphoreSlim(1, 1));

	// What the file holds now. A file that is not there, or that is still of the XML format of the older releases, has nothing newer than the project that the caller holds.
	private ProjectDocument ReadCurrent(Project project)
	{
		if (!File.Exists(project.FilePath))
			return project.Document;

		ProjectFileContent content = _reader.Read(project.FilePath);

		return content.Format == ProjectFileFormat.Json ? content.Document : project.Document;
	}

	private void Raise(string projectFile, ProjectDocument document)
	{
		try
		{
			DocumentChanged?.Invoke(this, new ProjectDocumentChangedEventArgs(Path.GetFullPath(projectFile), document));
		}
		catch (Exception exception)
		{
			// The file is written; a handler that fails must not turn that into a failed operation.
			s_logger.Error(exception, "A handler of the change of {0} failed.", projectFile);
		}
	}
}
