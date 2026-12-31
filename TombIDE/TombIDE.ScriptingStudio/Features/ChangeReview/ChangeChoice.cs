using Nickelony.Toolkit.LocalPaths;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// What the user chose of a proposed change.
/// </summary>
/// <param name="Documents">The documents with their hunks, of which the accepted ones are to be applied. When the user rejected the change, none is accepted.</param>
internal sealed record ChangeChoice(IReadOnlyList<DocumentChange> Documents)
{
	/// <summary>Gets what kept the change from being shown, or <see langword="null"/> when nothing did.</summary>
	public ChangeRefusal? Refusal { get; init; }

	/// <summary>Gets a value indicating whether the user accepted at least one hunk.</summary>
	public bool IsAccepted { get; init; }

	/// <summary>Gets a value indicating whether the user wants the files saved with the change.</summary>
	public bool IsSaving { get; init; }
}

/// <summary>
/// Why a change was refused before the user saw it, or before it was applied.
/// </summary>
/// <param name="Problem">The reason.</param>
/// <param name="DocumentUri">The document that it is about, or <see langword="null"/> when it is about none.</param>
internal sealed record ChangeRefusal(ChangeReviewProblem Problem, DocumentUri? DocumentUri = null);

/// <summary>
/// What can be in the way of a proposed change.
/// </summary>
internal enum ChangeReviewProblem
{
	/// <summary>A text is too long to be compared line by line.</summary>
	TooLarge,

	/// <summary>The document has another text than the one that the change was made for.</summary>
	DocumentChanged,

	/// <summary>The change names a document twice.</summary>
	DocumentNamedTwice,

	/// <summary>The document cannot be opened.</summary>
	DocumentNotOpened,

	/// <summary>Another window is open, or the caller does not let this one open any more.</summary>
	NotShown
}
