using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// A command of the shell: what a key, the Command Center and the title bar run. The command that it wraps is the one of the view model, so a button, a key and the Command Center always agree on
/// whether it can run.
/// </summary>
/// <param name="Id">The id of the command (<see cref="ShellCommandIds"/>).</param>
/// <param name="TitleKey">The key of its title, as the Command Center lists it.</param>
/// <param name="Category">The category of the command (<see cref="ShellCommandCategories"/>), which groups it in the Command Center and in the list of shortcuts.</param>
/// <param name="IconKey">The key of its icon, or <see langword="null"/>.</param>
/// <param name="Command">The command that runs it.</param>
public sealed record ShellCommand(string Id, string TitleKey, string Category, string? IconKey, ICommand Command)
{
	/// <summary>Gets a value indicating whether the command can run now.</summary>
	public bool CanRun => Command.CanExecute(null);
}
