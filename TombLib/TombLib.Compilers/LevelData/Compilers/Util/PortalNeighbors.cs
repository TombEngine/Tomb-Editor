#nullable enable

namespace TombLib.LevelData.Compilers.Util;

/// <summary>Finds the rooms on the other side of portals as the game has them, where a flip map can swap them.</summary>
internal static class PortalNeighbors
{
    /// <summary>
    /// Gets the room that is behind a portal while the room of the portal is in the game. A portal names the base room behind it
    /// (<see cref="PortalInstance.AdjoiningRoom"/>), but a flip room is seen together with the flip rooms of its own group, or with all of them where the
    /// engine flips every group at once.
    /// </summary>
    /// <param name="portal">The portal, in a room of the level.</param>
    public static Room RoomBehind(PortalInstance portal)
    {
        Room room = portal.Room;
        Room behind = portal.AdjoiningRoom;

        if (!room.IsAlternate || behind.AlternateRoom is not { } flipRoom)
            return behind;

        LevelSettings settings = room.Level.Settings;
        bool flipsTogether = flipRoom.AlternateGroup == room.AlternateGroup || settings.Engine.Rooms.MaxFlipGroup(settings) == 0;

        return flipsTogether ? flipRoom : behind;
    }
}
