namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// Which problems the list shows (plan T20): the documents it covers.
/// </summary>
internal enum ProblemScope
{
	/// <summary>The problems of the active document.</summary>
	CurrentDocument = 0,

	/// <summary>The problems of every document that a tab shows.</summary>
	OpenDocuments = 1,

	/// <summary>The problems of the whole project, open files or not.</summary>
	EntireProject = 2
}

/// <summary>
/// The choices of the Problems list of a project, in <c>.tide\state\problems.json</c> (plan T20, T46).
/// </summary>
/// <param name="Version">The version of the form; a file of another version is read as no state, and the next save replaces it.</param>
/// <param name="Scope">The documents the list covers.</param>
/// <param name="ShowErrors">Whether errors are listed.</param>
/// <param name="ShowWarnings">Whether warnings are listed.</param>
/// <param name="ShowMessages">Whether messages (information and hints) are listed.</param>
/// <param name="Source">The source the list is limited to, or an empty text for all sources.</param>
/// <param name="Text">The text a problem must contain (in its description, source or file).</param>
/// <param name="GroupByFile">Whether the rows are grouped by file.</param>
internal sealed record ProblemsState(int Version, ProblemScope Scope, bool ShowErrors, bool ShowWarnings, bool ShowMessages, string Source, string Text, bool GroupByFile)
{
	/// <summary>The version that this build writes and reads.</summary>
	public const int CurrentVersion = 1;

	/// <summary>The name of the file in <c>state\</c>.</summary>
	public const string FileName = "problems.json";
}
