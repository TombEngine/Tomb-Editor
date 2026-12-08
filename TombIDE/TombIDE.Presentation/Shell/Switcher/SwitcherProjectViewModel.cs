using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Switcher;

/// <summary>
/// A row of the list of the logo button for a project that is open (design V23): a tick when it is the one in front, the icon of its game, its name with the badge of its engine, a second line with its state
/// or its folder, the state icons, and a close button.
/// </summary>
public sealed class SwitcherProjectViewModel : SwitcherEntry
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly Localizer _text;
	private readonly IUiDispatcher _dispatcher;
	private string? _launcherPath;

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="session">The open project.</param>
	/// <param name="shell">The shell that brings the project to the front and closes it.</param>
	/// <param name="text">The texts.</param>
	/// <param name="dispatcher">Brings the launcher, which is looked for on a pool thread, to the UI thread.</param>
	public SwitcherProjectViewModel(ProjectSessionViewModel session, ShellViewModel shell, Localizer text, IUiDispatcher dispatcher)
	{
		Session = session;
		_text = text;
		_dispatcher = dispatcher;
		LauncherLoaded = LoadLauncherAsync();

		SwitchCommand = new RelayCommand(() => shell.SwitchTo(session));
		CloseCommand = new AsyncRelayCommand(() => shell.CloseSessionAsync(session));

		session.PropertyChanged += OnSessionPropertyChanged;
	}

	/// <summary>Gets the open project that the row is for.</summary>
	public ProjectSessionViewModel Session { get; }

	/// <summary>
	/// Gets the program that starts the game of the project, whose icon the row shows (the logo when it has none), or <see langword="null"/> until it is found, and when there is none. It is looked
	/// for once, on a pool thread, when the row is made: the list reads no folder on the UI thread.
	/// </summary>
	public string? LauncherPath
	{
		get => _launcherPath;
		private set => SetProperty(ref _launcherPath, value);
	}

	/// <summary>Gets a task that ends when the launcher was looked for and <see cref="LauncherPath"/> is set.</summary>
	public Task LauncherLoaded { get; }

	/// <summary>Gets the name of the project.</summary>
	public string Name => Session.Name;

	/// <summary>Gets the name of the picture of the badge of the engine of the project.</summary>
	public string EngineBadge => Session.EngineBadge;

	/// <summary>Gets the display name of the engine, which the badge shows as its tooltip.</summary>
	public string EngineName => Session.EngineName;

	/// <summary>Gets a value indicating whether the project is the one in front: the row shows a tick and the "Active" mark.</summary>
	public bool IsActive => Session.IsActive;

	/// <summary>Gets a value indicating whether the project has unsaved documents: the row shows the dot of the state legend (never color alone: the second line says it too).</summary>
	public bool HasUnsavedWork => Session.HasUnsavedWork;

	/// <summary>Gets the second line of the row: what is going on in the project (unsaved documents), or its folder.</summary>
	public string Detail => HasUnsavedWork ? _text["TombIDE.Shell.Switcher.UnsavedWork"] : Session.Root;

	/// <summary>Gets the tooltip of the close button.</summary>
	public string CloseTooltip => _text["TombIDE.Shell.Switcher.CloseProject"];

	/// <summary>Brings the project to the front.</summary>
	public ICommand SwitchCommand { get; }

	/// <inheritdoc/>
	public override bool IsSelectable => true;

	/// <inheritdoc/>
	public override ICommand? Command => SwitchCommand;

	/// <summary>Closes the project, asking about its unsaved documents first.</summary>
	public ICommand CloseCommand { get; }

	/// <summary>
	/// Reads the state of the project again, when the list opens: the studio does not tell the shell about unsaved documents as they appear.
	/// </summary>
	public void Refresh()
	{
		OnPropertyChanged(nameof(IsActive));
		OnPropertyChanged(nameof(HasUnsavedWork));
		OnPropertyChanged(nameof(Detail));
		OnPropertyChanged(nameof(Name));
	}

	private async Task LoadLauncherAsync()
	{
		string? launcher = null;

		try
		{
			launcher = await Task.Run(() => Session.Session.Project.FindLauncher()).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The launcher of {0} could not be looked for.", Session.Name);
		}

		_dispatcher.Post(() => LauncherPath = launcher);
	}

	private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(ProjectSessionViewModel.IsActive))
			OnPropertyChanged(nameof(IsActive));
		else if (e.PropertyName is nameof(ProjectSessionViewModel.Name))
			OnPropertyChanged(nameof(Name));
		else if (e.PropertyName is nameof(ProjectSessionViewModel.Root))
			OnPropertyChanged(nameof(Detail));
	}
}
