#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the edges of water surfaces: a sector of which one triangle is the surface of the water and the other is solid, where the solid triangle shows the water too.
/// </summary>
/// <remarks>
/// It looks only at floor and ceiling portals between a room of water and a room without, with a textured surface. The solid triangle shows the water when it has the texture of the surface,
/// or when the room draws both triangles as one square.
/// </remarks>
public sealed class PoolEdgeCheck : ILevelCheck
{
    private static readonly FindingFormat s_floorSquare = new("PoolEdges.FloorSquare", "The floor of sector ({0}, {1}) is drawn as one square, so the water surface of its triangle at the {2} also covers the solid triangle at the {3}.");
    private static readonly FindingFormat s_ceilingSquare = new("PoolEdges.CeilingSquare", "The ceiling of sector ({0}, {1}) is drawn as one square, so the water surface of its triangle at the {2} also covers the solid triangle at the {3}.") { Kind = "PoolEdges.FloorSquare" };
    private static readonly FindingFormat s_splitSquare = new("PoolEdges.SplitSquare", "Split the {0} of the sector so that the solid triangle stays at the {1}, then texture that triangle with the ground around it.");
    private static readonly FindingFormat s_sameTexture = new("PoolEdges.SameTexture", "In sector ({0}, {1}) the solid triangle of the {2} at the {3} has the same texture as the water surface beside it.");
    private static readonly FindingFormat s_textureIt = new("PoolEdges.TextureIt", "Texture the solid triangle with the ground around it.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "poolEdges";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("PoolEdges.Name", "Pool edges");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("PoolEdges.Description",
        "Looks for sectors of which one triangle is water and the other is solid ground, where the solid one shows the texture of the water too.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => level.Rooms.Where(static room => room is not null && !room.Properties.Hidden).SelectMany(Check);

    private static IEnumerable<LevelFinding> Check(Room room)
    {
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                if (Check(room, x, z, floor: true) is { } floor)
                    yield return floor;

                if (Check(room, x, z, floor: false) is { } ceiling)
                    yield return ceiling;
            }
        }
    }

    private static LevelFinding? Check(Room room, int x, int z, bool floor)
    {
        Sector sector = room.Sectors[x, z];

        if ((floor ? sector.FloorPortal : sector.CeilingPortal)?.AdjoiningRoom is not { } other
            || (room.Properties.Type == RoomType.Water) == (other.Properties.Type == RoomType.Water)
            || SurfaceTriangles.Of(room, x, z, floor) is not { Difference: TriangleDifference.Portal } triangles)
        {
            return null;
        }

        (SurfaceTriangle surface, SurfaceTriangle solid) = triangles.First.Kind == TriangleKind.Portal ? (triangles.First, triangles.Second) : (triangles.Second, triangles.First);
        TextureArea water = sector.GetFaceTexture(triangles.IsOneFace ? triangles.First.Face : surface.Face);
        FindingText corner = PlaceTexts.Corner(solid.Corner);

        if (water.Texture is null || water.TextureIsInvisible)
            return null;

        if (triangles.IsOneFace)
        {
            return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, new VectorInt2(x, z),
                (floor ? s_floorSquare : s_ceilingSquare).With(x, z, PlaceTexts.Corner(surface.Corner), corner), s_splitSquare.With(PlaceTexts.Surface(floor), corner));
        }

        TextureArea ground = sector.GetFaceTexture(solid.Face);

        if (ground.Texture != water.Texture || ground.GetRect() != water.GetRect())
            return null;

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, new VectorInt2(x, z),
            s_sameTexture.With(x, z, PlaceTexts.Surface(floor), corner), s_textureIt);
    }
}
