#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells whether an edit would change the level, without making it.
/// </summary>
/// <param name="session">The session of the level.</param>
internal sealed class LevelEditPreview(LevelSession session)
{
    /// <summary>Tells whether the changes of an edit differ from what the level has, by the same rules as <see cref="LevelEditSteps"/>.</summary>
    /// <param name="plan">The changes, which passed the checks.</param>
    /// <returns><see langword="true"/> when the edit would be an undo step.</returns>
    public bool IsChange(LevelEditPlan plan)
        => plan.Structure.ChangesStructure || plan.Structure.LosesObjects || plan.Structure.PortalChanges.Count > 0
            || plan.Additions.Count > 0 || plan.Deletions.Count > 0 || plan.Changes.Exists(IsChange)
            || plan.GhostBlocks.Additions.Count > 0 || plan.GhostBlocks.Changes.Count > 0
            || plan.Triggers.Additions.Count > 0 || plan.Triggers.Deletions.Count > 0 || plan.Triggers.Changes.Count > 0
            || plan.Rooms.Exists(static change => !change.IsEmpty)
            || plan.Piece is not null || plan.RoomWork is not null
            || (plan.ExtensionParts is { } parts && parts != session.Level.ExtensionParts)
            || (plan.EventSets is { } sets && EventSetsSnapshot.Capture(session.Level) is var now && !now.IsSameAs(sets.Apply(now)))
            || (plan.Settings is { } settings && !LevelSettingsSnapshot.Capture(session.Level, settings).IsSameAs(settings))
            || plan.Sectors.Exists(static change => change.Shape is not null) || plan.Sectors.Exists(HasNewTexture) || plan.AddedFaces.Exists(IsChange);

    private bool IsChange(ObjectChangePlan change)
    {
        PositionBasedObjectInstance instance = change.Instance;

        if (change.Room is { } room && room != instance.Room)
            return true;

        if (change.Position is { } position && position != instance.WorldPosition && position - instance.Room.WorldPos != instance.Position)
            return true;

        // An object can keep another value than the given one, such as an angle within one turn, so a copy of it takes the values. Some, such as the scale, show only in a room, whose level has the
        // engine. The copy knows the room, and the room does not know the copy.
        var copy = (PositionBasedObjectInstance)instance.Clone();

        copy.AddToRoom(session.Level, instance.Room);
        ObjectValues.Write(change.Values, copy, session.Level.Settings);

        return change.Values.LuaName is not null || !ObjectValues.AreSame(instance, copy);
    }

    // No sector gets another shape, so a group rests or shows as it would after the edit.
    private static bool IsChange(AddedFacesPlan plan)
    {
        IEnumerable<AddedFaceGroup> before = plan.Room.GetSector(plan.Position).Looks.AddedFaces;

        return plan.Group is { } group ? AddedRoomFaces.IsShown(plan.Room, plan.Position.X, plan.Position.Y, group) && !before.Contains(group) : before.Any(plan.IsMeant);
    }

    // No sector gets another shape, so the faces are those that the edit would find.
    private static bool HasNewTexture(SectorChangePlan change)
        => change.Textures.Any(plan => SectorFaces.Find(change.Room.Drawn, change.Position.X, change.Position.Y, plan.Face, plan.IsFitted)
            .Any(face => SectorChangeSteps.FindNewTexture(change.Room, change.Position, face, plan) is not null));
}
