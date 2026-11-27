using System.Threading.Tasks;
using TombIDE.Presentation.Shell;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The announcements of the shell (<see cref="IShellPrompts"/>) in the message box that the other applications of the repository use.
/// </summary>
public sealed class WpfShellPrompts : IShellPrompts
{
	private readonly IMessageService _messages;

	/// <summary>
	/// Creates the prompts.
	/// </summary>
	/// <param name="messages">The message box service.</param>
	public WpfShellPrompts(IMessageService messages)
		=> _messages = messages;

	/// <inheritdoc/>
	public Task ShowErrorAsync(string title, string message)
	{
		_messages.ShowError(message, title);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task ShowInformationAsync(string title, string message)
	{
		_messages.ShowInformation(message, title);

		return Task.CompletedTask;
	}
}
