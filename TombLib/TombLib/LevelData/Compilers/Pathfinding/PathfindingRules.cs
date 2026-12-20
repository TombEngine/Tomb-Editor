#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// The points where the pathfinding generators of the engines differ: the unit of heights, the limits, the features, the way a floor is read and the
/// zones. <see cref="PathfindingGenerator"/> holds everything they share. The classic generator was decompiled from the original level tools; the
/// TombEngine one is a reworked copy of it, so each point here is a difference between the two that the output depends on.
/// </summary>
public abstract class PathfindingRules
{
    private protected PathfindingRules() { }

    /// <summary>Gets the rules of the generator of a game version, with the limits of its engine catalog.</summary>
    /// <param name="version">The game version.</param>
    public static PathfindingRules ForGame(TRVersion.Game version)
        => version == TRVersion.Game.TombEngine ? new TombEnginePathfindingRules() : new ClassicPathfindingRules(version);

    /// <summary>
    /// Gets the number of kinds of enemy that get zones: the values of <see cref="ClassicZone"/> for the classic engines and of
    /// <see cref="TombEngineZone"/> for TombEngine.
    /// </summary>
    public abstract int ZoneCount { get; }

    // Heights. The classic generator works in clicks and the TombEngine one in world units; the rules of both are written in clicks.

    /// <summary>Gets the height that marks a sector enemies cannot stand on.</summary>
    internal abstract int NoHeight { get; }

    /// <summary>Converts a height in world units to the height unit of the engine.</summary>
    internal abstract int Height(int worldUnits);

    /// <summary>Gets the floor height of a sector from the sum of its four corners, in the height unit of the engine.</summary>
    internal abstract int Average(int sumOfCorners);

    /// <summary>Converts a number of clicks to the height unit of the engine.</summary>
    internal abstract int Clicks(int clicks);

    // Limits.

    /// <summary>Gets the number of boxes at which the generator stops, with no overlaps built.</summary>
    internal abstract int BoxLimit { get; }

    /// <summary>Gets the number of overlaps at which the generator stops building them.</summary>
    internal abstract int OverlapLimit { get; }

    // Features.

    /// <summary>Gets a value that says whether the monkey swing flag of a sector counts.</summary>
    internal abstract bool SupportsMonkeySwings { get; }

    /// <summary>Gets a value that says whether two boxes can be joined by a jump over a gap.</summary>
    internal abstract bool SupportsJumps { get; }

    // Reading the floor.

    /// <summary>Gets what a floor too steep to walk on makes of its sector.</summary>
    /// <param name="underwater">Whether the probe still counts the sector as under water (no dry room just above a shallow surface).</param>
    /// <param name="waterRoom">Whether the room of the floor is a water room.</param>
    internal abstract SteepFloor OnSteepFloor(bool underwater, bool waterRoom);

    /// <summary>
    /// Gets what the surface of the water makes of the floor of a sector in a water room below a dry room, or <see langword="null"/> when the floor is
    /// too deep for the surface to count.
    /// </summary>
    /// <param name="ceiling">The ceiling of the sector, with the height of the room.</param>
    /// <param name="average">The floor of the sector, without the height of the room.</param>
    /// <param name="floor">The floor of the sector, with the height of the room.</param>
    internal abstract WaterSurface? SurfaceOver(int ceiling, int average, int floor);

    /// <summary>Gets a value that says whether following wall portals stops, with a warning, when a portal leads back to the room it came from.</summary>
    internal abstract bool StopsAtPortalLoops { get; }

    /// <summary>
    /// Gets a value that says whether the test that a sector can be reached checks the sector and goes down through its floor portals only when the
    /// sector had to be looked for through wall portals; otherwise it does so for every sector.
    /// </summary>
    internal abstract bool ResolvesSectorOnlyAfterClamping { get; }

    /// <summary>
    /// Gets a value that says whether a new box is under water when the room its first sector belongs to is a water room, rather than the room the
    /// probe of that sector ended in.
    /// </summary>
    internal abstract bool BoxWaterFromStartRoom { get; }

    /// <summary>Gets a value that says whether two boxes with the same bounds and height are one box only when both are under water or neither is.</summary>
    internal abstract bool DuplicateBoxesMatchWater { get; }

    /// <summary>
    /// Gets a value that says whether the probe of a gap between two boxes always starts in the room of the box on the near side of the gap, whose last
    /// row it reaches first; otherwise, for a gap past the far edge of the first box tested, it starts in the room of the box beyond the gap.
    /// </summary>
    internal abstract bool JumpProbeStartsBeforeGap { get; }

    // Zones.

    /// <summary>Gets the zone of a box that no zone was given yet.</summary>
    internal abstract int UnassignedZone { get; }

    /// <summary>Gets a value that says whether finding the boxes of a zone stops when it reaches a box without overlaps.</summary>
    internal abstract bool ZoneEndsAtBoxWithoutOverlaps { get; }

    /// <summary>Gets a value that says whether an enemy of a zone can go over an overlap from one box to the next.</summary>
    /// <param name="zone">The kind of enemy: a <see cref="ClassicZone"/> or <see cref="TombEngineZone"/> value.</param>
    /// <param name="start">The box the zone was started from.</param>
    /// <param name="from">The box the enemy is in.</param>
    /// <param name="overlap">The overlap.</param>
    /// <param name="to">The box the overlap leads to, which exists in the flip state of the zone.</param>
    internal abstract bool CanCross(int zone, PathfindingBox start, PathfindingBox from, PathfindingOverlap overlap, PathfindingBox to);

    /// <summary>Converts a height in the height unit of the engine, such as <see cref="PathfindingBox.Height"/>, to world units.</summary>
    /// <param name="height">The height in the unit of the engine.</param>
    public abstract int WorldUnits(int height);
}
