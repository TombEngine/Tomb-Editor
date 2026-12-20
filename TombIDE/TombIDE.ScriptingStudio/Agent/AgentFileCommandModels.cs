using System.Collections.Generic;
using System.ComponentModel;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>One replacement of <c>editor.applyChange</c>.</summary>
/// <param name="Path">The file.</param>
/// <param name="OldText">The text to find.</param>
/// <param name="NewText">The text that takes its place.</param>
internal sealed record AppliedEdit(
	[property: Description("The file to change: a path relative to the script folder, or a full path inside it. The file may be open or not. Entries whose name starts with a dot are not written.")] string Path,
	[property: Description("The exact text to find, with enough of its surroundings to occur exactly once in the file at that point. It must not be empty.")] string OldText,
	[property: Description("The text that takes its place. Empty deletes the old text.")] string NewText);

/// <summary>The arguments of <c>editor.applyChange</c>.</summary>
/// <param name="Edits">The replacements.</param>
internal sealed record ApplyChangeArguments(
	[property: Description("The replacements, the same as for editor.proposeChange. Several may name one file, and each finds its text in the result of the ones before it.")]
	IReadOnlyList<AppliedEdit> Edits);

/// <summary>The arguments of <c>files.write</c>.</summary>
/// <param name="Path">The file.</param>
/// <param name="Text">The whole new text.</param>
internal sealed record WriteFileArguments(
	[property: Description("The file to write: a path relative to the script folder, or a full path inside it. It must exist; create a new one with files.create. Entries whose name starts with a dot are not written.")] string Path,
	[property: Description("The whole new text of the file. Its line terminators become those the file has now.")] string Text);

/// <summary>The arguments of <c>files.create</c>.</summary>
/// <param name="Path">The new file.</param>
/// <param name="Text">The text of the new file.</param>
internal sealed record CreateFileArguments(
	[property: Description("The new file: a path relative to the script folder, such as Levels/Moss_Garden.lua. Missing folders are created. The file must not exist yet, and no name in the path may start with a dot.")] string Path,
	[property: Description("The text of the new file. Empty by default. Its line terminators become CRLF, as for a new file of the studio.")] string? Text = null);

/// <summary>The arguments of <c>files.rename</c>.</summary>
/// <param name="Path">The file.</param>
/// <param name="NewPath">The new path.</param>
internal sealed record RenameFileArguments(
	[property: Description("The file to rename or move: a path relative to the script folder, or a full path inside it.")] string Path,
	[property: Description("The new path, relative to the script folder (not to the folder of the file), such as Levels/Old_Mill.lua. Missing folders are created. It must not exist yet, and no name in either path may start with a dot.")] string NewPath);

/// <summary>The arguments of <c>files.list</c>.</summary>
/// <param name="Include">The globs of the files to list.</param>
/// <param name="Offset">The number of files to skip.</param>
internal sealed record ListFilesArguments(
	[property: Description("Globs of the files to list, relative to the script folder, such as **/*.lua. Empty lists every file.")] string[]? Include = null,
	[property: Description("The number of files to skip, for the next page of a list that said hasMore. 0 by default.")] int Offset = 0);

/// <summary>One region of a file that a write changed.</summary>
/// <param name="Line">The first line of the region in the text before the write.</param>
/// <param name="RemovedLines">The number of lines that the write removed there.</param>
/// <param name="AddedLines">The number of lines that the write added there.</param>
internal sealed record WrittenHunk(
	[property: Description("The first line of the region in the text before the write, counted from 0; for an insertion, the line before which the text came.")] int Line,
	[property: Description("The number of lines that the write removed there.")] int RemovedLines,
	[property: Description("The number of lines that the write added there.")] int AddedLines);

/// <summary>What a write left in one file.</summary>
/// <param name="Path">The path of the file.</param>
/// <param name="Changed">Whether the write changed the text.</param>
/// <param name="IsSaved">Whether the file on the disk holds the text.</param>
/// <param name="Version">The version of the text in the editor.</param>
/// <param name="Fingerprint">The fingerprint of the text after the write.</param>
/// <param name="LineCount">The number of lines of the text after the write.</param>
/// <param name="Hunks">The regions that changed.</param>
internal sealed record WrittenFile(
	[property: Description("The path of the file, relative to the script folder.")] string Path,
	[property: Description("Whether the write changed the text; a write that gives the file the text it has changes nothing.")] bool Changed,
	[property: Description("Whether the file on the disk holds the text. False when the user had unsaved text in the file: the change joined it and stays unsaved until the user saves.")] bool IsSaved,
	[property: Description("The version of the text in the editor, or nothing when no tab shows the file. script.check answers Analysis Current for a file once its problems describe this version.")] long? Version,
	[property: Description("A fingerprint of the whole text after the write (16 hexadecimal digits); it changes with any change of the text.")] string Fingerprint,
	[property: Description("The number of lines of the text after the write.")] int LineCount,
	[property: Description("The regions that changed, in the order of the file.")] IReadOnlyList<WrittenHunk> Hunks);

/// <summary>The answer of <c>editor.applyChange</c> and <c>files.write</c>.</summary>
/// <param name="Files">What the write left in each file.</param>
/// <param name="UndoStep">The name of the undo step.</param>
/// <param name="Message">A sentence that says what happened.</param>
internal sealed record WriteResult(
	[property: Description("What the write left in each file it names.")] IReadOnlyList<WrittenFile> Files,
	[property: Description("The name of the undo step that takes the whole write back (Undo in the studio), or nothing when nothing changed.")] string? UndoStep,
	[property: Description("A sentence that says what happened.")] string Message);

/// <summary>The answer of <c>files.create</c>.</summary>
/// <param name="File">The new file.</param>
/// <param name="UndoStep">The name of the undo step.</param>
internal sealed record CreateFileResult(
	[property: Description("The new file.")] WrittenFile File,
	[property: Description("The name of the undo step that takes the new file back (Undo in the studio deletes it again).")] string UndoStep);

/// <summary>The answer of <c>files.rename</c>.</summary>
/// <param name="OldPath">The path the file had.</param>
/// <param name="NewPath">The path the file has now.</param>
/// <param name="UndoStep">The name of the undo step.</param>
internal sealed record RenameFileResult(
	[property: Description("The path the file had, relative to the script folder.")] string OldPath,
	[property: Description("The path the file has now, relative to the script folder. Its tabs follow it.")] string NewPath,
	[property: Description("The name of the undo step that takes the rename back.")] string UndoStep);

/// <summary>One file of <c>files.list</c>.</summary>
/// <param name="Path">The path.</param>
/// <param name="Bytes">The size of the file.</param>
/// <param name="IsOpen">Whether a tab shows the file.</param>
/// <param name="IsModified">Whether the open document has unsaved text.</param>
/// <param name="IsReadOnly">Whether the file is in a library folder.</param>
/// <param name="IsRequired">Whether the engine needs the file under its name.</param>
internal sealed record ListedFile(
	[property: Description("The path, relative to the script folder.")] string Path,
	[property: Description("The size of the file on the disk, in bytes.")] long Bytes,
	[property: Description("Whether a tab of the studio shows the file.")] bool IsOpen,
	[property: Description("Whether the open document has unsaved text.")] bool IsModified,
	[property: Description("Whether the file is in a library folder of the language (the API stubs, read with api.read), which no command writes.")] bool IsReadOnly,
	[property: Description("Whether the engine needs the file under its name, so files.rename refuses it.")] bool IsRequired);

/// <summary>The answer of <c>files.list</c>.</summary>
/// <param name="ScriptFolder">The full path of the script folder.</param>
/// <param name="Files">The files of the page.</param>
/// <param name="Total">The number of files that the globs match.</param>
/// <param name="HasMore">Whether more files follow the page.</param>
internal sealed record ListFilesResult(
	[property: Description("The full path of the script folder, which the relative paths start at.")] string ScriptFolder,
	[property: Description("The files of this page, ordered by path.")] IReadOnlyList<ListedFile> Files,
	[property: Description("The number of files that the globs match.")] int Total,
	[property: Description("Whether more files follow this page; ask again with offset set to the number of files read so far.")] bool HasMore);
