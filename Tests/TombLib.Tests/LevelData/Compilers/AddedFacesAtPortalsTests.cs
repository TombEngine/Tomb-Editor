using System.Collections.Immutable;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The light of added faces where rooms meet. The faces of the sectors have the light that they have in a level without added faces, and the edge of a face of a sector has the same light all along,
/// divided by added faces or not. Inside of the face the light goes over into the other room as on its edge.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class AddedFacesAtPortalsTests
{
    private const int Size = AddedFaceCorner.PlaceSize;

    // The levels with portals of every kind, and one with many lights.
    private static readonly string[] s_levels = ["Water", "WallPortals", "FloorPortals", "FlipRooms", "Portals", "Effects", "Lights"];

    // Whatever extensions add to the faces, and do not cover, the faces themselves stay as they are, in flipped rooms and at water too.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AddedFacesChangeNoLightOfTheFacesOfTheSectors(TRVersion.Game version)
    {
        int compared = 0;

        foreach (string name in s_levels)
        {
            (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CompileLevels.Build(name, version), level =>
            {
                var random = new RandomAddedFaces(name.Length);

                AddToAll(level, random, static group => Copy(group, group.Corners, coversFace: false));
            });

            compared += AssertPlainFacesAreTheSame(plain, added, name);
        }

        Assert.IsTrue(compared > 1000, $"{compared} faces");
    }

    // All faces are divided and no plain one is left, so some of the ends are in no face any more.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ALevelOfDividedFacesHasTheLightOfThePlainOneAlongItsEdges(TRVersion.Game version)
    {
        int compared = 0;

        foreach (string name in s_levels)
        {
            (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CompileLevels.Build(name, version), level =>
            {
                var random = new RandomAddedFaces(name.Length);

                // The product of two colors is another gray than that of their grays.
                bool hasColor = level.Settings.Engine.Lights.HasColor;

                AddToAll(level, random, group => Copy(group,
                    [.. group.Corners.Select(corner => new AddedFaceCorner(corner.Along, corner.Up) { Color = hasColor ? corner.Color : new Vector3(corner.Color.X) })], coversFace: true));
            });

            compared += AssertLight(plain, added, name, isInside: false);
        }

        Assert.IsTrue(compared > 5000, $"{compared} corners");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEdgeThatOnlyOneRoomDivides_HasOneLight(TRVersion.Game version)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateRooms(version), static level => level.Rooms[0]!.Sectors[4, 2].Looks.AddFaces(Grid(Vector3.One)));

        AssertPlainFacesAreTheSame(plain, added, "One side");
        Assert.AreEqual(16 * 4, AssertLight(plain, added, "One side", isInside: true));

        // The ambient light is the only one, so the matched light is the same at both ends.
        (Vector3 Position, Vector3 Light)[] edge = [.. added.AddedFacesOf(0).SelectMany(static face => face).Where(static corner => corner.Position is { X: 5120.0f, Y: 0.0f }).Distinct()];

        Assert.AreEqual(5, edge.Length);
        Assert.IsTrue(edge[0].Light.X is > 0.26f and < 0.99f, $"{edge[0]}: The light of both rooms.");
        Assert.IsTrue(edge.All(corner => Vector3.Distance(corner.Light, edge[0].Light) < 1e-5f), string.Join(' ', edge));

        // The light goes over into the room along the whole width.
        Assert.IsTrue(LightAlong(z: 2560.0f).Zip(LightAlong(z: 2048.0f)).All(pair => Vector3.Distance(pair.First, pair.Second) <= added.Step), string.Join(' ', LightAlong(z: 2560.0f)));
        Assert.IsTrue(LightAlong(z: 2560.0f)[1].X > LightAlong(z: 2560.0f)[3].X);

        Vector3[] LightAlong(float z)
            => [.. added.AddedFacesOf(0).SelectMany(static face => face).Where(corner => corner.Position.Z == z).Distinct().OrderByDescending(static corner => corner.Position.X).Select(static corner => corner.Light)];
    }

    // The faces of both rooms lie at the same place, on a grate for example.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AFloorPortalThatBothRoomsDivide_HasOneLight(TRVersion.Game version)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(CreateLevel, static level =>
        {
            level.Rooms[0]!.Sectors[2, 2].Looks.AddFaces(Grid(Vector3.One, target: SectorFace.Ceiling));
            level.Rooms[1]!.Sectors[2, 2].Looks.AddFaces(Grid(Vector3.One));
        });

        AssertPlainFacesAreTheSame(plain, added, "Floor portal");
        Assert.AreEqual(2 * 16 * 4, AssertLight(plain, added, "Floor portal", isInside: true));

        Vector3[] lights = [.. new[] { 0, 1 }.SelectMany(room => added.AddedFacesOf(room)).SelectMany(static face => face).Select(static corner => corner.Light)];

        Assert.IsTrue(lights[0].X is > 0.26f and < 0.99f, $"{lights[0]}: The light of both rooms.");
        Assert.IsTrue(lights.All(light => Vector3.Distance(light, lights[0]) <= added.Step), string.Join(' ', lights.Distinct()));

        Level CreateLevel() => CompileLevels.Build(static builder =>
        {
            RoomBuilder lower = builder.AddRoom("B", 5, 5);
            RoomBuilder upper = builder.AddRoom("A", 5, 5, new VectorInt3(0, Room.DefaultHeight, 0));
            lower.Room.Properties.AmbientLight = Vector3.One;
            upper.Room.Properties.AmbientLight = new Vector3(0.25f);

            upper.Portal(new RectangleInt2(1, 1, 3, 3), PortalDirection.Floor, lower.Room, PortalOpacity.TraversableFaces);

            foreach (PortalInstance portal in lower.Room.Portals)
                portal.Opacity = PortalOpacity.TraversableFaces;
        }, version);
    }

    // A bump with colors of its own at the portal, whose corners inside do not lie on the floor.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ABumpWithItsOwnColor_FollowsTheLightOfThePortal(TRVersion.Game version)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateRooms(version), static level =>
        {
            AddedFaceGroup grid = Grid(new Vector3(0.5f));

            level.Rooms[0]!.Sectors[4, 2].Looks.AddFaces(new AddedFaceGroup(grid.ExtensionId, grid.Target,
                [.. grid.Corners.Select(static corner => corner with { OffsetY = (short)(corner is { Along: 512, Up: 512 } ? 128 : 0) })], grid.Faces) { CoversFace = true });
        });

        AssertPlainFacesAreTheSame(plain, added, "Bump");
        Assert.AreEqual((12 * 4) + (8 * 3), AssertLight(plain, added, "Bump", isInside: true), "The bump has eight triangles.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AwayFromThePortal_TheLightStaysAsItIs(TRVersion.Game version)
    {
        (Vector3 Position, Vector3 Light)[][] alone = Compile(hasPortal: false);
        (Vector3 Position, Vector3 Light)[][] beside = Compile(hasPortal: true);

        Assert.AreEqual(3 * 16, alone.Length);
        Assert.IsTrue(alone.SelectMany(static face => face).DistinctBy(static corner => corner.Light).Count() > 3);

        for (int face = 0; face < alone.Length; face++)
            CollectionAssert.AreEqual(alone[face], beside[face]);

        (Vector3 Position, Vector3 Light)[][] Compile(bool hasPortal)
        {
            Level level = CompileLevels.Build(builder =>
            {
                RoomBuilder first = AddRoom(builder, "A", 6, new VectorInt3(0, 0, 0), 0.25f);
                RoomBuilder second = AddRoom(builder, "B", 6, new VectorInt3(4, 0, 0), 1.0f);

                first.Add(new LightInstance(LightType.Point) { Position = new Vector3(2300.0f, 700.0f, 2700.0f), Color = new Vector3(0.9f), Intensity = 0.8f, InnerRange = 1.0f, OuterRange = 5.0f });

                if (hasPortal)
                    first.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, second.Room);
            }, version);

            // There is a sector between these and the portal.
            for (int z = 1; z < 4; z++)
                level.Rooms[0]!.Sectors[3, z].Looks.AddFaces(Grid(new Vector3(0.7f)));

            level.Rooms[0]!.BuildGeometry();

            return new LightOfLevel(level).AddedFacesOf(0);
        }
    }

    // The two rooms behind the wall end at the same place, where the light of all three is blended. Next to it only two are.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void WhereThreeRoomsMeet_TheEdgesRunToTheSameLight(TRVersion.Game version)
    {
        (LightOfLevel plain, LightOfLevel added) = CompileTwice(CreateLevel, static level =>
        {
            level.Rooms[0]!.Sectors[4, 2].Looks.AddFaces(Grid(Vector3.One));
            level.Rooms[0]!.Sectors[4, 3].Looks.AddFaces(Grid(Vector3.One));
            level.Rooms[1]!.Sectors[1, 2].Looks.AddFaces(Grid(Vector3.One));
        });

        AssertPlainFacesAreTheSame(plain, added, "Three rooms");
        Assert.AreEqual(3 * 16 * 4, AssertLight(plain, added, "Three rooms", isInside: true));

        Vector3[] lights = [.. added.AddedFacesOf(0).SelectMany(static face => face).Where(static corner => corner.Position is { X: 5120.0f, Y: 0.0f }).Select(static corner => corner.Light).Distinct()];
        Assert.IsTrue(lights.Length > 2, $"The light changes toward the place: {string.Join(' ', lights)}");

        Level CreateLevel() => CompileLevels.Build(static builder =>
        {
            RoomBuilder first = AddRoom(builder, "A", 6, new VectorInt3(0, 0, 0), 0.25f);
            RoomBuilder second = AddRoom(builder, "B", 4, new VectorInt3(4, 0, 0), 1.0f);
            RoomBuilder third = AddRoom(builder, "C", 4, new VectorInt3(4, 0, 2), 0.6f);

            first.Portal(new RectangleInt2(5, 1, 5, 2), PortalDirection.WallPositiveX, second.Room);
            first.Portal(new RectangleInt2(5, 3, 5, 4), PortalDirection.WallPositiveX, third.Room);
        }, version);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void CornersThatTheRoomDoesNotLight_KeepTheirColorAtAPortal(TRVersion.Game version)
    {
        foreach (bool covers in new[] { false, true })
        {
            (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateRooms(version), level =>
            {
                AddedFaceGroup grid = Grid(new Vector3(0.5f), covers);

                for (int z = 1; z < 5; z++)
                    level.Rooms[0]!.Sectors[4, z].Looks.AddFaces(new AddedFaceGroup("test.unlit", grid.Target, grid.Corners, grid.Faces) { IsLitByRoom = false, CoversFace = covers });
            });

            Vector3[] lights = [.. added.AddedFacesOf(0).SelectMany(static face => face).Select(static corner => corner.Light)];

            Assert.AreEqual(4 * 16 * 4, lights.Length);
            Assert.IsTrue(lights.All(static light => Vector3.Distance(light, new Vector3(0.5f)) < 0.01f), string.Join(' ', lights.Distinct()));

            // A floor that is not there cannot give its light to the other room.
            if (!covers)
                AssertPlainFacesAreTheSame(plain, added, "Unlit");
        }
    }

    // The groups go over the middle of the edges only. The floor behind the portal has its light from the ends all the same, and the file has no vertex for them.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEndThatNoFaceHas_StillGivesItsLight(TRVersion.Game version)
    {
        AddedFaceGroup cross = new("test.cross", new AddedFaceTarget(SectorFace.Floor), [new(256, Size), new(768, Size), new(Size, 768), new(Size, 256), new(768, 0), new(256, 0), new(0, 256), new(0, 768)],
            [new(0, 1, 2, 7), new(7, 2, 3, 6), new(6, 3, 4, 5)]) { CoversFace = true };

        (LightOfLevel plain, LightOfLevel added) = CompileTwice(() => CreateRooms(version), level =>
        {
            for (int x = 1; x < 5; x++)
            {
                for (int z = 1; z < 5; z++)
                    level.Rooms[0]!.Sectors[x, z].Looks.AddFaces(cross);
            }
        });

        AssertPlainFacesAreTheSame(plain, added, "Missing ends");
        Assert.IsTrue(AssertLight(plain, added, "Missing ends", isInside: true) > 100);

        Assert.IsTrue(plain.VerticesOf(0).Contains(new Vector3(5120.0f, 0.0f, 3072.0f)));
        Assert.IsFalse(added.VerticesOf(0).Contains(new Vector3(5120.0f, 0.0f, 3072.0f)));
    }

    private static Level CreateRooms(TRVersion.Game version)
    {
        Level level = CompileLevels.Build(static builder =>
        {
            RoomBuilder first = AddRoom(builder, "A", 6, new VectorInt3(0, 0, 0), 0.25f);
            RoomBuilder second = AddRoom(builder, "B", 6, new VectorInt3(4, 0, 0), 1.0f);

            first.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, second.Room);
        }, version);

        // The other versions have no such option.
        level.Settings.Room32BitLighting = version == TRVersion.Game.TRNG;

        return level;
    }

    private static RoomBuilder AddRoom(LevelBuilder builder, string name, int depth, VectorInt3 position, float ambientLight)
    {
        RoomBuilder room = builder.AddRoom(name, 6, depth, position);
        room.Room.Properties.AmbientLight = new Vector3(ambientLight);

        return room;
    }

    private static AddedFaceGroup Grid(Vector3 color, bool coversFace = true, SectorFace target = SectorFace.Floor)
    {
        ImmutableArray<AddedFaceCorner> corners = [.. from up in Enumerable.Range(0, 5) from along in Enumerable.Range(0, 5) select new AddedFaceCorner((ushort)(along * 256), (ushort)(up * 256)) { Color = color }];

        ImmutableArray<AddedFacePolygon> faces = [.. from up in Enumerable.Range(0, 4) from along in Enumerable.Range(0, 4) let lower = (up * 5) + along
            select target == SectorFace.Ceiling
                ? new AddedFacePolygon((ushort)lower, (ushort)(lower + 1), (ushort)(lower + 6), (ushort)(lower + 5))
                : new AddedFacePolygon((ushort)(lower + 5), (ushort)(lower + 6), (ushort)(lower + 1), (ushort)lower)];

        return new AddedFaceGroup("test.grid", new AddedFaceTarget(target), corners, faces) { CoversFace = coversFace };
    }

    private static AddedFaceGroup Copy(AddedFaceGroup group, ImmutableArray<AddedFaceCorner> corners, bool coversFace)
        => new(group.ExtensionId, group.Target, corners, group.Faces) { CoversFace = coversFace, IsLitByRoom = group.IsLitByRoom || coversFace, IsSmooth = group.IsSmooth };

    private static void AddToAll(Level level, RandomAddedFaces random, Func<AddedFaceGroup, AddedFaceGroup> change)
    {
        foreach (Sector sector in level.ExistingRooms.SelectMany(static room => room.Sectors.Cast<Sector>()))
        {
            random.Fill(sector, []);

            foreach (AddedFaceGroup group in sector.Looks.AddedFaces)
                sector.Looks.AddFaces(change(group));
        }
    }

    private static (LightOfLevel Plain, LightOfLevel Added) CompileTwice(Func<Level> create, Action<Level> addFaces)
    {
        Level plain = create();
        Level added = create();
        addFaces(added);

        foreach (Room room in added.ExistingRooms)
            room.BuildGeometry();

        return (new LightOfLevel(plain), new LightOfLevel(added));
    }

    private static int AssertPlainFacesAreTheSame(LightOfLevel plain, LightOfLevel added, string name)
    {
        int compared = 0;

        for (int room = 0; room < plain.RoomCount; room++)
        {
            foreach ((RoomFace face, (Vector3 Position, Vector3 Light)[] corners) in added.PlainFacesOf(room))
            {
                CollectionAssert.AreEqual(plain.PlainFacesOf(room)[face], corners, $"{name}, room {room}, {face.Id}: {string.Join(' ', plain.PlainFacesOf(room)[face])} / {string.Join(' ', corners)}");
                compared++;
            }
        }

        return compared;
    }

    // A corner on an edge has the light that the level without added faces has at this place of the edge, times its own color. In a room with ambient light only, one inside of the face has it too.
    private static int AssertLight(LightOfLevel plain, LightOfLevel added, string name, bool isInside)
    {
        int compared = 0;

        for (int room = 0; room < plain.RoomCount; room++)
        {
            Dictionary<RoomFace, (Vector3 Position, Vector3 Light)[]> plainFaces = plain.PlainFacesOf(room);
            IReadOnlyList<(Vector3 Position, Vector3 Light)[]> addedFaces = added.AddedFacesOf(room);

            foreach ((int number, WrittenAddedFace face) in added.WrittenAddedOf(room).Index())
            {
                for (int i = 0; i < face.CornerCount; i++)
                {
                    AddedRoomCorner corner = face.CornerOf(i);

                    if ((!corner.IsOnBorder && !isInside) || !plainFaces.TryGetValue(corner.Place.Face, out (Vector3 Position, Vector3 Light)[]? ends))
                        continue;

                    Vector3 expected = Vector3.Zero;
                    bool isTooBright = false;

                    for (int vertex = 0; vertex < 3; vertex++)
                    {
                        if (corner.Place.Weights[vertex] == 0.0f)
                            continue;

                        Vector3 light = added.LightAt(room, ends, corner.Place.FirstVertex + vertex);
                        expected += corner.Place.Weights[vertex] * light;
                        isTooBright |= float.Max(light.X, float.Max(light.Y, light.Z)) >= added.BrightestLight;
                    }

                    // The file has less light at the end than there is.
                    if (isTooBright)
                        continue;

                    expected *= corner.OwnColor;

                    Vector3 position = added.PositionOf(room, corner.Position);
                    Vector3 actual = addedFaces[number].First(there => there.Position == position).Light;

                    Assert.IsTrue(Vector3.Abs(expected - actual) is var off && float.Max(off.X, float.Max(off.Y, off.Z)) <= added.Step, $"{name}, room {room}, {face.Face.Plain} {corner.Position}: {expected} / {actual}");
                    compared++;
                }
            }
        }

        return compared;
    }

    /// <summary>The faces of the rooms of a compiled level with the light of each corner.</summary>
    private sealed class LightOfLevel
    {
        private readonly Room[] _rooms;
        private readonly CompiledRooms _compiled;
        private readonly LevelSettings _settings;
        private readonly Dictionary<RoomFace, (Vector3 Position, Vector3 Light)[]>?[] _plainFaces;
        private readonly (Vector3 Position, Vector3 Light)[][]?[] _addedFaces;

        public LightOfLevel(Level level)
        {
            _settings = level.Settings;
            _compiled = CompiledRooms.Of(level);

            // Two rooms are higher than the numbers of the classic files reach.
            _rooms = [.. level.ExistingRooms.Where(room => level.IsTombEngine || room.Drawn.Positions.All(position => ClassicRoomGeometryRules.Instance.HasPlace(room, position)))];
            _plainFaces = new Dictionary<RoomFace, (Vector3, Vector3)[]>?[_rooms.Length];
            _addedFaces = new (Vector3, Vector3)[][]?[_rooms.Length];
        }

        public int RoomCount => _rooms.Length;

        /// <summary>Gets how much the light of a corner can be off: the classic files have few steps.</summary>
        public float Step => 1.01f / StepsToNormal;

        /// <summary>Gets the brightest light that the file has.</summary>
        public float BrightestLight => _settings.GameVersion == TRVersion.Game.TombEngine ? float.PositiveInfinity : 2.0f - (1.0f / StepsToNormal);

        // The steps up to normal brightness. A grayscale is rounded down twice, and TombEngine has no steps.
        private float StepsToNormal => _settings.GameVersion switch
        {
            TRVersion.Game.TR1 => 60.0f,
            TRVersion.Game.TR5 or TRVersion.Game.TRNG => 128.0f,
            TRVersion.Game.TombEngine => 1e5f,
            _ => 16.0f
        };

        public IEnumerable<Vector3> VerticesOf(int room)
            => _settings.GameVersion == TRVersion.Game.TombEngine ? _compiled.TombEngine(_rooms[room]).Vertices.Select(static vertex => vertex.Position) : _compiled.Classic(_rooms[room]).Vertices.Select(Position);

        public Vector3 PositionOf(int room, Vector3 position)
            => new(position.X, 0.0f - (position.Y + _rooms[room].WorldPos.Y), position.Z);

        public Vector3 LightAt(int room, (Vector3 Position, Vector3 Light)[] face, int plainVertex)
        {
            Vector3 position = PositionOf(room, _rooms[room].Plain.Positions[plainVertex]);
            return face.First(corner => corner.Position == position).Light;
        }

        public WrittenAddedFace[] WrittenAddedOf(int room)
            => [.. RoomGeometryFaces.WrittenAdded(_rooms[room], _settings.Engine.Textures.MaxFaceSpan, TombEngineRoomGeometryRules.Instance, null)];

        // Faces lie at the same place when a room has no height there. Those are left out.
        public Dictionary<RoomFace, (Vector3 Position, Vector3 Light)[]> PlainFacesOf(int room)
        {
            if (_plainFaces[room] is { } known)
                return known;

            Room plain = _rooms[room];
            ILookup<string, (Vector3 Position, Vector3 Light)[]> faces = FacesOf(room).ToLookup(KeyOf);
            var found = new Dictionary<RoomFace, (Vector3, Vector3)[]>();
            int count = 0;

            foreach ((RoomFace face, TextureArea texture) in RoomGeometryFaces.Written(plain, _settings.Engine.Textures.MaxFaceSpan, null).Select(static written => (written.Face, written.Texture)))
            {
                int sides = _settings.Engine.Textures.HasFaceForEachSide && texture.DoubleSided ? 2 : 1;
                string key = KeyOf([.. Enumerable.Range(0, plain.Plain.CornerCount(face)).Select(number => (PositionOf(room, plain.Plain.Positions[plain.Plain.Corner(face, number)]), Vector3.Zero))]);
                count++;

                if (faces[key].Count() == sides)
                    found.Add(face, [.. faces[key].First().OrderBy(static corner => corner.Position.ToString(), StringComparer.Ordinal)]);
            }

            Assert.IsTrue(found.Count * 10 >= count * 8, $"{found.Count} of {count} faces of {plain.Name}");

            return _plainFaces[room] = found;
        }

        public (Vector3 Position, Vector3 Light)[][] AddedFacesOf(int room)
        {
            if (_addedFaces[room] is { } known)
                return known;

            ILookup<string, (Vector3 Position, Vector3 Light)[]> faces = FacesOf(room).Reverse().ToLookup(KeyOf);

            return _addedFaces[room] = [.. WrittenAddedOf(room).Select(face => faces[KeyOf([.. Enumerable.Range(0, face.CornerCount).Select(number => (PositionOf(room, face.PositionOf(number)), Vector3.Zero))])].First())];
        }

        private static string KeyOf((Vector3 Position, Vector3 Light)[] face)
            => string.Join(' ', face.Select(static corner => corner.Position.ToString()).Order(StringComparer.Ordinal));

        private static Vector3 Position(tr_room_vertex vertex)
            => new(vertex.Position.X, vertex.Position.Y, vertex.Position.Z);

        private IEnumerable<(Vector3 Position, Vector3 Light)[]> FacesOf(int room)
        {
            if (_settings.GameVersion == TRVersion.Game.TombEngine)
            {
                TombEngineRoom written = _compiled.TombEngine(_rooms[room]);

                return written.Polygons.Select(polygon => polygon.Indices.Select(index => (written.Vertices[index].Position + Vector3.Zero, TombEngineShadeColorRules.Instance.ToLight(written.Vertices[index].Color))).ToArray());
            }

            tr_room classic = _compiled.Classic(_rooms[room]);
            var rules = ClassicShadeColorRules.For(_settings);

            return classic.Quads.Select(static quad => quad.Vertices).Concat(classic.Triangles.Select(static triangle => triangle.Vertices))
                .Select(vertices => vertices.Select(index => (Position(classic.Vertices[index]), rules.ToLight(rules.Read(classic.Vertices[index])))).ToArray());
        }
    }
}
