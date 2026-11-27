using Nickelony.Toolkit.MessageBox;
using TombIDE.Wpf.Hosting;
using TombLib.Workbench.Dialogs;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The announcements of the shell go through the message box of the Toolkit, as the questions do (not through the old message box of TombLib.WPF), with the icon that says what they are.
/// </summary>
[TestClass]
public class WpfShellPromptsTests
{
	[TestMethod]
	public async Task AnErrorIsAnOkBoxWithTheErrorIcon_AndAnAnnouncementWithTheInformationIcon()
	{
		var messages = new RecordingMessages();
		var prompts = new WpfShellPrompts(messages);

		await prompts.ShowErrorAsync("TombIDE", "It broke.");
		await prompts.ShowInformationAsync("About", "Version 1.");

		CollectionAssert.AreEqual(
			new[] { ("It broke.", "TombIDE", MessageBoxButtons.OK, MessageBoxIcon.Error), ("Version 1.", "About", MessageBoxButtons.OK, MessageBoxIcon.Information) },
			messages.Shown);
	}

	private sealed class RecordingMessages : IMessageBoxService
	{
		public List<(string Message, string? Caption, MessageBoxButtons Buttons, MessageBoxIcon Icon)> Shown { get; } = [];

		public Task<MessageBoxOutcome> ShowAsync(string message, string? caption = null, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None, CancellationToken cancellationToken = default)
		{
			Shown.Add((message, caption, buttons, icon));

			return Task.FromResult(MessageBoxOutcome.OK);
		}

		public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
			where TOutcome : struct
			=> throw new NotSupportedException();

		public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption = null, MessageBoxPromptOptions? prompt = null, MessageBoxIcon icon = MessageBoxIcon.Question, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();
	}
}
