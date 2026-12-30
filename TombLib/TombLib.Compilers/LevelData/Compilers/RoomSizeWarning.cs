using TombLib.Utils;

namespace TombLib.LevelData.Compilers;

/// <summary>The warning about a room that is too large for the engine.</summary>
internal static class RoomSizeWarning
{
    /// <summary>Warns about a room with more sectors on a side than the engine takes.</summary>
    /// <param name="room">The room.</param>
    /// <param name="maxDimensions">The number of sectors that the engine takes on a side.</param>
    /// <param name="engine">The name of the engine.</param>
    /// <param name="progressReporter">Takes the warning.</param>
    public static void Report(Room room, int maxDimensions, string engine, IProgressReporter progressReporter)
    {
        if (room.NumXSectors > maxDimensions || room.NumZSectors > maxDimensions)
        {
            progressReporter.ReportWarn("Room '" + room + "' has " + room.NumXSectors + " by " + room.NumZSectors + " sectors, but " + engine + " has room for " + maxDimensions +
                " on a side, the border walls included. In the game its far walls turn up on the wrong side of the room. Make the room smaller or split it.");
        }
    }
}
