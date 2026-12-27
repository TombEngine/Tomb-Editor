using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.Infrastructure;
using TombLib.Utils;

namespace TombLib.Tests.LevelData;

/// <summary>
/// The parts of <see cref="RoomGeometry"/> that a list of its faces does not show: computing the vertex colors apart from a relight, which face a ray picks, and what the textures of the
/// faces are after a texture was changed in place or the default texture was given.
/// </summary>
[TestClass]
public sealed class RoomGeometryTests
{
    [TestMethod]
    public void TheVertexColorsComputedApartAreWhatARelightStores_AndTheRoomKeepsItsOwn()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 5);

        hall.Walls(new RectangleInt2(3, 2, 3, 2)).FloorSlope(new RectangleInt2(1, 1, 2, 1), Direction.PositiveX, 256);
        hall.Add(new LightInstance(LightType.Point) { Position = new Vector3(1536.0f, 768.0f, 1536.0f), Color = new Vector3(1.0f, 0.6f, 0.3f) });
        hall.Add(new LightInstance(LightType.Sun) { Position = new Vector3(3072.0f, 1024.0f, 2560.0f), RotationX = -40.0f, RotationY = 120.0f, Intensity = 0.3f });
        hall.Add(new LightInstance(LightType.Spot) { Position = new Vector3(4096.0f, 1536.0f, 3072.0f), RotationX = -70.0f });
        builder.Build();

        RoomGeometry geometry = hall.Room.RoomGeometry;
        Vector3[] before = [.. geometry.VertexColors];
        var apart = new Vector3[geometry.VertexPositions.Count];

        hall.Room.RoomLight.CalculateVertexColors(hall.Room, highQuality: false, apart);

        CollectionAssert.AreEqual(before, geometry.VertexColors, "Computing the colors apart leaves the colors of the room as they were.");

        hall.Room.RebuildLighting(highQualityLighting: false);

        CollectionAssert.AreEqual(geometry.VertexColors, apart, "A relight stores the colors that are computed apart.");
        CollectionAssert.AreNotEqual(before, apart, "The lights change the colors of a room that was built without them.");
    }

    [TestMethod]
    public void ASplitOfAWallInAnOpeningShowsOnlyWhileTheSectorBehindHasNone()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder west = builder.AddRoom("West", 6, 5);
        RoomBuilder east = builder.AddRoom("East", 6, 5, new VectorInt3(4, 0, 0));

        west.Portal(new RectangleInt2(5, 2, 5, 2), PortalDirection.WallPositiveX, east.Room);
        builder.Build();

        Sector wall = west.Room.Sectors[5, 2];
        Sector behind = east.Room.Sectors[1, 2];

        for (var edge = SectorEdge.XnZp; edge < SectorEdge.Count; edge++)
            behind.Ceiling.SetHeight(edge, Room.DefaultHeight - 1024);

        wall.ExtraCeilingSplits.Add(new SectorSplit(Room.DefaultHeight - 256));
        CollectionAssert.AreEqual(new[] { Room.DefaultHeight - 256 }, DrawnSplits(), "The split of the wall itself.");

        behind.ExtraCeilingSplits.Add(new SectorSplit(Room.DefaultHeight - 512));
        CollectionAssert.AreEqual(new[] { Room.DefaultHeight - 512 }, DrawnSplits(), "The split of the sector behind.");

        // The heights between the ends of the wall above the opening at which a face of it ends.
        int[] DrawnSplits()
        {
            west.Room.BuildGeometry();

            VertexRange range = west.Room.RoomGeometry.VertexRangeLookup.First(static face => face.Key.Position == new VectorInt2(5, 2) && face.Key.Face == SectorFace.Wall_NegativeX_WS).Value;

            return [.. Enumerable.Range(range.Start, range.Count).Select(vertex => (int)west.Room.RoomGeometry.VertexPositions[vertex].Y).Distinct().Where(static y => y > Room.DefaultHeight - 1024 && y < Room.DefaultHeight)];
        }
    }

    [TestMethod]
    [DataRow(0.25f)]
    [DataRow(2.0f)]
    public void PickingUsesPhysicalDistanceAndIncludesHitsAtTheLimit(float speed)
    {
        var level = Level.CreateSimpleLevel();
        var geometry = new RoomGeometry();
        var picker = new RoomPicker(geometry.Faces);
        geometry.Build(new Room(level, 40, 40, Vector3.One));
        var ray = new Ray(new Vector3(4 * Level.SectorSizeUnit, 500.0f, 4 * Level.SectorSizeUnit), -Vector3.UnitY * speed);

        Assert.IsNull(picker.RayIntersectsGeometry(ray, 499.0f));
        var hit = picker.RayIntersectsGeometry(ray, 500.0f);
        Assert.IsNotNull(hit);
        Assert.AreEqual(new FaceId(4, 4, SectorFace.Floor), hit.Value.Face);
        Assert.AreEqual(500.0f, hit.Value.Distance);
    }

    [TestMethod]
    public void PickingSharedEdgesKeepsSectorOrderAcrossRoomRebuilds()
    {
        var level = Level.CreateSimpleLevel();
        var geometry = new RoomGeometry();
        var picker = new RoomPicker(geometry.Faces);
        var small = new Room(level, 10, 10, Vector3.One);
        var large = new Room(level, 40, 40, Vector3.One);
        var edge = new Ray(new Vector3(4 * Level.SectorSizeUnit, 500.0f, 4 * Level.SectorSizeUnit), -Vector3.UnitY);
        var outside = new Ray(edge.Position + Vector3.UnitX * 20 * Level.SectorSizeUnit, edge.Direction);

        geometry.Build(small);
        var hit = picker.RayIntersectsGeometry(edge);
        Assert.IsNotNull(hit);
        Assert.AreEqual(new FaceId(4, 4, SectorFace.Floor), hit.Value.Face);
        Assert.AreEqual(500.0f, hit.Value.Distance);
        Assert.AreEqual(0.0f, hit.Value.VerticalCoord);
        Assert.IsNull(picker.RayIntersectsGeometry(outside));

        geometry.Build(large);
        var expanded = picker.RayIntersectsGeometry(outside);
        Assert.IsNotNull(expanded);
        Assert.AreEqual(new FaceId(24, 4, SectorFace.Floor), expanded.Value.Face);

        geometry.Build(small);
        Assert.IsNull(picker.RayIntersectsGeometry(outside));
        Assert.AreEqual(hit, picker.RayIntersectsGeometry(edge));
    }

    // A sector with two extra splits at the height of its floor has no other faces on its sides than those below the second split, whose number is higher than
    // that of the floor although they are built before it.
    [TestMethod]
    public void ARayOnTheEdgeOfTwoFacesOfASectorPicksTheOneWithTheHigherNumber()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 6, 6);

        room.Floor(new RectangleInt2(2, 2, 2, 2), 1024).FloorSplit(2, 2, new SectorSplit(1024)).FloorSplit(2, 2, new SectorSplit(1024));
        builder.Build();

        RoomGeometry geometry = room.Room.RoomGeometry;
        int wallStart = geometry.VertexRangeLookup[new SectorFaceIdentity(2, 2, SectorFace.Wall_NegativeX_Floor3)].Start;
        int floorStart = geometry.VertexRangeLookup[new SectorFaceIdentity(2, 2, SectorFace.Floor)].Start;
        var onEdge = new Ray(new Vector3(1024.0f, 2048.0f, 2560.0f), new Vector3(1.0f, -1.0f, 0.0f));

        Assert.IsTrue(wallStart < floorStart, "The wall is built before the floor.");
        Assert.AreEqual(new FaceId(2, 2, SectorFace.Floor), room.Room.RoomPicker.RayIntersectsGeometry(onEdge with { Position = onEdge.Position + Vector3.UnitY })?.Face, "Just above the edge");
        Assert.AreEqual(new FaceId(2, 2, SectorFace.Wall_NegativeX_Floor3), room.Room.RoomPicker.RayIntersectsGeometry(onEdge with { Position = onEdge.Position - Vector3.UnitY })?.Face, "Just below the edge");
        Assert.AreEqual(new FaceId(2, 2, SectorFace.Wall_NegativeX_Floor3), room.Room.RoomPicker.RayIntersectsGeometry(onEdge)?.Face, "On the edge");
    }

    // The editor changes the texture of a face without a build. The corners of the texture turn then as they do in a build, for a ceiling in another way than for the
    // other faces.
    [TestMethod]
    public void ATextureChangedInPlaceIsWhatABuildGives()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        var first = new TexturePictures.Picture(ImageC.CreateNew(256, 256));
        var second = new TexturePictures.Picture(ImageC.CreateNew(256, 256));

        EveryShapeLevel.Shape(builder);
        EveryShapeLevel.SetTexturesInMixedOrder(builder.Level, first);

        foreach (Room room in builder.Build().ExistingRooms)
        {
            RoomGeometry geometry = room.RoomGeometry;

            foreach (SectorFaceIdentity face in geometry.VertexRangeLookup.Keys)
            {
                Sector sector = room.Sectors[face.Position.X, face.Position.Y];
                bool wasDoubleSided = sector.GetFaceTexture(face.Face).DoubleSided;
                TextureArea texture = EveryShapeLevel.TextureOf(second, face.Position.X + 1, face.Position.Y, face.Face);

                sector.SetFaceTexture(face.Face, texture);
                geometry.UpdateFaceTexture(face.Position.X, face.Position.Y, face.Face, texture, wasDoubleSided);
            }

            TextureArea[] inPlace = [.. geometry.TriangleTextureAreas];
            int doubleSidedInPlace = geometry.DoubleSidedTriangleCount;

            room.BuildGeometry();

            CollectionAssert.AreEqual(geometry.TriangleTextureAreas.ToArray(), inPlace, room.Name);
            Assert.AreEqual(geometry.DoubleSidedTriangleCount, doubleSidedInPlace, room.Name);
        }
    }

    // The second triangle of a floor or a ceiling gets the default texture also while it is drawn as one quad, and so has it when it folds later.
    [TestMethod]
    public void TheDefaultTextureGoesToTheFacesThatAreThereAndToTheSecondTriangleOfAFloorAndACeiling()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        TextureArea texture = EveryShapeLevel.TextureOf(new TexturePictures.Picture(ImageC.CreateNew(256, 256)), 1, 1, SectorFace.Floor);
        Room room = builder.AddRoom("Room", 5, 5).Room;

        builder.Level.Settings.DefaultTexture = texture;
        room.Sectors[1, 1].SetFaceTexture(SectorFace.Ceiling, TextureArea.Invisible);
        builder.Build();

        Assert.AreEqual("Ceiling Floor Floor_Triangle2 Ceiling_Triangle2", FacesOf(1, 1), "A flat sector");
        Assert.AreEqual("Wall_PositiveX_Middle", FacesOf(0, 1), "A border wall");
        Assert.AreEqual(TextureArea.Invisible, room.Sectors[1, 1].GetFaceTexture(SectorFace.Ceiling), "A face that had a texture keeps it.");
        Assert.AreEqual(texture, room.Sectors[1, 1].GetFaceTexture(SectorFace.Floor_Triangle2));
        Assert.IsFalse(room.IsFaceDefined(1, 1, SectorFace.Floor_Triangle2));

        string FacesOf(int x, int z)
            => string.Join(' ', room.Sectors[x, z].GetFaceTextures().Keys);
    }
}
