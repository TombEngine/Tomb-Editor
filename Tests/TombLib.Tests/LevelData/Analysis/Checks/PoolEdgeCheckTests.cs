using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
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
        Texture(deck, new FaceRule(FaceSurfaces.Floor), s_water);

        LevelFinding finding = new PoolEdgeCheck().Run(level).Single();

        Assert.AreSame(deck, finding.Room);
        Assert.AreEqual(new VectorInt2(PoolFixture.Edge, PoolFixture.Edge), finding.Sector);
        StringAssert.Contains(finding.Message, "one square");
    }

    [TestMethod]
    public void ASplitEdgeIsFoundWhileBothHalvesShowTheWater_AndPassesOnceTheSolidHalfHasTheGround()
    {
        (Level level, Room deck, _) = PoolFixture.Build(DiagonalSplit.XpZn);
        Texture(deck, new FaceRule(FaceSurfaces.Floor), s_water);

        Assert.AreEqual(new VectorInt2(PoolFixture.Edge, PoolFixture.Edge), new PoolEdgeCheck().Run(level).Single().Sector);

        Texture(deck, new FaceRule(FaceSurfaces.Floor, Opening: FaceOpening.Solid), s_ice);

        Assert.AreEqual(0, new PoolEdgeCheck().Run(level).Count());
    }

    [TestMethod]
    public void AnOpeningThatIsNoWaterSurface_OrHasNoTexture_IsNoPoolEdge()
    {
        (Level level, Room deck, Room pool) = PoolFixture.Build();

        Assert.AreEqual(0, new PoolEdgeCheck().Run(level).Count(), "The surface has no texture.");

        Texture(deck, new FaceRule(FaceSurfaces.Floor), s_water);
        pool.Properties.Type = RoomType.Normal;

        Assert.AreEqual(0, new PoolEdgeCheck().Run(level).Count(), "A textured opening between two dry rooms is a grate or a glass floor.");
    }

    private static void Texture(Room room, FaceRule rule, TextureArea texture)
    {
        foreach (SectorFaceIdentity face in FaceSelector.Select(room, room.LocalArea, rule))
            room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, texture);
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
