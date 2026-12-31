using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Extensions;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Shell;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;
using ProjectLevel = TombIDE.Extensions.ProjectLevel;
using RecentProject = TombIDE.Extensions.RecentProject;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Gives the open projects to the extensions.
/// </summary>
internal sealed class OpenProjects : IOpenProjects
{
	private readonly ShellViewModel _shell;
	private readonly ProjectOpening _opening;
	private readonly ProjectRenaming _renaming;
	private readonly EngineStatusTracker _engines;
	private readonly IRecentProjectsStore _recents;
	private readonly IRecentProjectSummaryReader _summaries;
	private readonly IUiDispatcher? _dispatcher;

	/// <summary>
	/// Initializes a new instance of the <see cref="OpenProjects"/> class.
	/// </summary>
	/// <param name="shell">Holds the open projects.</param>
	/// <param name="opening">Opens and closes the projects.</param>
	/// <param name="renaming">Renames the projects.</param>
	/// <param name="engines">Knows the versions of the engines.</param>
	/// <param name="recents">The list of the start page.</param>
	/// <param name="summaries">Reads a project that is not open.</param>
	/// <param name="notices">Tells the extensions what changed.</param>
	/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
	public OpenProjects(
		ShellViewModel shell,
		ProjectOpening opening,
		ProjectRenaming renaming,
		EngineStatusTracker engines,
		IRecentProjectsStore recents,
		IRecentProjectSummaryReader summaries,
		ExtensionNotices notices,
		IUiDispatcher? dispatcher = null)
	{
		_shell = shell;
		_opening = opening;
		_renaming = renaming;
		_engines = engines;
		_recents = recents;
		_summaries = summaries;
		_dispatcher = dispatcher;

		var watch = new ProjectWatch(shell, dispatcher);

		watch.Opened += project => notices.Raise(Opened, new ProjectNotice(project));
		watch.Changed += project => notices.Raise(Changed, new ProjectNotice(project));
		watch.Closed += project => notices.Raise(Closed, new ProjectNotice(project));
		watch.FrontChanged += () => notices.Raise(FrontChanged, new FrontProjectNotice(Front));
	}

	/// <inheritdoc/>
	public event Func<ProjectNotice, Task>? Opened;

	/// <inheritdoc/>
	public event Func<ProjectNotice, Task>? Changed;

	/// <inheritdoc/>
	public event Func<ProjectNotice, Task>? Closed;

	/// <inheritdoc/>
	public event Func<FrontProjectNotice, Task>? FrontChanged;

	/// <inheritdoc/>
	public GameProject? Front => _shell.ActiveSession is { } session ? ProjectCopies.Copy(session.Session) : null;

	/// <inheritdoc/>
	public IReadOnlyList<GameProject> GetAll()
	{
		IReadOnlyList<GameProject> projects = [];

		_dispatcher.RunOnUiThread(() => projects = [.. _shell.Sessions.Select(static session => ProjectCopies.Copy(session.Session))]);

		return projects;
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<ProjectLevel>?> GetLevelsAsync(ProjectId project, CancellationToken cancellationToken = default)
		=> ReadAsync(project, ProjectCopies.CopyLevels, cancellationToken);

	/// <inheritdoc/>
	public Task<ProjectDetails?> GetDetailsAsync(ProjectId project, CancellationToken cancellationToken = default)
	{
		return _dispatcher.RunAsync(ReadAsync, cancellationToken);

		async Task<ProjectDetails?> ReadAsync()
		{
			if (await _opening.FindStartedAsync(project, cancellationToken).ConfigureAwait(true) is not { } session)
				return null;

			ProjectRefusal? refusal = _opening.FindChangeRefusal(session);
			Project open = session.Session.Project;
			bool isLocked = session.Session.IsLocked;

			// The files can be on a slow drive.
			return await Task.Run(
				() => ProjectCopies.CopyDetails(open) with { ChangeObstacle = ProjectCopies.Copy(refusal ?? _opening.FindWriteRefusal(session)), IsLockedForOthers = isLocked },
				cancellationToken).ConfigureAwait(true);
		}
	}

	/// <inheritdoc/>
	public Task<ProjectOutcome> OpenAsync(string fileName, CancellationToken cancellationToken = default)
	{
		if (!Path.IsPathFullyQualified(fileName))
			throw new ArgumentException("The path of the project file is not a full path.", nameof(fileName));

		return _dispatcher.RunAsync(() => _opening.OpenAsync(fileName, cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	public Task<ProjectOutcome> CloseAsync(ProjectId project, CancellationToken cancellationToken = default)
		=> _dispatcher.RunAsync(() => _opening.CloseAsync(project, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public Task<ProjectOutcome> RenameAsync(ProjectId project, ProjectRename rename, CancellationToken cancellationToken = default)
		=> _dispatcher.RunAsync(() => _renaming.RenameAsync(project, rename, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public Task<ProjectEngineStatus?> GetEngineStatusAsync(ProjectId project, CancellationToken cancellationToken = default)
		=> GetEngineStatusAsync(project, readsAgain: false, cancellationToken);

	/// <inheritdoc/>
	public Task<ProjectEngineStatus?> GetEngineStatusAsync(ProjectId project, bool readsAgain, CancellationToken cancellationToken = default)
	{
		return _dispatcher.RunAsync(ReadAsync, cancellationToken);

		async Task<ProjectEngineStatus?> ReadAsync()
		{
			if (await _opening.FindStartedAsync(project, cancellationToken).ConfigureAwait(true) is not { } session)
				return null;

			SessionEngineStatus engine = _engines.For(session);

			if (!readsAgain)
				await engine.RefreshAsync(force: false).WaitAsync(cancellationToken).ConfigureAwait(true);
			else if (!await engine.ReadAgainAsync().WaitAsync(cancellationToken).ConfigureAwait(true))
				return null;

			// The user can have closed the project meanwhile.
			return engine.Status is { } status && _shell.Sessions.Contains(session) ? ProjectCopies.Copy(status, engine, _opening.GetWorkReason(session)) : null;
		}
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<RecentProject>> GetRecentAsync(CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return [.. (await _recents.ListAsync(_summaries, [], cancellationToken).ConfigureAwait(true)).Select(ProjectCopies.Copy)];
	}

	private async Task<T?> ReadAsync<T>(ProjectId project, Func<Project, T> read, CancellationToken cancellationToken) where T : class
	{
		cancellationToken.ThrowIfCancellationRequested();

		Project? open = null;

		_dispatcher.RunOnUiThread(() => open = _shell.Find(project)?.Session.Project);

		// The caller can be the UI thread, which does not wait for a slow drive.
		return open is null ? null : await Task.Run(() => read(open), cancellationToken).ConfigureAwait(true);
	}
}
