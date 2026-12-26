#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Splits a portal, a trigger or a ghost block at the border of an area of sectors.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="settings">Gives the options of the user.</param>
public sealed class SectorObjectSplit(LevelSession session, EditorUndoManager history, ILevelDocument document, ISelectionService selection, IModeService modes, ISettings settings)
{
    /// <summary>Splits a sector based object at the border of an area that an agent gave: the area is checked against the room of the object first.</summary>
    /// <param name="target">The object.</param>
    /// <param name="area">The area, in the sectors of the room of the object.</param>
    /// <returns>The new object: the piece inside the area.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The area is empty or not inside the room.</exception>
    public SectorBasedObjectInstance Split(SectorBasedObjectInstance target, SectorRect area)
    {
        Room room = target.Room ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);

        return Split(target, area.ToArea(RoomLookup.GetSlot(session.Level, room), room));
    }

    /// <summary>Splits a sector based object at the border of an area: the part inside the area becomes an object of its own.</summary>
    /// <param name="target">The object.</param>
    /// <param name="area">The area, in the sectors of the room of the object.</param>
    /// <returns>The new object: the piece inside the area.</returns>
    public SectorBasedObjectInstance Split(SectorBasedObjectInstance target, RectangleInt2 area)
    {
        Room room = target.Room ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);

        if (!target.Area.Intersects(area))
            throw new CommandRefusedException("Object and sectors don't intersect. No operation performed", PopupType.Info);

        bool wasSelected = selection.Object == target;
        using var undo = new RoomStructureUndoInstance(history, [room]);

        // Figure out where the trigger was placed.
        SectorTriggerPlaces? triggerPlaces = target is TriggerInstance trigger ? SectorTriggerPlaces.Of(room, trigger) : null;

        // Handle both base room and alternated room.
        var newObjects = new List<ObjectInstance>();
        SectorBasedObjectInstance? newObject = null;

        void HandleRoomVersion(Room roomVersion, SectorBasedObjectInstance objectVersion)
        {
            // Remove the object.
            roomVersion.RemoveObjectAndSingularPortal(session.Level, objectVersion);
            document.AnnounceObjectChange(objectVersion, ObjectChangeType.Remove, roomVersion);

            // Add it again in smaller pieces.
            foreach (SectorBasedObjectInstance splitInstance in objectVersion.SplitIntoRectangles(pos => !area.Contains(pos), new VectorInt2()))
                newObjects.Add(roomVersion.AddObjectAndSingularPortal(session.Level, splitInstance));

            newObject = objectVersion.Clone(objectVersion.Area.Intersect(area));
            newObjects.Add(roomVersion.AddObjectAndSingularPortal(session.Level, newObject));
        }

        if (target is PortalInstance portal && room.Alternated)
            HandleRoomVersion(room.AlternateOpposite, portal.FindAlternatePortal(room.AlternateOpposite));

        HandleRoomVersion(room, target);

        // Handle special objects.
        if (target is PortalInstance splitPortal)
        {
            var relevantRooms = new HashSet<Room> { room, splitPortal.AdjoiningRoom };

            Room.FixupNeighborPortals(session.Level, [room], [room], ref relevantRooms);

            Parallel.ForEach(relevantRooms, relevantRoom => relevantRoom.Rebuild(modes.ShouldRelight(), settings.Get(ViewportSettings.HighQualityLightPreview)));

            foreach (Room relevantRoom in relevantRooms)
                document.AnnounceRoomPropertiesChange(relevantRoom);
        }
        else
        {
            // Make sure that the trigger is in the same place in the trigger list. We don't want to change the order.
            triggerPlaces?.Restore();
        }

        // Update.
        document.AnnounceRoomSectorPropertiesChange(room);

        if (room.AlternateOpposite is not null)
            document.AnnounceRoomSectorPropertiesChange(room.AlternateOpposite);

        document.AnnounceObjectChange(newObjects, ObjectChangeType.Add);

        if (wasSelected)
            selection.SelectObject(newObject);

        undo.Push();

        return newObject ?? throw new InvalidOperationException("The split made no new object.");
    }
}
