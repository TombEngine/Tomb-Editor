using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>
/// The check for faces without a texture: it names the sector and the faces that the compilers leave out, one finding for each room, and passes faces that are
/// invisible on purpose, stored textures of faces that are not drawn, and hidden rooms.
/// </summary>
[TestClass]
public class UntexturedCheckTests
{
    [TestMethod]
    public void TheFacesThatAReshapeMakesAreOneFindingOfTheRoom_AndATexturedRoomPasses()
    {
        Level level = OneRoom(out RoomBuilder room);
        FaceTextures.Fill(level);

        Assert.AreEqual(0, new UntexturedCheck().Run(level).Count());

        room.Floor(new RectangleInt2(2, 2, 2, 2), 512);
        room.Room.Rebuild(relight: false);

        LevelFinding finding = new UntexturedCheck().Run(level).Single();

        Assert.IsTrue(finding.Room == room.Room && finding.Severity == LevelFindingSeverity.Warning && finding.Suggestion is not null);

        SectorFaceIdentity[] untextured = [.. room.Room.Drawn.SectorFaces()
            .Where(face => room.Room.Sectors[face.Position.X, face.Position.Y].GetFaceTexture(face.Face).Texture is null)];

        Assert.IsTrue(untextured.Length > 0, "The raised floor has new sides.");
        AssertNames(finding, untextured);

        // Another sector of the room is a place of the same finding, and the finding is at the first one.
        Assert.AreEqual(0, finding.Places.Count, "One sector needs no list.");
        room.Room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, TextureArea.None);
        room.Room.Sectors[3, 3].SetFaceTexture(SectorFace.Ceiling, TextureArea.None);
        finding = new UntexturedCheck().Run(level).Single();

        Assert.AreEqual(new VectorInt2(1, 1), finding.Sector);
        StringAssert.StartsWith(finding.Message.ToString(), $"{untextured.Length + 2} faces of the room have no texture, so the game draws nothing there.");
        CollectionAssert.AreEqual(new[] { new VectorInt2(1, 1), new VectorInt2(2, 2), new VectorInt2(3, 3) }, finding.Places.Select(static place => place.Sector).ToArray());
        Assert.AreEqual("floor", finding.Places[0].Text.ToString());
        Assert.AreEqual("ceiling", finding.Places[2].Text.ToString());
    }

    [TestMethod]
    public void TheFacesOfARoomWithAnImportedGeometryAreAnInformation_UnlessItHasNoModel()
    {
        Level level = OneRoom(out RoomBuilder room);
        ImportedGeometryInstance geometry = room.Add(new ImportedGeometryInstance());

        Assert.AreEqual(LevelFindingSeverity.Warning, new UntexturedCheck().Run(level).Single().Severity);

        geometry.Model = new ImportedGeometry();

        Assert.AreEqual(LevelFindingSeverity.Information, new UntexturedCheck().Run(level).Single().Severity);

        room.Room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, FaceTextures.Tile);
        LevelFinding finding = new UntexturedCheck().Run(level).Single();

        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        StringAssert.Contains(finding.Message.ToString(), $"{room.Room.Drawn.Faces.Count - 1} faces of the room");
    }

    [TestMethod]
    public void AHoleInATexturedRoomStaysAWarning_AlsoWithAnImportedGeometryInTheRoom()
    {
        Level level = OneRoom(out RoomBuilder room);
        FaceTextures.Fill(level);
        _ = room.Add(new ImportedGeometryInstance { Model = new ImportedGeometry() });
        room.Room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, TextureArea.None);

        Assert.AreEqual(LevelFindingSeverity.Warning, new UntexturedCheck().Run(level).Single().Severity);
    }

    [TestMethod]
    public void AFaceThatIsInvisibleOnPurposePasses_AndATextureLeftOnAFaceThatIsNotDrawnDoesNotCount()
    {
        Level level = OneRoom(out RoomBuilder room);
        FaceTextures.Fill(level);
        room.Room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);

        // The room is flat, so this sector has no wall that a texture could be on, and the texture stays behind when a step is taken away.
        Assert.IsFalse(room.Room.Drawn.Contains(new FaceId(2, 2, SectorFace.Wall_PositiveX_QA)));
        room.Room.Sectors[2, 2].SetFaceTexture(SectorFace.Wall_PositiveX_QA, FaceTextures.Tile);

        Assert.AreEqual(0, new UntexturedCheck().Run(level).Count());

        room.Room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, TextureArea.None);

        LevelFinding finding = new UntexturedCheck().Run(level).Single();

        Assert.AreEqual(new VectorInt2(1, 1), finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), "floor");
    }

    [TestMethod]
    public void ARoomWithoutAnyTextureIsOneFindingOfTheRoom_AndAHiddenRoomIsNone()
    {
        Level level = OneRoom(out RoomBuilder room);

        LevelFinding finding = new UntexturedCheck().Run(level).Single();

        Assert.AreSame(room.Room, finding.Room);
        Assert.IsNull(finding.Sector);
        Assert.AreEqual(0, finding.Places.Count, "Hundreds of faces are no list for anybody.");
        StringAssert.Contains(finding.Message.ToString(), room.Room.Drawn.Faces.Count + " faces");

        room.Room.Properties.Hidden = true;

        Assert.AreEqual(0, new UntexturedCheck().Run(level).Count(), "The compilers do not write a hidden room.");
    }

    [TestMethod]
    public void ASideOfAPortalPassesWhenTheOtherSideIsDrawnFromBothSides()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder lower = builder.AddRoom("Lower", 6, 6);
        RoomBuilder upper = builder.AddRoom("Upper", 6, 6, new VectorInt3(0, Room.DefaultHeight, 0));
        RoomBuilder beside = builder.AddRoom("Beside", 6, 6, new VectorInt3(4, 0, 0));
        lower.Portal(new RectangleInt2(2, 2, 3, 3), PortalDirection.Ceiling, upper.Room, PortalOpacity.TraversableFaces);
        lower.Portal(new RectangleInt2(5, 2, 5, 3), PortalDirection.WallPositiveX, beside.Room, PortalOpacity.TraversableFaces);

        foreach (PortalInstance portal in upper.Room.Portals.Concat(beside.Room.Portals))
            portal.Opacity = PortalOpacity.TraversableFaces;

        Level level = builder.Build();
        FaceTextures.Fill(level);

        Assert.AreEqual(0, new UntexturedCheck().Run(level).Count());

        CheckSide(level, lower.Room, upper.Room, new VectorInt2(2, 2), new VectorInt2(2, 2), SectorFace.Ceiling, SectorFace.Floor);
        CheckSide(level, upper.Room, lower.Room, new VectorInt2(3, 2), new VectorInt2(3, 2), SectorFace.Floor, SectorFace.Ceiling);
        CheckSide(level, lower.Room, beside.Room, new VectorInt2(5, 2), new VectorInt2(0, 2), SectorFace.Wall_NegativeX_Middle, SectorFace.Wall_PositiveX_Middle);
        CheckSide(level, beside.Room, lower.Room, new VectorInt2(0, 3), new VectorInt2(5, 3), SectorFace.Wall_PositiveX_Middle, SectorFace.Wall_NegativeX_Middle);
    }

    [TestMethod]
    public void AFloorAboveTheCeilingOfTheOtherRoomIsASurfaceOfItsOwn()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder lower = builder.AddRoom("Lower", 6, 6);
        RoomBuilder upper = builder.AddRoom("Upper", 6, 6, new VectorInt3(0, Room.DefaultHeight, 0));
        lower.Portal(new RectangleInt2(2, 2, 3, 3), PortalDirection.Ceiling, upper.Room);

        Sector raised = upper.Room.Sectors[2, 2];
        raised.Floor.XnZp = raised.Floor.XpZp = raised.Floor.XnZn = raised.Floor.XpZn = 1024;

        Level level = builder.Build();
        FaceTextures.Fill(level);

        TextureArea bothSides = lower.Room.Sectors[2, 2].GetFaceTexture(SectorFace.Ceiling);
        bothSides.DoubleSided = true;
        lower.Room.Sectors[2, 2].SetFaceTexture(SectorFace.Ceiling, bothSides);
        raised.SetFaceTexture(SectorFace.Floor, TextureArea.None);

        Assert.AreEqual(new VectorInt2(2, 2), new UntexturedCheck().Run(level).Single().Sector);
    }

    [TestMethod]
    public void ANewFaceWithThePlaceholderOfANewLevelIsFound_AndARoomOfThemIsOneFinding()
    {
        Level level = OneRoom(out RoomBuilder room);
        TextureArea placeholder = FaceTextures.Tile;
        placeholder.Texture = new LevelTexture { Path = @"$(LevelDirectory)\..\Assets\Textures\default.png" };
        level.Settings.DefaultTexture = placeholder;
        room.Room.Rebuild(relight: false);

        LevelFinding whole = new UntexturedCheck().Run(level).Single();

        Assert.IsNull(whole.Sector);
        StringAssert.Contains(whole.Message.ToString(), "default.png");

        FaceTextures.Fill(level);
        room.Floor(new RectangleInt2(2, 2, 2, 2), 512);
        room.Room.Rebuild(relight: false);

        LevelFinding raised = new UntexturedCheck().Run(level).Single();

        Assert.AreEqual(new VectorInt2(2, 2), raised.Sector);
        Assert.AreEqual(LevelFindingSeverity.Warning, raised.Severity);
        StringAssert.Contains(raised.Message.ToString(), "4 faces of sector (2, 2) still have the white placeholder");
    }

    [TestMethod]
    public void ThePictureOfThePlaceholderPassesWhereNoFaceGetsItByItself()
    {
        Level level = OneRoom(out RoomBuilder room);
        TextureArea chosen = FaceTextures.Tile;
        chosen.Texture = new LevelTexture { Path = @"$(LevelDirectory)\Textures\default.png" };

        foreach (SectorFaceIdentity face in room.Room.Drawn.SectorFaces())
            room.Room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, chosen);

        Assert.AreEqual(0, new UntexturedCheck().Run(level).Count(), "Somebody chose it.");
    }

    [TestMethod]
    public void FacesWithADefaultTextureThatTheBuilderChoseAreOneInformation_AndARoomThatIsMostlyOfItPasses()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder first = builder.AddRoom("First", 5, 5);
        builder.AddRoom("Stone", 5, 5, new VectorInt3(10, 0, 0));
        TextureArea stone = FaceTextures.Tile;
        builder.Level.Settings.DefaultTexture = stone;
        Level level = builder.Build();

        Assert.AreEqual(0, new UntexturedCheck().Run(level).Count(), "Both rooms are of the default texture.");

        TextureArea wood = stone;
        wood.TexCoord1 = new Vector2(32, 0);

        foreach (SectorFaceIdentity face in first.Room.Drawn.SectorFaces())
            first.Room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, wood);

        first.Floor(new RectangleInt2(2, 2, 2, 2), 512);
        first.Room.Rebuild(relight: false);

        LevelFinding finding = new UntexturedCheck().Run(level).Single();

        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        StringAssert.Contains(finding.Message.ToString(), "4 faces");
        StringAssert.Contains(finding.Message.ToString(), "First (4)");
    }

    private static void CheckSide(Level level, Room room, Room other, VectorInt2 sector, VectorInt2 otherSector, SectorFace face, SectorFace otherFace)
    {
        Assert.IsTrue(room.Drawn.Contains(new FaceId(sector.X, sector.Y, face)), $"{room} draws {face}.");
        Assert.IsTrue(other.Drawn.Contains(new FaceId(otherSector.X, otherSector.Y, otherFace)), $"{other} draws {otherFace}.");

        TextureArea before = room.Sectors[sector.X, sector.Y].GetFaceTexture(face);
        room.Sectors[sector.X, sector.Y].SetFaceTexture(face, TextureArea.None);

        Assert.AreEqual(sector, new UntexturedCheck().Run(level).Single().Sector, "The other side is seen from its own room only.");

        TextureArea opposite = other.Sectors[otherSector.X, otherSector.Y].GetFaceTexture(otherFace);
        TextureArea bothSides = opposite;
        bothSides.DoubleSided = true;
        other.Sectors[otherSector.X, otherSector.Y].SetFaceTexture(otherFace, bothSides);

        Assert.AreEqual(string.Empty, string.Join(" ", new UntexturedCheck().Run(level).Select(static finding => finding.Room + ": " + finding.Message)), "The other side is seen from both rooms.");

        other.Sectors[otherSector.X, otherSector.Y].SetFaceTexture(otherFace, opposite);
        room.Sectors[sector.X, sector.Y].SetFaceTexture(face, before);
    }

    // The new faces can belong to one sector, whose finding names them, or to several, which are listed.
    private static void AssertNames(LevelFinding finding, IReadOnlyList<SectorFaceIdentity> faces)
    {
        string message = finding.Message.ToString();
        VectorInt2[] sectors = [.. faces.Select(static face => face.Position).Distinct()];

        foreach (VectorInt2 sector in sectors)
            StringAssert.Contains(message, $"({sector.X}, {sector.Y})");

        foreach (SectorFaceIdentity face in sectors.Length == 1 ? faces : [])
            StringAssert.Contains(message, PlaceTexts.Face(face.Face).ToString());
    }

    private static Level OneRoom(out RoomBuilder room)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        room = builder.AddRoom("Room", 5, 5);

        return builder.Build();
    }
}
