using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Processes;
using TombIDE.Presentation.Localization;
using TombIDE.Presentation.Shell.Commands;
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
	private readonly ILocalizer _text;
	private readonly IShortcutTexts _shortcuts;

	private ShellViewModel? _shell;

	/// <summary>
	/// Creates the region.
	/// </summary>
	/// <param name="switcher">The logo button and its list.</param>
	/// <param name="starter">Opens the page of the releases in the browser.</param>
	/// <param name="prompts">Shows the About box.</param>
	/// <param name="text">The texts.</param>
	/// <param name="shortcuts">The shortcuts that the tooltips name.</param>
	public TitleBarViewModel(SwitcherViewModel switcher, IProgramStarter starter, IShellPrompts prompts, ILocalizer text, IShortcutTexts shortcuts)
	{
		Switcher = switcher;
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
	public string LaunchGameTooltip => _text.Format("Shell.TitleBar.LaunchGameTooltip", ActiveSession?.Name ?? string.Empty, _shortcuts.Get(ShellCommandIds.LaunchGame));

	/// <summary>Gets the tooltip of Open Project Folder: "Open Project Folder: Verdant Temple (F3)".</summary>
	public string OpenProjectFolderTooltip => _text.Format("Shell.TitleBar.OpenFolderTooltip", ActiveSession?.Name ?? string.Empty, _shortcuts.Get(ShellCommandIds.OpenProjectFolder));

	/// <summary>Gets the tooltip of the Help button.</summary>
	public string HelpTooltip => _text["Shell.TitleBar.HelpTooltip"];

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

		Switcher.Attach(shell);
	}

	private void RefreshShortcuts()
	{
		OnPropertyChanged(nameof(LaunchGameTooltip));
		OnPropertyChanged(nameof(OpenProjectFolderTooltip));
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

		await _prompts.ShowInformationAsync(_text["Shell.About.Title"], _text.Format("Shell.About.Text", version?.ToString(2) ?? string.Empty, ShellLinks.Releases));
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
