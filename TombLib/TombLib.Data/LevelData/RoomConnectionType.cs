#nullable enable

namespace TombLib.LevelData;

/// <summary>The part of a sector where a portal in the floor or the ceiling is open. A triangle has the name of the corner at its right angle.</summary>
public enum RoomConnectionType
{
    NoPortal,
    TriangularPortalXnZn,
    TriangularPortalXpZn,
    TriangularPortalXnZp,
    TriangularPortalXpZp,
    FullPortal
}
