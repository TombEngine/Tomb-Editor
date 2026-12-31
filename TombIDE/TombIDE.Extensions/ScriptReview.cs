using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// Changes of texts that the user looks at before they are made (<see cref="IScriptEdits.ReviewAsync"/>).
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="Title">What the edit does, in a few words. The user sees it at Undo, and in the window when there is no <see cref="Description"/>.</param>
/// <param name="Changes">The changes, by the rules of <see cref="ScriptEdit"/>. Only <see cref="ReplaceText"/> and <see cref="SetText"/> can be shown.</param>
[Experimental(ExperimentalTypes.Projects)]
public sealed record ScriptReview(ProjectId Project, string Title, IReadOnlyList<ScriptChange> Changes)
{
	/// <summary>
	/// Gets what the window says about the edit instead of <paramref name="Title"/>, so that the undo step can have a short name; <see langword="null"/> or a blank text shows the title. The window shows
	/// one line of it.
	/// </summary>
	public string? Description { get; init; }

	/// <summary>
	/// Gets a value indicating whether the window offers to save the files with the changes. The user decides, and a file in which the user has typed something is not saved in any case.
	/// </summary>
	public bool OffersToSave { get; init; }
}

/// <summary>
/// What became of an edit that the user looked at. When it was refused, every file is as it was, except for a <see cref="RefusalKind.Failed"/> whose reason says something else.
/// </summary>
/// <param name="Kind">How it ended.</param>
[Experimental(ExperimentalTypes.Projects)]
public sealed record ScriptReviewOutcome(OutcomeKind Kind) : Outcome(Kind)
{
	/// <summary>Gets the index of the change that is not possible, or <see langword="null"/> when the refusal is about none of them.</summary>
	public int? RefusedChange { get; init; }

	/// <summary>
	/// Gets the files that the user saw, when the edit was made or the user rejected all of it (<see cref="RefusalKind.Declined"/>). In a rejected edit, <see cref="ReviewedScript.Applied"/> is 0 for each.
	/// </summary>
	public IReadOnlyList<ReviewedScript> Files { get; init; } = [];
}

/// <summary>
/// How much of a file was changed after the user looked at it.
/// </summary>
/// <param name="FileName">The full path of the file.</param>
/// <param name="Applied">The number of places that were changed. Lines that follow each other are one place.</param>
/// <param name="LeftOut">The number of places that the user left out.</param>
[Experimental(ExperimentalTypes.Projects)]
public sealed record ReviewedScript(string FileName, int Applied, int LeftOut)
{
	/// <summary>Gets a value indicating whether the file has nothing unsaved now.</summary>
	public bool IsSaved { get; init; }
}
