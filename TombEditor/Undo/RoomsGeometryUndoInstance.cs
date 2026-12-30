#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Brings back the sectors of several rooms that were changed by turns, or of one (<see cref="GeometryUndoInstance"/>). All sectors are back before the first room is built, and each room is built once.
/// </summary>
/// <remarks>
/// A build gives the faces that have no texture the default one of the level. A room that is built beside another one that is still as it became can show a wall that was never there, and would keep that
/// texture.
/// </remarks>
internal sealed class RoomsGeometryUndoInstance : EditorUndoRedoInstance
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RoomsGeometryUndoInstance"/> class.
    /// </summary>
    /// <param name="parent">The undo history of the level.</param>
    /// <param name="copies">The copies of the rooms, one of each.</param>
    public RoomsGeometryUndoInstance(EditorUndoManager parent, IReadOnlyList<GeometryUndoInstance> copies)
        : base(parent, null)
    {
        Copies = copies;
        Valid = () => Copies.All(static copy => copy.Valid());
        UndoAction = () => TakeBack(Parent, Copies);
        RedoInstance = () => new RoomsGeometryUndoInstance(Parent, [.. Copies.Select(static copy => (GeometryUndoInstance)copy.RedoInstance())]);
    }

    /// <summary>Gets the copies of the rooms.</summary>
    public IReadOnlyList<GeometryUndoInstance> Copies { get; }

    internal override bool HasChanged()
        => Copies.Any(static copy => copy.HasChanged());

    internal override IEnumerable<Room> FindRooms()
        => Copies.SelectMany(static copy => copy.FindRooms());

    /// <summary>Brings back the sectors of rooms and builds the rooms and their neighbors once, while the 3D view does not draw.</summary>
    /// <param name="parent">The undo history of the level.</param>
    /// <param name="copies">The copies of the rooms, one of each.</param>
    internal static void TakeBack(EditorUndoManager parent, IReadOnlyList<GeometryUndoInstance> copies)
    {
        parent.SuspendRendering();

        try
        {
            foreach (GeometryUndoInstance copy in copies)
                copy.TakeBack();

            Room[] rooms = [.. copies.Select(static copy => copy.Room).OfType<Room>()];
            Room[] others = [.. rooms.SelectMany(static room => room.Portals).Select(static portal => portal.AdjoiningRoom).Distinct().Except(rooms)];

            Parallel.ForEach(rooms.Concat(others), parent.RebuildRoom);

            foreach (Room room in rooms)
            {
                parent.Document.AnnounceRoomGeometryChange(room);
                parent.Document.AnnounceRoomSectorPropertiesChange(room);
            }

            foreach (Room room in others)
                parent.Document.AnnounceRoomGeometryChange(room);
        }
        finally
        {
            parent.ResumeRendering();
        }
    }
}
