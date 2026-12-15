using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;
using TombIDE.Core.Tests.Shell;
using TombIDE.Wpf.Hosting;
using TombLib.Workbench.Dialogs;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// What the application does with an exception that nobody handled (plan step 8.2h, review S9, owner question Q5): one localized sentence that names the log, one box at a time, and an
/// exception of a task that nobody awaited is only logged.
/// </summary>
[TestClass]
public class UnexpectedErrorReporterTests
{
	private const string LogFile = @"C:\Program Files\TombIDE\TombIDELog.txt";

	[TestMethod]
	public async Task TheUserIsToldInTheWordsOfTheProgramAndTheLogIsNamed_NeverTheTextOfTheException()
	{
		var messages = new HoldingMessages();
		var reporter = new UnexpectedErrorReporter(messages, EchoLocalizer.Create(), LogFile);

		Task shown = reporter.ReportAsync(new InvalidOperationException("The secret internals of a handler."));

		Assert.AreEqual(1, messages.Shown.Count);
		Assert.AreEqual("TombIDE.Shell.Unexpected(" + LogFile + ")", messages.Shown[0].Message);
		Assert.AreEqual("TombIDE.Shell.Title", messages.Shown[0].Caption);
		Assert.AreEqual((MessageBoxButtons.OK, MessageBoxIcon.Error), (messages.Shown[0].Buttons, messages.Shown[0].Icon));
		Assert.IsFalse(messages.Shown[0].Message.Contains("secret", StringComparison.Ordinal));

		messages.CloseAll();

		await shown;
	}

	[TestMethod]
	public async Task OneBoxIsOpenAtATime_AndAnErrorThatFollowsItsBoxIsOpenedAgain()
	{
		var messages = new HoldingMessages();
		var reporter = new UnexpectedErrorReporter(messages, EchoLocalizer.Create(), LogFile);

		Task first = reporter.ReportAsync(new InvalidOperationException("one"));
		Task second = reporter.ReportAsync(new InvalidOperationException("two"));
		Task third = reporter.ReportAsync(new InvalidOperationException("three"));

		Assert.AreEqual(1, messages.Shown.Count, "The errors that come while the box is open are in the log and not in more boxes.");
		Assert.IsTrue(reporter.IsBoxOpen);
		Assert.IsTrue(second.IsCompleted && third.IsCompleted);
		Assert.IsFalse(first.IsCompleted);

		messages.CloseAll();

		await first;

		Assert.IsFalse(reporter.IsBoxOpen);

		Task fourth = reporter.ReportAsync(new InvalidOperationException("four"));

		Assert.AreEqual(2, messages.Shown.Count, "The box was closed: the next error has its own.");

		messages.CloseAll();

		await fourth;
	}

	[TestMethod]
	public async Task ABoxThatCannotBeShownLeavesTheReporterUsable()
	{
		var messages = new HoldingMessages { Fails = true };
		var reporter = new UnexpectedErrorReporter(messages, EchoLocalizer.Create(), LogFile);

		await reporter.ReportAsync(new InvalidOperationException("one"));

		Assert.IsFalse(reporter.IsBoxOpen);

		messages.Fails = false;

		Task again = reporter.ReportAsync(new InvalidOperationException("two"));

		Assert.AreEqual(2, messages.Shown.Count);

		messages.CloseAll();

		await again;
	}

	[TestMethod]
	public void ATaskThatNobodyAwaitedIsLoggedAndNobodyIsTold()
	{
		var messages = new HoldingMessages();
		var reporter = new UnexpectedErrorReporter(messages, EchoLocalizer.Create(), LogFile);

		reporter.ReportUnobserved(new AggregateException(new InvalidOperationException("in the background")));

		Assert.AreEqual(0, messages.Shown.Count);
		Assert.IsFalse(reporter.IsBoxOpen);
	}

	// A message box that stays open until the test closes it, as a real box does.
	private sealed class HoldingMessages : IMessageBoxService
	{
		private readonly List<TaskCompletionSource<MessageBoxOutcome>> _open = [];

		public List<(string Message, string? Caption, MessageBoxButtons Buttons, MessageBoxIcon Icon)> Shown { get; } = [];

		public bool Fails { get; set; }

		public void CloseAll()
		{
			foreach (TaskCompletionSource<MessageBoxOutcome> box in _open)
				box.TrySetResult(MessageBoxOutcome.OK);
		}

		public Task<MessageBoxOutcome> ShowAsync(string message, string? caption = null, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None, CancellationToken cancellationToken = default)
		{
			Shown.Add((message, caption, buttons, icon));

			if (Fails)
				return Task.FromException<MessageBoxOutcome>(new InvalidOperationException("No window."));

			var box = new TaskCompletionSource<MessageBoxOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);

			_open.Add(box);

			return box.Task;
		}

		public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
			where TOutcome : struct
			=> throw new NotSupportedException();

		public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption = null, MessageBoxPromptOptions? prompt = null, MessageBoxIcon icon = MessageBoxIcon.Question, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();
	}
}
