#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// A place where the generator came back to a room on its way through the portals, which only a broken level has. The sectors that it looked for there count as out of reach.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="Sector">The sector with the portal, or <see langword="null"/> when only the room is known.</param>
public readonly record struct PathfindingPortalLoop(Room Room, VectorInt2? Sector);
