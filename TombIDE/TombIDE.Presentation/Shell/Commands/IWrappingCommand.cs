using System.Threading.Tasks;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// A command of the shell that runs another one. <see cref="ICommand.Execute"/> cannot be waited for, so a wrapper also has a way to run that ends with the work of the command inside. A command of the
/// shell is one of these or a relay command of the toolkit; the work of any other would be lost.
/// </summary>
internal interface IWrappingCommand : ICommand
{
	/// <summary>Gets the command that it runs now, or <see langword="null"/> when there is none.</summary>
	ICommand? Inner { get; }

	/// <summary>
	/// Runs the command inside and waits for the end of its work.
	/// </summary>
	/// <returns>Why the work was not done, or <see langword="null"/> when it was. The task fails when the work fails.</returns>
	Task<ShellCommandStop?> RunAsync();
}
