using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// The turn of the reviews: one for the whole program, whichever project a review is about. Whoever has it can open the window, and keeps it until the change that the user chose is made, so no window
/// opens over another one and the next review is about the texts that this one leaves.
/// </summary>
/// <remarks>
/// Take it before anything else that is waited for, such as the turn of the edits. An edit must never wait for a review.
/// </remarks>
internal sealed class ChangeReviewTurn
{
	private readonly SemaphoreSlim _free = new(1, 1);

	/// <summary>
	/// Waits for the turn.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The turn, which goes to the next one when it is disposed.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	public async Task<IDisposable> TakeAsync(CancellationToken cancellationToken)
	{
		await _free.WaitAsync(cancellationToken).ConfigureAwait(true);

		return new Holder(_free);
	}

	private sealed class Holder(SemaphoreSlim free) : IDisposable
	{
		private int _isGone;

		public void Dispose()
		{
			if (Interlocked.Exchange(ref _isGone, 1) == 0)
				_ = free.Release();
		}
	}
}
