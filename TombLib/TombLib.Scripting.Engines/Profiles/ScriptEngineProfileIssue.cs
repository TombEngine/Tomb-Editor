namespace TombLib.Scripting.Engines.Profiles;

/// <summary>
/// A problem found while reading an engine profile file.
/// </summary>
/// <param name="Path">
/// Where the problem is, as a path into the JSON document such as <c>languages[1].rootFolder</c>, or <c>(file)</c> for the file itself.
/// </param>
/// <param name="Message">What is wrong.</param>
public sealed record ScriptEngineProfileIssue(string Path, string Message)
{
	/// <inheritdoc/>
	public override string ToString() => $"{Path}: {Message}";
}
