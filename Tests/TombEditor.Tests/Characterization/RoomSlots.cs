using TombLib.LevelData;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Fills the free room slots of a level, so that no command can make another room.
/// </summary>
internal static class RoomSlots
{
    /// <summary>
    /// Fills the free slots of the level of an editor with small rooms.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <param name="keepFree">The number of free slots (the lowest ones) that stay free.</param>
    public static void Fill(Editor editor, int keepFree = 0)
    {
        int free = keepFree;

        for (int slot = 0; slot < editor.Level.Rooms.Length; slot++)
        {
            if (editor.Level.Rooms[slot] is not null)
                continue;

            if (free > 0)
            {
                free--;

                continue;
            }

            editor.Level.Rooms[slot] = new Room(editor.Level, 3, 3, editor.Level.Settings.DefaultAmbientLight, "Filler " + slot);
        }
    }
}
