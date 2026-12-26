#nullable enable

using System;
using System.Collections.Generic;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Rooms;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.DockableViews.RoomOptionsPanel;

/// <summary>What the room options panel changes in the open level: the properties of a room, its flip room and the room in a slot. Each change is one undo step.</summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="navigation">Goes to rooms.</param>
/// <param name="newRooms">Makes rooms.</param>
/// <param name="flipRooms">Makes flip rooms.</param>
/// <param name="structure">Deletes flip rooms after a question.</param>
internal sealed class RoomOptionEdits(
    ILevelDocument document,
    EditorUndoManager history,
    RoomNavigation navigation,
    NewRooms newRooms,
    FlipRooms flipRooms,
    RoomStructureCommands structure)
{
    /// <summary>Goes to a room.</summary>
    /// <param name="room">The room.</param>
    public void Select(Room room)
        => navigation.SelectRoom(room);

    /// <summary>Makes a room in an empty slot.</summary>
    /// <param name="slot">The slot.</param>
    public void MakeRoom(int slot)
        => newRooms.Make(slot);

    /// <summary>Sets a property of a room. The value that it has already changes nothing.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="room">The room.</param>
    /// <param name="getter">Reads the property.</param>
    /// <param name="setter">Writes the property.</param>
    /// <param name="value">The value.</param>
    public void SetProperty<T>(Room room, Func<RoomProperties, T> getter, Action<RoomProperties, T> setter, T value)
    {
        if (EqualityComparer<T>.Default.Equals(getter(room.Properties), value))
            return;

        history.PushRoomPropertiesChanged(room);

        setter(room.Properties, value);
        document.AnnounceRoomPropertiesChange(room);
    }

    /// <summary>Sets the type of a room, which goes with the strength of its weather.</summary>
    /// <param name="room">The room.</param>
    /// <param name="type">The type.</param>
    /// <param name="strength">The strength.</param>
    public void SetType(Room room, RoomType type, byte strength)
    {
        if (room.Properties.Type == type && room.Properties.TypeStrength == strength)
            return;

        history.PushRoomPropertiesChanged(room);

        room.Properties.Type = type;
        room.Properties.TypeStrength = strength;

        document.AnnounceRoomPropertiesChange(room);
    }

    /// <summary>Sets the tags of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="tags">The tags, which differ from the ones that it has.</param>
    /// <param name="continuesInput">Whether the change belongs to the undo step of the one before.</param>
    public void SetTags(Room room, List<string> tags, bool continuesInput)
    {
        if (!continuesInput)
            history.PushRoomPropertiesChanged(room);

        room.Properties.Tags = tags;
        document.AnnounceRoomPropertiesChange(room);
    }

    /// <summary>Puts a room into a flip map: a room without a flip room gets one, and a room with one takes it along, unless another room of the pair is in the flip map already.</summary>
    /// <param name="room">The room.</param>
    /// <param name="group">The number of the flip map, or <c>-1</c> for none, which deletes the flip room after a question.</param>
    /// <param name="owner">The window that asks.</param>
    public void SetFlipMap(Room room, short group, IWindowOwner? owner)
    {
        if (room.Alternated)
        {
            if (group == -1)
            {
                structure.DeleteFlipRoom(room, owner);
            }
            else if (room.AlternateOpposite is { } opposite && room.AlternateGroup != group && opposite.AlternateGroup != group)
            {
                history.PushAlternateGroupChanged(room, opposite);

                room.AlternateGroup = group;
                opposite.AlternateGroup = group;

                document.AnnounceRoomPropertiesChange(room);
                document.AnnounceRoomPropertiesChange(opposite);
            }
        }
        else if (group != -1)
        {
            flipRooms.Make(room, group);
        }
    }
}
