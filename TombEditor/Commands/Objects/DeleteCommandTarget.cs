#nullable enable

using System.Diagnostics.CodeAnalysis;
using TombLib.LevelData;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Decides what the Delete command deletes: the selected object, or (in the 2D map) the selected rooms.
/// </summary>
internal static class DeleteCommandTarget
{
    /// <summary>Tells whether the Delete command deletes the selected object rather than the selected rooms.</summary>
    /// <param name="mode">The mode of the editor.</param>
    /// <param name="selectedObject">The selected object, or <see langword="null"/> for none.</param>
    /// <param name="selectedRoom">The selected room (the first of the selected rooms).</param>
    /// <returns>
    /// <see langword="true"/> outside the 2D map whenever an object is selected. In the 2D map the rooms are the selection, so <see langword="true"/> only for an object that the user
    /// picks there: an object of the selected room (from the object list), or a portal or a trigger (from the sector panel). An object of another room was left selected from earlier, and
    /// the rooms are deleted instead.
    /// </returns>
    public static bool IsSelectedObject(EditorMode mode, [NotNullWhen(true)] ObjectInstance? selectedObject, Room? selectedRoom)
    {
        if (selectedObject is null)
            return false;

        if (mode != EditorMode.Map2D)
            return true;

        return selectedObject is PortalInstance or TriggerInstance || selectedObject.Room == selectedRoom;
    }
}
