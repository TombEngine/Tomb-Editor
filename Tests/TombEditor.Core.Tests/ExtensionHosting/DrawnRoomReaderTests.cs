using System.Collections.Immutable;
using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The faces of a room that extensions read are those that the editor draws.
/// </summary>
[TestClass]
public sealed class DrawnRoomReaderTests
{
    private const string Extension = "Test.Test";

    [TestMethod]
    public void EveryTriangleIsThere_WithItsPlaceAndTexture()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.Rooms[0];
        var texture = new LevelTexture(level.Settings, Path.Combine(Path.GetTempPath(), "Sand.png"));
        var tile = new TextureArea { Texture = texture, TexCoord0 = new Vector2(0, 64), TexCoord1 = Vector2.Zero, TexCoord2 = new Vector2(64, 0), TexCoord3 = new Vector2(64), DoubleSided = true };

        level.Settings.Textures.Add(texture);
        room.Position = new VectorInt3(3, 512, 5);
        AddShapes(room);

        foreach (Sector sector in room.Sectors)
        {
            sector.SetFaceTexture(SectorFace.Floor, tile);
            sector.SetFaceTexture(SectorFace.Ceiling, TextureArea.Invisible);
        }

        room.Rebuild(relight: false);

        DrawnRoom drawn = Read(level, room);
        RoomFace[] faces = [.. room.Drawn.SortedFaces];

        Assert.AreEqual(faces.Length, drawn.Faces.Count);

        for (int i = 0; i < faces.Length; i++)
        {
            RoomFace face = faces[i];
            DrawnFace read = drawn.Faces[i];

            Assert.IsTrue(face.Id.TryGetSector(out SectorFaceIdentity place));
            Assert.AreEqual((place.Position.X, place.Position.Y), (read.X, read.Z));
            CollectionAssert.AreEqual(
                Enumerable.Range(face.FirstVertex, face.VertexCount).Select(vertex => (room.Drawn.Positions[vertex] + new Vector3(3072, 512, 5120), room.Drawn.TextureCoordinates[vertex])).ToArray(),
                read.Corners.Select(static corner => (corner.Position, corner.Texture)).ToArray());
            Assert.AreEqual(SectorFaces.GetName(room.Drawn, face, place.Face), read.Face);
            Assert.IsNull(read.Portal);

            for (int corner = 0; corner < read.Corners.Count; corner += 3)
            {
                Vector3 first = read.Corners[corner].Position;
                float up = Vector3.Cross(read.Corners[corner + 1].Position - first, read.Corners[corner + 2].Position - first).Y;

                Assert.AreEqual(read.Face.Kind switch { LevelFaceKind.Floor => 1, LevelFaceKind.Ceiling => -1, _ => 0 }, MathF.Sign(up), "Clockwise from the front.");
            }
        }

        DrawnFace floor = drawn.Faces.First(static face => face.Face == LevelFace.Floor);
        DrawnFace ceiling = drawn.Faces.First(static face => face.Face == LevelFace.Ceiling);

        Assert.AreEqual((6, texture.Path, true), (floor.Corners.Count, floor.Texture!.File, floor.Texture.IsDoubleSided));
        Assert.AreEqual(new PickedTexture((string?)null), ceiling.Texture);
        Assert.IsNull(drawn.Faces.First(static face => face.Face.Kind == LevelFaceKind.Wall).Texture);
        Assert.IsTrue(drawn.Faces.Any(static face => face.Face.Side == SectorSide.Diagonal));
        Assert.IsTrue(drawn.Faces.Any(static face => face is { Face.Half: not SectorCorner.None, Corners.Count: 3 }));
    }

    // The first group is drawn instead of the floor, the second one over the ceiling, and the third one rests.
    [TestMethod]
    public void AddedFacesAreThere_InPlaceOfTheFacesThatTheyCover()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.Rooms[0];
        var texture = new LevelTexture(level.Settings, Path.Combine(Path.GetTempPath(), "Sand.png"));
        TextureArea tile = new() { Texture = texture, TexCoord0 = new Vector2(0, 64), TexCoord1 = Vector2.Zero, TexCoord2 = new Vector2(64, 0), TexCoord3 = new Vector2(64) };
        TextureArea own = tile with { TexCoord0 = new Vector2(64, 64), TexCoord1 = new Vector2(64, 0), TexCoord2 = new Vector2(128, 0), TexCoord3 = new Vector2(128, 64) };

        level.Settings.Textures.Add(texture);
        room.Position = new VectorInt3(3, 512, 5);
        room.Sectors[3, 4].SetFaceTexture(SectorFace.Floor, tile);
        room.Sectors[3, 4].Looks.AddFaces(Create(new AddedFaceTarget(SectorFace.Floor), [new(0, 1, 2, 3)], [], coversFace: true));
        room.Sectors[3, 4].Looks.AddFaces(Create(new AddedFaceTarget(SectorFace.Ceiling), [new(2, 1, 0), new(3, 2, 1, 0)], [own, TextureArea.None], coversFace: false));
        room.Sectors[3, 4].Looks.AddFaces(Create(new AddedFaceTarget(SectorFace.Wall_PositiveX_QA), [new(0, 1, 2)], [], coversFace: true));
        room.Rebuild(relight: true);

        DrawnRoom drawn = Read(level, room);
        DrawnFace[] floor = [.. drawn.Faces.Where(static face => (face.X, face.Z) == (3, 4) && face.Face == LevelFace.Floor)];
        DrawnFace[] ceiling = [.. drawn.Faces.Where(static face => (face.X, face.Z) == (3, 4) && face.Face == LevelFace.Ceiling)];
        AddedRoomFace quad = room.Added!.Faces[0];

        Assert.AreEqual(room.Drawn.Faces.Count - 1 + 3, drawn.Faces.Count);
        CollectionAssert.AreEqual(
            new[] { 0, 1, 2, 0, 2, 3 }.Select(number => (room.Added.Corners[number].Position + new Vector3(3072, 512, 5120), room.Added.TextureOf(quad).GetTexCoord(number), room.Added.Colors[number])).ToArray(),
            floor.Single().Corners.Select(static corner => (corner.Position, corner.Texture, corner.Light)).ToArray());
        Assert.AreEqual(512 + 20, floor[0].Corners[0].Position.Y);
        Assert.AreEqual(texture.Path, floor[0].Texture!.File);

        CollectionAssert.AreEqual(new[] { 6, 3, 6 }, ceiling.Select(static face => face.Corners.Count).ToArray());
        CollectionAssert.AreEqual(new[] { new Vector2(64, 64), new Vector2(64, 0), new Vector2(128, 0) }, ceiling[1].Corners.Select(static corner => corner.Texture).ToArray());
        CollectionAssert.AreEqual(new[] { false, true, false }, ceiling.Select(static face => face.Texture is not null).ToArray());

        Assert.AreEqual(new AddedFaceHit("test.test", "Set", 0) { IsOwn = true }, floor[0].Added);
        CollectionAssert.AreEqual(new[] { null, new AddedFaceHit("test.test", "Set", 0) { IsOwn = true }, new AddedFaceHit("test.test", "Set", 1) { IsOwn = true } }, ceiling.Select(static face => face.Added).ToArray());
        Assert.AreEqual(3, drawn.Faces.Count(static face => face.Added is not null));

        static AddedFaceGroup Create(AddedFaceTarget target, ImmutableArray<AddedFacePolygon> faces, ImmutableArray<TextureArea> textures, bool coversFace) => new("test.test", target,
            [new(0, 0) { OffsetY = 20 }, new(0, 1024) { OffsetY = 20 }, new(1024, 1024) { OffsetY = 20 }, new(1024, 0) { OffsetY = 20 }], faces, textures) { CoversFace = coversFace, Name = "Set" };
    }

    [TestMethod]
    public void AnAddedFaceNamesItsExtensionAndSet_AndBothTrianglesOfABentQuadAreOneFace()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.Rooms[0];

        room.Sectors[3, 4].Looks.AddFaces(new AddedFaceGroup("other.dunes", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 1024), new(1024, 1024) { OffsetY = 90 }, new(1024, 0)], [new(0, 1, 2), new(0, 1, 2, 3)])
        {
            ExtensionName = "Dunes",
            Name = "Sand"
        });
        room.Rebuild(relight: true);

        CollectionAssert.AreEqual(
            new[] { new AddedFaceHit("Dunes", "Sand", 0), new AddedFaceHit("Dunes", "Sand", 1), new AddedFaceHit("Dunes", "Sand", 1) },
            Read(level, room).Faces.Select(static face => face.Added).Where(static added => added is not null).ToArray());
    }

    [TestMethod]
    public void AnOpenPortalHasNoFace_AndASurfaceOnOneNamesIt()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room below = level.Rooms[0];
        Room above = level.Rooms[1] = new Room(level, 20, 20, Vector3.One, "Above") { Position = below.Position + new VectorInt3(0, below.GetHighestCorner(), 0) };
        var ids = new LevelIds();
        var portal = new PortalInstance(new RectangleInt2(2, 2, 3, 3), PortalDirection.Ceiling, above);

        below.AddObject(level, portal);

        // The upper room meets the portal with one half only.
        above.Sectors[2, 3].Floor.SetHeight(SectorEdge.XnZp, 512);
        Rebuild();

        Assert.AreEqual(0, FacesOf(LevelFaceKind.Ceiling, 2, 2).Length);
        Assert.IsNull(FacesOf(LevelFaceKind.Ceiling, 2, 3).Single().Portal, "The closed half.");

        portal.Opacity = PortalOpacity.TraversableFaces;
        Rebuild();

        Assert.AreEqual(ids.GetId(portal), FacesOf(LevelFaceKind.Ceiling, 2, 2).Single().Portal);
        Assert.IsNull(FacesOf(LevelFaceKind.Ceiling, 4, 2).Single().Portal);
        Assert.IsNull(FacesOf(LevelFaceKind.Floor, 2, 2).Single().Portal);

        void Rebuild()
            => level.ExistingRooms.ToList().ForEach(static room => room.Rebuild(relight: false));

        DrawnFace[] FacesOf(LevelFaceKind kind, int x, int z)
            => [.. Read(level, below, ids).Faces.Where(face => face.Face.Kind == kind && (face.X, face.Z) == (x, z))];
    }

    [TestMethod]
    public void TheLightIsThatOfTheView()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.Rooms[0];

        room.Properties.AmbientLight = new Vector3(0.25f, 0.5f, 0.75f);
        room.AddObject(level, new LightInstance(LightType.Point) { Position = new Vector3(5 * 1024, 1024, 5 * 1024), Intensity = 1, InnerRange = 1, OuterRange = 5 });
        room.Rebuild(relight: true);

        Vector3[] light = [.. Read(level, room).Faces.SelectMany(static face => face.Corners).Select(static corner => corner.Light)];

        CollectionAssert.AreEquivalent(room.Drawn.Colors.ToArray(), light);
        Assert.IsTrue(light.Distinct().Count() > 5);
        Assert.IsNull(new DrawnRoomReader(new LevelIds()).Read(level, new RoomId(-1), 0, new HeldLight(), Extension));
    }

    private static DrawnRoom Read(Level level, Room room, LevelIds? ids = null)
    {
        ids ??= new LevelIds();

        DrawnRoom drawn = new DrawnRoomReader(ids).Read(level, ids.GetId(room), 12, new HeldLight(), Extension) ?? throw new AssertFailedException();

        Assert.AreEqual((ids.GetId(room), 12L), (drawn.Room, drawn.Revision));
        return drawn;
    }

    /// <summary>The light that the rooms hold.</summary>
    private sealed class HeldLight : ILevelLighting
    {
        public IReadOnlyList<Vector3> GetLight(Room room) => room.Drawn.Colors;

        public IReadOnlyList<Vector3> GetAddedLight(Room room) => room.Added?.Colors ?? [];

        public void UpdateRoom(Room room) => throw new NotSupportedException();

        public void UpdateRooms(IEnumerable<Room> rooms) => throw new NotSupportedException();

        public void LightRooms(IEnumerable<Room> rooms, bool inBestQuality) => throw new NotSupportedException();

        public void FollowPreviewQuality() => throw new NotSupportedException();
    }

    private static void AddShapes(Room room)
    {
        room.Sectors[3, 3].Floor.SetHeight(512);
        room.Sectors[5, 5].Floor.SetHeight(SectorEdge.XpZp, 768);
        room.Sectors[7, 7].Floor.SetHeight(512);
        room.Sectors[7, 7].Floor.DiagonalSplit = DiagonalSplit.XnZp;
        room.Sectors[7, 7].Floor.SetStepDiagonal(256, 128);
        room.Sectors[9, 4].Ceiling.SetHeight(room.Sectors[9, 4].Ceiling.Max - 512);
    }
}
