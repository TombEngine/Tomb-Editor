using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Switcher;

/// <summary>
/// A row of the list of the logo button for a project that is open (design V23): a tick when it is the one in front, the icon of its game, its name with the badge of its engine, a second line with its state
/// or its folder, the state icons, and a close button.
/// </summary>
public sealed class SwitcherProjectViewModel : SwitcherEntry, IDisposable
{
	private readonly Localizer _text;

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="session">The open project.</param>
	/// <param name="shell">The shell that brings the project to the front and closes it.</param>
	/// <param name="text">The texts.</param>
	public SwitcherProjectViewModel(ProjectSessionViewModel session, ShellViewModel shell, Localizer text)
	{
		Session = session;
		_text = text;

		SwitchCommand = new RelayCommand(() => shell.SwitchTo(session));
		CloseCommand = new AsyncRelayCommand(() => shell.CloseSessionAsync(session));

		session.PropertyChanged += OnSessionPropertyChanged;
	}

	/// <summary>Gets the open project that the row is for.</summary>
	public ProjectSessionViewModel Session { get; }

	/// <summary>
	/// Gets the program that starts the game of the project, whose icon the row shows (the logo when it has none), or <see langword="null"/> until it is found, and when there is none. The session
	/// looks for it on a pool thread, so the list reads no folder on the UI thread, and again when the project folder or the launcher is renamed: the row follows it.
	/// </summary>
	public string? LauncherPath => Session.LauncherPath;

	/// <summary>Gets a number that changes when the icon inside the launcher changed, with the path the same: the icon of the row is read again.</summary>
	public int LauncherIconVersion => Session.LauncherIconVersion;

	/// <summary>Gets a task that ends when the launcher was looked for and <see cref="LauncherPath"/> is set.</summary>
	public Task LauncherLoaded => Session.LauncherReady;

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
	/// Lets go of the session: the row that the list replaced does not follow it any more.
	/// </summary>
	public void Dispose()
		=> Session.PropertyChanged -= OnSessionPropertyChanged;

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

	private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(ProjectSessionViewModel.IsActive))
			OnPropertyChanged(nameof(IsActive));
		else if (e.PropertyName is nameof(ProjectSessionViewModel.Name))
			OnPropertyChanged(nameof(Name));
		else if (e.PropertyName is nameof(ProjectSessionViewModel.Root))
			OnPropertyChanged(nameof(Detail));
		else if (e.PropertyName is nameof(ProjectSessionViewModel.LauncherPath))
			OnPropertyChanged(nameof(LauncherPath));
		else if (e.PropertyName is nameof(ProjectSessionViewModel.LauncherIconVersion))
			OnPropertyChanged(nameof(LauncherIconVersion));
	}
}
