using System.Numerics;
using System.Runtime.InteropServices;
using TestSupport;
using TombEditor.Rendering;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Seams;
using TombLib.Rendering;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// The rooms whose lines of extensions the 3D view draws. A line can reach out of its room, so the camera need not see the room.
/// </summary>
[TestClass]
public sealed class MarkLineTests
{
    private const string Vertices = "EditorGeometryVertices";

    [TestMethod]
    [DataRow(false, DisplayName = "No room is in the picture")]
    [DataRow(true, DisplayName = "Another room is in the picture")]
    public void ALineOfARoomThatTheCameraDoesNotSee_IsDrawn(bool seesAnother)
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        Room other = level.Rooms[1] = new Room(level, 6, 6, Vector3.One) { Position = new(40, 0, 0) };
        var lines = new Dictionary<Room, MarkLine[]> { [room] = [new(Vector3.Zero, new Vector3(50 * Level.SectorSizeUnit, 0.0f, 0.0f), Vector4.One)] };

        Assert.AreEqual(2, Draw(level, seesAnother ? [other] : [], lines, [room, other]));
        Assert.AreEqual(0, Draw(level, seesAnother ? [other] : [], lines, [other]), "The view does not show the room of the line.");
        Assert.AreEqual(0, Draw(level, seesAnother ? [other] : [], null, [room, other]));
    }

    // Gets the number of the ends that are drawn.
    private static int Draw(Level level, Room[] visible, IReadOnlyDictionary<Room, MarkLine[]>? lines, Room[] shown)
    {
        var device = new RecordingDevice();
        using var renderer = new EditorGeometryRenderer(device, new SeamCache());
        var camera = new ArcBallCamera(Vector3.Zero, 0.0f, 0.0f, -1.57f, 1.57f, 4096.0f, 10.0f, 100000.0f, 1.0f);
        Matrix4x4 projection = camera.GetViewProjectionMatrix(64.0f, 64.0f);

        var scene = new RenderScene(level, camera, new System.Drawing.Size(64, 64), projection, level.Rooms[0], default, default, default, new SectorColoringInfo(new ColorScheme()),
            false, false, false, false, false, false, false, false, false, false, false, EditorMode.FaceEdit, 10.0f, markLines: lines, markRooms: shown);

        renderer.Render(device, visible, level, projection, scene);

        // An end is a position and a color.
        return MemoryMarshal.Cast<byte, uint>(device.Written(Vertices)).Length / 4;
    }
}
