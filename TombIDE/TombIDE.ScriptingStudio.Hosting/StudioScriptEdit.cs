using Nickelony.CodeKit.Text;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// Changes of script files that belong together: one undo step, made completely or not at all.
/// </summary>
/// <param name="Title">The name of the undo step, in the language of the user.</param>
/// <param name="Changes">The changes. The places of all changes of a text are places in the text before the edit.</param>
public sealed record StudioScriptEdit(string Title, IReadOnlyList<StudioScriptChange> Changes)
{
	/// <summary>Gets what a review says about the edit instead of the title, or <see langword="null"/> or a blank text to show the title.</summary>
	public string? Description { get; init; }

	/// <summary>Gets who makes the edit, which the notices about its files name (<see cref="StudioScriptEventArgs.Origin"/>).</summary>
	public object? Origin { get; init; }

	/// <summary>
	/// Gets a value indicating whether the changed texts are left unsaved in tabs of their own, so the user decides about them. A tab that is opened for it does not come to the front. New files and new
	/// names are written all the same.
	/// </summary>
	public bool LeavesUnsaved { get; init; }
}

/// <summary>
/// One change of a script file.
/// </summary>
/// <param name="Path">The full path of the file, or one that starts at the script folder.</param>
public abstract record StudioScriptChange(string Path);

/// <summary>
/// Replaces a part of a text.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="Range">The part, zero-based; an empty one inserts.</param>
/// <param name="Text">What takes its place. Its line ends become the ones of the file.</param>
/// <param name="ExpectedRevision">The number of the text that the range was found in (<see cref="StudioScriptText.Revision"/>), or <see langword="null"/> to take the text as it is.</param>
public sealed record StudioReplaceText(string Path, TextPositionRange Range, string Text, long? ExpectedRevision = null) : StudioScriptChange(Path);

/// <summary>
/// Gives a file another text.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="Text">The whole text. Its line ends become the ones of the file.</param>
/// <param name="ExpectedRevision">The number of the text that the new one was made from (<see cref="StudioScriptText.Revision"/>), or <see langword="null"/> to replace any text.</param>
public sealed record StudioSetText(string Path, string Text, long? ExpectedRevision = null) : StudioScriptChange(Path);

/// <summary>
/// Makes a file, with the folders above it that are missing.
/// </summary>
/// <param name="Path">The new file.</param>
/// <param name="Text">Its text.</param>
public sealed record StudioCreateScript(string Path, string Text) : StudioScriptChange(Path);

/// <summary>
/// Renames or moves a file. Its tabs follow it.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="NewPath">Its new path.</param>
public sealed record StudioRenameScript(string Path, string NewPath) : StudioScriptChange(Path);

/// <summary>
/// What became of an edit.
/// </summary>
/// <param name="Problem">What was in the way, so nothing is different; <see cref="StudioScriptEditProblem.None"/> when the edit was made.</param>
public sealed record StudioScriptEditReport(StudioScriptEditProblem Problem)
{
	/// <summary>Gets a value indicating whether something is different now. An edit that asks for what is there already changes nothing.</summary>
	public bool IsChanged { get; init; }

	/// <summary>Gets a value indicating whether a deleted file went to the recycle bin.</summary>
	public bool IsRecycled { get; init; }

	/// <summary>Gets the index of the change that is not possible, or <see langword="null"/> when the problem belongs to none of them.</summary>
	public int? Change { get; init; }

	/// <summary>Gets the path of the file that the problem is about, from the script folder on, or <see langword="null"/> when it is about none.</summary>
	public string? Path { get; init; }

	/// <summary>Gets more about the problem, as <see cref="Problem"/> says.</summary>
	public string? Detail { get; init; }
}

/// <summary>
/// What keeps an edit of script files from being made.
/// </summary>
public enum StudioScriptEditProblem
{
	/// <summary>Nothing.</summary>
	None,

	/// <summary>The studio stops, because the project is closed or a folder of it is moved.</summary>
	Closed,

	/// <summary>The path names no script file: it is outside the script folder, belongs to the studio or a tool, or the studio has no language for it.</summary>
	NoScript,

	/// <summary>There is no such file.</summary>
	Missing,

	/// <summary>A file or folder has the new name already.</summary>
	Taken,

	/// <summary>The file cannot be written: it is one of a library, or it is protected.</summary>
	ReadOnly,

	/// <summary>The engine needs the file under its name.</summary>
	RequiredByEngine,

	/// <summary>The drive of the file has no recycle bin, so it is not deleted.</summary>
	NoRecycleBin,

	/// <summary>The file has unsaved text, which a rename would have to save or drop.</summary>
	Unsaved,

	/// <summary>The text cannot be read, or the user is in the middle of typing something that is not finished.</summary>
	Unreadable,

	/// <summary>The text would be longer than the studio takes.</summary>
	TooLong,

	/// <summary>The text is not the one that the edit was made for.</summary>
	Changed,

	/// <summary>The range names a place that the text does not have.</summary>
	NoSuchPlace,

	/// <summary>Another change of the edit is about the same file, or the same part of its text.</summary>
	Conflict,

	/// <summary>The file cannot hold a character of the text; <see cref="StudioScriptEditReport.Detail"/> is the character.</summary>
	Character,

	/// <summary>A file could not be written, so everything was taken back; <see cref="StudioScriptEditReport.Detail"/> is what the disk or the editor said.</summary>
	Failed,

	/// <summary>A file could not be written, and not everything could be taken back; <see cref="StudioScriptEditReport.Detail"/> is what the disk or the editor said.</summary>
	Broken,

	/// <summary>The user was asked and said no.</summary>
	Declined,

	/// <summary>The change is none of a text, so it cannot be shown line by line.</summary>
	NotReviewable,

	/// <summary>The window for the question could not open, because another window was open or the host did not let it.</summary>
	NotShown
}

/// <summary>
/// What the user chose of an edit.
/// </summary>
/// <param name="Report">What was in the way, or that there is nothing to change. It says nothing of how the edit was made.</param>
public sealed record StudioScriptReview(StudioScriptEditReport Report)
{
	/// <summary>
	/// Gets the edit that the user chose, for <see cref="IStudioScripts.EditAsync"/>, or <see langword="null"/> when there is none. It is refused when a text is no longer the one that the user saw.
	/// </summary>
	public StudioScriptEdit? Edit { get; init; }

	/// <summary>Gets the files that the user saw.</summary>
	public IReadOnlyList<StudioReviewedScript> Files { get; init; } = [];
}

/// <summary>
/// How much of a file the user chose.
/// </summary>
/// <param name="Path">The full path of the file.</param>
/// <param name="Accepted">The number of changed places that the user chose.</param>
/// <param name="LeftOut">The number of those that the user left out.</param>
public sealed record StudioReviewedScript(string Path, int Accepted, int LeftOut);
