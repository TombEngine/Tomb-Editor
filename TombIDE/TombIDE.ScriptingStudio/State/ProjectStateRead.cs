namespace TombIDE.ScriptingStudio.State;

/// <summary>
/// How a read of a state file ended.
/// </summary>
internal enum ProjectStateReadOutcome
{
	/// <summary>The file was read and decoded.</summary>
	Read,

	/// <summary>There is no file, so the project holds no such state yet.</summary>
	Missing,

	/// <summary>The file exists but its text does not decode: it is damaged or another version wrote it. The next write may replace it.</summary>
	Damaged,

	/// <summary>The file could not be read at all. It may be intact, so nothing is written over it.</summary>
	Unreadable
}

/// <summary>
/// The result of <see cref="ProjectStateService.ReadStateAsync{T}"/>.
/// </summary>
/// <typeparam name="T">The type of the document.</typeparam>
/// <param name="Outcome">How the read ended.</param>
/// <param name="Value">The document when <paramref name="Outcome"/> is <see cref="ProjectStateReadOutcome.Read"/>, otherwise <see langword="null"/>.</param>
internal sealed record ProjectStateRead<T>(ProjectStateReadOutcome Outcome, T? Value)
	where T : class
{
	/// <summary>
	/// Gets a value indicating whether a write may replace the file: it is missing or damaged, but not unreadable.
	/// </summary>
	public bool MayWrite => Outcome != ProjectStateReadOutcome.Unreadable;
}
