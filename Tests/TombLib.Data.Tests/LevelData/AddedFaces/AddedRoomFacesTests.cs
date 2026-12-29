using System.Collections.Immutable;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Lighting;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.AddedFaces;

/// <summary>What is drawn of the added faces of a room: which groups, where their corners are, what they show and what light they have.</summary>
[TestClass]
public sealed class AddedRoomFacesTests
{
    private const int Size = AddedFaceCorner.PlaceSize;
    private const int Seeds = 12;

    private static readonly ImmutableArray<AddedFaceCorner> s_square = [new(0, Size), new(Size, Size), new(Size, 0), new(0, 0)];

    private readonly Level _level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
    private readonly LevelTexture[] _pictures;

    public AddedRoomFacesTests()
    {
        _pictures = [new LevelTexture(_level.Settings, "a.png"), new LevelTexture(_level.Settings, "b.png")];
        _level.Settings.Textures.AddRange(_pictures);
    }

    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void ARoomWithoutGroupsHasNoList_AndGroupsChangeNothingAboutThePlainFaces()
    {
        Room room = CreateRoom(1);
        room.Rebuild(relight: true, highQualityLighting: true);

        Assert.IsNull(room.Added);

        Vector3[] positions = [.. room.Plain.Positions];
        Vector3[] colors = [.. room.Plain.Colors];
        var random = new RandomAddedFaces(1);

        foreach (Sector sector in room.Sectors)
            random.Fill(sector, _pictures);

        room.Rebuild(relight: true, highQualityLighting: true);

        Assert.IsNotNull(room.Added);
        CollectionAssert.AreEqual(positions, room.Plain.Positions.ToArray());
        CollectionAssert.AreEqual(colors, room.Plain.Colors.ToArray());
    }

    // The strongest check of the shape, the texture and the light at once: an added face with the corners of the plain face is the plain face.
    [TestMethod]
    public void ACopyOfAFaceHasItsCornersItsTextureAndItsLight()
    {
        int compared = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            Room room = CreateRoom(seed);
            int copies = AddedFaceCopies.AddTo(room, coversFaces: true);
            room.Rebuild(relight: true, highQualityLighting: seed % 2 == 0);

            AddedRoomFaces added = room.Added!;
            Assert.AreEqual(copies, room.Plain.Faces.Count(face => added.Covers(face.Id)));

            foreach (AddedRoomFace copy in added.Faces)
            {
                Assert.IsTrue(room.Plain.TryGet(copy.Plain, out RoomFace face));

                // A quad whose corners are not on one plane has two triangles.
                if (copy.CornerCount != room.Plain.CornerCount(face))
                    continue;

                TextureArea expected = room.Plain.TextureOf(face);
                TextureArea actual = added.TextureOf(copy);
                bool isShown = expected.Texture is not null;

                Assert.AreEqual((expected.Texture, isShown && expected.DoubleSided, isShown ? expected.BlendMode : BlendMode.Normal), (actual.Texture, actual.DoubleSided, actual.BlendMode));

                for (int number = 0; number < copy.CornerCount; number++)
                {
                    int vertex = room.Plain.Corner(face, number);
                    AddedRoomCorner corner = added.Corners[copy.FirstCorner + number];

                    Assert.AreEqual(room.Plain.Positions[vertex], corner.Position);
                    Assert.AreEqual(room.Plain.Colors[vertex], added.Colors[copy.FirstCorner + number], $"{copy.Plain}, corner {number}");

                    if (isShown)
                        Assert.AreEqual(room.Plain.TextureCoordinates[vertex], actual.GetTexCoord(number), $"{copy.Plain}, corner {number}");
                }

                compared++;
            }
        }

        Assert.IsTrue(compared > 800, $"{compared} faces");
    }

    // Where added faces of neighbors have a corner at the same place of the common edge, their light is the same too.
    [TestMethod]
    public void NeighborsHaveTheSameColorsAlongTheirCommonEdge()
    {
        int shared = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            Room room = CreateRoom(seed);

            foreach ((AddedFaceTarget target, VectorInt2 sector) in WholeFloorsAndCeilings(room))
                room.GetSector(sector).Looks.AddFaces(Grid(target, parts: 4));

            room.Rebuild(relight: true);
            AddedRoomFaces added = room.Added!;

            foreach (var corners in added.Corners.Index().Where(static corner => corner.Item.IsOnBorder).GroupBy(corner => (corner.Item.Position, EdgeOf(room, corner.Item.Place))))
            {
                Vector3[] colors = [.. corners.Select(corner => added.Colors[corner.Index])];

                Assert.IsTrue(colors.All(color => Vector3.Distance(color, colors[0]) < 1e-4f), $"{corners.Key}: {string.Join(' ', colors)}");
                shared += colors.Length > 2 ? 1 : 0;
            }
        }

        Assert.IsTrue(shared > 200, $"{shared} places");
    }

    // A bump that goes on in the next sector has one color at the common corners, to the last bit: only equal corners become one vertex in a level, with one normal.
    [TestMethod]
    public void ABumpOverTwoSectorsHasExactlyOneColorAtTheirCommonCorners()
    {
        int shared = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            Room room = CreateRoom(seed);

            // In a dark room the light grows over many powers of two, where the order of the sums counts most.
            room.Properties.AmbientLight = new Vector3(0.01f, 0.013f, 0.017f);

            foreach ((AddedFaceTarget target, VectorInt2 sector) in WholeFloorsAndCeilings(room))
            {
                room.GetSector(sector).Looks.AddFaces(Bumps(target, sector));

                // An effect light reaches the corners of its sector only.
                var light = new LightInstance(LightType.Effect) { Intensity = 0.1f + (sector.X * 0.03f), Color = new Vector3(0.7f, 0.3f, 0.9f), InnerRange = 1.0f, OuterRange = 5.0f };
                light.Position = new Vector3((sector.X * Size) + 300.0f, 2500.0f, (sector.Y * Size) + 300.0f);
                room.AddObject(_level, light);
            }

            room.Rebuild(relight: true, highQualityLighting: true);
            AddedRoomFaces added = room.Added!;

            foreach (var corners in added.Corners.Index().Where(static corner => corner.Item.Place.IsOnBorder).GroupBy(corner => (corner.Item.Position, corner.Item.Normal, EdgeOf(room, corner.Item.Place))))
            {
                Vector3[] colors = [.. corners.Select(corner => added.Colors[corner.Index]).Distinct()];

                Assert.AreEqual(1, colors.Length, $"{corners.Key}: {string.Join(' ', colors)}");
                shared += corners.Select(static corner => corner.Item.Place.Face.Id).Distinct().Count() > 1 ? 1 : 0;
            }
        }

        Assert.IsTrue(shared > 80, $"{shared} places");

        // The height of a corner depends on its place in the room.
        static AddedFaceGroup Bumps(AddedFaceTarget target, VectorInt2 sector)
        {
            AddedFaceGroup grid = Grid(target, parts: 4);
            ImmutableArray<AddedFaceCorner> corners = [.. grid.Corners.Select(corner => corner with { OffsetY = (short)(20 + ((((sector.X * Size) + corner.Along) / 256 * 37) + (((sector.Y * Size) + corner.Up) / 256 * 53)) % 90) })];

            return new AddedFaceGroup("bumps", target, corners, grid.Faces);
        }
    }

    // Outside of the lighting mode an edit builds the faces without the lights.
    [TestMethod]
    public void BeforeTheLightsAreBakedTheFacesHaveTheAmbientLight()
    {
        Room room = _level.Rooms[0]!;
        room.Properties.AmbientLight = new Vector3(0.5f, 0.25f, 1.0f);

        AddedFaceGroup group = new("lit", new AddedFaceTarget(SectorFace.Floor), [.. s_square.Select(static corner => corner with { Color = new Vector3(0.5f) })], [new(0, 1, 2, 3)]);
        room.Sectors[2, 2].Looks.AddFaces(group);
        room.Sectors[3, 3].Looks.AddFaces(new AddedFaceGroup("unlit", group.Target, group.Corners, group.Faces) { IsLitByRoom = false });
        room.Rebuild(relight: false);

        Assert.AreEqual(2, room.Added!.Faces.Count);

        foreach (AddedRoomFace face in room.Added.Faces)
        {
            for (int i = face.FirstCorner; i < face.FirstCorner + face.CornerCount; i++)
                Assert.AreEqual(face.Group.IsLitByRoom ? new Vector3(0.25f, 0.125f, 0.5f) : new Vector3(0.5f), room.Added.Colors[i]);
        }
    }

    [TestMethod]
    public void PartsOfAFaceShowTheirPartOfItsTexture_AlsoAfterANewOne()
    {
        Room room = _level.Rooms[0]!;
        TextureArea texture = Area(_pictures[0], 64.0f);
        SetTexture(room, SectorFace.Floor, texture);
        SetTexture(room, SectorFace.Ceiling, texture);
        room.Sectors[2, 2].Looks.AddFaces(Grid(new AddedFaceTarget(SectorFace.Floor), parts: 2));
        room.Sectors[2, 2].Looks.AddFaces(Grid(new AddedFaceTarget(SectorFace.Ceiling), parts: 2));
        room.Rebuild(relight: false);

        AssertParts();

        // The texture tool changes only the plain face.
        texture = Area(_pictures[1], 128.0f);
        room.Plain.SetTexture(new FaceId(2, 2, SectorFace.Floor), texture);
        room.Plain.SetTexture(new FaceId(2, 2, SectorFace.Ceiling), texture);

        AssertParts();

        void AssertParts()
        {
            AddedRoomFaces added = room.Added!;
            Assert.AreEqual(8, added.Faces.Count);

            foreach (AddedRoomFace face in added.Faces)
            {
                TextureArea part = added.TextureOf(face);

                Assert.AreSame(texture.Texture, part.Texture);
                Assert.AreEqual(texture.GetRect(), part.ParentArea, "The packers keep the parts together.");

                Vector2[] whole = [.. Enumerable.Range(0, 4).Select(number => CoordinateAt(room, face.Plain, added.Corners[face.FirstCorner + number].Position))];
                CollectionAssert.AreEqual(whole, part.TexCoords);
            }
        }

        // The plain floor and ceiling are flat squares whose texture is not bent, so three corners give every coordinate.
        static Vector2 CoordinateAt(Room room, FaceId id, Vector3 position)
        {
            Assert.IsTrue(room.Plain.TryGet(id, out RoomFace face));
            int first = room.Plain.Corner(face, 0), second = room.Plain.Corner(face, 1), last = room.Plain.Corner(face, 3);
            Vector3 origin = room.Plain.Positions[first];
            Vector3 right = room.Plain.Positions[second] - origin, down = room.Plain.Positions[last] - origin;
            Vector2 start = room.Plain.TextureCoordinates[first];

            return start + (Vector3.Dot(position - origin, right) / right.LengthSquared() * (room.Plain.TextureCoordinates[second] - start))
                + (Vector3.Dot(position - origin, down) / down.LengthSquared() * (room.Plain.TextureCoordinates[last] - start));
        }
    }

    // On a folded floor with a texture for each triangle a face shows the one that its middle is on, and never something from beside it.
    [TestMethod]
    public void OnAFoldedFloorAFaceShowsTheTextureBelowItsMiddle()
    {
        Room room = _level.Rooms[0]!;
        Sector sector = room.Sectors[2, 2];
        sector.Floor.XnZn = 512;
        SetTexture(room, SectorFace.Floor, Area(_pictures[0], 64.0f));
        SetTexture(room, SectorFace.Floor_Triangle2, Area(_pictures[1], 64.0f));
        sector.Looks.AddFaces(Grid(new AddedFaceTarget(SectorFace.Floor), parts: 4));
        sector.Looks.AddFaces(new AddedFaceGroup("whole", new AddedFaceTarget(SectorFace.Floor), s_square, [new(0, 1, 2)]));
        room.Rebuild(relight: false);

        AddedRoomFaces added = room.Added!;
        PlainFace plain = PlainFace.Find(room, 2, 2, new AddedFaceTarget(SectorFace.Floor))!;

        CollectionAssert.AreEquivalent(new[] { SectorFace.Floor, SectorFace.Floor_Triangle2 }, added.Faces.Select(static face => face.Plain.TryGetSector(out SectorFaceIdentity id) ? id.Face : default).Distinct().ToArray());

        foreach (AddedRoomFace face in added.Faces)
        {
            TextureArea texture = added.TextureOf(face);
            Vector3 middle = Vector3.Zero;

            for (int i = 0; i < face.CornerCount; i++)
                middle += added.Corners[face.FirstCorner + i].Position / face.CornerCount;

            RoomFace below = plain.Locate(new AddedFaceCorner((ushort)(middle.X % Size), (ushort)(middle.Z % Size))).Face;

            Assert.AreSame(room.Plain.TextureOf(below).Texture, texture.Texture);
            Assert.IsTrue(texture.TexCoords.All(static place => place.X is >= 64.0f and <= 128.0f && place.Y is >= 0.0f and <= 64.0f), string.Join(' ', texture.TexCoords));
        }
    }

    [TestMethod]
    public void AGroupRestsWhileItsFaceIsNotThereOrDoesNotHaveAllPlaces()
    {
        Room room = _level.Rooms[0]!;
        Sector sector = room.Sectors[2, 2];
        sector.Looks.AddFaces(new AddedFaceGroup("floor", new AddedFaceTarget(SectorFace.Floor), s_square, [new(0, 1, 2, 3)]) { CoversFace = true });
        sector.Looks.AddFaces(new AddedFaceGroup("half", new AddedFaceTarget(SectorFace.Floor, SurfaceHalf.Main), s_square, [new(0, 1, 2)]) { CoversFace = true });
        sector.Looks.AddFaces(new AddedFaceGroup("wall", new AddedFaceTarget(SectorFace.Wall_PositiveX_QA), s_square, [new(0, 1, 2, 3)]) { CoversFace = true });

        AssertShown("floor");
        Assert.IsTrue(room.Added!.Covers(new FaceId(2, 2, SectorFace.Floor)));

        // The corner that the faces of the group need is at the other end of the first diagonal, and in the main half of the second.
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZn;
        AssertShown();
        Assert.IsFalse(room.Added!.Covers(new FaceId(2, 2, SectorFace.Floor)));

        sector.Floor.DiagonalSplit = DiagonalSplit.XpZp;
        AssertShown("half");

        sector.Floor.DiagonalSplit = DiagonalSplit.None;
        room.Sectors[3, 2].Floor.SetHeight(1024);
        AssertShown("floor");

        // The wall below a raised neighbor belongs to the lower or to the higher sector.
        SectorFace wall = room.Plain.Faces.Select(static face => face.SectorFace()).First(static face => face.Face is SectorFace.Wall_PositiveX_QA or SectorFace.Wall_NegativeX_QA).Face;
        VectorInt2 place = room.Plain.Faces.Select(static face => face.SectorFace()).First(face => face.Face == wall).Position;
        room.GetSector(place).Looks.AddFaces(new AddedFaceGroup("built", new AddedFaceTarget(wall), s_square, [new(0, 1, 2, 3)]));
        room.Rebuild(relight: false);
        CollectionAssert.Contains(room.Added!.Faces.Select(static face => face.Group.ExtensionId).ToArray(), "built");

        void AssertShown(params string[] extensions)
        {
            room.Rebuild(relight: false);
            CollectionAssert.AreEquivalent(extensions, room.Added!.Faces.Select(static face => face.Group.ExtensionId).ToArray());
        }
    }

    [TestMethod]
    public void ABentQuadIsTwoTriangles_AndAFaceWithoutAnAreaIsNone()
    {
        Room room = _level.Rooms[0]!;
        ImmutableArray<AddedFaceCorner> corners = [.. s_square, new(0, 0) { OffsetY = 100 }, new(0, 0) { OffsetY = 1 }, new(300, 700), new(512, Size)];

        room.Sectors[2, 2].Looks.AddFaces(new AddedFaceGroup("test", new AddedFaceTarget(SectorFace.Floor), corners,
            [new(0, 1, 2, 3), new(0, 1, 2, 4), new(0, 1, 2, 5), new(0, 1, 6, 3), new(0, 7, 1)]));

        room.Rebuild(relight: false);

        // The flat one, the bent one, the one that only rounding could have bent, and the one with a corner turned in, whose cut from the first to the third corner stays inside.
        CollectionAssert.AreEqual(new[] { (0, 4), (1, 3), (1, 3), (2, 4), (3, 3), (3, 3) }, room.Added!.Faces.Select(static face => (face.Number, face.CornerCount)).ToArray());
        CollectionAssert.AreEqual(new byte[] { 0, 1, 2, 0, 2, 3 }, room.Added.Corners.Skip(4).Take(6).Select(static corner => corner.Number).ToArray());
    }

    // Sunlight from above: a roof is as bright as its slope lets it, and with smooth light the ridge is in between.
    [TestMethod]
    public void TheLightFollowsTheNormals_SmoothOrFlat()
    {
        Room room = _level.Rooms[0]!;
        room.Properties.AmbientLight = Vector3.Zero;
        room.AddObject(_level, new LightInstance(LightType.Sun) { Position = new Vector3(2560.0f, 2800.0f, 2560.0f), RotationX = -90.0f, RotationY = 0.0f, Intensity = 0.5f, Color = Vector3.One });

        ImmutableArray<AddedFaceCorner> corners = [new(256, 256), new(256, 768), new(512, 768) { OffsetY = 256 }, new(512, 256) { OffsetY = 256 }, new(768, 768), new(768, 256)];
        ImmutableArray<AddedFacePolygon> faces = [new(0, 1, 2, 3), new(3, 2, 4, 5)];
        AddedFaceTarget floor = new(SectorFace.Floor);

        float[] smooth = Brightness(new AddedFaceGroup("test", floor, corners, faces));
        float[] flat = Brightness(new AddedFaceGroup("test", floor, corners, faces) { IsSmooth = false });
        float[] own = Brightness(new AddedFaceGroup("test", floor, [.. corners.Select(static corner => corner with { Color = new Vector3(0.25f) })], faces) { IsLitByRoom = false });
        float level = Brightness(new AddedFaceGroup("test", floor, [new(256, 256), new(256, 768), new(768, 768)], [new(0, 1, 2)]))[0];

        Assert.IsTrue(level > 0.1f, "The sun reaches the floor.");
        Assert.IsTrue(flat.All(value => float.Abs(value - (level * float.Sqrt(0.5f))) < 1e-3f), string.Join(' ', flat));
        Assert.AreEqual(level, smooth[2], 1e-3f, "The ridge looks up.");
        Assert.AreEqual(level * float.Sqrt(0.5f), smooth[0], 1e-3f, "The foot looks to the side.");
        Assert.IsTrue(own.All(static value => value == 0.25f));

        float[] Brightness(AddedFaceGroup group)
        {
            room.Sectors[2, 2].Looks.AddFaces(group);
            room.Rebuild(relight: true);

            return [.. room.Added!.Colors.Select(static color => color.X)];
        }
    }

    // A corner inside a sector behind a wall is dark like the corners of the plain face around it, wherever the light is.
    [TestMethod]
    public void WhatTheSectorsShadowIsDarkInsideTheSectorToo()
    {
        Room room = _level.Rooms[0]!;
        room.Properties.AmbientLight = Vector3.Zero;

        for (int z = 1; z < room.NumZSectors - 1; z++)
            room.Sectors[3, z].Type = SectorType.Wall;

        AddedFaceGroup inside = new("test", new AddedFaceTarget(SectorFace.Floor), [new(300, 300), new(300, 700), new(700, 700)], [new(0, 1, 2)]);

        foreach (int x in new[] { 1, 2, 4, 5 })
            room.Sectors[x, 3].Looks.AddFaces(inside);

        var light = new LightInstance(LightType.Point) { Position = new Vector3(1536.0f, 1536.0f, 3584.0f), InnerRange = 2.0f, OuterRange = 20.0f, Intensity = 0.5f, Color = Vector3.One };
        room.AddObject(_level, light);
        AssertLit(1, 2);

        light.Position = new Vector3(5632.0f, 1536.0f, 3584.0f);
        AssertLit(4, 5);

        void AssertLit(params int[] sectors)
        {
            room.Rebuild(relight: true);

            foreach (AddedRoomFace face in room.Added!.Faces)
            {
                bool isLit = Enumerable.Range(face.FirstCorner, face.CornerCount).All(corner => room.Added.Colors[corner].X > 0.05f);
                bool isDark = Enumerable.Range(face.FirstCorner, face.CornerCount).All(corner => room.Added.Colors[corner].X == 0.0f);

                Assert.IsTrue(sectors.Contains(face.Sector.X) ? isLit : isDark, $"Sector {face.Sector}, light at {light.Position}");
            }
        }
    }

    // An edit places only the groups that it changes or whose sector it changes. The list must be the one that a new room would have, whatever was edited, undone and done again.
    [TestMethod]
    public void FacesThatAreKeptAreThoseOfANewBuild()
    {
        int kept = 0, renumbered = 0, placed = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            var random = new Random(seed);
            var shapes = new RandomRooms(seed + 100, maxSplits: 2);
            var groups = new RandomAddedFaces(seed);
            Room room = CreateRoom(seed);
            Sector[] sectors = [.. room.Sectors.Cast<Sector>()];

            foreach (Sector sector in sectors)
                groups.Fill(sector, _pictures);

            room.Rebuild(relight: true);

            for (int step = 0; step < 40; step++)
            {
                Sector sector = sectors[random.Next(sectors.Length)];
                Sector other = sectors[random.Next(sectors.Length)];
                RoomStructureSnapshot before = RoomStructureSnapshot.Capture(_level, [room]);

                switch (random.Next(6))
                {
                    case 0:
                        shapes.Shape(sector);
                        break;

                    case 1:
                        sector.Floor.XnZp += 256;
                        break;

                    case 2:
                        groups.Fill(sector, _pictures);
                        break;

                    case 3:
                        sector.Looks.RemoveAddedFaces(_ => random.Next(2) == 0);
                        break;

                    // Two sectors have the same groups then, and two groups of a sector belong to one face.
                    case 4:
                        foreach (AddedFaceGroup group in other.Looks.AddedFaces)
                            sector.Looks.AddFaces(group);

                        break;

                    default:
                        foreach (AddedFaceGroup group in other.Looks.AddedFaces)
                            sector.Looks.AddFaces(new AddedFaceGroup("second", group.Target, group.Corners, group.Faces, group.Textures) { CoversFace = random.Next(2) == 0, IsSmooth = random.Next(2) == 0 });

                        break;
                }

                Rebuild(room);

                if (random.Next(3) > 0)
                    continue;

                RoomStructureSnapshot after = RoomStructureSnapshot.Capture(_level, [room]);
                before.Restore();
                Rebuild(room);

                if (random.Next(2) == 0)
                    continue;

                after.Restore();
                Rebuild(room);
            }
        }

        Assert.IsTrue(kept > 10 * placed && renumbered > 100, $"{kept} groups were kept, {renumbered} of them with other vertices, and {placed} were placed.");

        void Rebuild(Room room)
        {
            Dictionary<Vector3[], PlacedFaceGroup> before = (room.Added?.Placed ?? []).Where(static group => group.FaceNormals.Length > 0).ToDictionary(static group => group.FaceNormals);
            room.Rebuild(relight: true);

            AddedRoomFaces? expected = AddedRoomFaceBuilder.Build(room, kept: null);
            Assert.AreEqual(expected is null, room.Added is null);

            if (expected is null)
                return;

            AddedFaceLight.Relight(room, expected, highQuality: false);
            CollectionAssert.AreEqual(expected.Faces.ToArray(), room.Added!.Faces.ToArray());
            CollectionAssert.AreEqual(expected.Corners.ToArray(), room.Added.Corners.ToArray());
            CollectionAssert.AreEqual(expected.Colors.ToArray(), room.Added.Colors.ToArray());
            Assert.AreEqual(expected.Bounds, room.Added.Bounds);
            Assert.IsTrue(room.Plain.Faces.All(face => expected.Covers(face.Id) == room.Added.Covers(face.Id)));

            foreach (PlacedFaceGroup group in room.Added.Placed)
            {
                bool isKept = before.TryGetValue(group.FaceNormals, out PlacedFaceGroup? old);
                (kept, placed) = isKept ? (kept + 1, placed) : (kept, placed + 1);
                renumbered += isKept && group.Plain[0] != old!.Plain[0] ? 1 : 0;
            }
        }
    }

    // Edges that only cross have no common light.
    private static string EdgeOf(Room room, PlainPoint place)
        => string.Join(' ', Enumerable.Range(0, 3).Where(i => place.Weights[i] > 0.0f).Select(i => room.Plain.Positions[place.FirstVertex + i].ToString()).Order(StringComparer.Ordinal));

    private static AddedFaceGroup Grid(AddedFaceTarget target, int parts)
    {
        ImmutableArray<AddedFaceCorner> corners = [.. from up in Enumerable.Range(0, parts + 1) from along in Enumerable.Range(0, parts + 1) select new AddedFaceCorner((ushort)(along * Size / parts), (ushort)(up * Size / parts))];
        var faces = ImmutableArray.CreateBuilder<AddedFacePolygon>();

        for (int up = 0; up < parts; up++)
        {
            for (int along = 0; along < parts; along++)
            {
                var lower = (ushort)((up * (parts + 1)) + along);
                var upper = (ushort)(lower + parts + 1);
                faces.Add(target.Face == SectorFace.Ceiling ? new(lower, (ushort)(lower + 1), (ushort)(upper + 1), upper) : new(upper, (ushort)(upper + 1), (ushort)(lower + 1), lower));
            }
        }

        return new AddedFaceGroup("grid", target, corners, faces.ToImmutable());
    }

    private static IEnumerable<(AddedFaceTarget Target, VectorInt2 Sector)> WholeFloorsAndCeilings(Room room)
    {
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                yield return (new AddedFaceTarget(SectorFace.Floor), new VectorInt2(x, z));
                yield return (new AddedFaceTarget(SectorFace.Ceiling), new VectorInt2(x, z));
            }
        }
    }

    private static void SetTexture(Room room, SectorFace face, TextureArea texture)
        => room.Sectors[2, 2].SetFaceTexture(face, texture);

    private static TextureArea Area(Texture texture, float start) => new()
    {
        Texture = texture,
        TexCoord0 = new Vector2(start, 0.0f),
        TexCoord1 = new Vector2(start + 64.0f, 0.0f),
        TexCoord2 = new Vector2(start + 64.0f, 64.0f),
        TexCoord3 = new Vector2(start, 64.0f)
    };

    // A random room with textures and some lights of every kind.
    private Room CreateRoom(int seed)
    {
        var rooms = new RandomRooms(seed, maxSplits: 2);
        Room room = rooms.Create(_level, 40, 40);
        var random = new Random(seed);

        foreach (Sector sector in room.Sectors)
            rooms.Texture(sector, _pictures);

        foreach (LightType type in new[] { LightType.Point, LightType.Shadow, LightType.Spot, LightType.Sun, LightType.Effect })
        {
            room.AddObject(_level, new LightInstance(type)
            {
                Position = new Vector3(random.Next(1100, 4000), random.Next(1000, 2500), random.Next(1100, 4000)),
                Color = new Vector3(random.Next(1, 5), random.Next(1, 5), random.Next(1, 5)) / 4.0f,
                Intensity = 0.5f,
                InnerRange = 1.0f,
                OuterRange = 5.0f,
                InnerAngle = 30.0f,
                OuterAngle = 70.0f,
                RotationX = random.Next(-90, -30),
                RotationY = random.Next(360)
            });
        }

        room.BuildGeometry();
        return room;
    }
}
