using TombIDE.ScriptingStudio.Documents;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The bounded retry of the store operations that a file operation can hold up (plan phase 10; phase 9 review findings 6 and 7): a busy store is asked again after a wait, a conflict at once, the
/// series gives up after the last try and says so, and the precondition is checked before every try, so a file that another process wrote is never taken for ours.
/// </summary>
[TestClass]
public class StoreRetriesTests
{
	private sealed class Clock
	{
		public int Waits { get; private set; }

		public Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken)
		{
			Assert.AreEqual(StoreRetries.Delay, delay);
			Waits++;

			return Task.CompletedTask;
		}
	}

	private static Task<RetryResult> RunAsync(Func<bool> stillValid, Func<int, RetryAnswer> answers, Clock clock, out Func<int> tries)
	{
		int count = 0;

		tries = () => count;

		return StoreRetries.RunAsync(stillValid, _ => Task.FromResult(answers(count++)), clock.WaitAsync, CancellationToken.None);
	}

	[TestMethod]
	public async Task ABusyStore_IsAskedAgainAfterAWait_UntilItIsDone()
	{
		var clock = new Clock();

		RetryResult result = await RunAsync(static () => true, static attempt => attempt < 3 ? RetryAnswer.Busy : RetryAnswer.Done, clock, out Func<int> tries);

		Assert.AreEqual(RetryResult.Done, result);
		Assert.AreEqual(4, tries());
		Assert.AreEqual(3, clock.Waits, "A wait follows each busy answer.");
	}

	[TestMethod]
	public async Task AConflict_IsAskedAgainAtOnce()
	{
		var clock = new Clock();

		RetryResult result = await RunAsync(static () => true, static attempt => attempt < 2 ? RetryAnswer.Conflict : RetryAnswer.Done, clock, out Func<int> tries);

		Assert.AreEqual(RetryResult.Done, result);
		Assert.AreEqual(3, tries());
		Assert.AreEqual(0, clock.Waits);
	}

	[TestMethod]
	public async Task AStoreThatStaysBusy_IsGivenUpOnAfterTheLastTry_AndTheCallerIsTold()
	{
		var clock = new Clock();

		RetryResult result = await RunAsync(static () => true, static _ => RetryAnswer.Busy, clock, out Func<int> tries);

		Assert.AreEqual(RetryResult.GaveUp, result);
		Assert.AreEqual(StoreRetries.MaxAttempts, tries());
		Assert.AreEqual(StoreRetries.MaxAttempts, clock.Waits);
	}

	[TestMethod]
	public async Task AnAnswerThatCannotImprove_StopsTheSeries()
	{
		var clock = new Clock();

		RetryResult result = await RunAsync(static () => true, static attempt => attempt == 0 ? RetryAnswer.Busy : RetryAnswer.Failed, clock, out Func<int> tries);

		Assert.AreEqual(RetryResult.Abandoned, result);
		Assert.AreEqual(2, tries());
	}

	[TestMethod]
	public async Task APreconditionThatStopsHolding_StopsTheSeriesBeforeTheNextTry_SoNothingOfAnotherProcessIsOverwritten()
	{
		var clock = new Clock();
		int tries = 0;

		// The file is empty for two tries; then another process writes into it. The commit of a created file is the try, and the empty file is the precondition.
		bool fileIsStillEmpty = true;

		RetryResult result = await StoreRetries.RunAsync(
			() => fileIsStillEmpty,
			_ =>
			{
				tries++;

				if (tries == 2)
					fileIsStillEmpty = false;

				return Task.FromResult(RetryAnswer.Conflict);
			},
			clock.WaitAsync,
			CancellationToken.None);

		Assert.AreEqual(RetryResult.Abandoned, result);
		Assert.AreEqual(2, tries, "No third commit goes against a file that is no longer empty.");
	}

	[TestMethod]
	public async Task APreconditionThatFailsAtTheStart_AsksNothing()
	{
		var clock = new Clock();

		RetryResult result = await RunAsync(static () => false, static _ => RetryAnswer.Done, clock, out Func<int> tries);

		Assert.AreEqual(RetryResult.Abandoned, result);
		Assert.AreEqual(0, tries());
	}
}
