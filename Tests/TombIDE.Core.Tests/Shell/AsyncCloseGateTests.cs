using TombIDE.Presentation.Shell.Closing;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The async close gate (plan step 4.8): the first close is canceled, the question is awaited, and the window closes again when it was agreed.
/// </summary>
[TestClass]
public class AsyncCloseGateTests
{
	private readonly List<Action> _posted = [];

	private int _closes;
	private int _stops;
	private bool _hasUnsavedWork;

	private AsyncCloseGate CreateGate(Func<Task<bool>> confirm)
		=> new(confirm, () =>
		{
			_stops++;

			return Task.CompletedTask;
		}, () => _hasUnsavedWork, _posted.Add, () => _closes++);

	private void RunPosted()
	{
		Action[] actions = [.. _posted];

		_posted.Clear();

		foreach (Action action in actions)
			action();
	}

	[TestMethod]
	public async Task TheFirstCloseIsCanceledAndTheWindowClosesAgainAfterTheQuestionWasAgreed()
	{
		var question = new TaskCompletionSource<bool>();
		AsyncCloseGate gate = CreateGate(() => question.Task);

		Assert.IsFalse(gate.Intercept(CloseReason.Normal), "The first close is canceled.");
		Assert.IsTrue(gate.IsClosing);
		Assert.IsFalse(gate.Intercept(CloseReason.Normal), "A second close while the question is open is canceled too.");

		question.SetResult(true);

		await WaitUntilAsync(() => _posted.Count == 1);

		Assert.AreEqual(1, _stops);
		Assert.AreEqual(0, _closes, "The window closes after the first close returned, not inside it.");

		RunPosted();

		Assert.AreEqual(1, _closes);
		Assert.IsTrue(gate.IsStopped);
		Assert.IsTrue(gate.Intercept(CloseReason.Normal), "The window that closes again is let through.");
	}

	[TestMethod]
	public async Task AQuestionThatIsRefusedKeepsTheWindowOpenAndAnotherCloseAsksAgain()
	{
		int asked = 0;
		AsyncCloseGate gate = CreateGate(() => Task.FromResult(++asked > 1));

		Assert.IsFalse(gate.Intercept(CloseReason.Normal));

		await WaitUntilAsync(() => !gate.IsClosing);

		Assert.AreEqual(0, _stops);
		Assert.AreEqual(0, _posted.Count);

		Assert.IsFalse(gate.Intercept(CloseReason.Normal));

		await WaitUntilAsync(() => _posted.Count == 1);

		Assert.AreEqual(2, asked);
		Assert.AreEqual(1, _stops);
	}

	[TestMethod]
	public async Task AQuestionThatFailsCountsAsARefusal()
	{
		AsyncCloseGate gate = CreateGate(() => Task.FromException<bool>(new InvalidOperationException("broken")));

		Assert.IsFalse(gate.Intercept(CloseReason.Normal));

		await WaitUntilAsync(() => !gate.IsClosing);

		Assert.AreEqual(0, _stops);
		Assert.IsFalse(gate.IsStopped);
	}

	[TestMethod]
	public void TheEndOfTheSessionWithNothingUnsavedClosesAtOnceWithoutAQuestion()
	{
		AsyncCloseGate gate = CreateGate(() => throw new AssertFailedException("The system does not wait for a question."));

		Assert.IsTrue(gate.Intercept(CloseReason.SessionEnding));
		Assert.IsTrue(gate.IsStopped);
	}

	[TestMethod]
	public async Task TheEndOfTheSessionWithUnsavedWorkStillAsks()
	{
		_hasUnsavedWork = true;

		int asked = 0;
		AsyncCloseGate gate = CreateGate(() =>
		{
			asked++;

			return Task.FromResult(true);
		});

		Assert.IsFalse(gate.Intercept(CloseReason.SessionEnding));

		await WaitUntilAsync(() => _posted.Count == 1);

		Assert.AreEqual(1, asked);
	}

	[TestMethod]
	public async Task AnApplicationThatStopsItselfAsksStopsAndFinishesWithoutTheCloseHandler()
	{
		AsyncCloseGate gate = CreateGate(() => Task.FromResult(true));

		Assert.IsTrue(await gate.ConfirmAsync());

		await gate.StopAsync();

		Assert.AreEqual(1, _stops);

		gate.Finish();

		Assert.AreEqual(1, _closes);
		Assert.IsTrue(gate.IsStopped);
	}

	[TestMethod]
	public async Task AnotherQuestionWhileOneIsOpenIsRefused()
	{
		var question = new TaskCompletionSource<bool>();
		AsyncCloseGate gate = CreateGate(() => question.Task);

		Task<bool> first = gate.ConfirmAsync();

		Assert.IsFalse(await gate.ConfirmAsync());

		question.SetResult(true);

		Assert.IsTrue(await first);
	}

	private static async Task WaitUntilAsync(Func<bool> condition)
	{
		for (int attempt = 0; attempt < 300 && !condition(); attempt++)
			await Task.Delay(10);

		Assert.IsTrue(condition(), "The condition did not become true.");
	}
}
