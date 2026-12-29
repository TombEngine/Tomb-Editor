using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;
using ProjectLevel = TombIDE.Extensions.ProjectLevel;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Gives the open projects to the extensions.
/// </summary>
internal sealed class OpenProjects : IOpenProjects
{
	private readonly ShellViewModel _shell;
	private readonly ProjectOpening _opening;
	private readonly IUiDispatcher? _dispatcher;

	/// <summary>
	/// Initializes a new instance of the <see cref="OpenProjects"/> class.
	/// </summary>
	/// <param name="shell">Holds the open projects.</param>
	/// <param name="opening">Opens and closes the projects.</param>
	/// <param name="notices">Tells the extensions what changed.</param>
	/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
	public OpenProjects(ShellViewModel shell, ProjectOpening opening, ExtensionNotices notices, IUiDispatcher? dispatcher = null)
	{
		_shell = shell;
		_opening = opening;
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
	public async Task<IReadOnlyList<ProjectLevel>?> GetLevelsAsync(ProjectId project, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		Project? open = null;

		_dispatcher.RunOnUiThread(() => open = _shell.Find(project)?.Session.Project);

		// The caller can be the UI thread, which does not wait for a slow drive.
		return open is null ? null : await Task.Run(() => ProjectCopies.CopyLevels(open), cancellationToken).ConfigureAwait(true);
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
}
