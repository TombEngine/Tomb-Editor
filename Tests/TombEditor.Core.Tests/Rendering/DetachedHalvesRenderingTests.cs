using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// Diagonal steps whose step halves have heights of their own, on floors and ceilings in every split, drawn in perspective: a step half that meets the main
/// half along the whole diagonal looks exactly like a plain sector of the same six heights, and it does not look like the flat step it was before.
/// </summary>
[TestClass]
public sealed class DetachedHalvesRenderingTests
{
    private const int ImageSize = 256;
    private const int Click = 256;

    // The steps stand in a row along X, one per split with a sector between them; a second row has steps whose halves part along the diagonal.
    private const int MeetingRow = 3;
    private const int PartingRow = 6;
    private const int FirstColumn = 2;

    private enum Shape
    {
        // The step halves have heights of their own.
        Detached,

        // The same six heights as a sector with no diagonal split, cut along the same diagonal.
        Plain,

        // The step halves are flat at the apex, as before they were detached.
        Joined
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ADetachedStepHalfIsDrawnAtItsOwnHeights()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Enable Vulkan validation to run the rendering test.");

        var colors = new SectorColoringInfo(ColorScheme.Default);

        using var device = new VkDevice(WindowSystem.Headless);
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        byte[] Draw(Level level, bool fromBelow, EditorMode mode)
        {
            // Looking down at the floors, or up at the ceilings through the floor, which is not drawn from below, from the side of positive Z.
            Room room = level.Rooms[0];
            Vector3 target = room.WorldPos + new Vector3(5.5f * Level.SectorSizeUnit, fromBelow ? 10 * Click : 2 * Click, 5.0f * Level.SectorSizeUnit);
            var camera = new ArcBallCamera(target, fromBelow ? -0.8f : 0.8f, 0, -1.57f, 1.57f, 7 * Level.SectorSizeUnit, 10, 100000, 0.9f);
            Matrix4x4 projection = camera.GetViewProjectionMatrix(ImageSize, ImageSize);
            var scene = new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, room,
                SectorRegion.Empty, SectorSelection.None.Bounds, ArrowType.EntireFace, colors, false, false, false, false, false, false, false,
                false, false, false, false, mode, 1.5f / 1024.0f);

            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        Level detached = BuildLevel(Shape.Detached, partingRow: false);
        Level plain = BuildLevel(Shape.Plain, partingRow: false);
        Level joined = BuildLevel(Shape.Joined, partingRow: false);
        Level picture = BuildLevel(Shape.Detached, partingRow: true);
        var pictures = new List<byte[]>();
        var checks = new List<Action>();

        foreach (bool fromBelow in new[] { false, true })
        {
            string label = fromBelow ? "ceilings, from below" : "floors, from above";
            // The geometry view dims the step half of a diagonal step; the texture view draws every face of one texture alike.
            byte[] ofDetached = Draw(detached, fromBelow, EditorMode.FaceEdit);
            byte[] ofPlain = Draw(plain, fromBelow, EditorMode.FaceEdit);
            byte[] ofJoined = Draw(joined, fromBelow, EditorMode.FaceEdit);

            pictures.Add(Draw(picture, fromBelow, EditorMode.Geometry));
            checks.Add(() => Assert.AreEqual(0, DifferingPixels(ofDetached, ofPlain), $"{label}: the detached steps look like plain sectors of the same heights."));
            checks.Add(() => Assert.IsTrue(DifferingPixels(ofDetached, ofJoined) > ImageSize * ImageSize / 200, $"{label}: the detached steps do not look like flat steps."));
        }

        // The pictures first, so a failure can be looked at: the floors from above and the ceilings from below, with both rows of steps.
        WriteContactSheet(pictures, "detached-halves.png");

        foreach (Action check in checks)
            check();

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    // A level with a row of diagonal steps on the floor and the ceiling, one per split. The floor's main half is flat at 2 clicks and its step half falls to
    // the apex at the floor; the ceiling's main half is flat at 10 clicks and its step half rises to the apex at 12 clicks. In the meeting row the step half
    // meets the main half at both ends of the diagonal; in the parting row it meets it at the end with the lower X and is one click away at the other.
    private static Level BuildLevel(Shape shape, bool partingRow)
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];

        foreach ((DiagonalSplit split, int index) in new[] { DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn }.Select((split, index) => (split, index)))
        {
            Sector meeting = room.Sectors[FirstColumn + index * 2, MeetingRow];
            meeting.Floor = Step(split, 2 * Click, 0, 0, shape);
            meeting.Ceiling = Step(split, 10 * Click, 12 * Click, 0, shape);

            if (partingRow)
            {
                Sector parting = room.Sectors[FirstColumn + index * 2, PartingRow];
                parting.Floor = Step(split, 2 * Click, 0, -Click, shape);
                parting.Ceiling = Step(split, 10 * Click, 12 * Click, Click, shape);
            }
        }

        var grey = ImageC.CreateNew(1, 1);
        grey.SetPixel(0, 0, 128, 128, 128);
        var texture = new TextureArea { Texture = new WadTexture(grey), TexCoord1 = Vector2.UnitX, TexCoord2 = Vector2.One, TexCoord3 = Vector2.UnitY };

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                foreach (SectorFace face in new[] { SectorFace.Floor, SectorFace.Floor_Triangle2, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2 })
                    room.Sectors[x, z].SetFaceTexture(face, texture);
            }
        }

        room.BuildGeometry();
        return level;
    }

    // A surface whose main half is flat at the given height, with the step half at the apex height and, at the end of the diagonal with the higher X, the
    // given distance away from the main half.
    private static SectorSurface Step(DiagonalSplit split, int main, int apex, int parting, Shape shape)
    {
        var surface = new SectorSurface { XnZp = main, XpZp = main, XpZn = main, XnZn = main };
        surface.SetHeight(split.GetApex(), apex);

        if (shape == Shape.Plain)
        {
            surface.SplitDirectionIsXEqualsZ = split is DiagonalSplit.XpZn or DiagonalSplit.XnZp;
            return surface;
        }

        surface.DiagonalSplit = split;
        surface.SetStepDiagonal(main, main + parting);

        if (shape == Shape.Joined)
            surface.JoinStepHalf();

        return surface;
    }

    private static int DifferingPixels(byte[] first, byte[] second)
    {
        int count = 0;

        for (int offset = 0; offset < first.Length; offset += 4)
        {
            bool differs = Math.Abs(first[offset] - second[offset]) > 2
                || Math.Abs(first[offset + 1] - second[offset + 1]) > 2
                || Math.Abs(first[offset + 2] - second[offset + 2]) > 2;

            count += differs ? 1 : 0;
        }

        return count;
    }

    // Writes the pictures side by side to the folder of the variable TOMBEDITOR_RENDER_DIR, so they can be looked at; it does nothing without the variable.
    private static void WriteContactSheet(IReadOnlyList<byte[]> pictures, string fileName)
    {
        string? folder = Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR");

        if (string.IsNullOrEmpty(folder))
            return;

        int width = ImageSize * pictures.Count;
        var sheet = new byte[width * ImageSize * 4];

        for (int index = 0; index < pictures.Count; index++)
        {
            for (int y = 0; y < ImageSize; y++)
                Array.Copy(pictures[index], y * ImageSize * 4, sheet, (y * width + index * ImageSize) * 4, ImageSize * 4);
        }

        Directory.CreateDirectory(folder);
        ImageC.FromByteArray(sheet, width, ImageSize).SaveToFile(Path.Combine(folder, fileName));
    }
}
