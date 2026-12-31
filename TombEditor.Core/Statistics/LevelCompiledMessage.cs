namespace TombEditor.Statistics;

/// <summary>
/// Sent by the statistics of the level (<see cref="ILevelStatistics.CompilationCompleted"/>) after the level was compiled, once they took what the compile made.
/// </summary>
/// <param name="Counts">What the compile made that counts against the limits of the engines.</param>
public sealed record LevelCompiledMessage(CompiledLevelCounts Counts);
