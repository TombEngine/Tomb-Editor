namespace TombEditor.Statistics;

/// <summary>
/// Sent on the messenger of the editor after the level of the current session was compiled, on the thread of the editor and before the subscribers of the legacy event of the
/// compile hear of it.
/// </summary>
/// <param name="Counts">What the compile made that counts against the limits of the engines.</param>
public sealed record LevelCompiledMessage(CompiledLevelCounts Counts);
