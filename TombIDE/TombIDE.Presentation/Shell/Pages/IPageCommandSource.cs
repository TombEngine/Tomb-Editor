using System.Threading.Tasks;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// A page that has commands of the shell's registry (<see cref="Commands.ShellCommandCatalog"/>): the commands of the list of levels, for one. The shell binds the registry's key and the
/// Command Center row of such a command to the page that the project in front shows, so the same command runs from the key, the palette and the button.
/// </summary>
public interface IPageCommandSource
{
	/// <summary>
	/// Finds the command of the page that the registry's command stands for.
	/// </summary>
	/// <param name="commandId">The id of the command (<see cref="Commands.ShellCommandIds"/>).</param>
	/// <returns>The command, or <see langword="null"/> when the page has none of that id.</returns>
	ICommand? FindCommand(string commandId);

	/// <summary>
	/// Gets the work that a command started and left running, so that the user can start more meanwhile, such as a build.
	/// </summary>
	/// <param name="commandId">The id of the command that has just run.</param>
	/// <returns>
	/// A task that ends with that work; it is complete already for a command that leaves none. It gives why the work was not done, or <see langword="null"/> when it was.
	/// </returns>
	Task<Commands.ShellCommandStop?> GetStartedWork(string commandId)
		=> Task.FromResult<Commands.ShellCommandStop?>(null);
}
