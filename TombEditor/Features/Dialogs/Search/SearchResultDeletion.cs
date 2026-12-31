#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombLib.LevelData;

namespace TombEditor.Features.Dialogs.Search;

/// <summary>Deletes what the user selected among the results of the search window.</summary>
/// <param name="history">The undo history of the level.</param>
/// <param name="objects">Deletes objects.</param>
/// <param name="rooms">Deletes rooms.</param>
internal sealed class SearchResultDeletion(EditorUndoManager history, ObjectDeletion objects, RoomDeletion rooms)
{
    /// <summary>Deletes objects and rooms as one undo step. It does not tell the user which triggers go with them, because the question before it did.</summary>
    /// <param name="objectsToDelete">The objects.</param>
    /// <param name="roomsToDelete">The rooms.</param>
    /// <param name="stepName">The name of the undo step.</param>
    public void Delete(IReadOnlyList<ObjectInstance> objectsToDelete, IReadOnlyList<Room> roomsToDelete, string stepName)
    {
        using IDisposable? step = history.BeginNamedStep(stepName);

        // Triggers go first to avoid clashes with the objects they reference.
        objects.Delete([.. objectsToDelete.OrderBy(o => o is not TriggerInstance)], announceTriggers: false);
        rooms.Delete(roomsToDelete, announceTriggers: false);
    }
}
