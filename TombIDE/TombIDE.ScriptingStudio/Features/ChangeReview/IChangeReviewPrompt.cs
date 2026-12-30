using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// Shows a proposed change and lets the user choose which hunks to apply.
/// </summary>
internal interface IChangeReviewPrompt
{
	/// <summary>
	/// Gets a value indicating whether another window has to be closed before this one can be shown. Read it on the UI thread.
	/// </summary>
	bool IsBlocked { get; }

	/// <summary>
	/// Shows the change and waits for the decision of the user.
	/// </summary>
	/// <param name="model">The change; the prompt sets <see cref="ChangeHunk.IsAccepted"/> of each hunk to the choice of the user.</param>
	/// <param name="cancellationToken">A token that closes the prompt and counts as a rejection.</param>
	/// <returns><see langword="true"/> when the user chose to apply the accepted hunks; <see langword="false"/> when the user rejected the change.</returns>
	/// <exception cref="System.OperationCanceledException">The token was canceled before the prompt was there.</exception>
	Task<bool> ShowAsync(ChangeReviewModel model, CancellationToken cancellationToken);
}
