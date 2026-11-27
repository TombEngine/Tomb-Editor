using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Processes;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Navigation;
using TombIDE.Presentation.Shell.Switcher;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The region of the title bar (steps 4.2a and 4.2b): the logo button with the list of projects, Launch Game and Open Project Folder for the project in front, and the Help button.
/// The Command Center and Back and Forward (step 4.2b) join them here.
/// </summary>
public sealed class TitleBarViewModel : ObservableObject
{
	private readonly IProgramStarter _starter;
	private readonly IShellPrompts _prompts;
	private readonly Localizer _text;
	private readonly IShortcutTexts _shortcuts;

	private ShellViewModel? _shell;

	/// <summary>
	/// Creates the region.
	/// </summary>
	/// <param name="switcher">The logo button and its list.</param>
	/// <param name="commandCenter">The Command Center.</param>
	/// <param name="starter">Opens the page of the releases in the browser.</param>
	/// <param name="prompts">Shows the About box.</param>
	/// <param name="text">The texts.</param>
	/// <param name="shortcuts">The shortcuts that the tooltips name.</param>
	public TitleBarViewModel(SwitcherViewModel switcher, CommandCenterViewModel commandCenter, IProgramStarter starter, IShellPrompts prompts, Localizer text, IShortcutTexts shortcuts)
	{
		Switcher = switcher;
		CommandCenter = commandCenter;
		_starter = starter;
		_prompts = prompts;
		_text = text;
		_shortcuts = shortcuts;

		CheckForUpdatesCommand = new RelayCommand(CheckForUpdates);
		AboutCommand = new AsyncRelayCommand(ShowAboutAsync);

		shortcuts.Changed += (_, _) => RefreshShortcuts();
	}

	/// <summary>Gets the logo button and the list that it opens.</summary>
	public SwitcherViewModel Switcher { get; }

	/// <summary>Gets the Command Center: the box in the middle of the bar and the quick pick that opens over it.</summary>
	public CommandCenterViewModel CommandCenter { get; }

	/// <summary>Gets the title of the window.</summary>
	public string Title => Shell.WindowTitle;

	/// <summary>Gets the project in front, or <see langword="null"/> when the start page is shown.</summary>
	public ProjectSessionViewModel? ActiveSession => _shell?.ActiveSession;

	/// <summary>Gets a value indicating whether a project is in front: Launch Game and Open Project Folder show for it only.</summary>
	public bool HasProject => ActiveSession is not null;

	/// <summary>Launches the game of the project in front.</summary>
	public ICommand LaunchGameCommand => Shell.LaunchGameCommand;

	/// <summary>Shows the folder of the project in front in the file explorer.</summary>
	public ICommand OpenProjectFolderCommand => Shell.OpenProjectFolderCommand;

	/// <summary>Gets the tooltip of Launch Game: "Launch the game of Verdant Temple (F4)".</summary>
	public string LaunchGameTooltip => _text.Format("TombIDE.Shell.TitleBar.LaunchGameTooltip", ActiveSession?.Name ?? string.Empty, _shortcuts.Get(ShellCommandIds.LaunchGame));

	/// <summary>Gets the tooltip of Open Project Folder: "Open Project Folder: Verdant Temple (F3)".</summary>
	public string OpenProjectFolderTooltip => _text.Format("TombIDE.Shell.TitleBar.OpenFolderTooltip", ActiveSession?.Name ?? string.Empty, _shortcuts.Get(ShellCommandIds.OpenProjectFolder));

	/// <summary>Goes back in the navigation history of the project in front (design V07b); it cannot run without history.</summary>
	public ICommand BackCommand => Shell.NavigateBackCommand;

	/// <summary>Goes forward in the navigation history of the project in front.</summary>
	public ICommand ForwardCommand => Shell.NavigateForwardCommand;

	/// <summary>Gets the tooltip of Back: it names the place that Back goes to ("Back to Gameflow.lua:42 (Alt+Left)").</summary>
	public string BackTooltip => GetNavigationTooltip("TombIDE.Shell.TitleBar.Back", ActiveSession?.Navigation.PeekBack(), ShellCommandIds.NavigateBack);

	/// <summary>Gets the tooltip of Forward.</summary>
	public string ForwardTooltip => GetNavigationTooltip("TombIDE.Shell.TitleBar.Forward", ActiveSession?.Navigation.PeekForward(), ShellCommandIds.NavigateForward);

	/// <summary>Gets the tooltip of the Help button.</summary>
	public string HelpTooltip => _text["TombIDE.Shell.TitleBar.HelpTooltip"];

	/// <summary>Shows the list of keyboard shortcuts.</summary>
	public ICommand ShowShortcutsCommand => Shell.ShowShortcutsCommand;

	/// <summary>Opens the page of the releases in the browser, where the user finds a newer TombIDE.</summary>
	public ICommand CheckForUpdatesCommand { get; }

	/// <summary>Shows the About box.</summary>
	public ICommand AboutCommand { get; }

	private ShellViewModel Shell => _shell ?? throw new InvalidOperationException("The title bar is not attached to the shell.");

	/// <summary>
	/// Connects the region to the shell that it shows.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
	{
		_shell = shell;
		_shell.PropertyChanged += OnShellPropertyChanged;
		_shell.NavigationChanged += (_, _) => RefreshNavigation();

		Switcher.Attach(shell);
		CommandCenter.Attach(shell);
	}

	private void RefreshShortcuts()
	{
		RefreshNavigation();

		OnPropertyChanged(nameof(LaunchGameTooltip));
		OnPropertyChanged(nameof(OpenProjectFolderTooltip));
	}

	private void RefreshNavigation()
	{
		OnPropertyChanged(nameof(BackTooltip));
		OnPropertyChanged(nameof(ForwardTooltip));
	}

	// "Back to Gameflow.lua:42 (Alt+Left)", or "Back (Alt+Left)" while there is no place to go to.
	private string GetNavigationTooltip(string keyBase, NavigationEntry? target, string commandId)
	{
		string shortcut = _shortcuts.Get(commandId);

		return target is null ? _text.Format(keyBase, shortcut) : _text.Format(keyBase + "To", Describe(target), shortcut);
	}

	private string Describe(NavigationEntry entry)
	{
		if (entry.Location is { } location)
			return Path.GetFileName(location.Document) + ":" + location.Line;

		string? key = ActiveSession?.GetPageTitleKey(entry.PageId);

		return key is null ? entry.PageId : _text[key];
	}

	private void CheckForUpdates()
	{
		try
		{
			_starter.OpenAddress(ShellLinks.Releases);
		}
		catch (ProcessStartException)
		{
			// There is no browser to open the page in; the About box names the address too.
		}
	}

	private async Task ShowAboutAsync()
	{
		Version? version = typeof(TitleBarViewModel).Assembly.GetName().Version;

		await _prompts.ShowInformationAsync(_text["TombIDE.Shell.About.Title"], _text.Format("TombIDE.Shell.About.Text", version?.ToString(2) ?? string.Empty, ShellLinks.Releases));
	}

	private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ShellViewModel.WindowTitle))
		{
			OnPropertyChanged(nameof(Title));
		}
		else if (e.PropertyName == nameof(ShellViewModel.ActiveSession))
		{
			OnPropertyChanged(nameof(ActiveSession));
			OnPropertyChanged(nameof(HasProject));
			OnPropertyChanged(nameof(LaunchGameTooltip));
			OnPropertyChanged(nameof(OpenProjectFolderTooltip));
		}
	}
}
