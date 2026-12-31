using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Threading;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Brings the longer calls of extensions, which come from any thread, to the UI thread.
/// </summary>
internal static class UiThreadCalls
{
	/// <summary>
	/// Starts work on the UI thread and waits for all of it.
	/// </summary>
	/// <typeparam name="T">The type of the result.</typeparam>
	/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
	/// <param name="work">The work.</param>
	/// <param name="cancellationToken">Keeps work that has not begun from beginning.</param>
	/// <returns>The result of the work.</returns>
	public static async Task<T> RunAsync<T>(this IUiDispatcher? dispatcher, Func<Task<T>> work, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return dispatcher.IsUiThread()
			? await work().ConfigureAwait(true)
			: await (await dispatcher!.InvokeAsync(work, cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
	}
}
