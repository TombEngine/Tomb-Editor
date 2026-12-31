using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// Two rooms of other light joined by a portal meet at vertices that both rooms have. The compilers give such a pair one color, so no seam of light
/// shows at the portal. The shading level joins two rooms of other ambient light by a wall portal; the room on the positive side holds the portal in
/// the plane of the shared wall, the room on the negative side one unit inside its own wall, and the vertices of both must match.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PortalShadeMatchTests
{
    [TestMethod]
    public void TombEngineGivesTheVerticesThatTwoRoomsShareAtAPortalOneColor()
    {
        var matched = TombEnginePairs(fastMode: false);
        var unmatched = TombEnginePairs(fastMode: true);

        AssertOneColorPerSharedVertex(matched.Select(pair => pair.Hall.Color == pair.Side.Color).ToList(),
            unmatched.Select(pair => pair.Hall.Color == pair.Side.Color).ToList());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void TheClassicCompilerGivesTheVerticesThatTwoRoomsShareAtAPortalOneColor(TRVersion.Game version)
    {
        static bool SameColor((tr_room_vertex Hall, tr_room_vertex Side) pair)
            => pair.Hall.Lighting1 == pair.Side.Lighting1 && pair.Hall.Lighting2 == pair.Side.Lighting2 && pair.Hall.Color == pair.Side.Color;

        AssertOneColorPerSharedVertex(ClassicPairs(version, fastMode: false).Select(SameColor).ToList(), ClassicPairs(version, fastMode: true).Select(SameColor).ToList());
    }

    // A fast compile skips the shade matching, so it shows that the rooms light the shared vertices apart and the test means something.
    private static void AssertOneColorPerSharedVertex(List<bool> matched, List<bool> unmatched)
    {
        Assert.IsTrue(unmatched.Count > 0 && unmatched.All(sameColor => !sameColor), "Without shade matching the two rooms light their shared vertices apart.");
        Assert.AreEqual(unmatched.Count, matched.Count);
        Assert.IsTrue(matched.All(sameColor => sameColor), "Every vertex that both rooms have at the portal has one color.");
    }

    private static List<(TombEngineVertex Hall, TombEngineVertex Side)> TombEnginePairs(bool fastMode)
    {
        return Compile(TRVersion.Game.TombEngine, fastMode, (compiler, hall, side) =>
        {
            var rooms = (Dictionary<Room, TombEngineRoom>)CompilerStateText.RequiredField(compiler, "_tempRooms");
            TombEngineRoom first = rooms[hall];
            TombEngineRoom second = rooms[side];

            VectorInt3 World(TombEngineRoom room, TombEngineVertex vertex)
                => new(room.Info.X + (int)vertex.Position.X, (int)vertex.Position.Y, room.Info.Z + (int)vertex.Position.Z);

            return first.Vertices.SelectMany(vertex => second.Vertices.Where(other => World(first, vertex) == World(second, other)).Select(other => (vertex, other))).ToList();
        });
    }

    private static List<(tr_room_vertex Hall, tr_room_vertex Side)> ClassicPairs(TRVersion.Game version, bool fastMode)
    {
        return Compile(version, fastMode, (compiler, hall, side) =>
        {
            var rooms = (Dictionary<Room, tr_room>)CompilerStateText.RequiredField(compiler, "_tempRooms");
            tr_room first = rooms[hall];
            tr_room second = rooms[side];

            VectorInt3 World(tr_room room, tr_room_vertex vertex)
                => new(room.Info.X + vertex.Position.X, vertex.Position.Y, room.Info.Z + vertex.Position.Z);

            return first.Vertices.SelectMany(vertex => second.Vertices.Where(other => World(first, vertex) == World(second, other)).Select(other => (vertex, other))).ToList();
        });
    }

    // Compiles the shading level and reads the compiled hall and side room, which share the wall portal.
    private static T Compile<T>(TRVersion.Game version, bool fastMode, Func<LevelCompiler, Room, Room, T> read) where T : class
    {
        Level level = CompileLevels.Build("Shading", version);
        Room hall = level.ExistingRooms.Single(room => room.Name == "Hall");
        Room side = level.ExistingRooms.Single(room => room.Name == "Side");
        T? result = null;

        level.Settings.FastMode = fastMode;
        CompiledLevel.Compile(level, compiler =>
        {
            result = read(compiler, hall, side);
            return string.Empty;
        });

        return result ?? throw new InvalidOperationException("The compile did not reach the rooms.");
    }
}
