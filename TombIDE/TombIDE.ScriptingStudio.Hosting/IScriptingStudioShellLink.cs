namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// A place in a document of the studio, as the studio reports it to its host and as the host hands it back: the file, the one-based line, and a token that only the studio understands.
/// </summary>
/// <param name="Document">The full path of the document.</param>
/// <param name="Line">The one-based line, as it was when the place was reported.</param>
/// <param name="Token">
/// What the studio keeps to find the place again after edits (an anchor in the text), or <see langword="null"/>. The host keeps it and gives it back; it never looks inside.
/// </param>
public sealed record StudioPlace(string Document, int Line, object? Token = null);

/// <summary>
/// What a host that has a quick pick and a navigation history of its own gives the studio (the TombIDE shell). A studio that has no such link is standalone: it shows its own palette popup, its
/// own command center box and its own Back and Forward.
/// </summary>
public interface IScriptingStudioShellLink
{
	/// <summary>
	/// Opens the quick pick of the host. The studio asks for it when one of its palette commands runs (go to file, show all commands, go to line, symbols in the editor, symbols in the project).
	/// </summary>
	/// <param name="text">The text to start with: the prefix of the mode, and the query after it.</param>
	void OpenQuickPick(string text);

	/// <summary>
	/// Reports a place that the user came to in a document of the studio: a tab switch, a go to (a definition, a search result, a bookmark, a symbol) or a jump of more than a few lines.
	/// </summary>
	/// <param name="place">The place.</param>
	void ReportPlace(StudioPlace place);

	/// <summary>
	/// Asks the host whether a build of the script may start. The host refuses it while an operation of its own works in the folders of the project (a release is packed, the engine is replaced), because
	/// a build writes into the same folders, and tells the user what runs.
	/// </summary>
	/// <returns><see langword="null"/> when the build may start; otherwise, what the host told the user.</returns>
	string? RefuseBuild();
}

/// <summary>
/// A token of a <see cref="StudioPlace"/> that can tell the line that the place is at now, so that a host can show where an entry of its history leads after edits moved the place.
/// </summary>
public interface IStudioPlaceToken
{
	/// <summary>Gets the one-based line that the place is at now, or the last line that it had when the document is closed.</summary>
	int CurrentLine { get; }
}
