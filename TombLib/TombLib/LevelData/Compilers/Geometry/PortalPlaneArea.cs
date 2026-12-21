#nullable enable

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>A plane of a floor or ceiling portal and the rectangle of the sectors of the portal that lie in it.</summary>
/// <param name="Plane">The plane, in the height unit of the <see cref="PortalRules"/> that built it.</param>
/// <param name="Area">The smallest rectangle of sectors of the room that holds every sector in the plane.</param>
internal readonly record struct PortalPlaneArea(PortalPlane Plane, RectangleInt2 Area);
