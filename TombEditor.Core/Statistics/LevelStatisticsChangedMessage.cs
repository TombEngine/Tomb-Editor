namespace TombEditor.Statistics;

/// <summary>
/// Sent on the messenger of the program, on the thread that asked for the count, after the statistics of the level of the current session were counted again. It is sent
/// when the statistics changed, and after every count of the selected room alone and every count that follows a compile, even when they stayed the same. A session
/// whose level was closed sends nothing more.
/// </summary>
/// <param name="Previous">The statistics before the count.</param>
/// <param name="Current">The statistics after the count.</param>
public sealed record LevelStatisticsChangedMessage(LevelStatistics Previous, LevelStatistics Current);
