using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.Tests;

/// <summary>
/// The level compilers merge equal room geometry vertices into one. Two vertices merge only when they are equal, never
/// because their hash codes match, and the merged vertices keep the order in which they were first seen.
/// </summary>
[TestClass]
public class RoomVertexMergeTests
{
    private static readonly Vector3 s_color = new(0.75f, 0.5f, 0.25f);

    [TestMethod]
    public void TombEngineKeepsDistinctVerticesWithEqualHashCodesApart()
    {
        var room = Level.CreateSimpleLevel(TRVersion.Game.TombEngine).Rooms[0];
        var (first, second) = FindHashCollision(TombEngineRoomVertexComparer.Instance, position => new TombEngineVertex
        {
            Position = new Vector3(position.X, -(position.Y + room.WorldPos.Y), position.Z),
            Color = s_color * 0.5f
        });

        var vertices = new List<TombEngineVertex>();
        var merger = new VertexMerger<TombEngineVertex>(vertices, TombEngineRoomVertexComparer.Instance);
        int firstIndex = merger.GetOrAdd(TombEngineRoomGeometryRules.Instance.CreateVertex(room, first, s_color, 0));
        int secondIndex = merger.GetOrAdd(TombEngineRoomGeometryRules.Instance.CreateVertex(room, second, s_color, 0));

        Assert.AreNotEqual(firstIndex, secondIndex);
        Assert.AreEqual(2, vertices.Count);
        Assert.AreEqual(first.X, vertices[firstIndex].Position.X);
        Assert.AreEqual(second.X, vertices[secondIndex].Position.X);
    }

    [TestMethod]
    public void TombEngineMergesEqualVerticesWhateverTheirCornerInThePolygon()
    {
        var room = Level.CreateSimpleLevel(TRVersion.Game.TombEngine).Rooms[0];
        var position = new Vector3(1024.0f, 256.0f, 2048.0f);
        var vertices = new List<TombEngineVertex>();
        var merger = new VertexMerger<TombEngineVertex>(vertices, TombEngineRoomVertexComparer.Instance);

        int firstIndex = merger.GetOrAdd(TombEngineRoomGeometryRules.Instance.CreateVertex(room, position, s_color, 0));
        int secondIndex = merger.GetOrAdd(TombEngineRoomGeometryRules.Instance.CreateVertex(room, position, s_color, 2));
        int otherColorIndex = merger.GetOrAdd(TombEngineRoomGeometryRules.Instance.CreateVertex(room, position, Vector3.One, 0));

        Assert.AreEqual(firstIndex, secondIndex, "Polygons that share a corner position share the vertex and its normal.");
        Assert.AreNotEqual(firstIndex, otherColorIndex, "A vertex of another color is another vertex.");
        Assert.AreEqual(2, vertices.Count);
    }

    [TestMethod]
    public void TombEngineMergesARelitRoomIntoOneVertexPerPositionInFirstSeenOrder()
    {
        var room = BuildLitRoom(TRVersion.Game.TombEngine);
        var positions = room.RoomGeometry.VertexPositions;
        var colors = room.RoomGeometry.VertexColors;

        var merged = MergeTombEngineRoom(room);

        // The reference keeps the first vertex of each distinct position and color, in the order of the geometry.
        var expected = positions.Zip(colors, (position, color) => (new Vector3(position.X, -(position.Y + room.WorldPos.Y), position.Z), color * 0.5f))
            .Distinct()
            .ToList();

        Assert.IsTrue(expected.Count > 1000, "The room must be large enough for the test to mean something.");
        CollectionAssert.AreEqual(expected, merged);
        Assert.AreEqual(positions.Distinct().Count(), merged.Count, "The relit room has one color per position, so each position is one vertex.");
    }

    [TestMethod]
    public void ClassicKeepsDistinctVerticesWithEqualHashCodesApart()
    {
        var room = Level.CreateSimpleLevel(TRVersion.Game.TR4).Rooms[0];
        tr_room_vertex template = ClassicRoomGeometryRules.Instance.CreateVertex(room, Vector3.Zero, s_color, 0);

        var (first, second) = FindHashCollision(ClassicRoomVertexComparer.Instance, position =>
        {
            var vertex = template;
            vertex.Position = new tr_vertex((short)position.X, (short)-(position.Y + room.WorldPos.Y), (short)position.Z);
            return vertex;
        });

        var vertices = new List<tr_room_vertex>();
        var merger = new VertexMerger<tr_room_vertex>(vertices, ClassicRoomVertexComparer.Instance);
        int firstIndex = merger.GetOrAdd(ClassicRoomGeometryRules.Instance.CreateVertex(room, first, s_color, 0));
        int secondIndex = merger.GetOrAdd(ClassicRoomGeometryRules.Instance.CreateVertex(room, second, s_color, 0));

        Assert.AreNotEqual(firstIndex, secondIndex);
        Assert.AreEqual(2, vertices.Count);
    }

    [TestMethod]
    public void ClassicMergesEqualVerticesAndKeepsColorsApart()
    {
        var room = BuildLitRoom(TRVersion.Game.TR5);
        var positions = room.RoomGeometry.VertexPositions;
        var colors = room.RoomGeometry.VertexColors;
        var vertices = new List<tr_room_vertex>();
        var merger = new VertexMerger<tr_room_vertex>(vertices, ClassicRoomVertexComparer.Instance);

        for (int i = 0; i < positions.Count; i++)
            merger.GetOrAdd(ClassicRoomGeometryRules.Instance.CreateVertex(room, positions[i], colors[i], 0));

        int otherColorIndex = merger.GetOrAdd(ClassicRoomGeometryRules.Instance.CreateVertex(room, positions[0], Vector3.Zero, 0));

        Assert.AreNotEqual(Vector3.Zero, colors[0], "The ambient light keeps every room color above black.");
        Assert.AreEqual(positions.Distinct().Count() + 1, vertices.Count);
        Assert.AreEqual(vertices.Count - 1, otherColorIndex, "A TR5 vertex of another color is another vertex.");
    }

    private static List<(Vector3 Position, Vector3 Color)> MergeTombEngineRoom(Room room)
    {
        var positions = room.RoomGeometry.VertexPositions;
        var colors = room.RoomGeometry.VertexColors;
        var vertices = new List<TombEngineVertex>();
        var merger = new VertexMerger<TombEngineVertex>(vertices, TombEngineRoomVertexComparer.Instance);

        for (int i = 0; i < positions.Count; i++)
            merger.GetOrAdd(TombEngineRoomGeometryRules.Instance.CreateVertex(room, positions[i], colors[i], i % 3));

        return vertices.Select(vertex => (vertex.Position, vertex.Color)).ToList();
    }

    // A room with uneven floor and ceiling heights and a light, so vertices differ in position and color.
    private static Room BuildLitRoom(TRVersion.Game version)
    {
        var level = Level.CreateSimpleLevel(version);
        var room = level.Rooms[0];
        var random = new Random(1234);

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                var sector = room.Sectors[x, z];
                sector.Floor.XnZp = random.Next(0, 8) * 256;
                sector.Floor.XpZp = random.Next(0, 8) * 256;
                sector.Floor.XpZn = random.Next(0, 8) * 256;
                sector.Floor.XnZn = random.Next(0, 8) * 256;
                sector.Ceiling.XnZp = Room.DefaultHeight - random.Next(0, 4) * 256;
                sector.Ceiling.XpZn = Room.DefaultHeight - random.Next(0, 4) * 256;
            }
        }

        room.AddObject(level, new LightInstance(LightType.Point) { Position = new Vector3(5120.0f, 1024.0f, 7168.0f), Intensity = 1.0f });
        room.Rebuild(relight: true);
        return room;
    }

    // Searches integer positions for two that differ but have the same hash code under the comparer. The candidates
    // come from a seeded random sequence, so the search finds the same pair on every run.
    private static (Vector3 First, Vector3 Second) FindHashCollision<T>(IEqualityComparer<T> comparer, Func<Vector3, T> createVertex) where T : notnull
    {
        var random = new Random(4321);
        var seen = new Dictionary<int, Vector3>();

        for (int i = 0; i < 4_000_000; i++)
        {
            var position = new Vector3(random.Next(-16384, 16384), random.Next(-16384, 16384), random.Next(-16384, 16384));
            int hash = comparer.GetHashCode(createVertex(position));

            if (!seen.TryGetValue(hash, out var earlier))
                seen.Add(hash, position);
            else if (!comparer.Equals(createVertex(earlier), createVertex(position)))
                return (earlier, position);
        }

        Assert.Fail("No two vertices with equal hash codes were found.");
        return default;
    }
}
