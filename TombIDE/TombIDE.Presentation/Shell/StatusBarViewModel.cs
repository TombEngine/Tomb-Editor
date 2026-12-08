using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows.Input;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The region of the status bar (step 4.3, design V07 and V09): the message of the last thing that the shell did at the left, and at the right the number of open projects (when there is more
/// than one) and the engine item of the project in front, a flat button that names the engine and its installed version, then the state of the version (latest, update available, outdated, newer
/// than this TombIDE; <see cref="SessionEngineStatus"/>), and opens Update Engine (step 6.6) for an engine that has an update.
/// </summary>
public sealed class StatusBarViewModel : ObservableObject, IShellStatus
{
	// How long the message of a failure stays in the bar.
	private static readonly TimeSpan s_failureLifetime = TimeSpan.FromSeconds(10.0);

	private readonly Localizer _text;
	private readonly EngineStatusTracker _engines;
	private readonly IUiDispatcher _dispatcher;
	private readonly TimeProvider _time;

	private ShellViewModel? _shell;
	private SessionEngineStatus? _engineStatus;
	private ITimer? _expiry;
	private int _messageVersion;
	private string? _message;
	private Action? _action;
	private object? _actionOwner;
	private string _actionText = string.Empty;
	private string _engineText = string.Empty;
	private string _engineTooltip = string.Empty;
	private double? _progress;
	private string? _problemText;
	private readonly Dictionary<object, (int Count, ICommand? Next)> _pageProblems = [];

	/// <summary>
	/// Creates the region.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="engines">The state of the engine of each project: its version and whether an update is there.</param>
	/// <param name="dispatcher">Brings the end of the message of a failure, which a timer raises on a pool thread, to the UI thread.</param>
	/// <param name="time">The clock that ends the message of a failure, or <see langword="null"/> for the system clock.</param>
	public StatusBarViewModel(Localizer text, EngineStatusTracker engines, IUiDispatcher dispatcher, TimeProvider? time = null)
	{
		_text = text;
		_engines = engines;
		_dispatcher = dispatcher;
		_time = time ?? TimeProvider.System;

		EngineCommand = new RelayCommand(() => _ = _shell?.ActiveSession?.NavigateTo(ShellPageIds.UpdateEngine), () => _engineStatus?.CanOpenUpdatePage == true);
		ActionCommand = new RelayCommand(RunAction);
		PageProblemCommand = new RelayCommand(() => ActivePageProblems.Next?.Execute(null), () => ActivePageProblems.Next?.CanExecute(null) == true);
	}

	/// <summary>Gets the message at the left of the bar: what the shell reported last, or "Ready".</summary>
	public string Message => _message ?? _text["TombIDE.Shell.StatusBar.Ready"];

	/// <summary>Gets a value indicating whether more than one project is open, so that the bar says how many.</summary>
	public bool HasProjectCount => (_shell?.Sessions.Count ?? 0) > 1;

	/// <summary>Gets the number of open projects: "3 projects open".</summary>
	public string ProjectCountText => _text.Format("TombIDE.Shell.StatusBar.ProjectsOpen", _shell?.Sessions.Count ?? 0);

	/// <summary>Gets a value indicating whether a project is in front, so that the bar shows its engine.</summary>
	public bool HasEngine => _shell?.ActiveSession is not null;

	/// <summary>Gets the engine item: the name of the engine and its installed version ("Tomb Engine 1.7.2.0"), or the name alone for an engine that has no version to show.</summary>
	public string EngineText => _engineText;

	/// <summary>Gets the tooltip of the engine item.</summary>
	public string EngineTooltip => _engineTooltip;

	/// <summary>Gets the state that follows the version in the engine item: "Latest", "Update available", "Outdated", "Newer than this TombIDE", or an empty text.</summary>
	public string EngineStateText => _engineStatus?.ItemStateText ?? string.Empty;

	/// <summary>Gets a value indicating whether the engine item shows a state.</summary>
	public bool HasEngineState => EngineStateText.Length > 0;

	/// <summary>Gets the key of the icon of the state of the engine item.</summary>
	public string EngineStateIconKey => _engineStatus?.ItemIconKey ?? string.Empty;

	/// <summary>Gets a value indicating whether the state of the engine item needs the user (the warning color).</summary>
	public bool IsEngineStateWarning => _engineStatus?.ItemTone == EngineItemTone.Warning;

	/// <summary>Gets how far the operation of the project in front is (a running build), from 0 to 1.</summary>
	public double Progress => _progress ?? 0.0;

	/// <summary>Gets a value indicating whether the mini progress bar is shown.</summary>
	public bool HasProgress => _progress is not null;

	/// <summary>Gets the problem that stands after the message ("1 failed"), or an empty text.</summary>
	public string ProblemText => _problemText ?? string.Empty;

	/// <summary>Gets a value indicating whether a problem is shown.</summary>
	public bool HasProblem => !string.IsNullOrEmpty(_problemText);

	/// <summary>Gets the number of problems of the page of the project in front (the Game page): "3 problems", or an empty text when it has none.</summary>
	public string PageProblemText => ActivePageProblems.Count switch
	{
		0 => string.Empty,
		1 => _text["TombIDE.Shell.StatusBar.ProblemOne"],
		_ => _text.Format("TombIDE.Shell.StatusBar.Problems", ActivePageProblems.Count)
	};

	/// <summary>Gets a value indicating whether the page of the project in front has problems, so that the bar shows how many.</summary>
	public bool HasPageProblems => ActivePageProblems.Count > 0;

	/// <summary>Gets the number of projects that have problems on record, which a project that closed does not keep.</summary>
	internal int PageProblemOwnerCount => _pageProblems.Count;

	/// <summary>Goes to the next problem of the page of the project in front (F8).</summary>
	public ICommand PageProblemCommand { get; }

	/// <summary>Gets the text of the action that the message offers ("Undo"), or an empty text.</summary>
	public string ActionText => _actionText;

	/// <summary>Gets a value indicating whether the message offers an action: the action of a project is offered only while that project is in front.</summary>
	public bool HasAction => _action is not null && IsActionOwnerInFront;

	/// <summary>Runs the action that the message offers, once: the offer ends with it.</summary>
	public ICommand ActionCommand { get; }

	/// <summary>Opens Update Engine for the project in front.</summary>
	public ICommand EngineCommand { get; }

	/// <inheritdoc/>
	public void Report(string message)
		=> SetMessage(message, string.Empty, null, null);

	/// <inheritdoc/>
	public void ReportFailure(string message)
	{
		SetMessage(message, string.Empty, null, null);

		// The timer belongs to this message: a later message, or the end of this one, drops it.
		int version = _messageVersion;

		_expiry = _time.CreateTimer(_ => Expire(version), null, s_failureLifetime, Timeout.InfiniteTimeSpan);
	}

	/// <inheritdoc/>
	public void Report(string message, string actionText, Action action)
		=> SetMessage(message, actionText, action, null);

	/// <inheritdoc/>
	public void Report(object owner, string message, string actionText, Action action)
		=> SetMessage(message, actionText, action, owner);

	/// <inheritdoc/>
	public void ReportPageProblems(object owner, int count, ICommand? goToNext)
	{
		if (count == 0)
			_ = _pageProblems.Remove(owner);
		else
			_pageProblems[owner] = (count, goToNext);

		NotifyPageProblems();
	}

	/// <inheritdoc/>
	public void ReportProgress(double? fraction, string? problemText)
	{
		_progress = fraction is { } value ? Math.Clamp(value, 0.0, 1.0) : null;
		_problemText = problemText;

		OnPropertyChanged(nameof(Progress));
		OnPropertyChanged(nameof(HasProgress));
		OnPropertyChanged(nameof(ProblemText));
		OnPropertyChanged(nameof(HasProblem));
	}

	private (int Count, ICommand? Next) ActivePageProblems
		=> _shell?.ActiveSession is { } session && _pageProblems.TryGetValue(session, out (int Count, ICommand? Next) problems) ? problems : (0, null);

	private void NotifyPageProblems()
	{
		OnPropertyChanged(nameof(PageProblemText));
		OnPropertyChanged(nameof(HasPageProblems));
		((RelayCommand)PageProblemCommand).NotifyCanExecuteChanged();
	}

	// The action of a project is offered while that project is in front; an action that belongs to no project is always offered.
	private bool IsActionOwnerInFront
		=> _actionOwner is null || ReferenceEquals(_shell?.ActiveSession, _actionOwner);

	private void SetMessage(string message, string actionText, Action? action, object? owner)
	{
		_expiry?.Dispose();
		_expiry = null;
		_messageVersion++;
		_message = message;
		_actionText = actionText;
		_action = action;
		_actionOwner = action is null ? null : owner;

		OnPropertyChanged(nameof(Message));
		OnPropertyChanged(nameof(ActionText));
		OnPropertyChanged(nameof(HasAction));
	}

	// The failure message that was current when its timer was set goes; a message that came after it stays.
	private void Expire(int version)
	{
		void Clear()
		{
			if (version != _messageVersion)
				return;

			_expiry?.Dispose();
			_expiry = null;
			_message = null;
			_action = null;
			_actionOwner = null;

			OnPropertyChanged(nameof(Message));
			OnPropertyChanged(nameof(ActionText));
			OnPropertyChanged(nameof(HasAction));
		}

		_dispatcher.Post(Clear);
	}

	private void RunAction()
	{
		Action? action = _action;

		if (action is null || !IsActionOwnerInFront)
			return;

		// The offer ends when it is used, so that Undo cannot run twice.
		SetMessage(_message ?? string.Empty, string.Empty, null, null);

		action();
	}

	private static bool IsOpen(ShellViewModel shell, object session)
		=> shell.Sessions.Any(open => ReferenceEquals(open, session));

	// A project that closes takes its action and its problems with it.
	private void OnSessionsChanged()
	{
		if (_shell is { } shell)
		{
			if (_actionOwner is { } owner && !IsOpen(shell, owner))
				SetMessage(_message ?? string.Empty, string.Empty, null, null);

			foreach (object key in _pageProblems.Keys.Where(key => !IsOpen(shell, key)).ToList())
				_ = _pageProblems.Remove(key);

			NotifyPageProblems();
		}

		OnPropertyChanged(nameof(HasProjectCount));
		OnPropertyChanged(nameof(ProjectCountText));
	}

	/// <summary>
	/// Connects the region to the shell that it shows.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
	{
		_shell = shell;
		_shell.PropertyChanged += OnShellPropertyChanged;

		((INotifyCollectionChanged)shell.Sessions).CollectionChanged += (_, _) => OnSessionsChanged();

		RefreshEngine();
	}

	private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ShellViewModel.ActiveSession))
		{
			// The user went to another project: a failure message that was waiting to expire is old news.
			if (_expiry is not null)
				Expire(_messageVersion);

			RefreshEngine();
			NotifyPageProblems();

			// The action of a project shows only while that project is in front.
			OnPropertyChanged(nameof(HasAction));
			OnPropertyChanged(nameof(ActionText));
		}
	}

	private void RefreshEngine()
	{
		if (_engineStatus is not null)
			_engineStatus.PropertyChanged -= OnEngineStatusChanged;

		_engineStatus = _shell?.ActiveSession is { } session ? _engines.For(session) : null;

		if (_engineStatus is not null)
		{
			_engineStatus.PropertyChanged += OnEngineStatusChanged;

			// The item shows the installed version at once; the state after it comes when the update service has been asked.
			_ = _engineStatus.RefreshAsync(force: false);
		}

		ApplyEngineStatus();
	}

	private void OnEngineStatusChanged(object? sender, PropertyChangedEventArgs e)
		=> ApplyEngineStatus();

	private void ApplyEngineStatus()
	{
		_engineText = _engineStatus?.ItemText ?? string.Empty;
		_engineTooltip = _engineStatus?.ItemTooltip ?? string.Empty;

		OnPropertyChanged(nameof(HasEngine));
		OnPropertyChanged(nameof(EngineText));
		OnPropertyChanged(nameof(EngineTooltip));
		OnPropertyChanged(nameof(EngineStateText));
		OnPropertyChanged(nameof(HasEngineState));
		OnPropertyChanged(nameof(EngineStateIconKey));
		OnPropertyChanged(nameof(IsEngineStateWarning));

		((RelayCommand)EngineCommand).NotifyCanExecuteChanged();
	}
}
