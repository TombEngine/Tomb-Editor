#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// The undo of one delete command: everything that deleting a selection takes with it, recorded before the deletion and pushed as one
/// step. Ghost blocks come first, the portals follow as one room structure step (a portal exists on both sides and in the flip rooms),
/// and the objects and triggers come last as one <see cref="ObjectsDeletionUndoInstance"/>.
/// </summary>
/// <remarks>
/// The order is the order of the undo and of the redo, and the manager builds every redo instance before the first undo action runs.
/// A ghost block is placed before the structure restore writes the sector links, and removed before the structure restore of the redo
/// takes the sector away from it. The structure step restores the rooms of the portals, including their objects and triggers, and the
/// last entry only brings back what lives in other rooms: it skips what is part of a room already.
/// The step is pushed before the deletion runs, and the structure instance is committed by the push, so nothing is left to roll back.
/// </remarks>
internal sealed class ObjectsDeletionStep
{
    private readonly RoomStructureUndoInstance? _structure;
    private readonly List<UndoRedoInstance> _before;
    private readonly ObjectsDeletionUndoInstance? _objects;
    private readonly EditorUndoManager _manager;

    private ObjectsDeletionStep(
        EditorUndoManager manager,
        List<UndoRedoInstance> before,
        RoomStructureUndoInstance? structure,
        ObjectsDeletionUndoInstance? objects)
    {
        _manager = manager;
        _before = before;
        _structure = structure;
        _objects = objects;
    }

    /// <summary>
    /// Records the instances while they are still part of their rooms. Call it before the deletion, and <see cref="Push"/> once the
    /// deletion is decided.
    /// </summary>
    public static ObjectsDeletionStep Capture(EditorUndoManager manager, IReadOnlyCollection<ObjectInstance> instances)
    {
        var before = instances.OfType<GhostBlockInstance>()
            .Where(ghost => ghost.Room is not null)
            .Select(ghost => (UndoRedoInstance)new AddRemoveGhostBlockUndoInstance(manager, ghost, false))
            .ToList();

        var portalRooms = instances.OfType<PortalInstance>()
            .Where(portal => portal.Room is not null)
            .SelectMany(portal => new[] { portal.Room, portal.AdjoiningRoom })
            .ToList();

        var structure = portalRooms.Count > 0 ? new RoomStructureUndoInstance(manager, portalRooms) : null;

        return new ObjectsDeletionStep(manager, before, structure, ObjectsDeletionUndoInstance.Capture(manager, instances));
    }

    /// <summary>
    /// Pushes the recorded instances as one undo step; nothing is pushed if the selection holds nothing that an undo could bring back.
    /// </summary>
    public void Push()
    {
        var steps = new List<UndoRedoInstance>(_before);

        // The structure instance is part of every pushed list, so no path leaves it uncommitted and nothing needs a rollback.
        if (_structure is not null)
        {
            _structure.Commit();
            steps.Add(_structure);
        }

        if (_objects is not null)
            steps.Add(_objects);

        if (steps.Count > 0)
            _manager.Push(steps);
    }
}
