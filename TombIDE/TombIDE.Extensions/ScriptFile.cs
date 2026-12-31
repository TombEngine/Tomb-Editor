using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Extensions;

/// <summary>
/// A script file of an open project, as it was when the extension asked for it.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="FileName">The full path of the file.</param>
public sealed record ScriptFile(ProjectId Project, string FileName)
{
	/// <summary>
	/// Gets the language: <c>irisScript</c>, <c>gameFlow</c>, <c>lua</c>, <c>trx</c> or <c>plainText</c>. A later version of TombIDE can have more of them.
	/// </summary>
	public required string Language { get; init; }

	/// <summary>Gets a value indicating whether a tab of the script editor shows the file.</summary>
	public bool IsOpen { get; init; }

	/// <summary>Gets a value indicating whether the user has typed something in the file that is not saved.</summary>
	public bool HasUnsavedChanges { get; init; }

	/// <summary>Gets a value indicating whether TombIDE does not let the file be changed, such as one that belongs to the engine.</summary>
	public bool IsReadOnly { get; init; }
}

/// <summary>
/// The text of a script file, with what the user has typed and not saved.
/// </summary>
/// <param name="File">The file.</param>
/// <param name="Text">The text.</param>
/// <param name="Revision">
/// A number of the text, which an edit can name so that it is made only while the text is the same (<see cref="ReplaceText.ExpectedRevision"/>). The same text has the same number; compare numbers only to
/// see whether they are equal.
/// </param>
public sealed record ScriptText(ScriptFile File, string Text, long Revision);

/// <summary>
/// The script file that the user works in.
/// </summary>
/// <param name="File">The file.</param>
/// <param name="Selection">What is selected; <see cref="TextRange.End"/> equals <see cref="TextRange.Start"/> when there is only the caret. It is <see langword="null"/> while the file is shown as a table.</param>
public sealed record ActiveScript(ScriptFile File, TextRange? Selection)
{
	/// <summary>
	/// Gets the place of the caret, which is at the start or at the end of a selection, wherever the user ended it. It is <see langword="null"/> while the file is shown as a table.
	/// </summary>
	public TextPlace? Caret { get; init; }

	/// <summary>
	/// Gets the lines that the editor shows, or <see langword="null"/> while it is not on the screen, such as when another page is in front, and while the file is shown as a table. Lines that are folded
	/// away between them count too. The user scrolls without an event, so ask for them when they are needed.
	/// </summary>
	[Experimental(ExperimentalTypes.Projects)]
	public LineRange? VisibleLines { get; init; }
}
