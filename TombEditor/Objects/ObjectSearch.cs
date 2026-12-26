#nullable enable

using System;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Objects;

/// <summary>Shows the objects of the level that match, one after the other.</summary>
/// <param name="editor">The editor.</param>
public sealed class ObjectSearch(Editor editor)
{
    /// <summary>Selects and shows the next object that matches: the first after the selected one, and after the last object of the level the first one again.</summary>
    /// <param name="matches">The condition.</param>
    /// <returns><see langword="false"/> when no object matches.</returns>
    public bool ShowNext(Func<PositionBasedObjectInstance, bool> matches)
    {
        ObjectInstance? previous = editor.SelectedObject;

        ObjectInstance? found = editor.Level.ExistingRooms
            .SelectMany(static room => room.Objects)
            .FindFirstAfterWithWrapAround(instance => previous == instance, matches);

        if (found is null)
            return false;

        editor.ShowObject(found);

        return true;
    }
}
