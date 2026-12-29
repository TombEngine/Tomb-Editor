using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check for solid triangles at the edge of a pool that show the water.</summary>
[TestClass]
public class PoolEdgeCheckTests
{
    private static readonly LevelTexture s_texture = new();
    private static readonly TextureArea s_water = Tile(0);
    private static readonly TextureArea s_ice = Tile(64);

    [TestMethod]
    public void AnEdgeDrawnAsOneSquareIsFound_BecauseTheWaterCoversTheSolidHalf()
    {
        (Level level, Room deck, _) = PoolFixture.Build();
        TextureFloor(deck, s_water);

        LevelFinding finding = new PoolEdgeCheck().Run(level).Single();

        Assert.AreSame(deck, finding.Room);
        Assert.AreEqual(new VectorInt2(PoolFixture.Edge, PoolFixture.Edge), finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), "one square");
    }

    [TestMethod]
    public void ASplitEdgeIsFoundWhileBothHalvesShowTheWater_AndPassesOnceTheSolidHalfHasTheGround()
    {
        (Level level, Room deck, _) = PoolFixture.Build(DiagonalSplit.XpZn);
        TextureFloor(deck, s_water);

        Assert.AreEqual(new VectorInt2(PoolFixture.Edge, PoolFixture.Edge), new PoolEdgeCheck().Run(level).Single().Sector);

        TextureSolidFloor(deck, s_ice);

        Assert.AreEqual(0, new PoolEdgeCheck().Run(level).Count());
    }

    [TestMethod]
    public void AnOpeningThatIsNoWaterSurface_OrHasNoTexture_IsNoPoolEdge()
    {
        (Level level, Room deck, Room pool) = PoolFixture.Build();

        Assert.AreEqual(0, new PoolEdgeCheck().Run(level).Count(), "The surface has no texture.");

        TextureFloor(deck, s_water);
        pool.Properties.Type = RoomType.Normal;

        Assert.AreEqual(0, new PoolEdgeCheck().Run(level).Count(), "A textured opening between two dry rooms is a grate or a glass floor.");
    }

    // Gives both triangles of every floor the texture.
    private static void TextureFloor(Room room, TextureArea texture)
    {
        foreach (Sector sector in room.Sectors)
        {
            if (sector.IsFullWall)
                continue;

            sector.SetFaceTexture(SectorFace.Floor, texture);
            sector.SetFaceTexture(SectorFace.Floor_Triangle2, texture);
        }
    }

    // Gives the texture to the triangles of the floor that are solid ground; a square that is drawn as one face with an open triangle shows the portal.
    private static void TextureSolidFloor(Room room, TextureArea texture)
    {
        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                if (SurfaceTriangles.Of(room, x, z, floor: true) is not { } triangles || (triangles.IsOneFace && triangles.Difference == TriangleDifference.Portal))
                    continue;

                foreach (SurfaceTriangle triangle in new[] { triangles.First, triangles.Second }.Where(static triangle => triangle.Kind == TriangleKind.Solid))
                    room.Sectors[x, z].SetFaceTexture(triangle.Face, texture);
            }
        }
    }

    private static TextureArea Tile(float x)
    {
        return new TextureArea
        {
            Texture = s_texture,
            TexCoord0 = new Vector2(x, 0),
            TexCoord1 = new Vector2(x + 64, 0),
            TexCoord2 = new Vector2(x + 64, 64),
            TexCoord3 = new Vector2(x, 64)
        };
    }
}
