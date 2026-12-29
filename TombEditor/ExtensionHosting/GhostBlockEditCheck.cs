#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the changes of an edit that are for ghost blocks, which have nothing but a sector and a shape.
/// </summary>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class GhostBlockEditCheck(LevelEditRefusals refusals)
{
    /// <summary>Checks the change of a ghost block.</summary>
    /// <param name="change">The change.</param>
    /// <param name="ghost">The ghost block.</param>
    /// <param name="plan">Gets the change, unless the ghost block has the shape already.</param>
    /// <param name="targets">Knows the deleted rooms.</param>
    /// <exception cref="LevelEditRefusedException">The ghost block cannot get it.</exception>
    public void Check(ChangeObject change, GhostBlockInstance ghost, LevelEditPlan plan, EditTargets targets)
    {
        if (targets.Deleted.Contains(ghost.Room))
            throw refusals.Create("RoomDeleted");

        if (plan.Structure.Resizes.Exists(resize => ghost.Room.Versions.Contains(resize.Room) && !resize.Area.Contains(ghost.SectorPosition)))
            throw refusals.Create("GhostBlockGoes");

        CheckRest(change with { Settings = null }, new ChangeObject(change.Object));

        GhostBlockShape shape = GetShape(change.Settings, ghost);

        if (!ghost.HasShape(shape.Floor, shape.Ceiling, shape.HasWallHalf))
            plan.GhostBlocks.Changes.Add(new GhostBlockChangePlan(ghost, shape));
    }

    /// <summary>Checks a ghost block to add.</summary>
    /// <param name="addition">The change.</param>
    /// <param name="room">The room.</param>
    /// <param name="draft">The room as it is after the edit.</param>
    /// <param name="structure">What happens to the rooms.</param>
    /// <returns>What to add.</returns>
    /// <exception cref="LevelEditRefusedException">The sector takes no ghost block, or a value is wrong.</exception>
    public GhostBlockAdditionPlan Check(AddObject addition, Room room, Room draft, RoomEditPlan structure)
    {
        CheckRest(addition with { Settings = null, Id = null }, new AddObject(addition.Kind, addition.Room, addition.Position));

        Vector3 place = (addition.Position - draft.WorldPos) / Level.SectorSizeUnit;

        if (!(place.X >= 0 && place.X < draft.NumXSectors && place.Z >= 0 && place.Z < draft.NumZSectors))
            throw refusals.Create("SectorOutside", draft.NumXSectors, draft.NumZSectors);

        var sector = new VectorInt2((int)place.X, (int)place.Z);

        var ghost = new GhostBlockInstance();
        GhostBlockShape shape = GetShape(addition.Settings, ghost);

        ghost.SetShape(shape.Floor, shape.Ceiling, shape.HasWallHalf);

        return new GhostBlockAdditionPlan(room, sector, ghost);
    }

    /// <summary>Checks that each new ghost block has its sector for itself, once all changes are known.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="plan">The changes.</param>
    /// <param name="drafts">The rooms with other sizes after the edit.</param>
    /// <exception cref="LevelEditRefusedException">A sector has another one or is a whole wall.</exception>
    public void CheckSectors(LevelEdit edit, LevelEditPlan plan, RoomDrafts? drafts)
    {
        var taken = new HashSet<(Room, VectorInt2)>();

        edit.ForEach<AddObject>((_, index) =>
        {
            if (plan.Added.GetValueOrDefault(index) is not GhostBlockInstance ghost)
                return;

            GhostBlockAdditionPlan addition = plan.GhostBlocks.Additions.Find(added => added.GhostBlock == ghost)!;
            Sector? shape = plan.Sectors.Find(change => change.Room == addition.Room && change.Position == addition.Sector)?.Shape;

            if ((shape ?? (drafts?.Get(addition.Room) ?? addition.Room).GetSector(addition.Sector)).IsFullWall)
                throw refusals.Create("GhostBlockInWall");

            if (!taken.Add((addition.Room, addition.Sector)) || FindPresent(addition, plan) is { } present && !plan.Deletions.Contains(present))
                throw refusals.Create("GhostBlockTwice");
        });
    }

    // A copy of a room has the ghost blocks of the room, and one that gets another size has other numbers for its sectors.
    private static GhostBlockInstance? FindPresent(GhostBlockAdditionPlan addition, LevelEditPlan plan)
    {
        Room? source = addition.Room.ExistsInLevel ? addition.Room : plan.Structure.GetSource(addition.Room);

        if (source is null)
            return null;

        VectorInt2 sector = addition.Sector + (plan.Structure.Resizes.Find(resize => source.Versions.Contains(resize.Room))?.Area.Start ?? VectorInt2.Zero);

        return source.CoordinateInvalid(sector) ? null : source.GetSector(sector).GhostBlock;
    }

    private void CheckRest(ObjectChange rest, ObjectChange empty)
    {
        if (rest != empty)
            throw refusals.Create("GhostBlockValues");
    }

    private GhostBlockShape GetShape(ObjectSettings? settings, GhostBlockInstance ghost)
    {
        if (settings is not (GhostBlockSettings or null))
            throw refusals.Create("SettingsKind");

        var given = settings as GhostBlockSettings;

        SectorSurface floor = given?.Floor is { } newFloor ? GetSurface(newFloor) : ghost.Floor;
        SectorSurface ceiling = given?.Ceiling is { } newCeiling ? GetSurface(newCeiling) : ghost.Ceiling;
        bool hasWallHalf = given?.HasWallHalf ?? ghost.HasWallHalf;

        if (hasWallHalf && (floor.DiagonalSplit == DiagonalSplit.None || floor.DiagonalSplit != ceiling.DiagonalSplit))
            throw refusals.Create("DiagonalWall");

        return new GhostBlockShape(floor, ceiling, hasWallHalf);
    }

    private SectorSurface GetSurface(LevelSurface given)
    {
        refusals.CheckKnown<SectorCorner>(given.Diagonal);

        if (given.Splits.Count > 0 || given.Fold != SurfaceFold.None)
            throw refusals.Create("GhostBlockSurface");

        if (given.Step is not null && given.Diagonal == SectorCorner.None)
            throw refusals.Create("StepWithoutDiagonal");

        refusals.CheckHeights(given.Heights);

        if (given.Step is { } step)
            refusals.CheckHeights(new CornerHeights(step.West, step.East, step.East, step.West));

        var surface = new SectorSurface
        {
            XnZp = given.Heights.NorthWest,
            XpZp = given.Heights.NorthEast,
            XpZn = given.Heights.SouthEast,
            XnZn = given.Heights.SouthWest,
            DiagonalSplit = (DiagonalSplit)given.Diagonal
        };

        // A half that lies flat at its corner has no heights of its own, as in the work by hand.
        if (given.Step is { } ends && SectorShapes.GetStep(surface) != ends)
            surface.SetStepDiagonal(ends.West, ends.East);

        return surface;
    }
}
