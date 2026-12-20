using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Texturing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Tests.Infrastructure;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Analysis.Texturing;

/// <summary>
/// The texture consistency check on floors of rooms built in code: a face whose texture is turned against its neighbors, a face whose texture is shifted (also across a room
/// portal), squeezed and enlarged textures, and the seams it leaves alone because only another picture could hide them.
/// </summary>
[TestClass]
public class TextureConsistencyCheckTests
{
    private const int Tile = 64;
    private const int Row = 1;

    private static readonly RectangleInt2 s_firstTile = new(0, 0, Tile, Tile);

    [TestMethod]
    public void AFloorWhoseTextureIsTurnedAgainstItsNeighborsIsFound_WithTheTurnBackAsTheFix()
    {
        var texture = new TexturePictures.Picture(TexturePictures.Patterned(Tile, Tile, Tile));
        Room corridor = Corridor(6, x => Place(texture, s_firstTile, quarterTurns: x == 3 ? 1 : 0));

        TextureCheckReport report = Check(TexturedFaces.Of(corridor));
        TextureFinding finding = report.Findings.Single();

        Assert.AreEqual(TextureFindingKind.Turned, finding.Kind);
        Assert.AreEqual(new VectorInt2(3, Row), finding.Face.Identity.Position);
        CollectionAssert.AreEquivalent(new[] { 2, 4 }, finding.Neighbors.Select(static face => face.Identity.Position.X).ToArray());
        Assert.AreEqual(new TileOrientation(3, false), finding.Fix!.Change);
        Assert.AreEqual(new TexturePlacement(s_firstTile, default), finding.Fix.Placement);
        Assert.IsTrue(finding.MeasureAfterFix < finding.Measure * 0.5);
        Assert.AreEqual(1, report.SeamlessEdges, "Only the edge between the first two floors joins.");
    }

    [TestMethod]
    public void AFloorWhoseTextureIsShiftedIsFound_WithTheTileThatContinuesItsNeighborsAsTheFix()
    {
        // The texture repeats its pattern every tile, so a rectangle shifted by a quarter tile shows the pattern out of step with the neighbors.
        var texture = new TexturePictures.Picture(TexturePictures.Patterned(2 * Tile, Tile, Tile));
        Room corridor = Corridor(6, x => Place(texture, x == 3 ? new RectangleInt2(16, 0, 16 + Tile, Tile) : s_firstTile));

        TextureFinding finding = Check(TexturedFaces.Of(corridor)).Findings.Single();

        Assert.AreEqual(TextureFindingKind.Misaligned, finding.Kind);
        Assert.AreEqual(new VectorInt2(3, Row), finding.Face.Identity.Position);
        Assert.AreEqual(2, finding.Neighbors.Count, "The fix that continues the left neighbor also continues the right one.");
        Assert.AreEqual(new TexturePlacement(s_firstTile, default), finding.Fix!.Placement);
        Assert.IsNull(finding.Fix.Change);
    }

    [TestMethod]
    public void AShiftIsFoundAcrossAPortal_BetweenTheFloorsOfTwoRooms()
    {
        var texture = new TexturePictures.Picture(TexturePictures.Patterned(2 * Tile, Tile, Tile));
        (_, Room west, Room east) = SpatialLevels.TwoRooms();

        west.Sectors[6, 2].SetFaceTexture(SectorFace.Floor, Place(texture, s_firstTile));
        east.Sectors[1, 2].SetFaceTexture(SectorFace.Floor, Place(texture, new RectangleInt2(24, 0, 24 + Tile, Tile)));

        TextureFinding finding = Check([.. TexturedFaces.Of(west), .. TexturedFaces.Of(east)]).Findings.Single();

        Assert.AreEqual(TextureFindingKind.Misaligned, finding.Kind);
        Assert.AreSame(east, finding.Face.Room);
        Assert.AreSame(west, finding.Neighbors.Single().Room);
    }

    [TestMethod]
    public void TheSeamsOfATileThatDoesNotRepeat_AndOfUnrelatedPicturesAreCountedButNotFound()
    {
        // A ramp from dark to bright never joins a copy of itself on the bright side; the last floor shows a tile of another color.
        ImageC page = TexturePictures.ColoredTiles(2 * Tile, Tile, Tile);

        for (int y = 0; y < Tile; y++)
        {
            for (int x = 0; x < Tile; x++)
                page.SetPixel(x, y, (byte)(x * 4), (byte)(x * 4), (byte)(x * 4));
        }

        var texture = new TexturePictures.Picture(page);
        Room corridor = Corridor(7, x => Place(texture, x == 5 ? new RectangleInt2(Tile, 0, 2 * Tile, Tile) : s_firstTile));

        TextureCheckReport report = Check(TexturedFaces.Of(corridor));

        Assert.AreEqual(0, report.Findings.Count);
        Assert.AreEqual(4, report.Edges);
        Assert.AreEqual(4, report.InherentSeams + report.OtherSeams + report.SeamlessEdges);
        Assert.IsTrue(report.InherentSeams >= 2, "The ramp floors meet each other plainly repeated.");
    }

    [TestMethod]
    public void ASqueezedTextureAndATextureLargerThanOnTheOtherFacesAreFound()
    {
        var texture = new TexturePictures.Picture(TexturePictures.ColoredTiles(Tile, Tile, Tile));
        Room corridor = Corridor(9, x => x switch
        {
            1 => Place(texture, new RectangleInt2(0, 0, Tile, 16)),
            7 => Place(texture, new RectangleInt2(0, 0, 16, 16)),
            _ => Place(texture, s_firstTile)
        });

        TextureCheckReport report = Check(TexturedFaces.Of(corridor), new TextureCheckOptions(Turned: false, Misaligned: false));
        TextureFinding stretched = report.Findings.Single(static finding => finding.Kind == TextureFindingKind.Stretched);
        TextureFinding scaled = report.Findings.Single(static finding => finding.Kind == TextureFindingKind.Scale);

        Assert.AreEqual(1, stretched.Face.Identity.Position.X);
        Assert.AreEqual(4.0, stretched.Measure / stretched.Reference, 0.01, "The face shows 64 pixels one way and 16 the other over one sector.");
        Assert.AreEqual(7, scaled.Face.Identity.Position.X);
        Assert.AreEqual(16.0, scaled.Measure, 0.01, "Pixels per sector.");
        Assert.AreEqual(64.0, scaled.Reference, 0.01);
    }

    // A corridor of one row of open sectors along X (sectors 1 to length - 2), each floor textured as the function gives it.
    private static Room Corridor(int length, Func<int, TextureArea> floor)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room room = builder.AddRoom("Corridor", length, 3).Room;

        builder.Build();

        for (int x = 1; x < length - 1; x++)
            room.Sectors[x, Row].SetFaceTexture(SectorFace.Floor, floor(x));

        return room;
    }

    private static TextureArea Place(Texture texture, RectangleInt2 pixels, int quarterTurns = 0)
        => TextureAreas.FromRectangle(texture, pixels, quarterTurns, false, BlendMode.Normal, false);

    private static TextureCheckReport Check(IReadOnlyList<TexturedFace> faces, TextureCheckOptions? options = null)
        => TextureConsistencyCheck.Run(faces, options ?? new TextureCheckOptions(), static _ => Tile);
}
