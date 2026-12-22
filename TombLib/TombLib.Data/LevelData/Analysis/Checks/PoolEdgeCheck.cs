#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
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
    /// <summary>The id of the check.</summary>
    public const string CheckId = "poolEdges";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Pool edges: sectors of which one triangle is a textured water surface and the other is solid ground, where the solid triangle shows the texture of the water too, so that Lara "
            + "stands on water.";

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
        string name = floor ? "floor" : "ceiling";

        if (water.Texture is null || water.TextureIsInvisible)
            return null;

        if (triangles.IsOneFace)
        {
            return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, new VectorInt2(x, z),
                $"The {name} of sector ({x}, {z}) is drawn as one square, so the water surface of its triangle at {surface.Corner} also covers the solid triangle at {solid.Corner}.",
                $"Split the {name} of the sector (sectors.set-diagonal, again until sectors.get gives the solid triangle at {solid.Corner} as now), then texture that triangle with the ground "
                    + "around it (textures.apply with opening solid).");
        }

        TextureArea ground = sector.GetFaceTexture(solid.Face);

        if (ground.Texture != water.Texture || ground.GetRect() != water.GetRect())
            return null;

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, new VectorInt2(x, z),
            $"In sector ({x}, {z}) the solid triangle of the {name} at {solid.Corner} has the same texture as the water surface beside it.",
            "Texture the solid triangle with the ground around it (textures.apply with opening solid).");
    }
}
