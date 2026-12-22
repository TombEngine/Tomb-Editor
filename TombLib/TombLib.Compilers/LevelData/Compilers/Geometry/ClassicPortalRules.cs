#nullable enable

using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// The portal rules of the classic compiler. The classic engines keep floor heights in clicks (256 world units), so the portal planes are built in
/// clicks: the surfaces and the height of the room are rounded to clicks, and a sector is four clicks long.
/// </summary>
internal sealed class ClassicPortalRules : PortalRules
{
    private ClassicPortalRules() { }

    /// <summary>Gets the rules instance.</summary>
    public static ClassicPortalRules Instance { get; } = new();

    public override int SectorLength => (int)Level.SectorSizeUnit / Level.FullClickHeight;

    public override SectorSurface ToPlaneUnits(SectorSurface surface)
        => surface.WorldToClicks();

    public override int ToWorldHeight(Room room, int planeHeight)
        => Clicks.ToWorld(Clicks.FromWorld(room.Position.Y) + planeHeight);
}
