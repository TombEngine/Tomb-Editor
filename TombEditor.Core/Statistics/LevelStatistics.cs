using TombLib.LevelData.Analysis.Statistics;

namespace TombEditor.Statistics;

/// <summary>
/// The statistics of a level as the statistics bar shows them: the rooms, the objects of the level and of the selected room, the geometry of the selected room and
/// what the last compile of the level made. An immutable value: a change of the statistics replaces it.
/// </summary>
/// <param name="RoomCount">The rooms of the level.</param>
/// <param name="LevelObjects">The objects of every room of the level.</param>
/// <param name="RoomObjects">The objects of the selected room.</param>
/// <param name="RoomVertices">The vertices that the level compiler makes of the selected room.</param>
/// <param name="RoomFaces">The faces that the level compiler makes of the selected room.</param>
/// <param name="Compiled">What the last compile of the level made, or <see langword="null"/> when the level was not compiled since it was opened.</param>
public sealed record LevelStatistics(
    int RoomCount,
    ObjectCounts LevelObjects,
    ObjectCounts RoomObjects,
    int RoomVertices,
    int RoomFaces,
    CompiledLevelCounts? Compiled)
{
    /// <summary>Gets the statistics of a level that was not counted yet: nothing counted and no compile.</summary>
    public static LevelStatistics Empty { get; } = new(0, ObjectCounts.None, ObjectCounts.None, 0, 0, null);
}
