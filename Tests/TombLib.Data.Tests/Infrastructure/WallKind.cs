namespace TombLib.Data.Tests.Infrastructure;

/// <summary>
/// The kinds of walls that the room geometry builds from the heights of two sectors, or of the two halves of one sector. A wall of each kind is open or solid at other places.
/// </summary>
public enum WallKind
{
    /// <summary>The side of a floor sector toward the next one: solid below its floor and above its ceiling.</summary>
    OpenSector,

    /// <summary>The same for a floor sector whose floor and ceiling have a diagonal split with the step half on that side.</summary>
    OpenSectorWithDiagonalStep,

    /// <summary>A wall sector or a textured portal: solid everywhere.</summary>
    SolidWall,

    /// <summary>The side of a diagonal wall with the open half of the wall sector behind it: solid below the floor and above the ceiling of the open half.</summary>
    OpenSideOfDiagonalWall,

    /// <summary>The wall along the diagonal of a diagonal wall: solid everywhere.</summary>
    DiagonalWall,

    /// <summary>The wall along the diagonal of a floor step: solid between the step half and the main half of the floor.</summary>
    DiagonalFloorStep,

    /// <summary>The wall along the diagonal of a ceiling step: solid between the main half and the step half of the ceiling.</summary>
    DiagonalCeilingStep
}
