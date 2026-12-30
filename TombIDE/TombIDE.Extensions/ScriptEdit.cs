using System.Collections.Generic;

namespace TombIDE.Extensions;

/// <summary>
/// Changes of the script files of a project that belong together. Any number of files can take part.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="Title">What the edit does, in a few words. The user sees it at Undo.</param>
/// <param name="Changes">
/// The changes. Several <see cref="ReplaceText"/> of one file are possible, and all of their places are places in the text as it was before the edit. Of the other kinds, a file can have only one, and
/// nothing beside it.
/// </param>
public sealed record ScriptEdit(ProjectId Project, string Title, IReadOnlyList<ScriptChange> Changes)
{
	/// <summary>
	/// Gets a value indicating whether the changed texts stay unsaved, so the user looks at them and saves them or not. A file that is not open gets a tab, which does not come to the front. New files and
	/// new names are on the disk all the same, and a user who has the script editor save by itself has it save these texts too.
	/// </summary>
	public bool LeavesUnsaved { get; init; }
}

/// <summary>
/// One change of a script file.
/// </summary>
public abstract record ScriptChange
{
	private protected ScriptChange(string fileName)
		=> FileName = fileName;

	/// <summary>Gets the file: its full path, or a path that starts at the script folder.</summary>
	public string FileName { get; init; }
}

/// <summary>
/// Replaces a part of a text, inserts something or takes something out.
/// </summary>
/// <param name="FileName">The file: its full path, or a path that starts at the script folder.</param>
/// <param name="Range">The part. When its end is its start, the text is put in there.</param>
/// <param name="Text">What takes its place. Its line ends become the ones of the file.</param>
public sealed record ReplaceText(string FileName, TextRange Range, string Text) : ScriptChange(FileName)
{
	/// <summary>
	/// Gets the number of the text that the places were found in (<see cref="ScriptText.Revision"/>). The edit is refused when the user has typed since. Leave it out only when the places are right
	/// for any text.
	/// </summary>
	public long? ExpectedRevision { get; init; }
}

/// <summary>
/// Gives a file another text. The caret and the bookmarks stay where the text is the same.
/// </summary>
/// <param name="FileName">The file: its full path, or a path that starts at the script folder.</param>
/// <param name="Text">The whole text. Its line ends become the ones of the file.</param>
public sealed record SetText(string FileName, string Text) : ScriptChange(FileName)
{
	/// <summary>
	/// Gets the number of the text that the new one was made from (<see cref="ScriptText.Revision"/>). The edit is refused when the user has typed since. Leave it out only when what was there does not
	/// matter.
	/// </summary>
	public long? ExpectedRevision { get; init; }
}

/// <summary>
/// Makes a script file, with the folders above it that are missing.
/// </summary>
/// <param name="FileName">The new file: its full path, or a path that starts at the script folder.</param>
/// <param name="Text">Its text.</param>
public sealed record CreateScript(string FileName, string Text) : ScriptChange(FileName);

/// <summary>
/// Renames a script file or moves it inside of the script folder. A tab that shows it follows. The lines of other scripts that name the file are changes of their own.
/// </summary>
/// <param name="FileName">The file: its full path, or a path that starts at the script folder.</param>
/// <param name="NewFileName">Its new path, in the same forms.</param>
public sealed record RenameScript(string FileName, string NewFileName) : ScriptChange(FileName);
