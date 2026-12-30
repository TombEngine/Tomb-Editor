using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// Changes the script files of the open projects, as one step that the user can undo. An extension can tidy up the texts, rename something in all files, or add the lines of a level from a form. It can be
/// used on any thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// An edit is made completely or not at all, and the outcome says what was in the way. A file in which the user has typed something keeps that and gets the change unsaved, so the user decides about both. Any
/// other file is saved with the change, whether a tab shows it or not, unless the edit says otherwise (<see cref="ScriptEdit.LeavesUnsaved"/>). Undo takes back the edit in all of its files.
/// </para>
/// <para>
/// Of the files that TombIDE makes for the engine, those that the engine needs cannot be renamed, and those of its script library cannot be changed.
/// </para>
/// </remarks>
public interface IScriptEdits
{
	/// <summary>
	/// Makes an edit.
	/// </summary>
	/// <param name="edit">The edit.</param>
	/// <param name="cancellationToken">Cancels the edit before it is made. One that has begun is made completely.</param>
	/// <returns>The outcome; it is <see cref="OutcomeKind.Unchanged"/> when the texts are like that already.</returns>
	Task<ScriptEditOutcome> ApplyAsync(ScriptEdit edit, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells what <see cref="ApplyAsync"/> would answer at the moment, and changes nothing. An extension can list what is in the way before it asks the user for more, or before it changes something else.
	/// </summary>
	/// <param name="edit">The edit.</param>
	/// <param name="cancellationToken">Cancels the check.</param>
	/// <returns>The outcome: <see cref="OutcomeKind.Done"/> when the edit is possible and would change something. The user sees nothing of it.</returns>
	/// <remarks>
	/// It promises nothing about later: the user can change a text before the edit is made, and what the disk says only when a file is written, such as that it is full, is not found. So look at the outcome of
	/// <see cref="ApplyAsync"/> too, and give the changes their <see cref="ReplaceText.ExpectedRevision"/>.
	/// </remarks>
	Task<ScriptEditOutcome> CheckAsync(ScriptEdit edit, CancellationToken cancellationToken = default);

	/// <summary>
	/// Shows the user what an edit of texts changes, line by line, and makes the parts that the user chooses, as one step that can be undone. The project comes to the front with the window. An extension
	/// can show what a formatter would do, or offer spelling fixes one by one.
	/// </summary>
	/// <param name="review">The edit.</param>
	/// <param name="cancellationToken">Closes the window, or cancels the wait before it. Once the user has agreed, the edit is made.</param>
	/// <returns>
	/// The outcome. It is <see cref="OutcomeKind.Unchanged"/> without a window when the texts are like that already, and refused with <see cref="RefusalKind.Declined"/> when the user chose nothing. When a
	/// text is another one by the time that the user agrees, nothing is changed, and the refusal is <see cref="RefusalKind.Changed"/>.
	/// </returns>
	/// <remarks>
	/// The chosen parts stay unsaved, unless the review offers to save and the user agrees. While the window is open, every other edit is refused with <see cref="RefusalKind.Busy"/>.
	/// One review has its turn at a time, whichever project it is about. Another one that was asked for before the window opened waits until the chosen parts are made, and is about the texts as they are then.
	/// A review never opens over another window: when one is open at that moment, it is refused with <see cref="RefusalKind.Busy"/>.
	/// </remarks>
	[Experimental(ExperimentalTypes.Projects)]
	Task<ScriptReviewOutcome> ReviewAsync(ScriptReview review, CancellationToken cancellationToken = default);

	/// <summary>
	/// Deletes a script file after the user agreed: the project comes to the front, and the question is the one of the File Explorer. The file goes to the recycle bin and its tabs are closed.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="fileName">The file: its full path, or a path that starts at the script folder.</param>
	/// <param name="cancellationToken">Cancels the question.</param>
	/// <returns>
	/// The outcome. It is refused without a question when the engine needs the file, when it belongs to the script library, or when it has unsaved text. When it was refused, the file is still there.
	/// </returns>
	/// <remarks>
	/// Undo does not bring the file back, but the recycle bin does. Nothing is deleted for good: on a drive that has no recycle bin, such as a network share, the delete ends with
	/// <see cref="RefusalKind.Failed"/> after the question, and the file stays. Other files that name the deleted one are not changed.
	/// </remarks>
	Task<ScriptEditOutcome> DeleteAsync(ProjectId project, string fileName, CancellationToken cancellationToken = default);
}

/// <summary>
/// What became of an edit of script files. When it was refused, every file is as it was, except for a <see cref="RefusalKind.Failed"/> whose reason says something else.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record ScriptEditOutcome(OutcomeKind Kind) : Outcome(Kind)
{
	/// <summary>Gets the index of the change that is not possible, or <see langword="null"/> when the refusal is about none of them.</summary>
	public int? RefusedChange { get; init; }

	/// <summary>
	/// Gets a value indicating whether <see cref="IScriptEdits.DeleteAsync"/> moved the file to the recycle bin, where the user can bring it back.
	/// </summary>
	public bool IsRecycled { get; init; }
}
