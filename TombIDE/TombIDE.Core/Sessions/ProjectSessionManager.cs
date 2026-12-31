using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Sessions;

/// <summary>
/// The open projects (<see cref="IProjectSessionManager"/>): opens a project with the lock of its folder, keeps the sessions in the order they were opened, and gives each session
/// the changes that the shared <see cref="IProjectDocumentWriter"/> makes to its project file.
/// </summary>
public sealed class ProjectSessionManager : IProjectSessionManager, IAsyncDisposable
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IProjectOpener _opener;
	private readonly IProjectLockService _locks;
	private readonly IProjectDocumentWriter _documents;
	private readonly object _sync = new();
	private readonly SemaphoreSlim _opening = new(1, 1);
	private readonly List<ProjectSession> _sessions = [];

	/// <summary>
	/// Creates the manager.
	/// </summary>
	/// <param name="opener">Opens a project file.</param>
	/// <param name="locks">Takes the lock of a project folder.</param>
	/// <param name="documents">The writer that all services of the sessions write through; the manager hears its changes and gives them to the sessions.</param>
	public ProjectSessionManager(IProjectOpener opener, IProjectLockService locks, IProjectDocumentWriter documents)
	{
		_opener = opener;
		_locks = locks;
		_documents = documents;

		_documents.DocumentChanged += OnDocumentChanged;
	}

	/// <inheritdoc/>
	public event EventHandler<SessionsChangedEventArgs>? SessionsChanged;

	/// <inheritdoc/>
	public IReadOnlyList<ProjectSession> Sessions
	{
		get
		{
			lock (_sync)
				return [.. _sessions];
		}
	}

	/// <inheritdoc/>
	public ProjectSession? Find(string projectFile)
	{
		string path = Path.GetFullPath(projectFile);
		string folder = Path.GetDirectoryName(path) ?? string.Empty;

		lock (_sync)
		{
			return _sessions.FirstOrDefault(session => string.Equals(session.Project.FilePath, path, StringComparison.OrdinalIgnoreCase))
				?? _sessions.FirstOrDefault(session => string.Equals(session.Project.Root, folder, StringComparison.OrdinalIgnoreCase));
		}
	}

	/// <inheritdoc/>
	public async Task<SessionOpenResult> OpenAsync(string projectFile, CancellationToken cancellationToken = default)
	{
		string path = Path.GetFullPath(projectFile);

		// Opens take turns: two opens of one project (a double click and the forwarded command line of a second start) find the session of the first.
		await _opening.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			if (Find(path) is { } open)
				return new SessionOpenResult { Status = SessionOpenStatus.AlreadyOpen, ProjectFile = open.Project.FilePath, Session = open };

			return await OpenNewAsync(path, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_ = _opening.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<SessionOpenResult> RelocateAsync(string missingProjectFile, string folder, CancellationToken cancellationToken = default)
	{
		ProjectLocation location = ProjectRelocation.Locate(Path.GetFullPath(missingProjectFile), folder);

		if (location.ProjectFile is not { } file)
			return new SessionOpenResult { Status = SessionOpenStatus.NotFoundInFolder, ProjectFile = Path.GetFullPath(missingProjectFile), Candidates = location.Candidates };

		return await OpenAsync(file, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async Task CloseAsync(ProjectSession session)
	{
		bool removed;

		lock (_sync)
			removed = _sessions.Remove(session);

		await session.DisposeAsync().ConfigureAwait(false);

		if (removed)
			Raise(SessionsChange.Closed, session);
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		_documents.DocumentChanged -= OnDocumentChanged;

		foreach (ProjectSession session in Sessions)
			await CloseAsync(session).ConfigureAwait(false);
	}

	private async Task<SessionOpenResult> OpenNewAsync(string path, CancellationToken cancellationToken)
	{
		ProjectLock? held = null;

		// Only a file that is there has a project folder to lock; a file that is not there is what the opener answers.
		if (File.Exists(path))
		{
			ProjectLockResult lockResult = _locks.TryAcquire(Path.GetDirectoryName(path) ?? string.Empty);

			if (lockResult.Status == ProjectLockStatus.HeldByOther)
				return new SessionOpenResult { Status = SessionOpenStatus.LockedByAnotherProcess, ProjectFile = path, Holder = lockResult.Holder };

			// A project that cannot be locked (a read-only folder) opens without the lock; the writes that need the folder fail by themselves.
			held = lockResult.Lock;
		}

		try
		{
			ProjectOpenResult result = await _opener.OpenAsync(path, cancellationToken).ConfigureAwait(false);

			if (result.Status != ProjectOpenStatus.Opened || result.Project is not { } project)
				return Failed(path, result);

			var session = new ProjectSession(project, held, result.Migration, result.Problem, _documents, _locks);

			held = null;

			lock (_sync)
				_sessions.Add(session);

			Raise(SessionsChange.Opened, session);

			return new SessionOpenResult { Status = SessionOpenStatus.Opened, ProjectFile = project.FilePath, Session = session, Open = result };
		}
		finally
		{
			held?.Dispose();
		}
	}

	private static SessionOpenResult Failed(string path, ProjectOpenResult result)
		=> result.Status == ProjectOpenStatus.FileMissing
			? new SessionOpenResult { Status = SessionOpenStatus.FileMissing, ProjectFile = path, NearestExistingFolder = result.NearestExistingFolder, FolderExists = result.FolderExists }
			: new SessionOpenResult { Status = SessionOpenStatus.Unreadable, ProjectFile = path, FileError = result.FileError };

	private void OnDocumentChanged(object? sender, ProjectDocumentChangedEventArgs e)
	{
		ProjectSession? session;

		lock (_sync)
			session = _sessions.FirstOrDefault(candidate => string.Equals(candidate.Project.FilePath, e.ProjectFile, StringComparison.OrdinalIgnoreCase));

		session?.ApplyDocument(e.Document);
	}

	private void Raise(SessionsChange change, ProjectSession session)
	{
		try
		{
			SessionsChanged?.Invoke(this, new SessionsChangedEventArgs(change, session));
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "A handler of the change of the open projects failed.");
		}
	}
}
