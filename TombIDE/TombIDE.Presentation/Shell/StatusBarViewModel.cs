using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using TombIDE.Core.EngineUpdate;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The region of the status bar (step 4.3, design V07 and V09): the message of the last thing that the shell did at the left, and at the right the number of open projects (when there is more
/// than one) and the engine item of the project in front, a flat button that names the engine and its installed version and opens Update Engine (step 6.6). The states of the version (latest,
/// update available) come with the engine update page; until then the item names the engine only.
/// </summary>
public sealed class StatusBarViewModel : ObservableObject, IShellStatus
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly Localizer _text;
	private readonly IInstalledVersionSource _versions;

	private ShellViewModel? _shell;
	private string? _message;
	private Action? _action;
	private string _actionText = string.Empty;
	private string _engineText = string.Empty;
	private string _engineTooltip = string.Empty;
	private double? _progress;
	private string? _problemText;

	/// <summary>
	/// Creates the region.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="versions">Reads the version of the engine that a project has installed.</param>
	public StatusBarViewModel(Localizer text, IInstalledVersionSource versions)
	{
		_text = text;
		_versions = versions;

		EngineCommand = new RelayCommand(() => _ = _shell?.ActiveSession?.NavigateTo(ShellPageIds.UpdateEngine));
		ActionCommand = new RelayCommand(RunAction);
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

	/// <summary>Gets how far the operation of the project in front is (a running build), from 0 to 1.</summary>
	public double Progress => _progress ?? 0.0;

	/// <summary>Gets a value indicating whether the mini progress bar is shown.</summary>
	public bool HasProgress => _progress is not null;

	/// <summary>Gets the problem that stands after the message ("1 failed"), or an empty text.</summary>
	public string ProblemText => _problemText ?? string.Empty;

	/// <summary>Gets a value indicating whether a problem is shown.</summary>
	public bool HasProblem => !string.IsNullOrEmpty(_problemText);

	/// <summary>Gets the text of the action that the message offers ("Undo"), or an empty text.</summary>
	public string ActionText => _actionText;

	/// <summary>Gets a value indicating whether the message offers an action.</summary>
	public bool HasAction => _action is not null;

	/// <summary>Runs the action that the message offers, once: the offer ends with it.</summary>
	public ICommand ActionCommand { get; }

	/// <summary>Opens Update Engine for the project in front.</summary>
	public ICommand EngineCommand { get; }

	/// <inheritdoc/>
	public void Report(string message)
		=> SetMessage(message, string.Empty, null);

	/// <inheritdoc/>
	public void Report(string message, string actionText, Action action)
		=> SetMessage(message, actionText, action);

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

	private void SetMessage(string message, string actionText, Action? action)
	{
		_message = message;
		_actionText = actionText;
		_action = action;

		OnPropertyChanged(nameof(Message));
		OnPropertyChanged(nameof(ActionText));
		OnPropertyChanged(nameof(HasAction));
	}

	private void RunAction()
	{
		Action? action = _action;

		if (action is null)
			return;

		// The offer ends when it is used, so that Undo cannot run twice.
		SetMessage(_message ?? string.Empty, string.Empty, null);

		action();
	}

	/// <summary>
	/// Connects the region to the shell that it shows.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
	{
		_shell = shell;
		_shell.PropertyChanged += OnShellPropertyChanged;

		((INotifyCollectionChanged)shell.Sessions).CollectionChanged += (_, _) =>
		{
			OnPropertyChanged(nameof(HasProjectCount));
			OnPropertyChanged(nameof(ProjectCountText));
		};

		RefreshEngine();
	}

	private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ShellViewModel.ActiveSession))
			RefreshEngine();
	}

	private void RefreshEngine()
	{
		if (_shell?.ActiveSession is { } session)
		{
			string version = string.Empty;

			if (session.Session.Project.Engine.Features.ShowsVersionNumber)
			{
				try
				{
					version = " " + _versions.ReadInstalled(session.Session.Project);
				}
				catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
				{
					s_logger.Warn(exception, "The version of the engine of {0} could not be read.", session.Name);
				}
			}

			_engineText = session.EngineName + version;
			_engineTooltip = _text["TombIDE.Shell.StatusBar.EngineTooltip"];
		}
		else
		{
			_engineText = string.Empty;
			_engineTooltip = string.Empty;
		}

		OnPropertyChanged(nameof(HasEngine));
		OnPropertyChanged(nameof(EngineText));
		OnPropertyChanged(nameof(EngineTooltip));
	}
}
