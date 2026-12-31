using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Selection;

/// <summary>
/// Sent on the messenger of the program after the selected rooms of the current level session changed, and after another level was opened, with the rooms that were selected in the
/// level before. It is sent once per change and never for a list equal to the one before.
/// When the change cleared the sectors, <see cref="SectorSelectionChangedMessage"/> follows it, and the sectors already read as cleared while this one is delivered.
/// </summary>
/// <param name="Previous">The rooms before the change, the selected room first; empty when the first level is opened.</param>
/// <param name="Current">
/// The rooms after the change, the selected room first. A recipient that needs the latest value reads <see cref="ISelectionService.Rooms"/>: another recipient may have changed it
/// again.
/// </param>
public sealed record RoomSelectionChangedMessage(IReadOnlyList<Room> Previous, IReadOnlyList<Room> Current)
{
    /// <summary>Gets a value that tells whether another room is the selected room now, and not only the list behind it changed.</summary>
    public bool IsOtherRoom => Previous is not { Count: > 0 } || Previous[0] != Current[0];
}
