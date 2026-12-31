using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Fills the free room slots of a level, so that no command can make another room.
/// </summary>
internal static class RoomSlots
{
    /// <summary>
    /// Fills the free slots of the level of a workspace with small rooms.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="keepFree">The number of free slots (the lowest ones) that stay free.</param>
    public static void Fill(Workspace workspace, int keepFree = 0)
    {
        int free = keepFree;

        for (int slot = 0; slot < workspace.Level.Rooms.Length; slot++)
        {
            if (workspace.Level.Rooms[slot] is not null)
                continue;

            if (free > 0)
            {
                free--;

                continue;
            }

            workspace.Level.Rooms[slot] = new Room(workspace.Level, 3, 3, workspace.Level.Settings.DefaultAmbientLight, "Filler " + slot);
        }
    }
}
