#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombEditor.Lighting;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Objects;

/// <summary>Puts objects with a position into a room, on the floor of a sector, with the ids that new objects get.</summary>
/// <param name="editor">The editor.</param>
public sealed class ObjectPlacing(Editor editor)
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
        room.AddObject(editor.Level, instance);

        if (relight)
            editor.UpdateRoomsLighting(LitRooms.Of(instance));

        NewObjectIds.Give(editor.Level, [instance]);
        editor.ObjectChange(instance, ObjectChangeType.Add);

        if (select)
            editor.SelectedObject = instance;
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
            room.AddObject(editor.Level, member);
            NewObjectIds.Give(editor.Level, [member]);
            additions.Add(new AddRemoveObjectUndoInstance(editor.UndoManager, member, true));
        }

        // The views know the objects before the selection names them.
        editor.ObjectChange((ObjectInstance)group, ObjectChangeType.Add);
        editor.UndoManager.Push(additions);

        if (select)
            editor.SelectedObject = group;

        editor.UpdateRoomsLighting(LitRooms.Of(group));
    }
}
