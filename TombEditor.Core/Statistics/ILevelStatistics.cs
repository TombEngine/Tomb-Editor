using TombLib.LevelData;

namespace TombEditor.Statistics;

/// <summary>
/// The statistics of the level of one level session (<see cref="LevelStatistics"/>), counted on a thread of the pool from what the level holds when a count is asked
/// for, and announced by <see cref="LevelStatisticsChangedMessage"/>.
/// </summary>
/// <remarks>
/// Nothing is counted while the statistics bar is hidden (<c>LayoutState.ShowStats</c>); the next request after it is shown counts again. A request made while a
/// count runs is merged with the other requests made meanwhile and runs once that count ended. The statistics count again by themselves when the session starts and
/// when the selected rooms change.
/// </remarks>
public interface ILevelStatistics
{
    /// <summary>Gets the statistics of the last count; <see cref="LevelStatistics.Empty"/> until the first count ended.</summary>
    LevelStatistics Current { get; }

    /// <summary>Counts the whole level again: its content, its rooms or its game version changed.</summary>
    void Recount();

    /// <summary>Counts the geometry of the selected room again, when the room that changed is the selected room; the other statistics stay as they are.</summary>
    /// <param name="room">The room whose geometry, textures or properties changed.</param>
    void RecountRoom(Room room);

    /// <summary>Takes what a compile of the level made and counts the whole level again.</summary>
    /// <param name="counts">What the compile made.</param>
    void CompilationCompleted(CompiledLevelCounts counts);
}
