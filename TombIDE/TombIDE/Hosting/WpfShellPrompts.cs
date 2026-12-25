using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.Dialogs;

namespace TombIDE.Hosting;

/// <summary>
/// The announcements of the shell (<see cref="IShellPrompts"/>) in the message box of the Toolkit that the questions of the shell and the Scripting Studio use (<see cref="IMessageBoxService"/>),
/// so that every message of the IDE looks the same. The box is owned by the dialog owner of the process (<c>DialogOwner</c>, which the shell window registers), the one window
/// of the shell (a window per project would pass the window of the project instead).
/// </summary>
public sealed class WpfShellPrompts : IShellPrompts
{
	private readonly IMessageBoxService _messages;

	/// <summary>
	/// Creates the prompts.
	/// </summary>
	/// <param name="messages">The message box.</param>
	public WpfShellPrompts(IMessageBoxService messages)
		=> _messages = messages;

	/// <inheritdoc/>
	public Task ShowErrorAsync(string title, string message)
		=> _messages.ShowAsync(message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

	/// <inheritdoc/>
	public Task ShowInformationAsync(string title, string message)
		=> _messages.ShowAsync(message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

	/// <inheritdoc/>
	public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
		=> _messages.ShowAsync(
			message,
			title,
			MessageBoxIcon.Question,
			[
				new MessageBoxButton<bool>(confirmText, true),
				new MessageBoxButton<bool>(cancelText, false, ModalButtonRoles.Default | ModalButtonRoles.Cancel)
			]);

	/// <inheritdoc/>
	public async Task<bool?> ChooseAsync(string title, string message, string firstText, string secondText, string cancelText)
	{
		Choice choice = await _messages.ShowAsync(
			message,
			title,
			MessageBoxIcon.Question,
			[
				new MessageBoxButton<Choice>(firstText, Choice.First),
				new MessageBoxButton<Choice>(secondText, Choice.Second),
				new MessageBoxButton<Choice>(cancelText, Choice.Neither, ModalButtonRoles.Default | ModalButtonRoles.Cancel)
			]);

		return choice == Choice.Neither ? null : choice == Choice.First;
	}

	/// <inheritdoc/>
	public void ShowAbout()
		=> new AboutDialog().Show();

	// The box needs an answer of its own type; the default value is the answer that loses nothing.
	private enum Choice
	{
		Neither,
		First,
		Second
	}
}
