using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core;
using TombIDE.Core.Game;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The Project section of the Game page: the name of the project with Rename Project..., the launcher with Rename Launcher..., the folders of the project as
/// read-only rows with Open and, where the engine allows it, Change..., and the log of the game with Open Log. A project of the legacy structure has no launcher, and the
/// section says so in one line.
/// </summary>
public sealed class ProjectSectionViewModel : GameSectionViewModel
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly GameServices _services;
	private readonly GameBusyState _busy;
	private readonly Localizer _text;
	private IReadOnlyList<LocationRowViewModel> _locations = [];

	/// <summary>
	/// Creates the section.
	/// </summary>
	/// <param name="session">The project that the section is about.</param>
	/// <param name="services">What the page needs from the application.</param>
	/// <param name="busy">Whether the page writes something.</param>
	public ProjectSectionViewModel(ProjectSessionViewModel session, GameServices services, GameBusyState busy)
		: base(GameSectionIds.Project, services.Text, "TombIDE.Shell.Game.Project.")
	{
		_session = session;
		_services = services;
		_busy = busy;
		_text = services.Text;

		RenameProjectCommand = new AsyncRelayCommand(RenameProjectAsync, () => _busy.IsIdle && _session.RenameProjectRequest is not null);
		RenameLauncherCommand = new AsyncRelayCommand(RenameLauncherAsync, () => _busy.IsIdle && HasLauncher);
		Log = new GameLogViewModel(session, services);

		busy.Changed += (_, _) =>
		{
			RenameProjectCommand.NotifyCanExecuteChanged();
			RenameLauncherCommand.NotifyCanExecuteChanged();

			foreach (LocationRowViewModel row in _locations)
				(row.ChangeCommand as IRelayCommand)?.NotifyCanExecuteChanged();
		};

		Refresh();
	}

	/// <summary>Gets the name of the project, as the user typed it. A long name wraps in its row.</summary>
	public string ProjectName => _session.Name;

	/// <summary>Gets a value indicating whether the project has a launcher: a project of the legacy structure has none.</summary>
	public bool HasLauncher => _session.Session.Project.FindProjectLauncher() is not null;

	/// <summary>Gets the file name of the launcher, which may have been renamed, or an empty text.</summary>
	public string LauncherFileName => _session.Session.Project.FindProjectLauncher() is { } launcher ? Path.GetFileName(launcher) : string.Empty;

	/// <summary>Gets the one line that says why the project has no launcher and so no launcher icon and splash screen, or an empty text.</summary>
	public string NoLauncherText => HasLauncher ? string.Empty : _text["TombIDE.Shell.Game.Legacy"];

	/// <summary>Gets the folders of the project.</summary>
	public IReadOnlyList<LocationRowViewModel> Locations => _locations;

	/// <summary>Gets the log that the game wrote last, with Open Log.</summary>
	public GameLogViewModel Log { get; }

	/// <summary>Renames the project through the dialog of the shell.</summary>
	public IAsyncRelayCommand RenameProjectCommand { get; }

	/// <summary>Renames the launcher through the shared rename dialog.</summary>
	public IAsyncRelayCommand RenameLauncherCommand { get; }

	/// <summary>Raised when a rename of the launcher or a change of a folder changed the project, so that the other sections read their files again.</summary>
	public event EventHandler? ProjectChanged;

	/// <summary>
	/// Reads the names and the folders of the project again.
	/// </summary>
	public void Refresh()
	{
		_locations = CreateLocations();

		OnPropertyChanged(string.Empty);
		RenameLauncherCommand.NotifyCanExecuteChanged();
		RenameProjectCommand.NotifyCanExecuteChanged();
	}

	/// <summary>
	/// Finds the command that changes a folder.
	/// </summary>
	/// <param name="kind">Which folder.</param>
	/// <returns>The command, or <see langword="null"/> when the folder does not change in this project.</returns>
	public ICommand? FindChangeCommand(GameLocationKind kind)
		=> _locations.FirstOrDefault(row => row.Kind == kind)?.ChangeCommand;

	/// <summary>
	/// Finds the command that shows a folder in the file explorer.
	/// </summary>
	/// <param name="kind">Which folder.</param>
	/// <returns>The command, or <see langword="null"/> when the project has no such folder.</returns>
	public ICommand? FindOpenCommand(GameLocationKind kind)
		=> _locations.FirstOrDefault(row => row.Kind == kind)?.OpenCommand;

	private Project Current()
		=> _session.Session.Project;

	// An operation without a page (an engine update of an agent) works in the folders that this changes too.
	private bool RefuseWhileBusy()
		=> _session.RefuseWhileBusy(_services.Status, _text);

	private List<LocationRowViewModel> CreateLocations()
	{
		Project project = Current();
		var rows = new List<LocationRowViewModel>
		{
			CreateRow(project, GameLocationKind.Project, "Project", project.Root, LocationChangeKind.None),
			CreateRow(project, GameLocationKind.EngineFolder, "Engine", project.EngineRoot, LocationChangeKind.None),
			CreateRow(project, GameLocationKind.Script, "Script", project.ScriptDirectory, project.Engine.Script.AllowsCustomFolder ? LocationChangeKind.Changeable : LocationChangeKind.Fixed),
			CreateRow(project, GameLocationKind.Levels, "Levels", project.LevelsDirectory, LocationChangeKind.Changeable)
		};

		if (project.PluginsDirectory is { } plugins)
			rows.Add(CreateRow(project, GameLocationKind.Plugins, "Plugins", plugins, LocationChangeKind.Changeable));

		return rows;
	}

	private LocationRowViewModel CreateRow(Project project, GameLocationKind kind, string name, string path, LocationChangeKind changeKind)
	{
		string prefix = string.Empty;
		string shown = path;

		if (kind == GameLocationKind.EngineFolder && FolderPaths.IsSame(path, project.Root))
		{
			shown = _text["TombIDE.Shell.Game.Location.EngineIsProject"];
		}
		else if (kind != GameLocationKind.Project && !FolderPaths.IsSame(path, project.Root) && FolderPaths.IsSameOrInside(path, project.Root))
		{
			prefix = _text["TombIDE.Shell.Game.Location.ProjectPrefix"] + "\\";
			shown = Path.GetRelativePath(project.Root, path);
		}

		ICommand open = new RelayCommand(() => OpenFolder(path));
		ICommand copy = new RelayCommand(() => _services.Clipboard.SetText(path));
		ICommand? change = changeKind == LocationChangeKind.Changeable ? new AsyncRelayCommand(() => ChangeFolderAsync(kind), () => _busy.IsIdle) : null;

		return new LocationRowViewModel(kind, _text["TombIDE.Shell.Game.Location." + name], prefix, shown, path, changeKind, open, change, copy);
	}

	private void OpenFolder(string folder)
	{
		try
		{
			_services.Starter.OpenFolder(folder);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The folder {0} could not be opened.", folder);

			// The text names the folder; the reason is in the log.
			_ = _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Game.ShowFailed", folder));
		}
	}

	private Task RenameProjectAsync()
		=> _session.RenameProjectRequest?.Invoke() ?? Task.CompletedTask;

	private async Task RenameLauncherAsync()
	{
		if (Current().FindProjectLauncher() is not { } launcher || RefuseWhileBusy())
			return;

		string oldName = Path.GetFileNameWithoutExtension(launcher);
		var dialog = new LauncherRenameDialogViewModel(_text, _services.LauncherNames, Current, oldName);

		if (!await _services.Dialogs.ShowDialogAsync(_session.DialogOwner, dialog, DialogOptions.Default) || RefuseWhileBusy())
			return;

		LauncherRenameResult result;

		try
		{
			using (_busy.Begin())
				result = await _services.LauncherNames.RenameAsync(Current, dialog.TrimmedName);
		}
		catch (LauncherRenameException exception)
		{
			s_logger.Warn(exception, "The launcher {0} could not be renamed to {1}.", oldName, dialog.TrimmedName);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Rename.Launcher.ErrorFailed", Path.GetFileName(launcher)));

			return;
		}

		// The lists of projects show the icon of the launcher: they follow it to its new name.
		await _session.RefreshLauncherAsync();

		Refresh();
		ProjectChanged?.Invoke(this, EventArgs.Empty);

		UndoOffer.Report(
			_services,
			_session,
			_busy,
			_text.Format("TombIDE.Shell.Rename.Launcher.Done", Path.GetFileName(result.OldPath), Path.GetFileName(result.NewPath)),
			() => _ = UndoRenameLauncherAsync(Path.GetFileNameWithoutExtension(result.OldPath)));
	}

	private async Task UndoRenameLauncherAsync(string oldName)
	{
		try
		{
			using (_busy.Begin())
				_ = await _services.LauncherNames.RenameAsync(Current, oldName);

			await _session.RefreshLauncherAsync();

			Refresh();
			ProjectChanged?.Invoke(this, EventArgs.Empty);

			_services.Status.Report(_text.Format("TombIDE.Shell.Game.Undone", _text["TombIDE.Shell.Game.Location.Launcher"]));
		}
		catch (LauncherRenameException exception)
		{
			s_logger.Warn(exception, "The rename of the launcher could not be taken back.");

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Game.UndoFailed", _text["TombIDE.Shell.Game.Location.Launcher"]));
		}
		catch (OperationCanceledException exception)
		{
			s_logger.Info(exception, "The undo of the rename of the launcher was cancelled.");
		}
		catch (Exception exception)
		{
			// The undo runs from the status bar without anybody awaiting it: whatever else it throws is logged and told in words.
			s_logger.Error(exception, "The rename of the launcher could not be taken back.");

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Game.Slot.Unexpected", _text["TombIDE.Shell.Game.Location.Launcher"]));
		}
	}

	private async Task ChangeFolderAsync(GameLocationKind kind)
	{
		if (RefuseWhileBusy())
			return;

		Project project = Current();
		string current = kind switch
		{
			GameLocationKind.Script => project.ScriptDirectory,
			GameLocationKind.Levels => project.LevelsDirectory,
			GameLocationKind.Plugins => project.PluginsDirectory ?? project.Root,
			_ => project.Root
		};

		PickerResult picked = await _services.Dialogs.PickFolderAsync(
			_session.DialogOwner,
			FolderPickerOptions.Default with { Title = _text["TombIDE.Shell.Game.Folder.PickerTitle." + kind], InitialFolderPath = current });

		if (picked.FirstPath is not { } folder)
			return;

		ProjectFolderChange change;

		try
		{
			change = _services.Folders.Plan(
				project,
				kind switch
				{
					GameLocationKind.Script => ProjectFolderKind.Script,
					GameLocationKind.Plugins => ProjectFolderKind.Plugins,
					_ => ProjectFolderKind.Levels
				},
				folder);
		}
		catch (ProjectChangeException exception)
		{
			s_logger.Warn(exception, "The folder {0} was refused for {1}.", folder, kind);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], Describe(exception));

			return;
		}

		if (!await _services.Prompts.ConfirmAsync(_text["TombIDE.Shell.Title"], Summarize(change), _text["TombIDE.Shell.Game.Folder.Accept"], _text["TombIDE.Shell.Game.Folder.Cancel"]) || RefuseWhileBusy())
			return;

		bool changed;

		try
		{
			using (_busy.Begin())
				changed = await _session.ChangeFolderAsync(_services.Folders, change);
		}
		catch (Exception exception) when (exception is ProjectChangeException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The folder {0} could not be set for {1}.", folder, kind);

			// A refusal of the project says why in words of its own; the rest says that a file may be in use.
			string text = exception is ProjectChangeException refused ? Describe(refused) : _text.Format("TombIDE.Shell.Game.Folder.Failed", folder);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], text);

			return;
		}

		if (!changed)
			return;

		Refresh();
		ProjectChanged?.Invoke(this, EventArgs.Empty);

		_services.Status.Report(_text.Format("TombIDE.Shell.Game.Folder.Done." + kind, change.NewFolder));
	}

	private string Summarize(ProjectFolderChange change)
	{
		var lines = new List<string>
		{
			_text.Format("TombIDE.Shell.Game.Folder.Summary." + change.Kind, change.OldFolder, change.NewFolder)
		};

		if (change.CreatesFolder)
			lines.Add(_text.Format("TombIDE.Shell.Game.Folder.Creates", change.NewFolder));

		if (change.DroppedLevels.Count > 0)
		{
			string names = string.Join(", ", change.DroppedLevels.Select(static level => level.Name));

			lines.Add(_text.Format(change.DroppedLevels.Count == 1 ? "TombIDE.Shell.Game.Folder.LeavesOne" : "TombIDE.Shell.Game.Folder.Leaves", change.DroppedLevels.Count, names));
		}

		lines.Add(_text["TombIDE.Shell.Game.Folder.RestartsStudio"]);

		return string.Join(Environment.NewLine + Environment.NewLine, lines);
	}

	private string Describe(ProjectChangeException exception)
		=> _text.Format("TombIDE.Shell.Game.Folder.Error." + exception.Problem, exception.Detail ?? string.Empty);
}
