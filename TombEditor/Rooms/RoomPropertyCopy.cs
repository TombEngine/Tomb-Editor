#nullable enable

using System.Collections.Generic;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Rooms;

/// <summary>Gives chosen properties of one room to other rooms.</summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="lighting">The lighting of the rooms, which lights a room again after its ambient light changed.</param>
public sealed class RoomPropertyCopy(ILevelDocument document, EditorUndoManager history, ILevelLighting lighting)
{
    /// <summary>Copies properties of a room to other rooms, as one undo step.</summary>
    /// <param name="source">The room that has the values.</param>
    /// <param name="targets">The rooms that get them.</param>
    /// <param name="names">The names of the properties, as <see cref="RoomProperties"/> has them.</param>
    public void Copy(Room source, IEnumerable<Room> targets, IReadOnlyCollection<string> names)
    {
        var steps = new List<UndoRedoInstance>();

        foreach (Room target in targets)
        {
            steps.Add(new RoomPropertyUndoInstance(history, target));

            // Each room gets its own copy, so the rooms do not share a list such as the tags.
            RoomProperties values = source.Properties.Clone();

            foreach (string name in names)
            {
                if (typeof(RoomProperties).GetProperty(name) is not { } property)
                    continue;

                property.SetValue(target.Properties, property.GetValue(values));

                if (name == nameof(RoomProperties.AmbientLight))
                    lighting.UpdateRoom(target);
            }

            document.AnnounceRoomPropertiesChange(target);
        }

        history.Push(steps);
    }
}
