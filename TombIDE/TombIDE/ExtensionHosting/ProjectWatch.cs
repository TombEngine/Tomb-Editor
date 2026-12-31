using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;
using TombLib.Extensions.Hosting;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Follows the open projects and tells what is different from the last time, in a turn after the change.
/// </summary>
internal sealed class ProjectWatch
{
	private readonly ShellViewModel _shell;
	private readonly IUiDispatcher? _dispatcher;
	private readonly NoticeQueue<bool> _queue;

	private Dictionary<ProjectId, State> _told = [];
	private ProjectId? _toldFront;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProjectWatch"/> class, which counts what is open now as told.
	/// </summary>
	/// <param name="shell">Holds the open projects.</param>
	/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to tell each change at once.</param>
	public ProjectWatch(ShellViewModel shell, IUiDispatcher? dispatcher)
	{
		_shell = shell;
		_dispatcher = dispatcher;
		_queue = new NoticeQueue<bool>(dispatcher, (_, _) => Compare());
		_told = Read();
		_toldFront = GetFront();

		foreach (ProjectSessionViewModel session in shell.Sessions)
			session.Session.Changed += OnProjectChanged;

		((INotifyCollectionChanged)shell.Sessions).CollectionChanged += OnSessionsChanged;
		shell.PropertyChanged += OnShellChanged;
	}

	/// <summary>Raised when a project was opened.</summary>
	public event Action<GameProject>? Opened;

	/// <summary>Raised when an open project is different.</summary>
	public event Action<GameProject>? Changed;

	/// <summary>Raised when a project was closed.</summary>
	public event Action<GameProject>? Closed;

	/// <summary>Raised when something else is in front.</summary>
	public event Action? FrontChanged;

	private void OnSessionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		foreach (ProjectSessionViewModel session in e.OldItems?.OfType<ProjectSessionViewModel>() ?? [])
			session.Session.Changed -= OnProjectChanged;

		foreach (ProjectSessionViewModel session in e.NewItems?.OfType<ProjectSessionViewModel>() ?? [])
			session.Session.Changed += OnProjectChanged;

		_queue.Add(true);
	}

	private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ShellViewModel.ActiveSession))
			_queue.Add(true);
	}

	// The project file is written on any thread, which must not wait for the extensions.
	private void OnProjectChanged(object? sender, EventArgs e)
	{
		if (_dispatcher is null)
			_queue.Add(true);
		else
			_dispatcher.Post(() => _queue.Add(true));
	}

	private void Compare()
	{
		Dictionary<ProjectId, State> before = _told;
		Dictionary<ProjectId, State> now = Read();
		ProjectId? front = GetFront();
		bool isFrontNew = front != _toldFront;

		// What a handler does is compared with what is told here.
		_told = now;
		_toldFront = front;

		foreach (State closed in before.Where(pair => !now.ContainsKey(pair.Key)).Select(static pair => pair.Value))
			Closed?.Invoke(closed.Project);

		foreach ((ProjectId id, State state) in now)
		{
			if (!before.TryGetValue(id, out State? old))
				Opened?.Invoke(state.Project);
			else if (!state.IsSameAs(old))
				Changed?.Invoke(state.Project);
		}

		if (isFrontNew)
			FrontChanged?.Invoke();
	}

	private Dictionary<ProjectId, State> Read()
		=> _shell.Sessions.Select(static session => session.Session).ToDictionary(
			static session => new ProjectId(session.Id),
			static session => new State(ProjectCopies.Copy(session), session.Project.Document.Levels));

	private ProjectId? GetFront()
		=> _shell.ActiveSession is { } session ? new ProjectId(session.Session.Id) : null;

	private sealed record State(GameProject Project, IReadOnlyList<LevelEntry> Levels)
	{
		public bool IsSameAs(State other)
			=> Project == other.Project && Levels.SequenceEqual(other.Levels);
	}
}
