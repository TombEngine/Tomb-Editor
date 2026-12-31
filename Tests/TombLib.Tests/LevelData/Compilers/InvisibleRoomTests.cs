using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// A room whose faces are all invisible. TR4 and TombEngine skip the lights of a room without vertices, so such a room needs one vertex for its lights to
/// reach Lara and the objects in it.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public class InvisibleRoomTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ARoomWithALight_HasAVertexWithoutAFace(TRVersion.Game version)
        => Assert.AreEqual(new RoomSize(Vertices: 1, Faces: 0, Lights: 1), Compile(version, withLight: true));

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ARoomWithoutALight_StaysEmpty(TRVersion.Game version)
        => Assert.AreEqual(new RoomSize(Vertices: 0, Faces: 0, Lights: 0), Compile(version, withLight: false));

    private static RoomSize Compile(TRVersion.Game version, bool withLight)
    {
        Room? room = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder clear = builder.AddRoom("Clear", 5, 5);
            room = clear.Room;

            if (withLight)
                clear.Add(new LightInstance(LightType.Point) { Position = new Vector3(2048.0f, 512.0f, 2048.0f) });
        }, version);

        foreach (Sector sector in room!.Sectors)
        {
            foreach (SectorFace face in Enum.GetValues<SectorFace>())
                sector.SetFaceTexture(face, new TextureArea { Texture = TextureInvisible.Instance });
        }

        room.Rebuild(relight: false);
        CompiledRooms rooms = CompiledRooms.Of(level);

        if (level.IsTombEngine)
        {
            var tombEngineRoom = rooms.TombEngine(room);
            return new RoomSize(tombEngineRoom.Vertices.Count, tombEngineRoom.Polygons.Count, tombEngineRoom.Lights.Count);
        }

        var classicRoom = rooms.Classic(room);
        return new RoomSize(classicRoom.Vertices.Count, classicRoom.Quads.Count + classicRoom.Triangles.Count, classicRoom.Lights.Count);
    }

    /// <summary>How many vertices, faces and lights a compiled room has.</summary>
    private sealed record RoomSize(int Vertices, int Faces, int Lights);
}
