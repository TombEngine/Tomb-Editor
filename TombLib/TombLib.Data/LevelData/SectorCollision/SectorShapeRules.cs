#nullable enable

using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.SectorCollision;

/// <summary>
/// The points where the compilers read a floor or ceiling of a sector differently: the unit of heights and the shape they give the step half of a
/// diagonal step. <see cref="RoomSectorShape"/> holds everything they share. TombEngine stores a plane per triangle and writes the step half as the
/// editor draws it; the classic triangle encoding shares the corner values of the two triangles, so it has one step for both corners on the diagonal.
/// </summary>
internal abstract class SectorShapeRules
{
    private protected SectorShapeRules() { }

    /// <summary>Gets the rules of the classic compiler for the engines that read triangles: heights in clicks, one diagonal step for both corners on the diagonal.</summary>
    public static SectorShapeRules Classic { get; } = new ClassicSectorShapeRules(hasTriangles: true);

    /// <summary>Gets the rules of the classic compiler for TR1 and TR2, which have one slope for a whole surface.</summary>
    public static SectorShapeRules OneSlope { get; } = new ClassicSectorShapeRules(hasTriangles: false);

    /// <summary>Gets the rules of the TombEngine compiler: heights in world units, a step of its own at each corner on the diagonal.</summary>
    public static SectorShapeRules TombEngine { get; } = new TombEngineSectorShapeRules();

    /// <summary>Gets the rules that the classic compiler has for an engine.</summary>
    /// <param name="rules">What the collision of the engine of the level holds.</param>
    public static SectorShapeRules OfClassic(SectorRules rules)
        => rules.HasTriangles ? Classic : OneSlope;

    /// <summary>Converts the heights of a surface to the height unit of the engine.</summary>
    /// <param name="surface">The surface, in world units.</param>
    internal abstract SectorSurface ToEngineUnits(SectorSurface surface);

    /// <summary>Gets the heights of a surface with a diagonal step or wall: where the second triangle is, and how much higher it is on the diagonal.</summary>
    /// <param name="heights">The corner heights of the surface with the ghost block added, and no step.</param>
    /// <param name="surface">The surface without the ghost block, in the height unit of the engine; its <see cref="SectorSurface.DiagonalSplit"/> is
    /// not <see cref="SectorEnums.DiagonalSplit.None"/>.</param>
    /// <param name="ghost">The corner offsets of the ghost block, in the height unit of the engine, or zeros.</param>
    /// <param name="wall">Whether the sector is a wall, so the main half is the diagonal wall.</param>
    internal abstract ShapeHeights ReadDiagonalStep(ShapeHeights heights, SectorSurface surface, SectorSurface ghost, bool wall);
}
