using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What one try of an operation on the document store answered.
/// </summary>
internal enum RetryAnswer
{
	/// <summary>The operation is done.</summary>
	Done,

	/// <summary>A file operation of the store holds the document at the moment (the reload that the watcher starts for a file that was just written): ask again after a short wait.</summary>
	Busy,

	/// <summary>The stamp of the file changed under the operation: ask again at once, with what the store saw.</summary>
	Conflict,

	/// <summary>The operation cannot succeed by asking again.</summary>
	Failed
}

/// <summary>
/// How a series of tries ended.
/// </summary>
internal enum RetryResult
{
	/// <summary>A try was done.</summary>
	Done,

	/// <summary>A try failed for good, or the precondition no longer holds: nothing more was asked.</summary>
	Abandoned,

	/// <summary>The store stayed busy or in conflict for every try.</summary>
	GaveUp
}

/// <summary>
/// The bounded retry of the operations that a file operation of the store can hold up (plan phase 9 review 15; phase 10, review findings 6 and 7): at most <see cref="MaxAttempts"/>
/// tries, a short wait after a busy answer, a check of the precondition before every try, and an answer that says how the series ended so the caller reports a give-up.
/// </summary>
internal static class StoreRetries
{
	/// <summary>
	/// The number of tries.
	/// </summary>
	public const int MaxAttempts = 20;

	/// <summary>
	/// Gets the wait after a busy answer.
	/// </summary>
	public static TimeSpan Delay { get; } = TimeSpan.FromMilliseconds(50);

	/// <summary>
	/// Runs the tries.
	/// </summary>
	/// <param name="stillValid">Tells whether the operation still makes sense; it is asked before every try, so something that changed meanwhile (a file that another process wrote) stops the series.</param>
	/// <param name="attempt">One try.</param>
	/// <param name="wait">Waits for the delay; a test passes a function that does not wait.</param>
	/// <param name="cancellationToken">A token that cancels the waits.</param>
	/// <returns>How the series ended.</returns>
	public static async Task<RetryResult> RunAsync(Func<bool> stillValid, Func<CancellationToken, Task<RetryAnswer>> attempt, Func<TimeSpan, CancellationToken, Task> wait, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(stillValid);
		ArgumentNullException.ThrowIfNull(attempt);
		ArgumentNullException.ThrowIfNull(wait);

		for (int i = 0; i < MaxAttempts; i++)
		{
			if (!stillValid())
				return RetryResult.Abandoned;

			switch (await attempt(cancellationToken).ConfigureAwait(true))
			{
				case RetryAnswer.Done:
					return RetryResult.Done;

				case RetryAnswer.Failed:
					return RetryResult.Abandoned;

				case RetryAnswer.Busy:
					await wait(Delay, cancellationToken).ConfigureAwait(true);

					break;
			}
		}

		return RetryResult.GaveUp;
	}
}
