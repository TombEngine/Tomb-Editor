using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// A change of texts that the user is to review.
/// </summary>
/// <param name="Proposer">Who proposes the change, as the window and the undo step name it, in the language of the user.</param>
/// <param name="Description">What the proposer says about the change. The window shows one short line of it.</param>
/// <param name="Documents">The documents, each once, with their proposed texts.</param>
internal sealed record ChangeProposal(string Proposer, string Description, IReadOnlyList<ProposedText> Documents)
{
	/// <summary>Gets a value indicating whether the window lets the user choose to have the files saved.</summary>
	public bool OffersToSave { get; init; }

	/// <summary>
	/// Gets what is asked on the UI thread at the moment in which the window would open, and not before. <see langword="false"/> refuses the change (<see cref="ChangeReviewProblem.NotShown"/>).
	/// </summary>
	public Func<bool>? MayShow { get; init; }
}

/// <summary>
/// The proposed text of one document.
/// </summary>
/// <param name="DocumentUri">The document.</param>
/// <param name="Text">The whole text that is proposed.</param>
internal sealed record ProposedText(DocumentUri DocumentUri, string Text)
{
	/// <summary>
	/// Gets the text that the proposed one was made from, or <see langword="null"/> to take the one that the review reads. A document that has another text by then refuses the whole change.
	/// </summary>
	public string? BaseText { get; init; }
}
