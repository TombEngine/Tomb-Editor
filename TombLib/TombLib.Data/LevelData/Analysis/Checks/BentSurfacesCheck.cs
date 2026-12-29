#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorCollision;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks for floors and ceilings that do not lie in one plane, in the games whose collision knows no triangles (<see cref="SectorRules.HasTriangles"/>). Such a game holds one height and one slope for a whole
/// surface: the compiler takes the slope from three of the corners and the height from the highest one (of a ceiling, the lowest), and the drawn surface is another one.
/// </summary>
/// <remarks>
/// It finds folded surfaces, those that a ghost block bends, and flat diagonal steps, of which one half or both collide at another height, by the direction of the diagonal. The other diagonal steps and the diagonal walls
/// have findings of their own (<see cref="DiagonalStepsCheck"/>). An opening of a portal has no collision and passes. A surface can be out of the reach of Lara, so a finding is a warning, one for each room, and a note when
/// only ceilings are found.
/// </remarks>
public sealed class BentSurfacesCheck : ILevelCheck
{
    private static readonly FindingFormat s_bent = new("BentSurfaces.Bent", "The {2} of sector ({0}, {1}) is bent. {3} writes one slope for the whole {2}, so Lara does not collide with it as it is drawn.");
    private static readonly FindingFormat s_step = new("BentSurfaces.Step", "The {2} of sector ({0}, {1}) has a diagonal step. {3} writes one slope for the whole {2}, so Lara does not collide with it as it is drawn.") { Kind = "BentSurfaces.Bent" };
    private static readonly FindingFormat s_several = new("BentSurfaces.Several", "{0} floors and ceilings of the room are not one plane. {1} writes one slope for a whole floor or ceiling, so Lara does not collide with them as they are drawn.") { Kind = "BentSurfaces.Bent" };
    private static readonly FindingFormat s_severalCeilings = new("BentSurfaces.SeveralCeilings", "{0} ceilings of the room are not one plane. {1} writes one slope for a whole ceiling, so Lara does not collide with them as they are drawn.") { Kind = "BentSurfaces.Bent" };
    private static readonly FindingFormat s_flatten = new("BentSurfaces.Flatten", "Move the corners until the whole surface is one flat or sloped plane, or keep Lara away from it.");
    private static readonly FindingFormat s_diagonalStep = new("BentSurfaces.DiagonalStep", "{0} with a diagonal step");

    private enum Shape { Bent, Step }

    /// <summary>The id of the check.</summary>
    public const string CheckId = "bentSurfaces";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("BentSurfaces.Name", "Bent floors and ceilings");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("BentSurfaces.Description",
        "Looks for floors and ceilings that are not one plane, in the games whose collision knows no triangles, so Lara does not collide with them as they are drawn.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        if (level.Settings.Engine.Sectors.HasTriangles)
            return [];

        return level.ExistingRooms.Where(static room => !room.Properties.Hidden).Select(Check).OfType<LevelFinding>();
    }

    /// <summary>Gets whether a floor or a ceiling collides as another surface than the drawn one, in a game without triangles, and no other check says so.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The sector, in the coordinates of the room.</param>
    /// <param name="floor">Whether to look at the floor instead of the ceiling.</param>
    public static bool IsBent(Room room, VectorInt2 position, bool floor)
    {
        Sector sector = room.Sectors[position.X, position.Y];

        if (sector.IsFullWall)
            return false;

        // Beside a diagonal wall the game has the slope of the open half, which is one triangle. That the solid half is not solid there is a finding of the check for diagonal steps and walls.
        SectorSurface surface = sector.GetCollisionSurface(floor);

        if (sector.IsAnyWall && surface.DiagonalSplit != DiagonalSplit.None)
            return false;

        if (IsPlane(surface) || DiagonalStepIssues.Find(room, position, floor) is not (DiagonalStepIssue.None or DiagonalStepIssue.OpenWall))
            return false;

        return (floor ? PortalConnections.OfFloor(room, position, true) : PortalConnections.OfCeiling(room, position, true)).TraversableType != RoomConnectionType.FullPortal;
    }

    private static LevelFinding? Check(Room room)
    {
        var found = new List<(VectorInt2 Sector, bool Floor, Shape Shape)>();

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                foreach (bool floor in (bool[])[true, false])
                {
                    if (IsBent(room, new VectorInt2(x, z), floor))
                        found.Add((new VectorInt2(x, z), floor, ShapeOf(room.Sectors[x, z], floor)));
                }
            }
        }

        if (found.Count == 0)
            return null;

        (VectorInt2 sector, bool isFloor, Shape shape) = found[0];
        string engine = room.Level.Settings.Engine.Name;
        bool hasFloor = found.Any(static surface => surface.Floor);

        FindingText message = found.Count > 1
            ? (hasFloor ? s_several : s_severalCeilings).With(found.Count, engine)
            : FormatOf(shape).With(sector.X, sector.Y, PlaceTexts.Surface(isFloor), engine);

        // Lara walks on the floors. The ceilings can be high above her, as those of a cave are.
        LevelFindingSeverity severity = hasFloor ? LevelFindingSeverity.Warning : LevelFindingSeverity.Information;

        return new LevelFinding(CheckId, severity, room, sector, message, s_flatten)
        {
            Places = LevelFindingPlace.OfSectors(found.Select(static surface => (surface.Sector, Describe(surface.Shape, PlaceTexts.Surface(surface.Floor)))))
        };
    }

    private static Shape ShapeOf(Sector sector, bool floor)
        => HasStep(sector.GetCollisionSurface(floor).WorldToClicks()) ? Shape.Step : Shape.Bent;

    private static FindingFormat FormatOf(Shape shape) => shape switch
    {
        Shape.Step => s_step,
        _ => s_bent
    };

    private static FindingText Describe(Shape shape, FindingText surface) => shape switch
    {
        Shape.Step => s_diagonalStep.With(surface),
        _ => surface
    };

    // In clicks, as the game holds the heights. The two halves of a surface are one plane when they meet along the diagonal and the fourth corner is in the plane of the other three.
    private static bool IsPlane(SectorSurface surface)
    {
        SectorSurface held = surface.WorldToClicks();

        return !HasStep(held) && held.XnZp + held.XpZn == held.XpZp + held.XnZn;
    }

    private static bool HasStep(SectorSurface held)
        => held.DiagonalSplit != DiagonalSplit.None && held.GetStepRise() != (0, 0);
}
