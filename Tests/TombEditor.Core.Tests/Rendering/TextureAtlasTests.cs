using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System.Numerics;
using TombEditor.Rendering;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Rendering;

[TestClass]
public sealed class TextureAtlasTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void ExportReadsTheLatestPaintedRegionAndItsGutter()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var device = new VkDevice(WindowSystem.Headless);
        var directory = Directory.CreateTempSubdirectory();

        try
        {
            using var lifetime = device;
            Assert.IsTrue(device.ValidationEnabled);
            using var atlas = new TextureAtlas(device, level, 1024);
            var image = ImageC.CreateNew(64, 64);

            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                    image.SetPixel(x, y, 23, 150, 77);
            }

            var texture = new WadTexture(image);
            room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
            {
                Texture = texture,
                TexCoord0 = Vector2.Zero,
                TexCoord1 = new Vector2(64, 0),
                TexCoord2 = new Vector2(64, 64),
                TexCoord3 = new Vector2(0, 64)
            });
            room.BuildGeometry();
            atlas.InvalidateRoom(room);
            Assert.IsTrue(atlas.TryIncludeRooms([room]));

            var mapped = atlas.MapFace(texture, Vector2.Zero, new Vector2(64, 64));
            var origin = mapped.Map(Vector2.Zero) * 1024.0f;
            atlas.Dump(directory.FullName);
            using var layer = Image.Load<Rgba32>(Path.Combine(directory.FullName, $"LevelAtlas{mapped.Layer}.png"));
            var expected = new Rgba32(23, 150, 77);
            Assert.AreEqual(expected, layer[(int)origin.X + 32, (int)origin.Y + 32]);
            Assert.AreEqual(expected, layer[(int)origin.X - 1, (int)origin.Y - 1]);
            Assert.AreEqual(atlas.LayerCount, directory.GetFiles("*.png").Length);
        }
        finally
        {
            directory.Delete(recursive: true);
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
