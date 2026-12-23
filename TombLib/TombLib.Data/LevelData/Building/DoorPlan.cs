#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Building;

/// <summary>Where a door goes and how it turns, as <see cref="DoorPlanner"/> planned it.</summary>
/// <param name="Sector">The sector of the door, in its room.</param>
/// <param name="Blocks">The side of the sector that the door closes.</param>
/// <param name="RotationY">The rotation of the door around the vertical axis, in degrees.</param>
/// <param name="BlockedSector">The sector next to the door on that side, which the engine makes impassable while the door is shut; it may be on the border of the room.</param>
/// <param name="BlockedIsPortal">Whether the blocked sector is a wall portal, so the door also closes the matching sector of the room beyond.</param>
/// <param name="Clearance">The least room between floor and ceiling of the sector of the door and the blocked sector (the blocked sector counts only when it is open floor of the room).</param>
/// <param name="Notes">What else the agent should know, in words; empty when nothing.</param>
public sealed record DoorPlan(
    VectorInt2 Sector,
    Direction Blocks,
    float RotationY,
    VectorInt2 BlockedSector,
    bool BlockedIsPortal,
    int Clearance,
    IReadOnlyList<string> Notes);

/// <summary>Where an object that hangs on a wall (a switch, a key hole) goes and how it turns, as <see cref="DoorPlanner"/> planned it.</summary>
/// <param name="Sector">The sector in front of the wall, where Lara stands to use the object, in its room.</param>
/// <param name="Wall">The side of the sector where the wall is.</param>
/// <param name="RotationY">The rotation of the object around the vertical axis, in degrees: the way Lara faces when she uses it.</param>
public sealed record WallFixturePlan(VectorInt2 Sector, Direction Wall, float RotationY);
