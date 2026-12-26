using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;
using TombIDE.Hosting;
using TombLib.Workbench.Dialogs;

namespace TombIDE.Tests.Hosting;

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

	[TestMethod]
	public async Task AConfirmationHasTwoButtonsAndTheOneThatCancelsIsTheDefault()
	{
		var messages = new RecordingMessages();
		var prompts = new WpfShellPrompts(messages);

		messages.ChosenButton = 0;

		Assert.IsTrue(await prompts.ConfirmAsync("Delete Level", "Delete the level?", "Delete Level", "Cancel"), "The first button confirms.");

		messages.ChosenButton = 1;

		Assert.IsFalse(await prompts.ConfirmAsync("Delete Level", "Delete the level?", "Delete Level", "Cancel"), "The second button cancels.");

		CollectionAssert.AreEqual(new[] { "Delete Level", "Cancel" }, messages.Choices);
		Assert.AreEqual(ModalButtonRoles.None, messages.ChoiceRoles[0], "Enter never confirms a deletion.");
		Assert.AreEqual(ModalButtonRoles.Default | ModalButtonRoles.Cancel, messages.ChoiceRoles[1]);
	}

	[TestMethod]
	[DataRow(0, true)]
	[DataRow(1, false)]
	[DataRow(2, null)]
	public async Task AChoiceHasAThirdButtonThatDoesNeitherAndIsTheAnswerOfEscape(int button, bool? expected)
	{
		var messages = new RecordingMessages { ChosenButton = button };
		var prompts = new WpfShellPrompts(messages);

		Assert.AreEqual(expected, await prompts.ChooseAsync("Notes", "Which text stays?", "Replace the File", "Drop My Text", "Cancel"));

		CollectionAssert.AreEqual(new[] { "Replace the File", "Drop My Text", "Cancel" }, messages.Choices);
		CollectionAssert.AreEqual(new[] { ModalButtonRoles.None, ModalButtonRoles.None, ModalButtonRoles.Default | ModalButtonRoles.Cancel }, messages.ChoiceRoles);
	}

	private sealed class RecordingMessages : IMessageBoxService
	{
		public List<(string Message, string? Caption, MessageBoxButtons Buttons, MessageBoxIcon Icon)> Shown { get; } = [];

		public int ChosenButton { get; set; }

		public List<string> Choices { get; } = [];

		public List<ModalButtonRoles> ChoiceRoles { get; } = [];

		public Task<MessageBoxOutcome> ShowAsync(string message, string? caption = null, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None, CancellationToken cancellationToken = default)
		{
			Shown.Add((message, caption, buttons, icon));

			return Task.FromResult(MessageBoxOutcome.OK);
		}

		public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
			where TOutcome : struct
		{
			Choices.Clear();
			ChoiceRoles.Clear();

			foreach (MessageBoxButton<TOutcome> button in buttons)
			{
				Choices.Add(button.Content.ToString() ?? string.Empty);
				ChoiceRoles.Add(button.Roles);
			}

			return Task.FromResult(buttons[ChosenButton].Outcome);
		}

		public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption = null, MessageBoxPromptOptions? prompt = null, MessageBoxIcon icon = MessageBoxIcon.Question, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();
	}
}
