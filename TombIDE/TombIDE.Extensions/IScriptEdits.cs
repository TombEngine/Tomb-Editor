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
/// other file is saved with the change, whether a tab shows it or not. Undo takes back the edit in all of its files.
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
}

/// <summary>
/// What became of an edit of script files. When it was refused, every file is as it was, except for a <see cref="RefusalKind.Failed"/> whose reason says something else.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record ScriptEditOutcome(OutcomeKind Kind) : Outcome(Kind)
{
	/// <summary>Gets the index of the change that is not possible, or <see langword="null"/> when the refusal is about none of them.</summary>
	public int? RefusedChange { get; init; }
}
