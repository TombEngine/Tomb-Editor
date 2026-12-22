using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Data.Tests.LevelData.Lighting;

/// <summary>
/// The relight of a room (<see cref="RoomGeometry.Relight"/>) takes shortcuts in large rooms. The colors stay the same bit for bit as those of the plain calculation,
/// vertex after vertex on one core.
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
        LightInstance[] lights = RoomGeometry.GetBakedLights(room);
        var colors = new Vector3[positions.Count];

        for (int i = 0; i < colors.Length; i++)
        {
            int first = i - (i % 3);
            Vector3 normal = Vector3.Normalize(Vector3.Cross(positions[first + 1] - positions[first], positions[first + 2] - positions[first]));

            colors[i] = RoomGeometry.CalculateVertexColor(room, lights, positions[i], normal, highQuality);
        }

        foreach (List<int> shared in room.RoomGeometry.SharedVertices.Values)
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
}
