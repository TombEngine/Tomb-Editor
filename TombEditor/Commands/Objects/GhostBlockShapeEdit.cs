#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Commands.Objects;

/// <summary>Changes the corner offsets and the diagonal of a ghost block for <c>objects.edit</c>. Every value is checked before anything changes, and the change is one undo step.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
public sealed class GhostBlockShapeEdit(LevelSession session, ILevelDocument document, EditorUndoManager history)
{
    /// <summary>The names of the arguments that this edit takes.</summary>
    public static IReadOnlyList<string> ArgumentNames { get; } = ["floorCorners", "ceilingCorners", "floorSplit", "ceilingSplit", "floorStepHalf", "ceilingStepHalf", "wallHalf"];

    /// <summary>Changes what the arguments give.</summary>
    /// <param name="ghostBlock">The ghost block.</param>
    /// <param name="arguments">The arguments; a value that is left out stays as it is.</param>
    /// <param name="triangles">Refuses new triangles that the arguments do not allow.</param>
    /// <returns>The names of the values that changed; empty when nothing did, and then no undo step was made.</returns>
    /// <exception cref="CommandInvalidArgumentsException">
    /// A height is not whole clicks in an engine that needs them, a step half is given for a surface without a diagonal, or a wall half has no diagonal or two that differ.
    /// </exception>
    public List<string> Apply(GhostBlockInstance ghostBlock, EditObjectArguments arguments, TriangleGuard triangles)
    {
        RequireWholeClicks(Values(arguments.FloorCorners), "The floor corner offset", arguments.VisualOffset);
        RequireWholeClicks(Values(arguments.CeilingCorners), "The ceiling corner offset", arguments.VisualOffset);
        RequireWholeClicks(Values(arguments.FloorStepHalf), "The offset of the floor step half", arguments.VisualOffset);
        RequireWholeClicks(Values(arguments.CeilingStepHalf), "The offset of the ceiling step half", arguments.VisualOffset);

        bool wallHalf = arguments.WallHalf ?? ghostBlock.HasWallHalf;
        DiagonalSplit floorSplit = arguments.FloorSplit ?? ghostBlock.Floor.DiagonalSplit;
        DiagonalSplit ceilingSplit = arguments.CeilingSplit ?? ghostBlock.Ceiling.DiagonalSplit;

        if (wallHalf)
            (floorSplit, ceilingSplit) = GetWallSplits(arguments, floorSplit, ceilingSplit);

        SectorSurface floor = WithShape(ghostBlock.Floor, floorSplit, arguments.FloorCorners, arguments.FloorStepHalf, "floor");
        SectorSurface ceiling = WithShape(ghostBlock.Ceiling, ceilingSplit, arguments.CeilingCorners, arguments.CeilingStepHalf, "ceiling");
        List<string> changed = [.. FindChanges("floor", ghostBlock.Floor, floor), .. FindChanges("ceiling", ghostBlock.Ceiling, ceiling)];

        changed.AddIf("wallHalf", wallHalf != ghostBlock.HasWallHalf);

        if (changed.Count == 0)
            return changed;

        CheckTriangles(ghostBlock, floor, ceiling, wallHalf, triangles);

        // The step of the corner handles of the 3D view.
        history.PushGhostBlockTransformed(ghostBlock);
        ghostBlock.SetShape(floor, ceiling, wallHalf);
        document.AnnounceObjectChange(ghostBlock, ObjectChangeType.Change);

        if (ghostBlock.Room is { } room)
            document.AnnounceRoomSectorPropertiesChange(room);

        return changed;
    }

    // Tries the shape and takes it back, so that a refusal leaves neither a change nor an undo step.
    private static void CheckTriangles(GhostBlockInstance ghostBlock, SectorSurface floor, SectorSurface ceiling, bool wallHalf, TriangleGuard triangles)
    {
        (SectorSurface floorBefore, SectorSurface ceilingBefore, bool wallHalfBefore) = (ghostBlock.Floor, ghostBlock.Ceiling, ghostBlock.HasWallHalf);

        triangles.Watch([ghostBlock.Room]);
        ghostBlock.SetShape(floor, ceiling, wallHalf);

        try
        {
            triangles.Check();
        }
        finally
        {
            ghostBlock.SetShape(floorBefore, ceilingBefore, wallHalfBefore);
        }
    }

    // A wall stands in the same half at the floor and at the ceiling, so one of the two splits is enough.
    private static (DiagonalSplit Floor, DiagonalSplit Ceiling) GetWallSplits(EditObjectArguments arguments, DiagonalSplit floorSplit, DiagonalSplit ceilingSplit)
    {
        if (arguments.CeilingSplit is null && (arguments.FloorSplit is not null || floorSplit != DiagonalSplit.None))
            ceilingSplit = floorSplit;
        else if (arguments.FloorSplit is null)
            floorSplit = ceilingSplit;

        if (floorSplit == DiagonalSplit.None || ceilingSplit == DiagonalSplit.None)
            throw new CommandInvalidArgumentsException("A wall half needs a diagonal: give floorSplit with the corner that the wall fills, or wallHalf false with floorSplit and ceilingSplit none to remove the wall and its diagonal.");

        if (floorSplit != ceilingSplit)
            throw new CommandInvalidArgumentsException("A wall half stands at the same corner in the floor and the ceiling: give floorSplit or ceilingSplit, or the same corner for both.");

        return (floorSplit, ceilingSplit);
    }

    private static SectorSurface WithShape(SectorSurface surface, DiagonalSplit split, GhostCornersEdit? corners, StepHalfHeights? stepHalf, string name)
    {
        if (stepHalf is not null && split == DiagonalSplit.None)
            throw new CommandInvalidArgumentsException($"The {name} of the ghost block has no diagonal, so it has no step half. Give {name}Split with {name}StepHalf.");

        SectorSurface result = surface;

        // A diagonal that is new starts with a step half that is flat at its corner.
        if (split != surface.DiagonalSplit)
            result = new SectorSurface { XnZp = surface.XnZp, XpZp = surface.XpZp, XpZn = surface.XpZn, XnZn = surface.XnZn, DiagonalSplit = split };

        if (corners is not null)
        {
            result.XnZn = corners.XnZn ?? result.XnZn;
            result.XpZn = corners.XpZn ?? result.XpZn;
            result.XpZp = corners.XpZp ?? result.XpZp;
            result.XnZp = corners.XnZp ?? result.XnZp;
        }

        if (stepHalf is { } offsets)
            result.SetStepDiagonal(offsets.AtLowXEnd, offsets.AtHighXEnd);

        return result;
    }

    private static IEnumerable<string> FindChanges(string name, SectorSurface before, SectorSurface after)
    {
        if (before.XnZn != after.XnZn || before.XpZn != after.XpZn || before.XpZp != after.XpZp || before.XnZp != after.XnZp)
            yield return name + "Corners";

        if (before.DiagonalSplit != after.DiagonalSplit)
            yield return name + "Split";

        if (GetStepHalf(before) != GetStepHalf(after))
            yield return name + "StepHalf";
    }

    /// <summary>Gets the offsets of a step half that is not flat at its corner, or <see langword="null"/>.</summary>
    /// <param name="offsets">The offsets of the floor or the ceiling of a ghost block.</param>
    public static StepHalfHeights? GetStepHalf(SectorSurface offsets)
    {
        if (offsets.DiagonalSplit == DiagonalSplit.None)
            return null;

        (int atLowXEnd, int atHighXEnd) = offsets.GetStepDiagonal();
        int apex = offsets.GetHeight(offsets.DiagonalSplit.GetApex());

        return atLowXEnd == apex && atHighXEnd == apex ? null : new StepHalfHeights(atLowXEnd, atHighXEnd);
    }

    private static IEnumerable<int> Values(GhostCornersEdit? corners)
        => new[] { corners?.XnZn, corners?.XpZn, corners?.XpZp, corners?.XnZp }.OfType<int>();

    private static IEnumerable<int> Values(StepHalfHeights? stepHalf)
        => stepHalf is { } offsets ? [offsets.AtLowXEnd, offsets.AtHighXEnd] : [];

    private void RequireWholeClicks(IEnumerable<int> offsets, string what, bool visualOffset)
    {
        foreach (int offset in offsets)
            WholeClicks.Require(session.Level, offset, what, visualOffset);
    }
}
