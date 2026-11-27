using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TombIDE.Presentation.Localization;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The commands of the shell in one list ([SHELL-SHORTCUT-INFRA]): what the Command Center lists after <c>&gt;</c>, and what the registry of key bindings binds keys to. A command is added here
/// once, with its title and its id, and every surface sees it.
/// </summary>
public sealed class ShellCommandCatalog
{
	private readonly ILocalizer _text;
	private readonly List<ShellCommand> _commands = [];

	/// <summary>
	/// Creates the catalog of a shell. The shell has made its commands by now.
	/// </summary>
	/// <param name="shell">The shell.</param>
	/// <param name="text">The texts.</param>
	internal ShellCommandCatalog(ShellViewModel shell, ILocalizer text)
	{
		_text = text;

		Add(ShellCommandIds.LaunchGame, "LaunchGame", "Actions/play", shell.LaunchGameCommand);
		Add(ShellCommandIds.OpenProjectFolder, "OpenProjectFolder", "General/folder", shell.OpenProjectFolderCommand);
		Add(ShellCommandIds.SwitchProject, "SwitchProject", "ide.logo", shell.TitleBar.Switcher.OpenCommand);
		Add(ShellCommandIds.ShowStartPage, "ShowStartPage", "ide.logo", shell.ShowStartPageCommand);
		Add(ShellCommandIds.NewProject, "NewProject", "General/plus_math", shell.NewProjectCommand);
		Add(ShellCommandIds.OpenProjectFile, "OpenProjectFile", "General/Open", shell.OpenProjectFileCommand);
		Add(ShellCommandIds.ImportProject, "ImportProject", "General/Import", shell.ImportProjectCommand);
		Add(ShellCommandIds.CloseProject, "CloseProject", "Misc/Close_16xLG", shell.CloseActiveSessionCommand);
		Add(ShellCommandIds.Exit, "Exit", "Misc/exit", shell.ExitCommand);
		Add(ShellCommandIds.NavigateBack, "NavigateBack", "Actions/back", shell.NavigateBackCommand);
		Add(ShellCommandIds.NavigateForward, "NavigateForward", "Actions/back", shell.NavigateForwardCommand);
		Add(ShellCommandIds.CheckForUpdates, "CheckForUpdates", "General/help", shell.TitleBar.CheckForUpdatesCommand);
		Add(ShellCommandIds.About, "About", "General/help", shell.TitleBar.AboutCommand);
		Add(ShellCommandIds.ShowShortcuts, "ShowShortcuts", "Misc/properties_16xLG", shell.ShowShortcutsCommand);
		Add(ShellCommandIds.GoToAnything, "GoToAnything", "General/search", shell.TitleBar.CommandCenter.OpenGoToCommand);
		Add(ShellCommandIds.ShowAllCommands, "ShowAllCommands", "General/search", shell.TitleBar.CommandCenter.OpenCommandsCommand);
		Add(ShellCommandIds.SearchProjects, "SearchProjects", "General/search", shell.TitleBar.CommandCenter.OpenProjectsCommand);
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
	/// Gets the title of the category that the Command Center shows after the title of a command.
	/// </summary>
	/// <returns>The localized category.</returns>
	public string GetCategory()
		=> _text["Shell.Commands.Category"];

	private void Add(string id, string name, string? iconKey, ICommand command)
	{
		_commands.Add(new ShellCommand(id, "Shell.Commands." + name, iconKey, command));

		command.CanExecuteChanged += (_, _) => AvailabilityChanged?.Invoke(this, EventArgs.Empty);
	}
}
