using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The script files of the project as the studio has them: their texts with what is not saved yet, what the user is working in, and what happens to them.
/// </summary>
/// <remarks>
/// <para>
/// It belongs to the UI thread, and its events come there. It answers from a studio that has started (<see cref="IScriptingStudioHost.StartAndWaitAsync"/>); until then no file is open.
/// </para>
/// <para>
/// A path is a full path, or one that starts at the script folder. A file outside the script folder, or one that belongs to the studio or a tool (its name, or the name of a folder above it, starts
/// with a dot), is no script file.
/// </para>
/// </remarks>
public interface IStudioScripts
{
	/// <summary>
	/// Raised when the text of a file is different, saved or not, or when a file was made, renamed or deleted. The event names the path; a renamed file raises it for both paths. Typing raises it
	/// again and again.
	/// </summary>
	event EventHandler<StudioScriptEventArgs>? Changed;

	/// <summary>
	/// Raised when the studio wrote the text of a file: the user saved it, or an edit did, also in a file that no tab shows.
	/// </summary>
	event EventHandler<StudioScriptEventArgs>? Saved;

	/// <summary>
	/// Raised when a file was opened in a tab, or when its last tab was closed.
	/// </summary>
	event EventHandler? OpenFilesChanged;

	/// <summary>
	/// Raised when the user works in another file, or moved the caret or the selection.
	/// </summary>
	event EventHandler? ActiveChanged;

	/// <summary>
	/// Finds the script files of the project: the files in the script folder and below that the studio has a language for.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the search.</param>
	/// <returns>The files, ordered by their paths.</returns>
	/// <exception cref="System.IO.IOException">The script folder cannot be read.</exception>
	/// <exception cref="UnauthorizedAccessException">The script folder cannot be read.</exception>
	Task<IReadOnlyList<StudioScriptFile>> GetFilesAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the text of a file, with what the user has typed and not saved. It opens no tab.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The text, or <see langword="null"/> when the path names no script file.</returns>
	/// <exception cref="System.IO.IOException">The file cannot be read, or its text is longer than the studio takes.</exception>
	Task<StudioScriptText?> ReadAsync(string path, CancellationToken cancellationToken = default);

	/// <summary>
	/// Finds a script file.
	/// </summary>
	/// <param name="path">The full path of the file, or one that starts at the script folder.</param>
	/// <returns>The file, or <see langword="null"/> when there is no such script.</returns>
	StudioScriptFile? Find(string path);

	/// <summary>
	/// Gets the file that the user works in.
	/// </summary>
	/// <returns>The file with the selection, or <see langword="null"/> when no tab with a script file is active.</returns>
	StudioActiveScript? GetActive();

	/// <summary>
	/// Shows a file in a tab, and selects a place in it.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <param name="range">What to select, zero-based, or <see langword="null"/> to show the file where the user left it. A range that ends behind the text is cut.</param>
	/// <param name="cancellationToken">A token that cancels the jump.</param>
	/// <returns><see langword="false"/> when the path names no script file, or one that cannot be opened.</returns>
	Task<bool> ShowAsync(string path, TextPositionRange? range, CancellationToken cancellationToken = default);

	/// <summary>
	/// Shows a line of a file in a tab, and leaves the caret and the selection where they are.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <param name="line">The zero-based line. One behind the end of the text becomes the last one.</param>
	/// <param name="cancellationToken">A token that cancels the opening of the file.</param>
	/// <returns><see langword="false"/> when the path names no script file, or one that cannot be opened.</returns>
	/// <remarks>A file that is shown as a table of strings has no caret, so its row is selected.</remarks>
	Task<bool> ShowLineAsync(string path, int line, CancellationToken cancellationToken = default);

	/// <summary>
	/// Changes, makes and renames script files as one undo step. A file that has unsaved text gets the change unsaved, and any other file is saved, unless
	/// <see cref="StudioScriptEdit.LeavesUnsaved"/> says otherwise.
	/// </summary>
	/// <param name="edit">The changes.</param>
	/// <param name="cancellationToken">A token that cancels the edit before it is made. One that has begun is made completely.</param>
	/// <returns>What became of the edit. When there is a problem, everything is as before.</returns>
	Task<StudioScriptEditReport> EditAsync(StudioScriptEdit edit, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells what <see cref="EditAsync"/> would answer at the moment, and changes nothing. What the disk says only when a file is written is not known before.
	/// </summary>
	/// <param name="edit">The changes.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The report; <see cref="StudioScriptEditReport.IsChanged"/> says whether the edit would change something.</returns>
	Task<StudioScriptEditReport> CheckEditAsync(StudioScriptEdit edit, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells whether <see cref="AskToReviewAsync"/> can show an edit at the moment, and changes nothing.
	/// </summary>
	/// <param name="edit">The changes.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The report; <see cref="StudioScriptEditReport.IsChanged"/> says whether there is something to show.</returns>
	Task<StudioScriptEditReport> CheckReviewAsync(StudioScriptEdit edit, CancellationToken cancellationToken = default);

	/// <summary>
	/// Shows the user what an edit changes in the texts, line by line, and lets the user choose the parts that are to be made. It changes nothing itself.
	/// One review is shown at a time in the whole program, and never over another window; the edit is about the texts as they are when its turn comes.
	/// </summary>
	/// <param name="edit">The changes, which are changes of texts only. The description, or the title without one, tells the user what they do.</param>
	/// <param name="proposer">Who proposes the edit, in the language of the user.</param>
	/// <param name="offersToSave">Whether the user can choose to have the files saved with it.</param>
	/// <param name="mayShow">Is asked at the moment in which the window would open; <see langword="false"/> ends it with <see cref="StudioScriptEditProblem.NotShown"/>.</param>
	/// <param name="makeEdit">Makes the edit that the user chose, with <see cref="EditAsync"/>. The next review waits for it, so what the user agreed to is not in its way. It must not ask for a review itself.</param>
	/// <param name="cancellationToken">A token that ends the wait for the window, or closes it. It does not take back that the user agreed.</param>
	/// <returns>What the user chose; the problem is <see cref="StudioScriptEditProblem.Declined"/> when that is nothing.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled before the user agreed.</exception>
	Task<StudioScriptReview> AskToReviewAsync(StudioScriptEdit edit, string proposer, bool offersToSave, Func<bool>? mayShow = null, Func<StudioScriptReview, Task>? makeEdit = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells whether a script file can be deleted at the moment.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <returns>The report.</returns>
	StudioScriptEditReport CheckDelete(string path);

	/// <summary>
	/// Asks the user whether to delete a script file, with the question of the File Explorer. A file that cannot be deleted is not asked about.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>The report; it is <see cref="StudioScriptEditProblem.Declined"/> when the user said no.</returns>
	Task<StudioScriptEditReport> AskToDeleteAsync(string path, CancellationToken cancellationToken = default);

	/// <summary>
	/// Deletes a script file as the File Explorer does after its question: into the recycle bin, with its tabs and bookmarks. No undo of the studio brings it back.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <param name="origin">Who deletes the file, for <see cref="StudioScriptEventArgs.Origin"/>, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token that cancels the delete before it is made.</param>
	/// <returns>The report. When there is a problem, the file is still there.</returns>
	Task<StudioScriptEditReport> DeleteAsync(string path, object? origin, CancellationToken cancellationToken = default);
}

/// <summary>
/// A script file as the studio has it.
/// </summary>
/// <param name="Path">The full path.</param>
/// <param name="LanguageId">The id of the language that the studio reads the file with, or an empty text for a plain text.</param>
/// <param name="IsOpen">Whether a tab shows the file.</param>
/// <param name="HasUnsavedChanges">Whether the user has changed the file without saving it.</param>
/// <param name="IsReadOnly">Whether the studio lets nobody change the file, as one of a library of the language.</param>
public sealed record StudioScriptFile(string Path, string LanguageId, bool IsOpen, bool HasUnsavedChanges, bool IsReadOnly);

/// <summary>
/// The text of a script file.
/// </summary>
/// <param name="File">The file.</param>
/// <param name="Text">The whole text, with the line ends of the file.</param>
/// <param name="Revision">A number that stands for the text: the same text has the same number.</param>
public sealed record StudioScriptText(StudioScriptFile File, string Text, long Revision);

/// <summary>
/// The file that the user works in.
/// </summary>
/// <param name="File">The file.</param>
/// <param name="Selection">
/// The selection, zero-based, which is empty at the caret when nothing is selected; <see langword="null"/> when the file is shown in another way than as a text, such as a table of strings.
/// </param>
public sealed record StudioActiveScript(StudioScriptFile File, TextPositionRange? Selection)
{
	/// <summary>Gets the caret, zero-based, or <see langword="null"/> when the file is not shown as a text.</summary>
	public TextPosition? Caret { get; init; }

	/// <summary>Gets the first and the last line that the editor shows, zero-based, or <see langword="null"/> when it is not on the screen or shows no text.</summary>
	public (int First, int Last)? VisibleLines { get; init; }
}

/// <summary>
/// Tells which script file something happened to, and by whom.
/// </summary>
/// <param name="path">The full path of the file.</param>
/// <param name="origin">Who made the text, as the edit named it, or <see langword="null"/> when it was the user or something else.</param>
public sealed class StudioScriptEventArgs(string path, object? origin = null) : EventArgs
{
	/// <summary>Gets the full path of the file.</summary>
	public string Path { get; } = path;

	/// <summary>Gets who made the text, as the edit named it, or <see langword="null"/> when it was the user or something else.</summary>
	public object? Origin { get; } = origin;
}
