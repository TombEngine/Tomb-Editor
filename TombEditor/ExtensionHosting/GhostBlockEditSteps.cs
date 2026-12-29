#nullable enable

using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Changes and adds the ghost blocks of an edit that was checked, with the undo steps that the same work by hand has. The selection of the user stays.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
internal sealed class GhostBlockEditSteps(LevelSession session, ILevelDocument document, EditorUndoManager history)
{
    /// <summary>Changes and adds the ghost blocks, once the deleted ones are gone and the rooms have their sizes.</summary>
    /// <param name="plan">The changes of the edit.</param>
    public void Run(LevelEditPlan plan)
    {
        foreach ((GhostBlockInstance named, GhostBlockShape shape) in plan.GhostBlocks.Changes)
        {
            GhostBlockInstance ghost = plan.Structure.GetCurrent(named);

            history.Push(new TransformGhostBlockUndoInstance(history, ghost));
            ghost.SetShape(shape.Floor, shape.Ceiling, shape.HasWallHalf);
            document.AnnounceObjectChange(ghost, ObjectChangeType.Change);
            document.AnnounceRoomSectorPropertiesChange(ghost.Room);
        }

        foreach ((Room room, VectorInt2 sector, GhostBlockInstance ghost) in plan.GhostBlocks.Additions)
        {
            ghost.SectorPosition = sector;
            room.AddObject(session.Level, ghost);
            history.PushGhostBlockCreated(ghost);
            document.AnnounceObjectChange(ghost, ObjectChangeType.Add);
            document.AnnounceRoomSectorPropertiesChange(room);
        }
    }
}
