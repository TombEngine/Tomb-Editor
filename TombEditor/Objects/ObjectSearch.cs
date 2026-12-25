#nullable enable

using System;
using System.Linq;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Objects;

/// <summary>Shows the objects of the level that match, one after the other.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="navigation">Shows objects to the user.</param>
public sealed class ObjectSearch(LevelSession session, ISelectionService selection, RoomNavigation navigation)
{
    /// <summary>Selects and shows the next object that matches: the first after the selected one, and after the last object of the level the first one again.</summary>
    /// <param name="matches">The condition.</param>
    /// <returns><see langword="false"/> when no object matches.</returns>
    public bool ShowNext(Func<PositionBasedObjectInstance, bool> matches)
    {
        ObjectInstance? previous = selection.Object;

        ObjectInstance? found = session.Level.ExistingRooms
            .SelectMany(static room => room.Objects)
            .FindFirstAfterWithWrapAround(instance => previous == instance, matches);

        if (found is null)
            return false;

        navigation.ShowObject(found);

        return true;
    }
}
