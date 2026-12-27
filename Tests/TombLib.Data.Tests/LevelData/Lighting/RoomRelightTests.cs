using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using TombLib.LevelData;
using TombLib.LevelData.Lighting;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData.Lighting;

/// <summary>
/// The relight of a room (<see cref="RoomLight.Relight"/>) takes shortcuts in large rooms: it calculates on several cores, and after an edit it calculates only the
/// vertices whose light can differ. The colors stay the same bit for bit as those of the plain calculation, vertex after vertex on one core.
/// </summary>
[TestClass]
public class RoomRelightTests
{
    private const int Click = 256;

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TombEngine, false)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void ALargeRoomHasTheColorsThatAreCalculatedVertexByVertex(TRVersion.Game game, bool highQuality)
    {
        Room room = BuildRoom(game, size: 24, lights: 20, new Random(7));

        room.RebuildLighting(highQuality);

        AssertSameColors(CalculatePlainly(room, highQuality), room.RoomGeometry, $"{game}, high quality: {highQuality}");
    }

    // The safety net of the shortcuts: a too small reach of a light or of a changed sector, or a value that the comparison forgets, gives stale colors here.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 3)]
    [DataRow(TRVersion.Game.TR4, 20)]
    [DataRow(TRVersion.Game.TRNG, 5)]
    [DataRow(TRVersion.Game.TombEngine, 17)]
    [DataRow(TRVersion.Game.TombEngine, 24)]
    public void AfterRandomEditsTheKeptLightIsThatOfAFullRelight(TRVersion.Game game, int seed)
    {
        var random = new Random(seed);
        Room room = BuildRoom(game, size: 16, lights: 8, random);
        var edits = new RandomRoomEdits(room, random);
        var geometry = new RoomGeometry();
        var roomLight = new RoomLight(geometry.Faces) { MinRememberedLightSamples = 0 };
        var history = new List<string>();
        bool highQuality = seed % 2 == 0;
        int vertices = 0;
        int calculated = 0;

        geometry.Build(room);
        roomLight.Relight(room, highQuality);

        for (int step = 0; step < 120; step++)
        {
            history.Add(string.Join(" + ", Enumerable.Range(0, random.Next(1, 4)).Select(_ => edits.EditOnce())));

            if (random.Next(30) == 0)
                highQuality = !highQuality;

            geometry.Build(room);
            roomLight.Relight(room, highQuality);
            vertices += geometry.VertexPositions.Count;
            calculated += roomLight.RelitVertexCount;

            var full = new RoomGeometry();
            var fullLight = new RoomLight(full.Faces) { MinRememberedLightSamples = long.MaxValue };

            full.Build(room);
            fullLight.Relight(room, highQuality);
            Assert.AreEqual(full.VertexPositions.Count, fullLight.RelitVertexCount, "The other geometry calculates every vertex.");
            AssertSameColors(CollectionsMarshal.AsSpan(full.VertexColors), geometry, $"{game}, seed {seed}, step {step} ({history[^1]}), high quality: {highQuality}");
        }

        Assert.IsTrue(calculated < vertices * 0.8, $"Most edits calculate only a part of the room ({calculated} of {vertices} vertices were calculated).");
    }

    // The outer samples of a light lie half a sector beside it, so a sector that is not between the light and a vertex can still shadow the vertex.
    [TestMethod]
    public void AWallBesideALightShadowsItsOuterSamples()
    {
        Room room = new(Level.CreateSimpleLevel(TRVersion.Game.TombEngine), 12, 12, Vector3.Zero);
        var beside = new Vector3((5 * Level.SectorSizeUnit) - 100.0f, 8 * Click, 5.5f * Level.SectorSizeUnit);

        room.AddObject(room.Level, new LightInstance(LightType.Point) { Position = beside, Quality = LightQuality.High });

        AssertSameAfter(room, "a wall beside the light", () => room.Sectors[5, 5].Type = SectorType.Wall);
    }

    // The height of a detached step half is no corner of the floor, but the floor starts at it.
    [TestMethod]
    public void AStepHalfThatGoesDownLetsLightReachTheFloorBesideIt()
    {
        Room room = new(Level.CreateSimpleLevel(TRVersion.Game.TombEngine), 12, 12, Vector3.Zero);
        Sector sector = room.Sectors[5, 5];

        sector.Floor.SetHeight(4 * Click);
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        sector.Floor.SetStepDiagonal(4 * Click, 4 * Click);
        room.AddObject(room.Level, new LightInstance(LightType.Point) { Position = new Vector3(5.5f, 2.0f, 5.5f) * Level.SectorSizeUnit });

        AssertSameAfter(room, "a lower step half", () => sector.Floor.SetStepDiagonal(0, 0));
    }

    private static void AssertSameAfter(Room room, string edit, Action change)
    {
        var geometry = new RoomGeometry();
        var roomLight = new RoomLight(geometry.Faces) { MinRememberedLightSamples = 0 };

        geometry.Build(room);
        roomLight.Relight(room, highQuality: true);
        change();

        // Without a rebuild every face keeps its place, so only the shadows change.
        Vector3[] before = [.. geometry.VertexColors];

        roomLight.Relight(room, highQuality: true);
        CollectionAssert.AreNotEqual(before, geometry.VertexColors, $"The shadows change with {edit}.");
        Assert.IsTrue(roomLight.RelitVertexCount < before.Length, $"Only a part of the room is calculated after {edit}.");

        geometry.Build(room);
        roomLight.Relight(room, highQuality: true);
        room.BuildGeometry();
        AssertSameColors(CalculatePlainly(room, highQuality: true), geometry, edit);
    }

    [TestMethod]
    public void AChangeOfAnyValueOfALightIsSeen()
    {
        Room room = BuildRoom(TRVersion.Game.TombEngine, size: 12, lights: 0, new Random(3));
        PropertyInfo[] properties = [.. typeof(LightInstance).GetProperties().Where(static property => property.CanWrite && property.GetSetMethod() is not null && ValuesOf(property) is not null)];

        Assert.IsTrue(properties.Length >= 15, "The values of a light are found.");

        foreach (LightType type in Enum.GetValues<LightType>())
        {
            foreach (PropertyInfo property in properties)
            {
                var light = new LightInstance(type) { Position = new Vector3(5632.0f, 3072.0f, 6656.0f), RotationX = -60.0f };

                room.AddObject(room.Level, light);

                var geometry = new RoomGeometry();
                var roomLight = new RoomLight(geometry.Faces) { MinRememberedLightSamples = 0 };

                geometry.Build(room);
                roomLight.Relight(room, highQuality: true);

                foreach (object value in ValuesOf(property) ?? [])
                {
                    property.SetValue(light, value);
                    roomLight.Relight(room, highQuality: true);
                    AssertSameColors(CalculatePlainly(room, highQuality: true), geometry, $"{type}, {property.Name} = {value}");
                }

                room.RemoveObject(room.Level, light);
            }
        }
    }

    [TestMethod]
    public void EditsOfALargeRoomCalculateOnlyWhatTheyReach()
    {
        Room room = BuildRoom(TRVersion.Game.TombEngine, size: 40, lights: 0, new Random(5));
        Level level = room.Level;

        for (int x = 2; x < 40; x += 4)
        {
            for (int z = 2; z < 40; z += 4)
                room.AddObject(level, new LightInstance(LightType.Point) { Position = new Vector3(x, 2.5f, z) * Level.SectorSizeUnit, OuterRange = 5.0f });
        }

        room.RebuildLighting(highQualityLighting: false);

        int all = room.RoomGeometry.VertexPositions.Count;
        LightInstance light = room.Objects.OfType<LightInstance>().ElementAt(33);

        Assert.AreEqual(all, room.RoomLight.RelitVertexCount, "The first relight calculates everything.");

        AssertPartial("a relight without a change", 0.0, () => { });
        AssertPartial("a moved light", 0.15, () => light.Position += new Vector3(512.0f, 0.0f, 0.0f));
        AssertPartial("a changed color", 0.15, () => light.Color = new Vector3(1.0f, 0.5f, 0.0f));
        AssertPartial("a deleted light", 0.15, () => room.RemoveObject(level, light));
        AssertPartial("an added light", 0.15, () => room.AddObject(level, light));

        AssertPartial("a raised sector", 0.15, () =>
        {
            room.Sectors[20, 20].Floor.SetHeight(8 * Click);
            room.SmartBuildGeometry(new RectangleInt2(20, 20, 20, 20), relight: false);
        });

        AssertPartial("a whole rebuild after the undo of a sector", 0.15, () =>
        {
            room.Sectors[20, 20].Floor.SetHeight(0);
            room.Rebuild(relight: false);
        });

        AssertPartial("another ambient light", 1.0, () => room.Properties.AmbientLight = Vector3.One);

        void AssertPartial(string edit, double share, Action change)
        {
            change();
            room.RebuildLighting(highQualityLighting: false);
            AssertSameColors(CalculatePlainly(room, highQuality: false), room.RoomGeometry, edit);

            double calculated = room.RoomLight.RelitVertexCount / (double)room.RoomGeometry.VertexPositions.Count;

            Assert.IsTrue(calculated <= share, $"After {edit}, {calculated:P1} of the vertices were calculated.");
            Assert.AreEqual(share > 0.0, calculated > 0.0, $"After {edit}, vertices were calculated.");
        }
    }

    private static object[]? ValuesOf(PropertyInfo property)
        => property.PropertyType switch
        {
            Type type when type == typeof(bool) => [false, true, false],
            Type type when type == typeof(float) => [0.0f, 1.5f, 6.0f, 45.0f],
            Type type when type == typeof(Vector3) => [new Vector3(0.5f, 1.0f, 2.0f), new Vector3(7168.0f, 1024.0f, 4096.0f), new Vector3(5120.0f, 4096.0f, 5120.0f)],
            { IsEnum: true } type => [.. Enum.GetValues(type).Cast<object>()],
            _ => null
        };

    private static Room BuildRoom(TRVersion.Game game, int size, int lights, Random random)
    {
        Level level = Level.CreateSimpleLevel(game);
        var room = new Room(level, size, size, new Vector3(0.4f, 0.5f, 0.6f));

        level.Settings.DefaultLightQuality = LightQuality.Medium;
        level.Rooms[1] = room;

        for (int x = 1; x < size - 1; x++)
        {
            for (int z = 1; z < size - 1; z++)
            {
                room.Sectors[x, z].Floor.SetHeight(SectorEdge.XnZn, random.Next(4) * Click);
                room.Sectors[x, z].Ceiling.SetHeight(SectorEdge.XpZp, (20 - random.Next(4)) * Click);

                if (random.Next(10) == 0)
                    room.Sectors[x, z].Type = SectorType.Wall;
            }
        }

        for (int i = 0; i < lights; i++)
            room.AddObject(level, RandomLight(room, random));

        room.BuildGeometry();
        return room;
    }

    private static LightInstance RandomLight(Room room, Random random)
        => new((LightType)random.Next(Enum.GetValues<LightType>().Length))
        {
            Position = RandomPosition(room, random),
            Color = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle()) * 2.0f,
            Intensity = random.NextSingle() - 0.2f,
            InnerRange = random.NextSingle() * 2.0f,
            OuterRange = 1.0f + (random.NextSingle() * 5.0f),
            InnerAngle = random.NextSingle() * 40.0f,
            OuterAngle = 40.0f + (random.NextSingle() * 60.0f),
            RotationX = (random.NextSingle() * 180.0f) - 90.0f,
            RotationY = random.NextSingle() * 360.0f,
            Quality = (LightQuality)random.Next(Enum.GetValues<LightQuality>().Length),
            IsObstructedByRoomGeometry = random.Next(5) != 0
        };

    private static Vector3 RandomPosition(Room room, Random random)
        => new(random.Next(room.NumXSectors * 8) * 128.0f, random.Next(24) * Click, random.Next(room.NumZSectors * 8) * 128.0f);

    // What a relight means, without its shortcuts: every vertex adds up all lights in their order, then the vertices at one position share their average.
    private static Vector3[] CalculatePlainly(Room room, bool highQuality)
    {
        List<Vector3> positions = room.RoomGeometry.VertexPositions;
        LightInstance[] lights = VertexLighting.GetBakedLights(room);
        var colors = new Vector3[positions.Count];

        for (int i = 0; i < colors.Length; i++)
        {
            int first = i - (i % 3);
            Vector3 normal = Vector3.Normalize(Vector3.Cross(positions[first + 1] - positions[first], positions[first + 2] - positions[first]));

            colors[i] = VertexLighting.CalculateVertexColor(room, lights, positions[i], normal, highQuality);
        }

        foreach (List<int> shared in room.Drawn.SharedVertices.Values)
        {
            Vector3 sum = Vector3.Zero;

            foreach (int vertex in shared)
                sum += colors[vertex];

            foreach (int vertex in shared)
                colors[vertex] = sum / shared.Count;
        }

        return colors;
    }

    private static void AssertSameColors(ReadOnlySpan<Vector3> expected, RoomGeometry geometry, string message)
    {
        ReadOnlySpan<Vector3> actual = CollectionsMarshal.AsSpan(geometry.VertexColors);

        if (MemoryMarshal.AsBytes(expected).SequenceEqual(MemoryMarshal.AsBytes(actual)))
            return;

        int different = 0;

        for (int i = 0; i < expected.Length; i++)
            different += expected[i].Equals(actual[i]) ? 0 : 1;

        Assert.Fail($"{message}: {different} of {expected.Length} vertices have another color than after the plain calculation.");
    }

    /// <summary>
    /// Edits a room at random, one light or one sector at a time, as a user does.
    /// </summary>
    private sealed class RandomRoomEdits
    {
        private readonly Room _room;
        private readonly Random _random;
        private readonly Room _neighbor;
        private LightInstance? _deleted;

        public RandomRoomEdits(Room room, Random random)
        {
            _room = room;
            _random = random;
            _neighbor = new Room(room.Level, room.NumXSectors, room.NumZSectors, Vector3.One);
            room.Level.Rooms[2] = _neighbor;

            // The room below, and the lights without a sun, whose shadows reach everything. The edits add suns now and then.
            _neighbor.Position = new VectorInt3(room.Position.X, room.Position.Y - (40 * Click), room.Position.Z);

            foreach (LightInstance sun in Lights.Where(static light => light.Type == LightType.Sun).ToList())
                room.RemoveObject(room.Level, sun);
        }

        private List<LightInstance> Lights
            => [.. _room.Objects.OfType<LightInstance>()];

        // Makes one edit and gives its name.
        public string EditOnce()
        {
            List<LightInstance> lights = Lights;
            LightInstance? light = lights.Count == 0 ? null : lights[_random.Next(lights.Count)];
            Sector sector = PickSector(light);

            switch (_random.Next(20))
            {
                case 0 or 1 or 2 when light is not null:
                    light.Position = _random.Next(2) == 0 ? RandomPosition(_room, _random) : light.Position + new Vector3(_random.Next(-300, 300), 0.0f, _random.Next(-300, 300));
                    return $"move {light.Type}";

                case 3 or 4 or 5 when light is not null:
                    return ChangeValue(light);

                case 6 when light is not null:
                    _deleted = light;
                    _room.RemoveObject(_room.Level, light);
                    return $"delete {light.Type}";

                case 7 when _deleted is not null:
                    _room.AddObject(_room.Level, _deleted);
                    _deleted = null;
                    return "bring the deleted light back";

                case 6 or 7 or 8:
                    LightInstance added = RandomLight(_room, _random);

                    if (added.Type == LightType.Sun && _random.Next(3) != 0)
                        added.Type = LightType.Point;

                    _room.AddObject(_room.Level, added);
                    return $"add {added.Type}";

                case 9 or 10:
                    sector.Floor.SetHeight((SectorEdge)_random.Next(4), _random.Next(12) * Click);
                    return "raise a corner of a floor";

                case 11:
                    sector.Floor.SetHeight(_random.Next(16) * Click);
                    return "raise a floor";

                case 12:
                    sector.Ceiling.SetHeight(_random.Next(8, 24) * Click);
                    return "move a ceiling";

                case 13:
                    sector.Floor.DiagonalSplit = (DiagonalSplit)_random.Next(5);

                    if (sector.Floor.DiagonalSplit != DiagonalSplit.None)
                        sector.Floor.SetStepDiagonal(_random.Next(-4, 8) * Click, _random.Next(-4, 8) * Click);

                    return "split a floor with a step half of its own";

                case 14:
                    sector.ExtraFloorSplits.Add(new SectorSplit(_random.Next(-8, 0) * Click));
                    return "split the wall below a floor";

                case 15 or 16:
                    sector.Type = sector.Type == SectorType.Wall ? SectorType.Floor : SectorType.Wall;
                    return "toggle a wall";

                case 17:
                    return TogglePortal();

                case 18 when _random.Next(4) == 0:
                    _room.Properties.AmbientLight = new Vector3(_random.NextSingle());
                    return "change the ambient light";

                case 18 when _random.Next(4) == 0:
                    _room.Level.Settings.DefaultLightQuality = (LightQuality)_random.Next(1, 4);
                    return "change the light quality of the level";

                case 19:
                    // The neighbor goes along, so a portal between them stays valid.
                    _room.Position += new VectorInt3(1, 0, 2);
                    _neighbor.Position += new VectorInt3(1, 0, 2);
                    return "move the room";

                default:
                    return "nothing";
            }
        }

        // Any sector, or often one at a light, where the edge of its shadow and the samples of the light beside it matter most.
        private Sector PickSector(LightInstance? light)
        {
            int x = _random.Next(1, _room.NumXSectors - 1);
            int z = _random.Next(1, _room.NumZSectors - 1);

            if (light is not null && _random.Next(2) == 0)
            {
                x = Math.Clamp((int)(light.Position.X / Level.SectorSizeUnit) + _random.Next(-1, 2), 1, _room.NumXSectors - 2);
                z = Math.Clamp((int)(light.Position.Z / Level.SectorSizeUnit) + _random.Next(-1, 2), 1, _room.NumZSectors - 2);
            }

            return _room.Sectors[x, z];
        }

        private string ChangeValue(LightInstance light)
        {
            LightInstance values = RandomLight(_room, _random);

            switch (_random.Next(7))
            {
                case 0: light.Color = values.Color; return "change a color";
                case 1: light.Intensity = values.Intensity; return "change an intensity";
                case 2: (light.InnerRange, light.OuterRange) = (values.InnerRange, values.OuterRange); return "change a range";
                case 3: (light.InnerAngle, light.OuterAngle) = (values.InnerAngle, values.OuterAngle); return "change an angle";
                case 4: (light.RotationX, light.RotationY) = (values.RotationX, values.RotationY); return "turn a light";
                case 5: light.Enabled = !light.Enabled; return "switch a light";
                default: light.Quality = values.Quality; return "change the quality of a light";
            }
        }

        private string TogglePortal()
        {
            if (_room.Portals.FirstOrDefault() is { } portal)
            {
                _room.RemoveObject(_room.Level, portal);
                return "delete a portal";
            }

            int x = _random.Next(1, _room.NumXSectors - 3);
            int z = _random.Next(1, _room.NumZSectors - 3);

            _room.AddObject(_room.Level, new PortalInstance(new RectangleInt2(x, z, x + 2, z + 2), PortalDirection.Floor, _neighbor));
            return "add a portal";
        }
    }
}
