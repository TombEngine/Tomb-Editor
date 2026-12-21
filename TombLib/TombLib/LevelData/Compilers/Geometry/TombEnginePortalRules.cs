#nullable enable

using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>The portal rules of the TombEngine compiler: the portal planes are built in world units, as TombEngine keeps its heights.</summary>
internal sealed class TombEnginePortalRules : PortalRules
{
    private TombEnginePortalRules() { }

    /// <summary>Gets the rules instance.</summary>
    public static TombEnginePortalRules Instance { get; } = new();

    // The classic value, four: a sector in clicks, while these plane heights are world units, so the normal of a sloped portal leans far toward the level.
    public override int NormalRise => 4;

    public override SectorSurface ToPlaneUnits(SectorSurface surface)
        => surface;

    public override int ToWorldHeight(Room room, int planeHeight)
        => room.Position.Y + planeHeight;
}
