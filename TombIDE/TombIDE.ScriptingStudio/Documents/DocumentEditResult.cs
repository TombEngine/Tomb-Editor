namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The result of applying a workspace edit to the documents of the project.
/// </summary>
/// <param name="Succeeded">Whether the whole edit was applied.</param>
/// <param name="ChangedDocuments">How many documents the edit changed (a partly applied edit counts those it reached).</param>
/// <param name="Failure">Why the edit was not applied as asked, or <see langword="null"/> when it was (a declined edit says so).</param>
internal sealed record DocumentEditResult(bool Succeeded, int ChangedDocuments, string? Failure = null)
{
	/// <summary>Gets a value indicating whether a text was no longer the one that the edit names by its version, so nothing was changed.</summary>
	public bool IsOutdated { get; init; }
}
