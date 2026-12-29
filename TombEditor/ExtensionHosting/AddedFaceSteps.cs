#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Gives sectors their added faces. A group that its sector could not show is left out.
/// </summary>
/// <param name="ids">Numbers the rooms.</param>
internal sealed class AddedFaceSteps(LevelIds ids)
{
    /// <summary>Changes the sectors. The rooms have to be built afterwards.</summary>
    /// <param name="plans">The changes.</param>
    /// <param name="areFacesKnown">Whether the faces of the rooms are those that they have after the edit. Otherwise a group that has no face is found by <see cref="TakeBackMissing"/>.</param>
    /// <param name="missing">Gets the faces that the sectors do not have.</param>
    /// <returns>What was changed, with the added faces that the sector had before.</returns>
    public IReadOnlyList<(AddedFacesPlan Plan, AddedFaceGroup? Before)> Run(IReadOnlyList<AddedFacesPlan> plans, bool areFacesKnown, List<MissingFace> missing)
    {
        List<(AddedFacesPlan, AddedFaceGroup?)> changed = [];

        foreach (AddedFacesPlan plan in plans)
        {
            SectorLooks looks = plan.Room.GetSector(plan.Position).Looks;

            if (plan.Group is not { } group)
            {
                if (looks.AddedFaces.Any(plan.IsMeant))
                {
                    looks.RemoveAddedFaces(plan.IsMeant);
                    changed.Add((plan, null));
                }

                continue;
            }

            if (areFacesKnown && !IsShown(plan))
            {
                missing.Add(GetMissing(plan));
                continue;
            }

            AddedFaceGroup? before = looks.AddedFaces.FirstOrDefault(group.Replaces);

            if (group.Equals(before))
                continue;

            looks.AddFaces(group);
            changed.Add((plan, before));
        }

        return changed;
    }

    /// <summary>Takes back the new groups that the rooms, which are built now, do not show.</summary>
    /// <param name="changed">What <see cref="Run"/> changed.</param>
    /// <param name="missing">Gets the faces that the sectors do not have.</param>
    /// <returns>The rooms that have to be built again, because the added faces of before are back.</returns>
    public IReadOnlySet<Room> TakeBackMissing(IReadOnlyList<(AddedFacesPlan Plan, AddedFaceGroup? Before)> changed, List<MissingFace> missing)
    {
        HashSet<Room> unbuilt = [];

        foreach ((AddedFacesPlan plan, AddedFaceGroup? before) in changed)
        {
            if (plan.Group is not { } group || IsShown(plan))
                continue;

            SectorLooks looks = plan.Room.GetSector(plan.Position).Looks;

            if (before is null)
            {
                looks.RemoveAddedFaces(plan.IsMeant);
            }
            else
            {
                looks.AddFaces(before);
                unbuilt.Add(plan.Room);
            }

            missing.Add(GetMissing(plan));
        }

        return unbuilt;
    }

    private static bool IsShown(AddedFacesPlan plan)
        => plan.Group is { } group && AddedRoomFaces.IsShown(plan.Room, plan.Position.X, plan.Position.Y, group);

    private MissingFace GetMissing(AddedFacesPlan plan)
        => new(ids.GetId(plan.Room), plan.Position.X, plan.Position.Y, plan.Face);
}
