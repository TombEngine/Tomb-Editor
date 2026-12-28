using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;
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

	/// <summary>
	/// Runs the command and waits for the end of its work, such as a build. A button that runs <see cref="Command"/> does not wait.
	/// </summary>
	/// <returns>Why the work was not done, or <see langword="null"/> when it was. The task fails when the work fails.</returns>
	public Task<ShellCommandStop?> RunAsync()
		=> RunAsync(Command);

	internal static async Task<ShellCommandStop?> RunAsync(ICommand command)
	{
		if (!command.CanExecute(null))
			return ShellCommandStop.CannotRun;

		if (command is IWrappingCommand wrapper)
			return await wrapper.RunAsync();

		if (command is IAsyncRelayCommand work)
			await work.ExecuteAsync(null);
		else
			command.Execute(null);

		return null;
	}
}
