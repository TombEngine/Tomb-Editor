#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// Something that is wrong with the pathfinding data of a level (<see cref="PathfindingPreview.Warnings"/>).
/// </summary>
/// <param name="Kind">What it is.</param>
/// <param name="Room">The room, or <see langword="null"/> when it concerns the level as a whole.</param>
/// <param name="Sector">The sector of the room, or <see langword="null"/> when only the room is known.</param>
public sealed record PathfindingWarning(PathfindingWarningKind Kind, Room? Room = null, VectorInt2? Sector = null);

/// <summary>What a <see cref="PathfindingWarning"/> tells.</summary>
public enum PathfindingWarningKind
{
    /// <summary>The portals of the room lead in a circle.</summary>
    PortalLoop,

    /// <summary>The room lies outside the map.</summary>
    RoomOutsideMap,

    /// <summary>The level has fewer boxes than its engine needs.</summary>
    TooFewBoxes,

    /// <summary>The boxes reached the limit of the engine.</summary>
    TooManyBoxes,

    /// <summary>The overlaps reached the limit of the engine.</summary>
    TooManyOverlaps
}
