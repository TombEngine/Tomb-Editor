#nullable enable

using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// Finds the diagonal steps and walls whose collision an engine does not hold as the editor draws them (<see cref="SectorRules.HasUnevenDiagonalSteps"/> and
/// <see cref="SectorRules.HasCrossingDiagonalSteps"/>), those that the engine can miss (<see cref="SectorRules.MissesStepsThatCrossInTheMiddle"/>), the diagonal walls in the games without triangles, whose solid half is not solid, and the diagonals of ghost blocks that do not fit the drawn sector or the engine. The level check and the hint of the status bar ask here.
/// </summary>
public static class DiagonalStepIssues
{
    /// <summary>Finds what the collision of the engine of the level gets wrong on the diagonal step of a floor or a ceiling, a drawn one or one of a ghost block.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The sector, in the coordinates of the room.</param>
    /// <param name="floor">Whether to look at the floor instead of the ceiling.</param>
    /// <returns>
    /// The issue, or <see cref="DiagonalStepIssue.None"/> as well for a full wall and for a surface that a portal opens, which has no collision. A diagonal wall has its issue on the floor alone, whatever
    /// opens there, because it is the wall that the game does not have.
    /// </returns>
    public static DiagonalStepIssue Find(Room room, VectorInt2 position, bool floor)
    {
        Sector sector = room.Sectors[position.X, position.Y];
        SectorRules rules = room.Level.Settings.Engine.Sectors;
        DiagonalStepIssue issue;

        if (sector.IsAnyWall)
            return floor && !sector.IsFullWall && !rules.HasTriangles ? DiagonalStepIssue.OpenWall : DiagonalStepIssue.None;

        if (sector.GhostBlock?.HasActingDiagonal(floor) == true)
        {
            issue = !rules.HasTriangles ? DiagonalStepIssue.OneSlope : sector.HasCollisionWall ? DiagonalStepIssue.None : Find(sector.GetCollisionSurface(floor), rules);

            if (issue == DiagonalStepIssue.None && sector.GhostBlock.ReplacesDrawnDiagonal(floor))
                issue = DiagonalStepIssue.ReplacedDiagonal;
        }
        else
        {
            issue = Find(floor ? sector.Floor : sector.Ceiling, rules);
        }

        // The game takes the surface with the offsets of the ghost block, so they count here for a drawn step, too.
        if (issue == DiagonalStepIssue.None && floor && rules.MissesStepsThatCrossInTheMiddle && !sector.HasCollisionWall && sector.GetCollisionSurface(floor).HalvesCrossInTheMiddle)
            issue = DiagonalStepIssue.MissedStep;

        if (issue == DiagonalStepIssue.None)
            return issue;

        RoomConnectionInfo connection = floor ? PortalConnections.OfFloor(room, position, true) : PortalConnections.OfCeiling(room, position, true);

        return connection.TraversableType == RoomConnectionType.FullPortal ? DiagonalStepIssue.None : issue;
    }

    /// <summary>Finds what the collision of an engine gets wrong on a floor or a ceiling that is no wall and no opening.</summary>
    /// <param name="surface">The surface, in world units.</param>
    /// <param name="rules">What the collision of the engine holds.</param>
    /// <returns>The issue. The heights count as the collision holds them, so ends that round to the same step are even.</returns>
    public static DiagonalStepIssue Find(SectorSurface surface, SectorRules rules)
    {
        if (surface.DiagonalSplit == DiagonalSplit.None)
            return DiagonalStepIssue.None;

        SectorSurface held = rules.HasFineHeights ? surface : surface.WorldToClicks();

        // A flat step half that a sloped main half crosses is a shape of older levels. The compilers write it as a step that is uneven at the two ends.
        if (!rules.HasCrossingDiagonalSteps && held.StepHalfDetached && held.HalvesCross)
            return DiagonalStepIssue.Crossing;

        (int atLowXEnd, int atHighXEnd) = held.GetStepRise();

        if (!rules.HasTriangles)
        {
            // Two tilted halves in one plane are the one slope that such a game writes.
            bool isOnePlane = (atLowXEnd, atHighXEnd) == (0, 0) && held.XnZp + held.XpZn == held.XpZp + held.XnZn;

            return atLowXEnd != atHighXEnd || (held.StepHalfHasOwnHeights && !isOnePlane) ? DiagonalStepIssue.OneSlopeStep : DiagonalStepIssue.None;
        }

        return !rules.HasUnevenDiagonalSteps && atLowXEnd != atHighXEnd ? DiagonalStepIssue.Uneven : DiagonalStepIssue.None;
    }
}
