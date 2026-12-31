using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombLib.Tests.Rendering;

/// <summary>The sector coloring of the geometry view tints the faces next to a T-junction with the seam crack color of the scheme, only while seam cracks are drawn.</summary>
[TestClass]
public class SectorTexturesTests
{
    [TestMethod]
    public void OnlyTheFaceWhoseEdgeAJunctionSplitsTakesATint_WhileSeamCracksAreDrawn()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder corridor = builder.AddRoom("Corridor", 12, 3);

        // The raised sector (3, 1) splits the edges of the border walls beside it; the wall at (7, 0) is far from it.
        corridor.Floor(new RectangleInt2(3, 1, 3, 1), 512);
        builder.Build();

        Room room = corridor.Room;
        var textures = new SectorTextureDefault { DrawSeamCracks = true };
        ColorScheme scheme = textures.ColoringInfo.SectorColorScheme;

        Vector4 beside = textures.Get(room, 2, 0, SectorFace.Wall_PositiveZ_Middle).Color;
        Vector4 step = textures.Get(room, 3, 1, SectorFace.Wall_NegativeX_QA).Color;
        Vector4 far = textures.Get(room, 7, 0, SectorFace.Wall_PositiveZ_Middle).Color;

        textures.DrawSeamCracks = false;

        Assert.AreEqual(Vector4.Lerp(scheme.ColorWall, scheme.ColorSeamCrack, 0.35f), beside, "The wall whose edge the step splits.");
        Assert.AreEqual(scheme.ColorWallLower, step, "The step that meets the split edge has no fault.");
        Assert.AreEqual(scheme.ColorWall, far);
        Assert.AreEqual(scheme.ColorWall, textures.Get(room, 2, 0, SectorFace.Wall_PositiveZ_Middle).Color);
        Assert.AreEqual(SectorTexture.None, textures.Get(room, 2, 0, SectorFace.Wall_PositiveZ_Middle).SectorTexture, "The tint draws no icon.");
    }

    [TestMethod]
    [DataRow(DiagonalSplit.XnZp)]
    [DataRow(DiagonalSplit.XpZp)]
    [DataRow(DiagonalSplit.XpZn)]
    [DataRow(DiagonalSplit.XnZn)]
    public void TheSlideArrowsOfADiagonalStep_DoNotDependOnTheDiagonalThatTheHeightsWouldGive(DiagonalSplit split)
    {
        // The floor data of TR4 has one step for both ends of the diagonal, so the half that is drawn flat slides there as well.
        foreach ((TRVersion.Game game, int slides) in new[] { (TRVersion.Game.TombEngine, 1), (TRVersion.Game.TR4, 2) })
        {
            List<SectorTexture> arrows = SlideArrows(game, split, splitToggled: false);

            Assert.AreEqual(slides, arrows.Count(static arrow => arrow != SectorTexture.None), $"{game}");
            CollectionAssert.AreEqual(arrows, SlideArrows(game, split, splitToggled: true), $"{game}");
        }
    }

    // Gets the arrows on the two halves of a step whose main half rises along X.
    private static List<SectorTexture> SlideArrows(TRVersion.Game game, DiagonalSplit split, bool splitToggled)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 6);

        hall.FloorCorners(2, 2, xnZp: 0, xpZp: 1024, xpZn: 1024, xnZn: 0, split, splitToggled);
        builder.Build();

        var textures = new SectorTextureDefault { DrawSlideDirections = true };

        return
        [
            textures.Get(hall.Room, 2, 2, SectorFace.Floor).SectorTexture,
            textures.Get(hall.Room, 2, 2, SectorFace.Floor_Triangle2).SectorTexture
        ];
    }
}
