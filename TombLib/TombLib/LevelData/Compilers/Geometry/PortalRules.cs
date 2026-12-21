#nullable enable

using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// The points where the compilers build floor and ceiling portals differently: the unit their portal planes are built in, clicks or world units.
/// <see cref="PortalBuilder"/> holds what they share.
/// </summary>
internal abstract class PortalRules
{
    private protected PortalRules() { }

    /// <summary>
    /// Gets the length of one sector in the unit of the plane heights. The normal of a floor or ceiling portal is built from the slopes of its plane on X
    /// and Z (the rise over one sector) with this as the Y part, so that it stands on the plane.
    /// </summary>
    public abstract int SectorLength { get; }

    /// <summary>Gets a floor or ceiling surface with its heights in the unit the portal planes are built in.</summary>
    /// <param name="surface">The surface, in world units.</param>
    public abstract SectorSurface ToPlaneUnits(SectorSurface surface);

    /// <summary>Gets the world height (Y up) of a height of a portal plane of a room.</summary>
    /// <param name="room">The room that owns the portal.</param>
    /// <param name="planeHeight">The height of the plane, relative to the room, in the unit the plane is built in.</param>
    public abstract int ToWorldHeight(Room room, int planeHeight);
}
