#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Objects;

/// <summary>Puts objects with a position into a room, on the floor of a sector, with the ids that new objects get.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="lighting">Lights the rooms of changed lights again.</param>
public sealed class ObjectPlacing(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    ILevelLighting lighting)
{
    /// <summary>Puts one object into a room. The caller records it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector, or a place between sectors.</param>
    /// <param name="instance">The object.</param>
    /// <param name="relight">Whether the room of a light is relit.</param>
    /// <param name="select">Whether the object is selected.</param>
    public void Place(Room room, Vector2 sector, PositionBasedObjectInstance instance, bool relight = true, bool select = true)
    {
        instance.Position = room.GetFloorMidpointPosition(sector.X, sector.Y);
        room.AddObject(session.Level, instance);

        if (relight)
            lighting.UpdateRooms(LitRooms.Of(instance));

        NewObjectIds.Give(session.Level, [instance]);
        document.AnnounceObjectChange(instance, ObjectChangeType.Add);

        if (select)
            selection.SelectObject(instance);
    }

    /// <summary>Puts the objects of a group into a room, as an undo step. They keep their places in the group.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector, or a place between sectors, for the middle of the group.</param>
    /// <param name="group">The group.</param>
    /// <param name="select">Whether the group is selected.</param>
    public void PlaceGroup(Room room, Vector2 sector, ObjectGroup group, bool select = true)
    {
        group.Position = room.GetFloorMidpointPosition(sector.X, sector.Y);
        group.SetRoom(room);

        List<UndoRedoInstance> additions = [];

        foreach (PositionBasedObjectInstance member in group)
        {
            room.AddObject(session.Level, member);
            NewObjectIds.Give(session.Level, [member]);
            additions.Add(new AddRemoveObjectUndoInstance(history, member, true));
        }

        // The views know the objects before the selection names them.
        document.AnnounceObjectChange((ObjectInstance)group, ObjectChangeType.Add);
        history.Push(additions);

        if (select)
            selection.SelectObject(group);

        lighting.UpdateRooms(LitRooms.Of(group));
    }
}
