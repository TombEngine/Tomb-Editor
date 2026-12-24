#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>The portals between rooms: a portal is made as one structure step of the undo history, and its opacity and its mirror are properties of the portal.</summary>
/// <param name="editor">The editor whose level holds the rooms.</param>
public sealed class RoomPortals(Editor editor)
{
    private readonly RoomRebuild _roomRebuild = new(editor);

    /// <summary>
    /// Makes a portal over an area of a room, also in the flip rooms of both rooms. A wall under the portal loses its extra splits, which would cover the other room.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors of the portal.</param>
    /// <param name="direction">The side of the room that the portal is at.</param>
    /// <param name="destination">The room behind the portal.</param>
    /// <param name="resetSelection">Whether to end the action of the user and to select no sectors and no object, as the commands of the user do; the agent leaves them alone.</param>
    public void Create(Room room, RectangleInt2 area, PortalDirection direction, Room destination, bool resetSelection = true)
    {
        using var undo = new RoomStructureUndoInstance(editor.UndoManager, [room, destination]);

        PortalInstance[] portals = [.. room.AddObject(editor.Level, new PortalInstance(area, direction, destination)).Cast<PortalInstance>()];

        if (direction is not (PortalDirection.Floor or PortalDirection.Ceiling))
            ClearSplits(room, area);

        foreach (Room portalRoom in portals.Select(static portal => portal.Room).Distinct())
            _roomRebuild.Rebuild(portalRoom);

        foreach (PortalInstance portal in portals)
            editor.ObjectChange(portal, ObjectChangeType.Add);

        if (resetSelection)
        {
            editor.Action = null;
            editor.SelectedSectors = SectorSelection.None;
            editor.SelectedObject = null;
            editor.SelectedRooms = [editor.SelectedRoom];
        }

        editor.RoomSectorPropertiesChange(room);
        editor.RoomSectorPropertiesChange(destination);

        undo.Push();
    }

    /// <summary>Sets the opacity of a portal. Setting the opacity that the portal has is no undo step.</summary>
    /// <param name="portal">The portal.</param>
    /// <param name="opacity">The opacity.</param>
    public void SetOpacity(PortalInstance portal, PortalOpacity opacity)
    {
        if (portal.Opacity != opacity)
            editor.UndoManager.PushPortalPropertiesChanged(portal);

        portal.Opacity = opacity;
        _roomRebuild.Rebuild(portal.Room);
        editor.RoomGeometryChange(portal.Room);
        editor.ObjectChange(portal, ObjectChangeType.Change);
    }

    /// <summary>Makes a portal a classic mirror, or a portal without an effect when it is one.</summary>
    /// <param name="portal">The portal.</param>
    public void ToggleClassicMirror(PortalInstance portal)
    {
        editor.UndoManager.PushPortalPropertiesChanged(portal);

        portal.Effect = portal.Effect == PortalEffectType.ClassicMirror ? PortalEffectType.None : PortalEffectType.ClassicMirror;
        editor.ObjectChange(portal, ObjectChangeType.Change);
    }

    private static void ClearSplits(Room room, RectangleInt2 area)
    {
        for (int z = area.Y0; z <= area.Y1; z++)
        {
            for (int x = area.X0; x <= area.X1; x++)
            {
                if (room.GetSectorTry(x, z) is not { } sector)
                    continue;

                sector.ExtraFloorSplits.Clear();
                sector.ExtraCeilingSplits.Clear();
            }
        }
    }
}
