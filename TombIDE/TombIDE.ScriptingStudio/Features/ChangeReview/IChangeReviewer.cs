using Nickelony.Toolkit.LocalPaths;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// Shows a proposed change of texts to the user, who chooses the parts of it that are applied. One change is shown at a time in the whole program (<see cref="ChangeReviewTurn"/>), and never over another window.
/// </summary>
internal interface IChangeReviewer
{
	/// <summary>
	/// Shows a change and tells what the user chose. It applies nothing. The caller has the <see cref="ChangeReviewTurn"/>, and keeps it until it has applied the choice.
	/// </summary>
	/// <param name="proposal">The change.</param>
	/// <param name="readText">Reads the text of a document as the user sees it now.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the window. When the window is open, it is closed, which counts as a rejection.</param>
	/// <returns>The choice. A proposal that changes nothing is not shown.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled before the window was there.</exception>
	Task<ChangeChoice> ChooseAsync(ChangeProposal proposal, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken);

	/// <summary>
	/// Waits for the <see cref="ChangeReviewTurn"/>, shows a change and applies what the user chose, as one undo step. The documents are opened in tabs and stay unsaved.
	/// </summary>
	/// <param name="proposal">The change.</param>
	/// <param name="readText">Reads the text of a document as the user sees it now.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the user, as for <see cref="ChooseAsync"/>, and also a change that the user has accepted, until it is made.</param>
	/// <returns>What the user chose.</returns>
	/// <exception cref="InvalidOperationException">
	/// A document is too large to review, is named twice, changed meanwhile or could not be opened, another window is open, or the edit failed; nothing was applied. The message is for the user.
	/// </exception>
	/// <exception cref="OperationCanceledException">The token was canceled before the window was there, or before an accepted change was made; nothing was applied.</exception>
	Task<ChangeChoice> ReviewAsync(ChangeProposal proposal, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken);
}
