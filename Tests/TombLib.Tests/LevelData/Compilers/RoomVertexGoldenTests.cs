using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The room vertices that the compilers write for the compile levels, with every float to its exact value: for TombEngine the vertices (position, color,
/// normal, effects, portal flag) and the polygons of each room (corners, texture coordinates, normals, tangents); for TR5 the vertices (their normals are
/// floats). The compiled output goldens round these floats to four decimals and the checksum that holds their bits is compared on Windows only, so these
/// lock the merged vertices and the matched portal colors bit for bit on every platform. Each room is one line with a checksum of its exact values.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RoomVertexGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "Goldens");

    public static IEnumerable<object[]> Levels
        => CompileLevels.Names.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Levels), DynamicDataSourceType.Property)]
    public void TheRoomVerticesAreWhatTheGoldenSays(string levelName)
    {
        var text = new StringBuilder();

        text.AppendLine("== TombEngine ==");
        text.Append(Compile(levelName, TRVersion.Game.TombEngine, DescribeTombEngine));
        text.AppendLine("== TR5 ==");
        text.Append(Compile(levelName, TRVersion.Game.TR5, DescribeClassic));

        Golden.Verify(s_goldenFolder, levelName + ".vertices", text.ToString());
    }

    private static string Compile(string levelName, TRVersion.Game version, Func<Level, LevelCompiler, string> describe)
    {
        Level level = CompileLevels.Build(levelName, version);
        return CompiledLevel.Compile(level, compiler => describe(level, compiler), game => CompileLevels.FillGameFolder(levelName, level, game)).State;
    }

    private static string DescribeTombEngine(Level level, LevelCompiler compiler)
    {
        var tempRooms = (Dictionary<Room, TombEngineRoom>)CompilerStateText.RequiredField(compiler, "_tempRooms");
        var text = new StringBuilder();

        foreach (Room room in level.ExistingRooms)
        {
            TombEngineRoom compiled = tempRooms[room];
            var vertices = compiled.Vertices.Select(vertex => Exact(vertex.Position) + " " + Exact(vertex.Color) + " " + Exact(vertex.Normal) + " "
                + Exact(vertex.Glow) + " " + Exact(vertex.Move) + " " + Flag(vertex.Locked) + Flag(vertex.IsOnPortal));
            var polygons = compiled.Buckets.SelectMany(bucket => bucket.Polygons).Select(Polygon);

            text.AppendLine("room " + room.Name + ": vertices " + TextChecksum.OfLines(vertices) + ", polygons " + TextChecksum.OfLines(polygons));
        }

        return text.ToString();
    }

    private static string DescribeClassic(Level level, LevelCompiler compiler)
    {
        var tempRooms = (Dictionary<Room, tr_room>)CompilerStateText.RequiredField(compiler, "_tempRooms");
        var text = new StringBuilder();

        foreach (Room room in level.ExistingRooms)
        {
            tr_room compiled = tempRooms[room];
            var vertices = compiled.Vertices.Select(vertex => Invariant.I(vertex.Position.X) + " " + Invariant.I(vertex.Position.Y) + " " + Invariant.I(vertex.Position.Z)
                + " " + Invariant.I(vertex.Lighting1) + " " + Invariant.I(vertex.Attributes) + " " + Invariant.I(vertex.Lighting2) + " " + Exact(vertex.Normal)
                + " " + Invariant.I(vertex.Color) + " " + Flag(vertex.IsOnPortal));

            text.AppendLine("room " + room.Name + ": vertices " + TextChecksum.OfLines(vertices));
        }

        return text.ToString();
    }

    private static string Polygon(TombEnginePolygon polygon)
    {
        return Invariant.I((int)polygon.Shape) + " " + string.Join(",", polygon.Indices.Select(index => Invariant.I(index))) + " "
            + Invariant.I(polygon.AnimatedSequence) + " " + Invariant.I(polygon.AnimatedFrame) + " " + Exact(polygon.Normal)
            + " uv " + string.Join(" ", polygon.TextureCoordinates.Select(uv => Exact(uv.X) + "," + Exact(uv.Y)))
            + " n " + string.Join(" ", polygon.Normals.Select(Exact)) + " t " + string.Join(" ", polygon.Tangents.Select(Exact))
            + " b " + string.Join(" ", polygon.Binormals.Select(Exact));
    }

    private static string Flag(bool value)
        => value ? "1" : "0";

    private static string Exact(Vector3 value)
        => "(" + Exact(value.X) + " " + Exact(value.Y) + " " + Exact(value.Z) + ")";

    // The shortest text that reads back as the same float, so two values with different bits never print alike (negative zero prints as -0).
    private static string Exact(float value)
        => value.ToString("R", CultureInfo.InvariantCulture);
}
