using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Workbench.Session;

/// <summary>
/// Runs asynchronous writes one after another, in the order they were appended, and survives a failed write: the failure is logged and the next write runs.
/// </summary>
/// <remarks>
/// A write that throws must not end the saves of the studio, so a failure never reaches the chain itself (<see cref="Completion"/> never faults). Append from the thread that
/// the continuations must return to (the UI thread); the chain is not thread-safe.
/// </remarks>
/// <param name="logger">The logger that names a failed write.</param>
internal sealed class WriteChain(ILogger logger)
{
	private Task _tail = Task.CompletedTask;

	/// <summary>
	/// Gets a task that completes when every write appended so far has ended. It never faults.
	/// </summary>
	public Task Completion => _tail;

	/// <summary>
	/// Appends a write; it starts when the writes before it have ended.
	/// </summary>
	/// <param name="write">The write.</param>
	/// <returns>A task that completes when this write has ended; it never faults.</returns>
	public Task Append(Func<Task> write)
		=> _tail = RunAfterAsync(_tail, write);

	private async Task RunAfterAsync(Task previous, Func<Task> write)
	{
		await previous.ConfigureAwait(true);

		try
		{
			await write().ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogWarning(exception, "A write of the session of the project failed; the next save still runs.");
		}
	}
}
