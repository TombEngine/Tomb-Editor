#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;

namespace TombEditor.Commands;

/// <summary>
/// The sectors that an edit was given, as they were before it, to say how many of them it changed and why a raise left some where they were. The user sees it in the 3D view, an agent only in the
/// answer. The faces of the room and of the rooms beside it are watched as well.
/// </summary>
/// <param name="level">The level.</param>
/// <param name="room">The room of the edit.</param>
/// <param name="region">The sectors that the edit is given.</param>
internal sealed class AddressedSectors(Level level, Room room, SectorRegion region)
{
    private const int MaxListed = 8;

    private readonly List<(VectorInt2 Position, Sector Before)> _sectors = [.. region.SectorsWidened().Select(position => (position, room.GetSector(position).Clone()))];

    /// <summary>Gets what tells the faces that the edit leaves to be textured.</summary>
    public FaceTextureWatch Textures { get; } = new(level, room);

    /// <summary>Counts the sectors whose kind, flags, heights or splits are not what they were.</summary>
    /// <returns>The number of sectors.</returns>
    public int CountChanged()
        => _sectors.Count(entry => !room.GetSector(entry.Position).HasSameShape(entry.Before));

    /// <summary>Says which sectors a raise without smoothing did not move, or moved by less than it was asked to, and what stopped them.</summary>
    /// <param name="moved">The sectors of the raise with the halves that it names.</param>
    /// <param name="arguments">The arguments of the raise.</param>
    /// <returns>A note for each reason; none when every sector moved all the way.</returns>
    public IEnumerable<string> DescribeStopped(SectorRegion moved, RaiseArguments arguments)
    {
        var stopped = new List<(VectorInt2 Position, bool Partly, string Reason)>();

        foreach ((VectorInt2 position, Sector before) in _sectors)
        {
            Sector after = room.GetSector(position);
            SurfaceHalf half = SectorHalf.RaisesDiagonalStep(before, moved.PartAt(position), arguments.Part, arguments.OppositeDiagonal) ? SurfaceHalf.Step : SurfaceHalf.Main;
            int distance = MovedDistance(before, after, CornersToMove(before, half, moved, arguments), half, arguments.Part);

            if (distance < Math.Abs(arguments.Amount))
                stopped.Add((position, distance > 0, WhyStopped(before, after, half, arguments)));
        }

        return stopped
            .GroupBy(static entry => (entry.Partly, entry.Reason), static entry => entry.Position)
            .Select(group => Describe([.. group], group.Key.Partly, group.Key.Reason));
    }

    private string Describe(IReadOnlyList<VectorInt2> positions, bool partly, string reason)
    {
        string named = string.Join(", ", positions.Take(MaxListed).Select(static position => $"({position.X}, {position.Y})"));
        string more = positions.Count > MaxListed ? $" and {positions.Count - MaxListed} more" : string.Empty;

        return $"{positions.Count} of {_sectors.Count} sectors {(partly ? "moved by less than the amount" : "did not move")}: {named}{more}. {reason}";
    }

    private static SectorCorners CornersToMove(Sector sector, SurfaceHalf half, SectorRegion region, RaiseArguments arguments)
    {
        if (arguments.Part is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
            return SectorArrowEdit.Corners(arguments.Arrow);

        DiagonalSplit split = SurfaceOf(sector, arguments.Part).DiagonalSplit;

        return SectorArrowEdit.KeepsSteps(region) && !arguments.OppositeDiagonal && SectorArrowEdit.IsStep(sector, arguments.Part)
            ? SectorArrowEdit.MovedCornersOfKeptStep(arguments.Arrow, split)
            : SectorArrowEdit.MovedCorners(arguments.Arrow, split, half);
    }

    // How far the corner that moved the least came; 0 when there is no corner to move. A split that the raise made has no height to compare, so it counts as moved all the way.
    private static int MovedDistance(Sector before, Sector after, SectorCorners corners, SurfaceHalf half, SectorVerticalPart part)
    {
        if (corners == SectorCorners.None)
            return 0;

        bool isSurface = part is SectorVerticalPart.QA or SectorVerticalPart.WS;

        if (!isSurface && !before.SplitExists(part))
            return after.SplitExists(part) ? int.MaxValue : 0;

        return Enumerable.Range(0, (int)SectorEdge.Count)
            .Select(static index => (SectorEdge)index)
            .Where(corner => (corners & corner.ToCorners()) != 0)
            .Min(corner => Math.Abs(HeightOf(after, corner) - HeightOf(before, corner)));

        int HeightOf(Sector sector, SectorEdge corner)
            => isSurface ? SurfaceOf(sector, part).GetHeight(corner, half) : sector.GetHeight(part, corner);
    }

    private static string WhyStopped(Sector before, Sector after, SurfaceHalf half, RaiseArguments arguments)
    {
        bool isFloor = arguments.Part.IsOnFloor();
        string surface = isFloor ? "floor" : "ceiling";

        if (arguments.Part is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
        {
            if (after.SplitExists(arguments.Part))
                return $"The {surface}, or the split before this one, is in the way: a split does not pass them.";

            return before.IsValidNextSplit(arguments.Part)
                ? $"There is no wall for the split: the {surface} is not {(isFloor ? "higher" : "lower")} than those beside it, or the split before this one already ends at them."
                : "The split before this one does not exist yet: make the splits in their order.";
        }

        DiagonalSplit split = SurfaceOf(before, arguments.Part).DiagonalSplit;

        if (split == DiagonalSplit.None && half == SurfaceHalf.Step)
            return $"The {surface} has no diagonal split, so oppositeDiagonal moves nothing of it.";

        if (split != DiagonalSplit.None && SectorArrowEdit.MovesTowardOther(half, isFloor, arguments.Amount) && MeetsTheOtherHalf(SurfaceOf(after, arguments.Part), isFloor))
        {
            SurfaceHalf other = half == SurfaceHalf.Main ? SurfaceHalf.Step : SurfaceHalf.Main;
            string name = (before.IsAnyWall, other) switch
            {
                (true, SurfaceHalf.Main) => "wall half",
                (true, _) => "open half",
                _ => "other half"
            };

            return $"The {name} of the {surface} (corner {EnumNames.Of(split.GetOwnCorner(other))}) is in the way: move that half first, {(arguments.OppositeDiagonal ? "without" : "with")} oppositeDiagonal.";
        }

        if (split != DiagonalSplit.None && arguments.Arrow != ArrowType.EntireFace)
            return "A diagonal step moves only by the corners that its half has, and keeps its shape in an area of several whole sectors: name one step, or its halves, to shape it.";

        return isFloor ? "The ceiling is in the way: raise it first." : "The floor is in the way: lower it first.";
    }

    private static bool MeetsTheOtherHalf(in SectorSurface surface, bool isFloor)
    {
        (int atLowXEnd, int atHighXEnd) = surface.GetStepDepth(isFloor);

        return Math.Min(atLowXEnd, atHighXEnd) <= 0;
    }

    private static SectorSurface SurfaceOf(Sector sector, SectorVerticalPart part)
        => part.IsOnFloor() ? sector.Floor : sector.Ceiling;
}
