using System.Collections.Generic;
using System.Threading.Tasks;
using TombIDE.Core.Hosting;
using TombIDE.Presentation.Shell;
using TombIDE.Wpf.Views;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Acts on a command line ([START-CLI], plan step 4.1): the one that this process started with, and the ones that later starts handed over (single instance). The project file
/// is opened directly, bypassing the start page, and the window comes to the front.
/// </summary>
public sealed class ShellCommandHandler
{
	private readonly ShellViewModel _shell;
	private readonly ShellWindow _window;

	/// <summary>
	/// Creates the handler.
	/// </summary>
	/// <param name="shell">The shell that opens the project.</param>
	/// <param name="window">The window that comes to the front.</param>
	public ShellCommandHandler(ShellViewModel shell, ShellWindow window)
	{
		_shell = shell;
		_window = window;
	}

	/// <summary>
	/// Acts on the files of a command line. Only the first file is a project to open, as in the old IDE.
	/// </summary>
	/// <param name="files">The full paths that the command line named; none when it only wants the window in front.</param>
	/// <returns><see langword="false"/> when the first file is not a project file (the user was told, and a start that began with it exits), otherwise <see langword="true"/>.</returns>
	public async Task<bool> HandleAsync(IReadOnlyList<string> files)
	{
		_window.BringToFront();

		if (files.Count == 0)
			return true;

		ShellOpenOutcome outcome = await _shell.OpenProjectAsync(files[0]);

		return outcome.Status != ShellOpenStatus.InvalidFileType;
	}

	/// <summary>
	/// Acts on a command line that a later start handed over.
	/// </summary>
	/// <param name="command">The command of the second start.</param>
	/// <returns>The same as <see cref="HandleAsync(IReadOnlyList{string})"/>.</returns>
	public Task<bool> HandleAsync(ForwardedCommand command)
		=> HandleAsync(command.ResolveFiles());
}
