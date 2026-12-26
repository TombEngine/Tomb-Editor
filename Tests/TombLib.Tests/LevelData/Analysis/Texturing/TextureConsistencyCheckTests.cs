using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Texturing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Tests.Infrastructure;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Analysis.Texturing;

/// <summary>
/// The texture consistency check on rooms built in code: a face whose texture is turned against its neighbors (a floor, a ceiling and a wall), a face whose texture is shifted
/// (also across a room portal), squeezed and enlarged textures, and the seams it leaves alone because only another picture, or a change of a whole run of faces, could hide them.
/// Ceilings are stored with their triangles reversed, so their corners are checked against the floors below them, which show the same texture coordinates at the same corners.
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
        Assert.AreEqual(1, report.Edges!.Seamless, "Only the edge between the first two floors joins.");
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
        TextureEdgeCounts edges = report.Edges!;

        Assert.AreEqual(4, edges.Count);
        Assert.AreEqual(4, edges.InherentSeams + edges.OtherSeams + edges.Seamless);
        Assert.IsTrue(edges.InherentSeams >= 2, "The ramp floors meet each other plainly repeated.");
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

        Assert.IsNull(report.Edges, "Without the kinds that compare edges no edge is read.");

        TextureFinding stretched = report.Findings.Single(static finding => finding.Kind == TextureFindingKind.Stretched);
        TextureFinding scaled = report.Findings.Single(static finding => finding.Kind == TextureFindingKind.Scale);

        Assert.AreEqual(1, stretched.Face.Identity.Position.X);
        Assert.AreEqual(4.0, stretched.Measure / stretched.Reference, 0.01, "The face shows 64 pixels one way and 16 the other over one sector.");
        Assert.AreEqual(7, scaled.Face.Identity.Position.X);
        Assert.AreEqual(16.0, scaled.Measure, 0.01, "Pixels per sector.");
        Assert.AreEqual(64.0, scaled.Reference, 0.01);
    }

    [TestMethod]
    public void AFloorThatOnlyItsSlopeStretchesIsMarked_AndComesAfterTheOthers()
    {
        var texture = new TexturePictures.Picture(TexturePictures.ColoredTiles(Tile, Tile, Tile));
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder corridor = builder.AddRoom("Slopes", 6, 3, ceiling: 4096);

        // Two floors of the same steep slope: the first shows a whole tile, the second a quarter of one.
        corridor.FloorSlope(new RectangleInt2(1, Row, 2, Row), Direction.PositiveX, 1280);
        corridor.FloorSlope(new RectangleInt2(3, Row, 3, Row), Direction.PositiveX, 1280);
        builder.Build();
        corridor.Room.Sectors[1, Row].SetFaceTexture(SectorFace.Floor, Place(texture, s_firstTile));
        corridor.Room.Sectors[3, Row].SetFaceTexture(SectorFace.Floor, Place(texture, new RectangleInt2(0, 0, Tile, 16)));

        IReadOnlyList<TextureFinding> findings = Check(TexturedFaces.Of(corridor.Room), new TextureCheckOptions(Scale: false, Turned: false, Misaligned: false)).Findings;

        CollectionAssert.AreEqual(new[] { (3, false), (1, true) }, findings.Select(static finding => (finding.Face.Identity.Position.X, finding.IsBySlope)).ToArray());
        Assert.AreEqual(1.6, findings[1].Measure / findings[1].Reference, 0.01);
    }

    [TestMethod]
    public void ARunOfFloorsShownOutOfStepWithTheRunBeforeIt_IsNoFinding_SinceShiftingOneFloorOnlyMovesTheSeam()
    {
        // Floors 1 to 3 show the pattern in step, floors 4 to 7 a quarter tile further on: each run joins within itself, and only the edge between the runs breaks.
        var texture = new TexturePictures.Picture(TexturePictures.Patterned(2 * Tile, Tile, Tile));
        Room corridor = Corridor(9, x => Place(texture, x <= 3 ? s_firstTile : new RectangleInt2(16, 0, 16 + Tile, Tile)));

        TextureCheckReport report = Check(TexturedFaces.Of(corridor));
        TextureEdgeCounts edges = report.Edges!;

        Assert.AreEqual(0, report.Findings.Count, "A shift of floor 3 or 4 would break the edge on its other side.");
        Assert.AreEqual((6, 5, 1), (edges.Count, edges.Seamless, edges.OtherSeams));
    }

    [TestMethod]
    public void CeilingsAreReadWithTheCornersOfTheFloorsBelowThem_SoEvenCeilingsJoin_AndATurnedCeilingIsFound()
    {
        var texture = new TexturePictures.Picture(TexturePictures.Patterned(Tile, Tile, Tile));
        Room corridor = Corridor(6, x => Place(texture, s_firstTile));

        for (int x = 1; x < 5; x++)
            corridor.Sectors[x, Row].SetFaceTexture(SectorFace.Ceiling, Place(texture, s_firstTile));

        IReadOnlyList<TexturedFace> faces = TexturedFaces.Of(corridor);

        AssertCeilingsLieAboveTheFloors(faces);

        TextureCheckReport even = Check(faces);

        Assert.AreEqual(0, even.Findings.Count, "Even ceilings are neither stretched nor scaled nor broken.");
        Assert.AreEqual((6, 6), (even.Edges!.Count, even.Edges.Seamless), "Three floor edges and three ceiling edges join.");

        corridor.Sectors[3, Row].SetFaceTexture(SectorFace.Ceiling, Place(texture, s_firstTile, quarterTurns: 1));

        TextureFinding finding = Check(TexturedFaces.Of(corridor)).Findings.Single();

        Assert.AreEqual(TextureFindingKind.Turned, finding.Kind);
        Assert.AreEqual(new SectorFaceIdentity(3, Row, SectorFace.Ceiling), finding.Face.Identity);
        CollectionAssert.AreEquivalent(new[] { 2, 4 }, finding.Neighbors.Select(static face => face.Identity.Position.X).ToArray());
        Assert.AreEqual(new TexturePlacement(s_firstTile, default), finding.Fix!.Placement);
    }

    [TestMethod]
    public void TheTrianglesOfDiagonallySplitCeilingsAreReadWithTheCornersOfTheFloorTrianglesBelowThem()
    {
        var texture = new TexturePictures.Picture(TexturePictures.Patterned(Tile, Tile, Tile));
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder shape = builder.AddRoom("Split", 5, 3, ceiling: 1024);

        for (int x = 1; x < 4; x++)
        {
            shape.FloorCorners(x, Row, 0, 0, 0, 0, DiagonalSplit.XpZn).CeilingCorners(x, Row, 1024, 1024, 1024, 1024, DiagonalSplit.XpZn);

            foreach (SectorFace face in (SectorFace[])[SectorFace.Floor, SectorFace.Floor_Triangle2, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2])
                shape.Room.Sectors[x, Row].SetFaceTexture(face, Place(texture, s_firstTile));
        }

        builder.Build();

        IReadOnlyList<TexturedFace> faces = TexturedFaces.Of(shape.Room);

        Assert.AreEqual(12, faces.Count(static face => !face.IsQuad), "Two floor and two ceiling triangles in each of three sectors.");
        AssertCeilingsLieAboveTheFloors(faces);
        Assert.AreEqual(0, Check(faces, new TextureCheckOptions(Turned: false, Misaligned: false)).Findings.Count, "Triangles that show the tile upright are not stretched.");
    }

    [TestMethod]
    public void TheWallsOfACorridorAreComparedSideBySideAndAtItsCorners_AndATurnedWallIsFound()
    {
        var texture = new TexturePictures.Picture(TexturePictures.Patterned(Tile, Tile, Tile));
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room corridor = builder.AddRoom("Corridor", 6, 3, ceiling: 1024).Room;

        builder.Build();

        foreach (SectorFaceIdentity identity in corridor.RoomGeometry.VertexRangeLookup.Keys)
            corridor.Sectors[identity.Position.X, identity.Position.Y].SetFaceTexture(identity.Face, Place(texture, s_firstTile));

        TextureCheckReport even = Check(TexturedFaces.Of(corridor));

        Assert.AreEqual(0, even.Findings.Count);
        Assert.AreEqual((16, 16), (even.Edges!.Count, even.Edges.Seamless), "Floors, ceilings and both long walls three edges each, and the four corners at the ends.");

        corridor.Sectors[3, 0].SetFaceTexture(SectorFace.Wall_PositiveZ_Middle, Place(texture, s_firstTile, quarterTurns: 1));

        TextureFinding finding = Check(TexturedFaces.Of(corridor)).Findings.Single();

        Assert.AreEqual(TextureFindingKind.Turned, finding.Kind);
        Assert.AreEqual(new SectorFaceIdentity(3, 0, SectorFace.Wall_PositiveZ_Middle), finding.Face.Identity);
        Assert.AreEqual(2, finding.Neighbors.Count);
        Assert.AreEqual(new TexturePlacement(s_firstTile, default), finding.Fix!.Placement);
    }

    // Each ceiling of the faces lies above the floor of its sector with the same shape, and its corner i, which shows texture coordinate i, above corner i of the floor: the room
    // geometry lays both from the same corners, so a ceiling read in the wrong order shows its texture turned or mirrored against its floor.
    private static void AssertCeilingsLieAboveTheFloors(IReadOnlyList<TexturedFace> faces)
    {
        TexturedFace[] ceilings = [.. faces.Where(static face => face.Identity.Face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2)];

        Assert.IsTrue(ceilings.Length > 0);

        foreach (TexturedFace ceiling in ceilings)
        {
            SectorFace floorFace = ceiling.Identity.Face == SectorFace.Ceiling ? SectorFace.Floor : SectorFace.Floor_Triangle2;
            TexturedFace floor = faces.Single(face => face.Identity == new SectorFaceIdentity(ceiling.Identity.Position.X, ceiling.Identity.Position.Y, floorFace));

            Assert.AreEqual(floor.Corners.Count, ceiling.Corners.Count, ceiling.ToString());

            for (int i = 0; i < ceiling.Corners.Count; i++)
                Assert.AreEqual((floor.Corners[i].X, floor.Corners[i].Z), (ceiling.Corners[i].X, ceiling.Corners[i].Z), $"{ceiling}, corner {i}");

            CollectionAssert.AreEqual(floor.Uvs.ToArray(), ceiling.Uvs.ToArray(), ceiling.ToString());
        }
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
