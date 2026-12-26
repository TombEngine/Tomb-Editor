using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TombIDE.Presentation.Game;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The commands of the shell in one list: what the Command Center lists after <c>&gt;</c>, and what the registry of key bindings binds keys to. A command is added here
/// once, with its title and its id, and every surface sees it.
/// </summary>
public sealed class ShellCommandCatalog
{
	private readonly Localizer _text;
	private readonly ShellViewModel _shell;
	private readonly List<ShellCommand> _commands = [];

	/// <summary>
	/// Creates the catalog of a shell. The shell has made its commands by now.
	/// </summary>
	/// <param name="shell">The shell.</param>
	/// <param name="text">The texts.</param>
	internal ShellCommandCatalog(ShellViewModel shell, Localizer text)
	{
		_text = text;
		_shell = shell;

		Add(ShellCommandIds.LaunchGame, "LaunchGame", ShellCommandCategories.Game, "Actions/play", shell.LaunchGameCommand);
		Add(ShellCommandIds.OpenProjectFolder, "OpenProjectFolder", ShellCommandCategories.Project, "General/folder", shell.OpenProjectFolderCommand);
		Add(ShellCommandIds.SwitchProject, "SwitchProject", ShellCommandCategories.Project, "ide.logo", shell.TitleBar.Switcher.OpenCommand);
		Add(ShellCommandIds.ShowStartPage, "ShowStartPage", ShellCommandCategories.Navigation, "ide.logo", shell.ShowStartPageCommand);
		Add(ShellCommandIds.NewProject, "NewProject", ShellCommandCategories.Project, "General/plus_math", shell.NewProjectCommand);
		Add(ShellCommandIds.OpenProjectFile, "OpenProjectFile", ShellCommandCategories.Project, "General/folder", shell.OpenProjectFileCommand);
		Add(ShellCommandIds.ImportProject, "ImportProject", ShellCommandCategories.Project, "General/Import", shell.ImportProjectCommand);
		Add(ShellCommandIds.RenameProject, "RenameProject", ShellCommandCategories.Project, "General/edit", shell.RenameProjectCommand);
		Add(ShellCommandIds.CloseProject, "CloseProject", ShellCommandCategories.Project, "General/close", shell.CloseActiveSessionCommand);
		Add(ShellCommandIds.Exit, "Exit", ShellCommandCategories.Project, "Misc/exit", shell.ExitCommand);
		Add(ShellCommandIds.NavigateBack, "NavigateBack", ShellCommandCategories.Navigation, "Actions/back", shell.NavigateBackCommand);
		Add(ShellCommandIds.NavigateForward, "NavigateForward", ShellCommandCategories.Navigation, "Actions/forward", shell.NavigateForwardCommand);
		Add(ShellCommandIds.CheckForUpdates, "CheckForUpdates", ShellCommandCategories.Help, "Actions/refresh", shell.TitleBar.CheckForUpdatesCommand);
		Add(ShellCommandIds.About, "About", ShellCommandCategories.Help, "General/AboutIcon", shell.TitleBar.AboutCommand);
		Add(ShellCommandIds.ShowShortcuts, "ShowShortcuts", ShellCommandCategories.Help, "General/keyboard", shell.ShowShortcutsCommand);
		Add(ShellCommandIds.GoToAnything, "GoToAnything", ShellCommandCategories.Navigation, "General/search", shell.TitleBar.CommandCenter.OpenGoToCommand);
		Add(ShellCommandIds.ShowAllCommands, "ShowAllCommands", ShellCommandCategories.Navigation, "General/search", shell.TitleBar.CommandCenter.OpenCommandsCommand);
		Add(ShellCommandIds.SearchProjects, "SearchProjects", ShellCommandCategories.Navigation, "General/search", shell.TitleBar.CommandCenter.OpenProjectsCommand);

		// The commands of the page that the project in front shows: the list of levels answers them.
		Add(ShellCommandIds.LevelOpenInEditor, "LevelOpenInEditor", ShellCommandCategories.Levels, "Misc/TE_icon", shell.GetPageCommand(ShellCommandIds.LevelOpenInEditor));
		Add(ShellCommandIds.LevelRebuild, "LevelRebuild", ShellCommandCategories.Levels, "Actions/compile", shell.GetPageCommand(ShellCommandIds.LevelRebuild));
		Add(ShellCommandIds.LevelRebuildAll, "LevelRebuildAll", ShellCommandCategories.Levels, "Actions/compile", shell.GetPageCommand(ShellCommandIds.LevelRebuildAll));
		Add(ShellCommandIds.LevelPublish, "LevelPublish", ShellCommandCategories.Levels, "Misc/archive-folder", shell.GetPageCommand(ShellCommandIds.LevelPublish));
		Add(ShellCommandIds.LevelDeleteLogs, "LevelDeleteLogs", ShellCommandCategories.Levels, "General/trash", shell.GetPageCommand(ShellCommandIds.LevelDeleteLogs));
		Add(ShellCommandIds.UpdateEngine, "UpdateEngine", ShellCommandCategories.Levels, "General/download", shell.UpdateEngineCommand);
		Add(ShellCommandIds.ReapplyEngineUpdate, "ReapplyEngineUpdate", ShellCommandCategories.Levels, "General/download", shell.UpdateEngineCommand);
		Add(ShellCommandIds.LevelMoveUp, "LevelMoveUp", ShellCommandCategories.Levels, "General/ArrowUp", shell.GetPageCommand(ShellCommandIds.LevelMoveUp));
		Add(ShellCommandIds.LevelMoveDown, "LevelMoveDown", ShellCommandCategories.Levels, "General/ArrowDown", shell.GetPageCommand(ShellCommandIds.LevelMoveDown));
		Add(ShellCommandIds.LevelRename, "LevelRename", ShellCommandCategories.Levels, "General/edit", shell.GetPageCommand(ShellCommandIds.LevelRename));
		Add(ShellCommandIds.LevelDelete, "LevelDelete", ShellCommandCategories.Levels, "General/trash", shell.GetPageCommand(ShellCommandIds.LevelDelete));

		// The commands of the Plugin Manager, when it is the page in front.
		Add(ShellCommandIds.PluginInstallArchive, "PluginInstallArchive", ShellCommandCategories.Plugins, "General/Import", shell.GetPageCommand(ShellCommandIds.PluginInstallArchive));
		Add(ShellCommandIds.PluginInstallFolder, "PluginInstallFolder", ShellCommandCategories.Plugins, "General/folder", shell.GetPageCommand(ShellCommandIds.PluginInstallFolder));
		Add(ShellCommandIds.PluginRefresh, "PluginRefresh", ShellCommandCategories.Plugins, "Actions/refresh", shell.GetPageCommand(ShellCommandIds.PluginRefresh));
		Add(ShellCommandIds.PluginOpenFolder, "PluginOpenFolder", ShellCommandCategories.Plugins, "General/folder", shell.GetPageCommand(ShellCommandIds.PluginOpenFolder));
		Add(ShellCommandIds.PluginRemove, "PluginRemove", ShellCommandCategories.Plugins, "General/trash", shell.GetPageCommand(ShellCommandIds.PluginRemove));
		Add(ShellCommandIds.PluginDownload, "PluginDownload", ShellCommandCategories.Plugins, "General/download", shell.GetPageCommand(ShellCommandIds.PluginDownload));

		// The commands of the Game page. They run from anywhere: each brings the page and its section into view first. One command changes the picture of each slot that an engine has.
		AddGame(GameCommandIds.RenameLauncher, "GameRenameLauncher", "General/edit");
		AddGame(GameCommandIds.ChangeIcon, "GameChangeIcon", "General/folder");
		AddGame(GameCommandIds.ResetIcon, "GameResetIcon", "General/undo");
		AddGame(GameCommandIds.ChangeSplash, "GameChangeSplash", "General/folder");
		AddGame(GameCommandIds.EditSplashBars, "GameEditSplashBars", "General/edit");
		AddGame(GameCommandIds.SplashLivePreview, "GameSplashLivePreview", "Actions/play");
		AddGame(GameCommandIds.ChangeScriptFolder, "GameChangeScriptFolder", "General/folder");
		AddGame(GameCommandIds.ChangeLevelsFolder, "GameChangeLevelsFolder", "General/folder");
		AddGame(GameCommandIds.ChangePluginsFolder, "GameChangePluginsFolder", "General/folder");
		AddGame(GameCommandIds.OpenEngineFolder, "GameOpenEngineFolder", "General/folder");
		AddGame(GameCommandIds.OpenScriptFolder, "GameOpenScriptFolder", "General/folder");
		AddGame(GameCommandIds.OpenLevelsFolder, "GameOpenLevelsFolder", "General/folder");
		AddGame(GameCommandIds.OpenLog, "GameOpenLog", "Misc/file");
		AddGame(GameCommandIds.NextProblem, "GameNextProblem", "General/ArrowDown");
		AddGame(GameCommandIds.PreviousProblem, "GamePreviousProblem", "General/ArrowUp");

		foreach ((string commandId, string titleKey) in GameCommandIds.GetSlotCommands())
			AddGame(commandId, titleKey["TombIDE.Shell.Commands.".Length..], "General/folder");

		// Delete in a list of a page: the page in front answers it with Delete Level or Remove Plugin from Project.
		Add(ShellCommandIds.DeleteSelected, "DeleteSelected", ShellCommandCategories.Project, "General/trash", shell.GetPageCommand(ShellCommandIds.DeleteSelected));
	}

	/// <summary>Gets every command, in the order that the Command Center lists them when nothing is typed.</summary>
	public IReadOnlyList<ShellCommand> Commands => _commands;

	/// <summary>
	/// Raised when a command can run that could not before, or the other way round.
	/// </summary>
	public event EventHandler? AvailabilityChanged;

	/// <summary>
	/// Finds a command by its id.
	/// </summary>
	/// <param name="id">The id (<see cref="ShellCommandIds"/>).</param>
	/// <returns>The command, or <see langword="null"/> when the catalog has none of that id.</returns>
	public ShellCommand? Find(string id)
		=> _commands.FirstOrDefault(command => string.Equals(command.Id, id, StringComparison.Ordinal));

	/// <summary>
	/// Gets the title of a command, as the user reads it.
	/// </summary>
	/// <param name="command">The command.</param>
	/// <returns>The localized title.</returns>
	public string GetTitle(ShellCommand command)
		=> _text[command.TitleKey];

	/// <summary>
	/// Gets the title of the category of a command, which the Command Center shows after its title and the list of shortcuts shows as the heading of its group.
	/// </summary>
	/// <param name="command">The command.</param>
	/// <returns>The localized category.</returns>
	public string GetCategory(ShellCommand command)
		=> _text["TombIDE.Shell.Commands.Categories." + command.Category];

	private void AddGame(string id, string name, string iconKey)
		=> Add(id, name, ShellCommandCategories.Game, iconKey, _shell.GetPageCommand(id));

	private void Add(string id, string name, string category, string? iconKey, ICommand command)
	{
		_commands.Add(new ShellCommand(id, "TombIDE.Shell.Commands." + name, category, iconKey, command));

		command.CanExecuteChanged += (_, _) => AvailabilityChanged?.Invoke(this, EventArgs.Empty);
	}
}
