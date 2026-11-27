namespace TombIDE.Core.Tests.Support;

/// <summary>
/// Assertions about canceled work.
/// </summary>
internal static class Cancellation
{
	/// <summary>
	/// Runs work that is expected to end by cancellation. A task that was canceled in the middle of its work throws <see cref="TaskCanceledException"/>, one that was canceled
	/// before it started throws <see cref="OperationCanceledException"/>; both are a cancellation.
	/// </summary>
	public static async Task ExpectAsync(Func<Task> work)
	{
		try
		{
			await work();
		}
		catch (OperationCanceledException)
		{
			return;
		}

		Assert.Fail("The work was not canceled.");
	}
}
