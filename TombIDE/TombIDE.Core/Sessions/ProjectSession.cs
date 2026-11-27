using NLog;
using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.Sessions;

/// <summary>
/// One open project (plan step 4.4): the project as the services see it, the lock that keeps other processes away from it, and the way to change its document without losing
/// another operation's change. Everything that works on a project takes the session, or the <see cref="Project"/> that it holds, as input; nothing keeps a pointer to "the
/// current project", and the shell is the only one that knows which session is in front.
/// </summary>
/// <remarks>
/// The session is made by <see cref="IProjectSessionManager"/> and ends with <see cref="IProjectSessionManager.CloseAsync"/>. <see cref="Project"/> can be read on any thread.
/// </remarks>
public sealed class ProjectSession : IAsyncDisposable
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IProjectDocumentWriter _documents;
	private readonly IProjectLockService _locks;

	private Project _project;
	private ProjectLock? _lock;
	private bool _isClosed;

	internal ProjectSession(Project project, ProjectLock? held, ProjectMigrationResult? migration, ProjectProblem? problem, IProjectDocumentWriter documents, IProjectLockService locks)
	{
		_project = project;
		_lock = held;
		_documents = documents;
		_locks = locks;

		Migration = migration;
		OpenProblem = problem;
	}

	/// <summary>
	/// Raised when <see cref="Project"/> is another one: its document was written, or it was renamed. It can run on any thread.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>The id of the session, which stays the same when the project is renamed or moved.</summary>
	public Guid Id { get; } = Guid.NewGuid();

	/// <summary>The project, with the document that was written last.</summary>
	public Project Project => Volatile.Read(ref _project);

	/// <summary>The name of the project.</summary>
	public string DisplayName => Project.Name;

	/// <summary>What the migration of the project file did when the session opened a project of the XML format, for the user interface to announce; otherwise <see langword="null"/>.</summary>
	public ProjectMigrationResult? Migration { get; }

	/// <summary>What was wrong with the project when it was opened (a folder that is gone, an engine that was not found), or <see langword="null"/>. The project is open all the same.</summary>
	public ProjectProblem? OpenProblem { get; }

	/// <summary>
	/// Whether the session holds the lock of its project folder. It does not when the lock file could not be made (a read-only folder) or when the lock could not be taken again after
	/// the project folder was renamed; the session works all the same, but another process is not kept away.
	/// </summary>
	public bool IsLocked => _lock?.IsHeld == true;

	/// <summary>Whether the session ended.</summary>
	public bool IsClosed => _isClosed;

	/// <summary>
	/// Changes the document of the project: the file is read when this change has its turn, <paramref name="change"/> is applied to what it holds, and the result is written.
	/// </summary>
	/// <param name="change">Makes the new document from the one that the file holds.</param>
	/// <param name="cancellationToken">A token that cancels the wait and the write before the file is replaced.</param>
	/// <returns>The document that the file holds now.</returns>
	public Task<ProjectDocument> UpdateDocumentAsync(Func<ProjectDocument, ProjectDocument> change, CancellationToken cancellationToken = default)
	{
		ThrowIfClosed();

		return _documents.UpdateAsync(() => Project, change, cancellationToken);
	}

	/// <summary>
	/// Compares the project file on the disk with the project that the session holds: the file may have been edited by something else while TombIDE was in the background.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the turn.</param>
	/// <returns>How they compare, with the document that the file holds when it changed.</returns>
	public Task<ProjectDiskCheck> CheckDiskAsync(CancellationToken cancellationToken = default)
	{
		ThrowIfClosed();

		return _documents.CheckDiskAsync(() => Project, cancellationToken);
	}

	/// <summary>
	/// Takes what the project file holds now as the project of the session ("Reload"): the levels, the folders and the name that the file names are what every page shows from now on.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the turn.</param>
	/// <returns><see langword="true"/> when the file was different and the session took it.</returns>
	public async Task<bool> ReloadFromDiskAsync(CancellationToken cancellationToken = default)
	{
		ThrowIfClosed();

		try
		{
			// The file is read and taken in one turn, so a write of the session cannot land between the two and be replaced by the older document.
			return await _documents.RunExclusiveAsync(
				Project,
				fresh =>
				{
					if (fresh.Document.Equals(Project.Document))
						return Task.FromResult(false);

					ApplyDocument(fresh.Document);

					return Task.FromResult(true);
				},
				cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ProjectFileException)
		{
			s_logger.Warn(exception, "The project file {0} could not be read to reload it; the open project is kept.", Project.FilePath);

			return false;
		}
	}

	/// <summary>
	/// Writes the project of the session over what the project file holds ("Keep Mine"): the edit on the disk is dropped, and the file is the project that is open again.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the turn.</param>
	/// <returns>A task that ends when the file is written.</returns>
	public async Task KeepOpenProjectAsync(CancellationToken cancellationToken = default)
	{
		ThrowIfClosed();

		ProjectDocument mine = Project.Document;

		_ = await _documents.UpdateAsync(() => Project, _ => mine, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Renames the project, and its folder when asked to. The rename has the project file to itself, and the lock is let go while the project folder moves (a folder with a file
	/// open in it cannot be renamed) and taken again in the new folder.
	/// </summary>
	/// <param name="renamer">The service that renames.</param>
	/// <param name="newName">The new name, as the user typed it.</param>
	/// <param name="renameFolder">Whether the project folder is renamed after the sanitized name.</param>
	/// <param name="cancellationToken">A token that cancels the rename before the project file is replaced.</param>
	/// <returns>What the rename did.</returns>
	/// <exception cref="ProjectChangeException">The rename cannot be made (see <see cref="IProjectRenamer"/>).</exception>
	public Task<ProjectRenameResult> RenameAsync(IProjectRenamer renamer, string newName, bool renameFolder, CancellationToken cancellationToken = default)
	{
		ThrowIfClosed();

		return _documents.RunExclusiveAsync(
			Project,
			async fresh =>
			{
				// A project folder cannot be renamed while the lock file is open in it.
				if (renameFolder)
					ReleaseLock();

				ProjectRenameResult result;

				try
				{
					result = await renamer.RenameAsync(fresh, newName, renameFolder, cancellationToken).ConfigureAwait(false);
				}
				catch
				{
					// The renamer moves a folder that it moved back when the rename fails. When that move back failed too, the folder is not there: taking the lock would make
					// the folder again (with nothing but the lock in it), so the session stays unlocked and the log says where the project is not.
					if (renameFolder && Directory.Exists(fresh.Root))
						AcquireLock(fresh.Root);
					else if (renameFolder)
						s_logger.Error("The project folder {0} is not where it was after a failed rename; the project is not locked.", fresh.Root);

					throw;
				}

				if (renameFolder)
					AcquireLock(result.Project.Root);

				Adopt(result.Project);

				return result;
			},
			cancellationToken);
	}

	/// <summary>
	/// Ends the session: the lock is released. The project and its files are not touched.
	/// </summary>
	/// <returns>A task that is complete when the session has ended.</returns>
	public ValueTask DisposeAsync()
	{
		_isClosed = true;

		ReleaseLock();

		return ValueTask.CompletedTask;
	}

	internal void ApplyDocument(ProjectDocument document)
	{
		if (_isClosed)
			return;

		Adopt(Project.WithDocument(document));
	}

	private void Adopt(Project project)
	{
		Volatile.Write(ref _project, project);

		try
		{
			Changed?.Invoke(this, EventArgs.Empty);
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "A handler of the change of the project {0} failed.", project.Name);
		}
	}

	private void ReleaseLock()
	{
		_lock?.Dispose();
		_lock = null;
	}

	private void AcquireLock(string projectRoot)
	{
		ProjectLockResult result = _locks.TryAcquire(projectRoot);

		_lock = result.Lock;

		if (result.Status != ProjectLockStatus.Acquired)
			s_logger.Warn("The project {0} is not locked after it was renamed ({1}).", projectRoot, result.Status);
	}

	private void ThrowIfClosed()
		=> ObjectDisposedException.ThrowIf(_isClosed, this);
}
