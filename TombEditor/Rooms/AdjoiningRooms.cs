#nullable enable

using System.Threading.Tasks;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Rooms;

/// <summary>Makes a room at a side of a room, connected by a portal, as one structure step of the undo history.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selectionService">The selection of the user, which moves to the new room.</param>
/// <param name="settings">The settings, which say whether the new room gets a grid and a name with its place.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
/// <param name="newRooms">Gives the walls of a new room a grid.</param>
public sealed class AdjoiningRooms(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selectionService,
    ISettings settings,
    RoomRebuild roomRebuild,
    NewRooms newRooms)
{
    /// <summary>Makes the room. It takes the light and the flags of the room that it is at.</summary>
    /// <param name="room">The room.</param>
    /// <param name="selection">The sectors that the new room is at, or no sectors for the whole room.</param>
    /// <param name="direction">The side of the room.</param>
    /// <param name="grid">Whether the walls of the new room get a grid when the settings say that a new room has one.</param>
    /// <param name="depth">How far the new room reaches from the room: in sectors at a wall, in world units above and below.</param>
    /// <param name="select">Whether to select the new room when the room or its flip room is selected.</param>
    /// <param name="flattenArea">Whether to flatten the ceiling or the floor of the room at a room above or below.</param>
    /// <returns>The new room.</returns>
    /// <exception cref="CommandRefusedException">
    /// The selection is invalid, is no rectangle, is inside the border walls, holds a portal already or does not touch the wall of the side; or the level has no free room slot.
    /// </exception>
    public Room Make(Room room, SectorSelection selection, PortalDirection direction, bool grid, int depth, bool select = true, bool flattenArea = false)
    {
        SectorSelection inside = Check(room, selection, direction);

        using var undo = new RoomStructureUndoInstance(history, [room]);

        var plan = AdjoiningRoomPlan.At(room, selection.Bounds, inside, direction, depth);

        if (flattenArea && direction is PortalDirection.Floor or PortalDirection.Ceiling)
            SurfaceHeightEdits.Flatten(room, inside.Bounds, null, direction == PortalDirection.Ceiling, false);

        Room newRoom = MakeRoom(room, plan, direction);

        if (grid && settings.Get(GeneralSettings.GridNewRoom) && plan.WallArea.Size.X > 0 && plan.WallArea.Size.Y > 0)
            newRooms.GridWalls(newRoom, plan.WallArea);

        document.AnnounceRoomListChange();

        // The new portal is in the flip room too, so its geometry changes as well.
        Parallel.Invoke(
            () => roomRebuild.Rebuild(newRoom),
            () => roomRebuild.Rebuild(room),
            () =>
            {
                if (room.AlternateOpposite is { } flipRoom)
                    roomRebuild.Rebuild(flipRoom);
            });

        foreach (Room version in room.Versions)
            document.AnnounceRoomGeometryChange(version);

        if (select && (selectionService.Room == room || selectionService.Room == room.AlternateOpposite))
        {
            selectionService.SelectRooms([newRoom]);
        }
        else
        {
            document.AnnounceRoomSectorPropertiesChange(room);
            document.AnnounceRoomSectorPropertiesChange(newRoom);
        }

        undo.Push();

        return newRoom;
    }

    // Refuses what no room can be made at, before anything changes, and gives the sectors that the portal can be over.
    private SectorSelection Check(Room room, SectorSelection selection, PortalDirection direction)
    {
        if (!selection.Empty && !selection.Valid)
            throw new CommandRefusedException("Selection is invalid. Can't create new room.", PopupType.Error);

        if (!selection.Empty)
            RectangularRegion.Require(selection.Region, "Creating an adjoining room");

        SectorSelection chosen = selection.Empty ? new SectorSelection { Region = room.LocalArea } : selection;
        SectorSelection inside = chosen.ClampToRoom(room, PortalInstance.GetDirection(direction))
            ?? throw new CommandRefusedException("Can't create adjoining room. \nSelection is inside border walls.", PopupType.Error);

        if (room.IsAnyPortal(direction, inside.Bounds))
            throw new CommandRefusedException("Can't create adjoining room. \nSelection contains existing portals.", PopupType.Error);

        if (!AdjoiningRoomPlan.TouchesWall(room, inside.Bounds, direction))
            throw new CommandRefusedException("Can't create horizontally adjoining room. \nSelect room border to attach it.", PopupType.Error);

        FreeRoomSlots.Require(session.Level, 1);

        return inside;
    }

    private Room MakeRoom(Room room, AdjoiningRoomPlan plan, PortalDirection direction)
    {
        Level level = session.Level;
        var newRoom = new Room(level, plan.Size.X, plan.Size.Y, level.Settings.DefaultAmbientLight, "", plan.Height);
        int slot = level.AssignRoomToFree(newRoom);

        newRoom.Position = plan.Position;
        newRoom.AddObject(level, new PortalInstance(plan.PortalArea, PortalInstance.GetOppositeDirection(direction), room));
        newRoom.Name = "Room " + slot;

        newRoom.Properties.AmbientLight = room.Properties.AmbientLight;
        newRoom.Properties.Type = room.Properties.Type;
        newRoom.Properties.TypeStrength = room.Properties.TypeStrength;
        newRoom.Properties.FlagCold = room.Properties.FlagCold;
        newRoom.Properties.FlagDamage = room.Properties.FlagDamage;
        newRoom.Properties.FlagOutside = room.Properties.FlagOutside;
        newRoom.Properties.FlagHorizon = room.Properties.FlagHorizon;

        if (settings.Get(InterfaceSettings.GenerateRoomDescriptions))
            newRoom.Name += " (dug " + plan.Place + ")";

        return newRoom;
    }
}
