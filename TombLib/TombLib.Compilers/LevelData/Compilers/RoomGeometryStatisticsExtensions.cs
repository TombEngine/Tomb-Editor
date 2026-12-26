#nullable enable

namespace TombLib.LevelData.Compilers;

/// <summary>Counts the vertices and faces of a room in one step.</summary>
public static class RoomGeometryStatisticsExtensions
{
    /// <summary>Counts the vertices and faces that the classic level compiler would make of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="vertices">The vertices.</param>
    /// <param name="faces">The faces.</param>
    public static void GetGeometryStatistics(this Room room, out int vertices, out int faces)
        => (vertices, faces) = RoomGeometryStatistics.Begin(room).Count();
}
