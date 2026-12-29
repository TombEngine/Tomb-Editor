#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks for floors and ceilings that do not lie in one plane, in the games whose collision knows no triangles (<see cref="SectorRules.HasTriangles"/>). Such a game holds one height and one slope for a whole
/// surface: the compiler takes the slope from three of the corners and the height from the highest one (of a ceiling, the lowest), and the drawn surface is another one.
/// </summary>
/// <remarks>
/// It finds folded surfaces, those that a ghost block bends, and flat diagonal steps, of which one half or both collide at another height, by the direction of the diagonal. The other diagonal steps have findings of their own
/// (<see cref="DiagonalStepsCheck"/>). A surface can be out of the reach of Lara, so a finding is a warning, one for each room. An opening of a portal has no collision and passes, and so does the open half of a
/// diagonal wall, which is one triangle.
/// </remarks>
public sealed class BentSurfacesCheck : ILevelCheck
{
    private static readonly FindingFormat s_bent = new("BentSurfaces.Bent", "The {2} of sector ({0}, {1}) is bent. {3} writes one slope for a whole floor or ceiling, so Lara stands and walks at another height than the drawn one there.");
    private static readonly FindingFormat s_step = new("BentSurfaces.Step", "The {2} of sector ({0}, {1}) has a diagonal step. {3} writes one slope for a whole floor or ceiling, so Lara stands and walks at another height than the drawn one there.");
    private static readonly FindingFormat s_several = new("BentSurfaces.Several", "{0} floors and ceilings of the room are bent or have a diagonal step. {1} writes one slope for a whole floor or ceiling, so Lara stands and walks at another height than the drawn one there.");
    private static readonly FindingFormat s_flatten = new("BentSurfaces.Flatten", "Move the corners until the whole surface is one flat or sloped plane, or keep Lara away from it.");
    private static readonly FindingFormat s_diagonalStep = new("BentSurfaces.DiagonalStep", "{0} with a diagonal step");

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

        if (sector.IsAnyWall || IsPlane(sector.GetCollisionSurface(floor)) || DiagonalStepIssues.Find(room, position, floor) != DiagonalStepIssue.None)
            return false;

        return (floor ? PortalConnections.OfFloor(room, position, true) : PortalConnections.OfCeiling(room, position, true)).TraversableType != RoomConnectionType.FullPortal;
    }

    private static LevelFinding? Check(Room room)
    {
        var found = new List<(VectorInt2 Sector, bool Floor, bool IsStep)>();

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                foreach (bool floor in (bool[])[true, false])
                {
                    if (IsBent(room, new VectorInt2(x, z), floor))
                        found.Add((new VectorInt2(x, z), floor, HasStep(room.Sectors[x, z].GetCollisionSurface(floor).WorldToClicks())));
                }
            }
        }

        if (found.Count == 0)
            return null;

        (VectorInt2 sector, bool isFloor, bool isStep) = found[0];
        string engine = room.Level.Settings.Engine.Name;

        FindingText message = found.Count > 1
            ? s_several.With(found.Count, engine)
            : (isStep ? s_step : s_bent).With(sector.X, sector.Y, PlaceTexts.Surface(isFloor), engine);

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, sector, message, s_flatten)
        {
            Places = LevelFindingPlace.OfSectors(found.Select(static surface =>
            {
                FindingText name = PlaceTexts.Surface(surface.Floor);

                return (surface.Sector, surface.IsStep ? s_diagonalStep.With(name) : name);
            }))
        };
    }

    // In clicks, as the game holds the heights. The two halves of a surface are one plane when they meet along the diagonal and the fourth corner is in the plane of the other three.
    private static bool IsPlane(SectorSurface surface)
    {
        SectorSurface held = surface.WorldToClicks();

        return !HasStep(held) && held.XnZp + held.XpZn == held.XpZp + held.XnZn;
    }

    private static bool HasStep(SectorSurface held)
        => held.DiagonalSplit != DiagonalSplit.None && held.GetStepRise() != (0, 0);
}
