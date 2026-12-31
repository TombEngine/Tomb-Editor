using Nickelony.Toolkit.MessageBox;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// A message box service that answers from a script and keeps what it was asked, so a test checks the questions and the order of the answers.
/// An unanswered question fails the test (a prompt the test did not expect).
/// </summary>
/// <remarks>
/// A question with the standard buttons takes its answer from the outcomes given to the constructor or <see cref="Enqueue"/>; a question with
/// buttons of its own takes the index of the button from <see cref="EnqueueChoice"/>.
/// </remarks>
internal sealed class ScriptedMessageBox : IMessageBoxService
{
	private readonly Queue<MessageBoxOutcome> _answers;
	private readonly Queue<int> _choices = new();
	private readonly Queue<MessageBoxPromptResult> _prompts = new();

	public ScriptedMessageBox(params MessageBoxOutcome[] answers)
		=> _answers = new Queue<MessageBoxOutcome>(answers);

	/// <summary>Gets the questions that were asked, in order.</summary>
	public List<Asked> Questions { get; } = [];

	/// <summary>Adds answers for the questions with standard buttons that follow.</summary>
	public void Enqueue(params MessageBoxOutcome[] answers)
	{
		foreach (MessageBoxOutcome answer in answers)
			_answers.Enqueue(answer);
	}

	/// <summary>Adds the indexes of the buttons to press for the questions with buttons of their own that follow.</summary>
	public void EnqueueChoice(params int[] indexes)
	{
		foreach (int index in indexes)
			_choices.Enqueue(index);
	}

	public Task<MessageBoxOutcome> ShowAsync(
		string message,
		string? caption = null,
		MessageBoxButtons buttons = MessageBoxButtons.OK,
		MessageBoxIcon icon = MessageBoxIcon.None,
		MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
		CancellationToken cancellationToken = default)
	{
		Questions.Add(new Asked(message, caption, buttons, defaultButton, null));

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
	{
		Questions.Add(new Asked(message, caption, MessageBoxButtons.OK, MessageBoxDefaultButton.None, [.. buttons.Select(static button => button.Content.ToString() ?? string.Empty)]));

		return _choices.Count > 0
			? Task.FromResult(buttons[_choices.Dequeue()].Outcome)
			: throw new InvalidOperationException("An unexpected question: " + message);
	}

	public Task<MessageBoxPromptResult> PromptAsync(
		string message,
		string? caption = null,
		MessageBoxPromptOptions? prompt = null,
		MessageBoxIcon icon = MessageBoxIcon.Question,
		CancellationToken cancellationToken = default)
	{
		Questions.Add(new Asked(message, caption, MessageBoxButtons.OKCancel, MessageBoxDefaultButton.None, null) { InitialValue = prompt?.InitialValue, Validation = prompt?.Validate });

		return _prompts.Count > 0
			? Task.FromResult(_prompts.Dequeue())
			: throw new InvalidOperationException("An unexpected prompt: " + message);
	}

	/// <summary>Adds the answers for the prompts (a question with a text box) that follow.</summary>
	public void EnqueuePrompt(MessageBoxOutcome outcome, string? text)
		=> _prompts.Enqueue(new MessageBoxPromptResult(outcome, text));

	internal sealed record Asked(string Message, string? Caption, MessageBoxButtons Buttons, MessageBoxDefaultButton DefaultButton, IReadOnlyList<string>? CustomButtons)
	{
		public string? InitialValue { get; init; }

		public Func<string, string?>? Validation { get; init; }
	}
}
