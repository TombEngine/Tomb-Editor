using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Processes;
using TombIDE.Core.Updates;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Navigation;
using TombIDE.Presentation.Shell.Switcher;
using TombIDE.Presentation.Shell.Updates;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The region of the title bar: the logo button with the list of projects, Launch Game and Open Project Folder for the project in front, and the Help button.
/// The Command Center and Back and Forward join them here, and so does the button of an update of the suite that the automatic check found.
/// </summary>
public sealed class TitleBarViewModel : ObservableObject
{
	private readonly IProgramStarter _starter;
	private readonly IShellPrompts _prompts;
	private readonly Localizer _text;
	private readonly IShortcutTexts _shortcuts;
	private readonly IAppUpdater _updater;
	private readonly AppUpdateMonitor _updates;
	private readonly AsyncRelayCommand _updateNow;

	private ShellViewModel? _shell;
	private UpdateNoticeViewModel? _updateNotice;
	private bool _isUpdating;

	/// <summary>
	/// Creates the region.
	/// </summary>
	/// <param name="switcher">The logo button and its list.</param>
	/// <param name="commandCenter">The Command Center.</param>
	/// <param name="starter">Opens the page of the releases in the browser.</param>
	/// <param name="prompts">Shows the About box and the questions of the update.</param>
	/// <param name="text">The texts.</param>
	/// <param name="shortcuts">The shortcuts that the tooltips name.</param>
	/// <param name="updater">Downloads and applies an update of the suite.</param>
	/// <param name="updates">The check for updates, which the command and the automatic check share, and the update that it found.</param>
	public TitleBarViewModel(SwitcherViewModel switcher, CommandCenterViewModel commandCenter, IProgramStarter starter, IShellPrompts prompts, Localizer text, IShortcutTexts shortcuts,
		IAppUpdater updater, AppUpdateMonitor updates)
	{
		Switcher = switcher;
		CommandCenter = commandCenter;
		_starter = starter;
		_prompts = prompts;
		_text = text;
		_shortcuts = shortcuts;
		_updater = updater;
		_updates = updates;

		CheckForUpdatesCommand = new AsyncRelayCommand(() => RunUpdateFlowAsync(confirm: true));
		_updateNow = new AsyncRelayCommand(() => RunUpdateFlowAsync(confirm: false));
		AboutCommand = new RelayCommand(_prompts.ShowAbout);

		shortcuts.Changed += (_, _) => RefreshShortcuts();
		_updates.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(AppUpdateMonitor.Available))
				RefreshUpdate();
		};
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

	/// <summary>Gets the tooltip of Open Project Folder: "Open Project Folder: Verdant Temple (Shift+Alt+R)".</summary>
	public string OpenProjectFolderTooltip => _text.Format("TombIDE.Shell.TitleBar.OpenFolderTooltip", ActiveSession?.Name ?? string.Empty, _shortcuts.Get(ShellCommandIds.OpenProjectFolder));

	/// <summary>Goes back in the navigation history of the project in front; it cannot run without history.</summary>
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

	/// <summary>Gets the command that opens the dialog of the extensions.</summary>
	public ICommand ShowExtensionsCommand => Shell.ShowExtensionsCommand;

	/// <summary>
	/// Checks for a newer version of the suite and installs it when the user agrees. Outside an install of the updater, opens the page of the releases
	/// in the browser instead.
	/// </summary>
	public ICommand CheckForUpdatesCommand { get; }

	/// <summary>Gets a value indicating whether a check found a newer version of the suite: the button of the update shows then.</summary>
	public bool IsUpdateAvailable => _updates.Available is not null;

	/// <summary>Gets the text of the update button: "Update to 2.2.0".</summary>
	public string UpdateText => _text.Format("TombIDE.Shell.TitleBar.UpdateIndicator", _updates.Available?.NewVersion ?? string.Empty);

	/// <summary>Gets the tooltip of the update button.</summary>
	public string UpdateTooltip => _text.Format("TombIDE.Shell.TitleBar.UpdateIndicatorTooltip", _updates.Available?.NewVersion ?? string.Empty, _updates.Available?.CurrentVersion ?? string.Empty);

	/// <summary>Gets the notice that offers the update, or <see langword="null"/> while there is no update. The user hides it with Later; it is made again only for a newer version.</summary>
	public UpdateNoticeViewModel? UpdateNotice => _updateNotice;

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

	// The update that the checks know of changed: the button follows it, and the notice is made once for each version, so that Later is kept while the same version is found again.
	private void RefreshUpdate()
	{
		AppUpdateCheck? available = _updates.Available;
		string version = available?.NewVersion ?? string.Empty;

		if (available is null)
			_updateNotice = null;
		else if (_updateNotice?.NewVersion != version)
			_updateNotice = new UpdateNoticeViewModel(version, available.CurrentVersion ?? string.Empty, _updateNow, _text);

		OnPropertyChanged(nameof(IsUpdateAvailable));
		OnPropertyChanged(nameof(UpdateText));
		OnPropertyChanged(nameof(UpdateTooltip));
		OnPropertyChanged(nameof(UpdateNotice));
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

	// The commands that check or install run one at a time, and the automatic check waits for them: a new check would replace the update that the installation works on.
	private async Task RunUpdateFlowAsync(bool confirm)
	{
		if (_isUpdating)
			return;

		_isUpdating = true;
		_updates.IsBusy = true;

		try
		{
			await CheckForUpdatesAsync(confirm);
		}
		finally
		{
			_isUpdating = false;
			_updates.IsBusy = false;
		}
	}

	// Checks again even when the automatic check found an update, so that the update is the one that is published now. With confirm off, the user asked for the installation by
	// a button that says what it does (the notice), and the question of the installation is not asked a second time.
	private async Task CheckForUpdatesAsync(bool confirm)
	{
		string title = _text["TombIDE.Shell.TitleBar.CheckForUpdates"];
		AppUpdateCheck check;

		try
		{
			check = await _updates.CheckAsync();
		}
		catch (Exception exception)
		{
			// The command is a boundary of the UI: any failure of the updater is shown, never thrown.
			await _prompts.ShowErrorAsync(title, _text.Format("TombIDE.Shell.TitleBar.UpdateCheckFailed", exception.Message));

			return;
		}

		switch (check.State)
		{
			case AppUpdateState.Available:
				await InstallUpdateAsync(title, check, confirm);
				break;

			case AppUpdateState.UpToDate:
				await _prompts.ShowInformationAsync(title, _text.Format("TombIDE.Shell.TitleBar.UpdateUpToDate", check.CurrentVersion ?? string.Empty, check.Channel));
				break;

			case AppUpdateState.Failed:
				await _prompts.ShowErrorAsync(title, _text.Format("TombIDE.Shell.TitleBar.UpdateCheckFailed", check.Error ?? string.Empty));
				break;

			default:
				await OpenReleasesPageAsync();
				break;
		}
	}

	// The update downloads, closes the projects of this IDE (which asks about their unsaved work), then asks the other tools to close (each asks
	// about its own), and is applied once TombIDE has exited. A cancel at any step leaves the other tools open and applies nothing. The question that
	// opens the flow explains these steps; it is skipped (confirm off) for the Update Now button of the notice, whose text explains them.
	private async Task InstallUpdateAsync(string title, AppUpdateCheck check, bool confirm)
	{
		string question = _text.Format("TombIDE.Shell.TitleBar.UpdateAvailable", check.NewVersion ?? string.Empty, check.CurrentVersion ?? string.Empty);

		if (confirm && !await _prompts.ConfirmAsync(title, question, _text["TombIDE.Shell.TitleBar.UpdateNow"], _text["TombIDE.Shell.TitleBar.UpdateLater"]))
			return;

		IReadOnlyList<string> stillOpen;

		try
		{
			await _updater.DownloadAsync();

			if (!await Shell.CloseAllAsync())
				return;

			stillOpen = await _updater.CloseOtherToolsAsync();
		}
		catch (Exception exception)
		{
			await _prompts.ShowErrorAsync(title, _text.Format("TombIDE.Shell.TitleBar.UpdateDownloadFailed", exception.Message));

			return;
		}

		if (stillOpen.Count > 0)
		{
			await _prompts.ShowInformationAsync(title, _text.Format("TombIDE.Shell.TitleBar.UpdateToolsStayOpen", string.Join(Environment.NewLine, stillOpen)));

			return;
		}

		try
		{
			// A project may have been opened while the other tools answered: it closes now, or the update waits.
			if (!await Shell.CloseAllAsync())
				return;

			_updater.ApplyOnExit();
		}
		catch (Exception exception)
		{
			await _prompts.ShowErrorAsync(title, _text.Format("TombIDE.Shell.TitleBar.UpdateDownloadFailed", exception.Message));

			return;
		}

		Shell.ExitCommand.Execute(null);
	}

	private async Task OpenReleasesPageAsync()
	{
		try
		{
			_starter.OpenAddress(ShellLinks.Releases);
		}
		catch (ProcessStartException)
		{
			// There is no browser to open the page in: tell the user the address instead.
			await _prompts.ShowInformationAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.TitleBar.CheckForUpdatesNoBrowser", ShellLinks.Releases));
		}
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
