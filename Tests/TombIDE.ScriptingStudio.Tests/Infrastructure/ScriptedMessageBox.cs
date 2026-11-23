using Nickelony.Toolkit.MessageBox;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// A message box service that answers from a script and keeps what it was asked, so a test checks the questions and the order of the answers.
/// An unanswered question fails the test (a prompt the test did not expect).
/// </summary>
internal sealed class ScriptedMessageBox : IMessageBoxService
{
	private readonly Queue<MessageBoxOutcome> _answers;

	public ScriptedMessageBox(params MessageBoxOutcome[] answers)
		=> _answers = new Queue<MessageBoxOutcome>(answers);

	/// <summary>Gets the questions that were asked, in order.</summary>
	public List<Asked> Questions { get; } = [];

	/// <summary>Adds answers for the questions that follow.</summary>
	public void Enqueue(params MessageBoxOutcome[] answers)
	{
		foreach (MessageBoxOutcome answer in answers)
			_answers.Enqueue(answer);
	}

	public Task<MessageBoxOutcome> ShowAsync(
		string message,
		string? caption = null,
		MessageBoxButtons buttons = MessageBoxButtons.OK,
		MessageBoxIcon icon = MessageBoxIcon.None,
		MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
		CancellationToken cancellationToken = default)
	{
		Questions.Add(new Asked(message, caption, buttons, defaultButton));

		return _answers.Count > 0
			? Task.FromResult(_answers.Dequeue())
			: throw new InvalidOperationException("An unexpected question: " + message);
	}

	public Task<TOutcome> ShowAsync<TOutcome>(
		string message,
		string? caption,
		MessageBoxIcon icon,
		IReadOnlyList<MessageBoxButton<TOutcome>> buttons,
		CancellationToken cancellationToken = default)
		where TOutcome : struct
		=> throw new NotSupportedException();

	public Task<MessageBoxPromptResult> PromptAsync(
		string message,
		string? caption = null,
		MessageBoxPromptOptions? prompt = null,
		MessageBoxIcon icon = MessageBoxIcon.Question,
		CancellationToken cancellationToken = default)
		=> throw new NotSupportedException();

	internal sealed record Asked(string Message, string? Caption, MessageBoxButtons Buttons, MessageBoxDefaultButton DefaultButton);
}
