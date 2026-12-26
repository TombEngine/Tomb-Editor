using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Tests.Undo;

/// <summary>What several undo tests put into the level.</summary>
internal static partial class UndoTestSupport
{
    /// <summary>
    /// Adds a room under the first room of the level, joins them with a floor portal and selects the portal.
    /// </summary>
    public static PortalInstance CreateSelectedPortal(Workspace workspace)
    {
        var level = workspace.Level;
        var room = level.Rooms[0];
        var below = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 1")
        {
            Position = new VectorInt3(0, -Room.DefaultHeight / Level.FullClickHeight, 0)
        };

        level.Rooms[1] = below;

        var portal = new PortalInstance(new RectangleInt2(2, 2, 5, 5), PortalDirection.Floor, below);
        room.AddObject(level, portal);
        workspace.Selection.SelectObject(portal);

        return portal;
    }

    /// <summary>
    /// An owner for actions that take one but never show a window.
    /// </summary>
    public static IWindowOwner Owner { get; } = new FakeWindowOwner();

    private sealed class FakeWindowOwner : IWindowOwner
    {
        public nint Handle => 0;
    }
}
