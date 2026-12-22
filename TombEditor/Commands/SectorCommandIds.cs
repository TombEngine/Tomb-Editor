#nullable enable

namespace TombEditor.Commands;

/// <summary>
/// The ids of the Action cores of the Geometry and Sectors commands. The interactive commands keep their interactive ids (the names in <see cref="CommandHandler"/>), so these are the ids that an
/// agent runs, with explicit arguments (the records of SectorCommandArguments.cs).
/// </summary>
public static class SectorCommandIds
{
    /// <summary>Raises or lowers a surface of an area (<see cref="RaiseArguments"/>).</summary>
    public const string Raise = "geometry.raise";

    /// <summary>Moves the corners of an area by random steps (<see cref="RandomizeArguments"/>).</summary>
    public const string Randomize = "geometry.randomize";

    /// <summary>Moves the corners of a surface to the nearest step height (<see cref="SurfaceStepArguments"/>).</summary>
    public const string Realign = "geometry.realign";

    /// <summary>Converts a surface of an area to quads (<see cref="SurfaceStepArguments"/>).</summary>
    public const string ConvertToQuads = "geometry.convert-to-quads";

    /// <summary>Smooths a surface of an area (<see cref="SurfaceStepArguments"/>).</summary>
    public const string Smooth = "geometry.smooth";

    /// <summary>Gives every sector of an area the average height of its corners (<see cref="SurfaceStepArguments"/>).</summary>
    public const string Average = "geometry.average";

    /// <summary>Flips the split direction of a surface of an area (<see cref="FlipSplitArguments"/>).</summary>
    public const string FlipSplit = "geometry.flip-split";

    /// <summary>Grids the walls of an area (<see cref="GridWallsArguments"/>).</summary>
    public const string GridWalls = "geometry.grid-walls";

    /// <summary>Flattens a surface of a room or of an area of it (<see cref="FlattenArguments"/>).</summary>
    public const string Flatten = "geometry.flatten";

    /// <summary>Resets the geometry of a room or of an area of it (<see cref="ResetGeometryArguments"/>).</summary>
    public const string Reset = "geometry.reset";

    /// <summary>Gives the step halves of a surface of an area heights of their own, keeping the shape (<see cref="DetachHalvesArguments"/>).</summary>
    public const string DetachHalves = "geometry.detach-halves";

    /// <summary>Makes the detached step halves of a surface of an area flat at their apex again (<see cref="JoinHalvesArguments"/>).</summary>
    public const string JoinHalves = "geometry.join-halves";

    /// <summary>Adds a portal over an area of a room (<see cref="AddPortalArguments"/>).</summary>
    public const string AddPortal = "geometry.add-portal";

    /// <summary>Reads the sectors of an area: heights, kind, flags and diagonal splits (a Query, <see cref="GetSectorsArguments"/>, answering <see cref="SectorsResult"/>).</summary>
    public const string Get = "sectors.get";

    /// <summary>Sets the sectors of an area to a floor, a ceiling or a wall (<see cref="SetSectorKindArguments"/>).</summary>
    public const string SetKind = "sectors.set-kind";

    /// <summary>Toggles a flag of the sectors of an area (<see cref="SetSectorFlagArguments"/>).</summary>
    public const string SetFlag = "sectors.set-flag";

    /// <summary>Sets or rotates a diagonal step of the sectors of an area (<see cref="SetDiagonalArguments"/>).</summary>
    public const string SetDiagonal = "sectors.set-diagonal";

    /// <summary>Toggles the forced solid floor of the sectors of an area (<see cref="SectorAreaArguments"/>).</summary>
    public const string ToggleForceFloorSolid = "sectors.toggle-force-floor-solid";
}
