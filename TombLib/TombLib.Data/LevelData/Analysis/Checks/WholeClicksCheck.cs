#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that the floors and the ceilings are at whole clicks in the engines whose collision holds heights in clicks (<see cref="SectorRules.HeightGrain"/>). Other heights are drawn as
/// they are but collide at a whole click, so Lara sinks into the floor or floats over it.
/// </summary>
/// <remarks>
/// Such a height can be meant, for deep snow that the feet of Lara sink into for example, so the finding is a warning, one for each room. An opening of a portal has no collision and passes,
/// and so do the extra splits of the walls, which are only drawn.
/// </remarks>
public sealed class WholeClicksCheck : ILevelCheck
{
    private static readonly SectorEdge[] s_corners = [SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn];

    private static readonly FindingFormat s_room = new("WholeClicks.Room", "The room stands at the height {0}, which is not a whole number of clicks ({1} units).") { Kind = "WholeClicks.Sector" };
    private static readonly FindingFormat s_sector = new("WholeClicks.Sector", "Sector ({1}, {2}) is not at a whole number of clicks ({0} units): {3}.");
    private static readonly FindingFormat s_sectors = new("WholeClicks.Sectors", "The floor or the ceiling of {1} sectors is not at a whole number of clicks ({0} units).") { Kind = "WholeClicks.Sector" };
    private static readonly FindingFormat s_effect = new("WholeClicks.Effect", "It is drawn there, but Lara collides with it at whole clicks, so she sinks in or floats.");
    private static readonly FindingFormat s_move = new("WholeClicks.Move", "Move the heights to whole clicks, unless the offset is meant for looks, such as deep snow.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "wholeClicks";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("WholeClicks.Name", "Heights between clicks");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("WholeClicks.Description",
        "Looks for floors, ceilings and rooms that are not at whole clicks, in the engines whose collision knows whole clicks only.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        int grain = level.Settings.Engine.Sectors.HeightGrain;

        if (grain == 1)
            return [];

        return level.Rooms.Where(static room => room is not null && !room.Properties.Hidden).Select(room => Check(room, grain)).OfType<LevelFinding>();
    }

    private static LevelFinding? Check(Room room, int grain)
    {
        var surfaces = new List<(VectorInt2 Sector, FindingText Text)>();

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                foreach (bool floor in (bool[])[true, false])
                {
                    if (!IsWhole(room, x, z, floor, grain))
                        surfaces.Add((new VectorInt2(x, z), PlaceTexts.Surface(floor)));
                }
            }
        }

        bool roomIsWhole = room.Position.Y % grain == 0;

        if (surfaces.Count == 0 && roomIsWhole)
            return null;

        IReadOnlyList<LevelFindingPlace> places = LevelFindingPlace.OfSectors(surfaces);
        List<FindingText> sentences = [];

        if (!roomIsWhole)
            sentences.Add(s_room.With(room.Position.Y, grain));

        if (places.Count > 0)
            sentences.Add(s_sectors.With(grain, places.Count));
        else if (surfaces.Count > 0)
            sentences.Add(s_sector.With(grain, surfaces[0].Sector.X, surfaces[0].Sector.Y, FindingText.List(surfaces.Select(static surface => surface.Text))));

        sentences.Add(s_effect);

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, surfaces.Count > 0 ? surfaces[0].Sector : null,
            FindingText.List(sentences, separator: " "), s_move) { Id = s_sector.Kind, Places = places };
    }

    private static bool IsWhole(Room room, int x, int z, bool floor, int grain)
    {
        var position = new VectorInt2(x, z);

        if (room.Sectors[x, z].IsFullWall || (floor ? PortalConnections.OfFloor(room, position) : PortalConnections.OfCeiling(room, position)).AnyType == RoomConnectionType.FullPortal)
            return true;

        SectorSurface surface = floor ? room.Sectors[x, z].Floor : room.Sectors[x, z].Ceiling;

        if (SurfaceTriangles.Of(room, x, z, floor) is not { } triangles)
            return true;

        // The solid half of a diagonal wall has no surface, whatever heights its corners hold.
        return IsWholeTriangle(triangles.First) && IsWholeTriangle(triangles.Second);

        bool IsWholeTriangle(SurfaceTriangle triangle)
            => triangle.Kind == TriangleKind.Wall
                || s_corners.Where(corner => corner != SurfaceTriangles.Opposite(triangle.Corner)).All(corner => surface.GetHeight(corner, surface.HalfOf(triangle.Face)) % grain == 0);
    }
}
