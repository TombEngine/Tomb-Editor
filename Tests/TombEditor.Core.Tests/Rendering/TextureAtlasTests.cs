using System.Numerics;
using TestSupport;
using TombEditor.Rendering;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

[TestClass]
[TestCategory("LevelRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class TextureAtlasTests
{
    [TestMethod]
    public void ALevelTextureKeepsItsPlaceWhenTheFirstSaveRewritesItsPath()
    {
        const int side = 64;
        string folder = Path.Combine(Path.GetTempPath(), "te-atlas");
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        string path = level.Settings.MakeRelative(Path.Combine(folder, "page.png"), VariableType.LevelDirectory);
        var texture = new LoadedLevelTexture(level.Settings, path, ImageC.CreateNew(side, side));
        level.Settings.Textures.Add(texture);

        room.Sectors[2, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
        {
            Texture = texture,
            TexCoord0 = Vector2.Zero,
            TexCoord1 = new Vector2(side, 0),
            TexCoord2 = new Vector2(side, side),
            TexCoord3 = new Vector2(0, side)
        });

        room.BuildGeometry();
        using var device = CreateDevice();
        using var atlas = new TextureAtlas(device, level, 1024);
        Vector2 Map() => atlas.MapFace(texture, Vector2.Zero, new Vector2(side)).Map(Vector2.One);
        var before = Map();
        Assert.AreNotEqual(atlas.WhitePixelUv, before);

        LevelFileMove.Apply(level.Settings, Path.Combine(folder, "level.prj2"));
        Assert.AreNotEqual(path, texture.GetPath());
        Assert.AreEqual(before, Map());
    }

    // The editor's own pictures take a part of the first layer, so the large textures need a second one.
    [TestMethod]
    [DataRow(512, 64)]
    [DataRow(1024, 16)]
    [DataRow(2048, 4)]
    [DataRow(4096, 1)]
    public void LargeTexturesFillALayerAndKeepTheirSize(int side, int count)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var textures = new List<WadTexture>();

        for (int i = 0; i < count; i++)
        {
            var image = ImageC.CreateNew(side, side);
            image.SetPixel(0, 0, (byte)(i + 1), 0, 0);
            var texture = new WadTexture(image);
            textures.Add(texture);

            room.Sectors[1 + i % 8, 1 + i / 8].SetFaceTexture(SectorFace.Floor, new TextureArea
            {
                Texture = texture,
                TexCoord0 = Vector2.Zero,
                TexCoord1 = new Vector2(side, 0),
                TexCoord2 = new Vector2(side, side),
                TexCoord3 = new Vector2(0, side)
            });
        }

        room.BuildGeometry();
        using var atlas = new TextureAtlas(new RecordingDevice(), level, maxLayers: 2);

        foreach (var texture in textures)
        {
            var mapping = atlas.MapFace(texture, Vector2.Zero, new Vector2(side));
            Assert.AreEqual(side, (mapping.Map(new Vector2(side)).X - mapping.Map(Vector2.Zero).X) * atlas.Size.X, 0.01f);
        }
    }

    // Reading a picture file needs Windows, so the test hands over the picture.
    private sealed class LoadedLevelTexture : LevelTexture
    {
        public LoadedLevelTexture(LevelSettings settings, string path, ImageC image) : base(settings, path)
            => Image = image;
    }

    [TestMethod]
    public void PaintingFullPagesPreservesExistingLayersAndRescalesOversizedRegions()
    {
        const int size = 1024;
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];

        WadTexture Paint(int sector, int side, byte red)
        {
            var image = ImageC.CreateNew(side, side);

            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                    image.SetPixel(x, y, red, (byte)(x < side / 2 ? 0 : 255), 0);
            }

            var texture = new WadTexture(image);
            room.Sectors[sector, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
            {
                Texture = texture,
                TexCoord0 = Vector2.Zero,
                TexCoord1 = new Vector2(side, 0),
                TexCoord2 = new Vector2(side, side),
                TexCoord3 = new Vector2(0, side)
            });
            return texture;
        }

        var original = Paint(2, 64, 45);
        room.BuildGeometry();
        var device = CreateDevice();

        using (device)
        {
            using var atlas = new TextureAtlas(device, level, size);
            var pixels = new byte[size * size * 4];

            TextureAtlas.FaceUvMapper Map(WadTexture texture)
                => atlas.MapFace(texture, Vector2.Zero, new Vector2(texture.Image.Width));

            void Check(TextureAtlas source, WadTexture texture, byte red)
            {
                var mapping = source.MapFace(texture, Vector2.Zero, new Vector2(texture.Image.Width));
                device.ReadTextureLayer(source.Texture, mapping.Layer, pixels);

                foreach (float fraction in new[] { 0.1f, 0.9f })
                {
                    var uv = mapping.Map(new Vector2(texture.Image.Width * fraction));
                    int offset = ((int)(uv.Y * size) * size + (int)(uv.X * size)) * 4;
                    Assert.AreEqual(red, pixels[offset + 2]);
                    Assert.AreEqual((byte)(fraction < 0.5f ? 0 : 255), pixels[offset + 1]);
                }
            }

            int initialLayers = atlas.LayerCount;
            var oldMapping = Map(original);
            var first = Paint(3, size, 90);
            var firstArea = room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor);
            var second = Paint(4, size * 2, 180);
            room.BuildGeometry();
            atlas.InvalidateRoom(room);
            Assert.IsTrue(atlas.TryIncludeRooms([room]));
            Assert.AreEqual(initialLayers + 2, atlas.LayerCount);
            Assert.AreEqual(oldMapping.Layer, Map(original).Layer);
            Assert.AreEqual(oldMapping.Map(Vector2.One), Map(original).Map(Vector2.One));
            Check(atlas, original, 45);
            Check(atlas, first, 90);
            Check(atlas, second, 180);

            WadTexture replacement;

            // A smaller pool must retain both halves of every texture, including newly painted tiles.
            using (var compact = new TextureAtlas(device, level, size, maxLayers: initialLayers + 1))
            {
                Assert.IsTrue(compact.LayerCount <= initialLayers + 1);
                Check(compact, original, 45);
                Check(compact, first, 90);
                Check(compact, second, 180);
                replacement = Paint(3, size, 135);
                room.BuildGeometry();
                compact.InvalidateRoom(room);
                Assert.IsTrue(compact.TryIncludeRooms([room]));
                Check(compact, replacement, 135);
                Check(compact, second, 180);
            }

            // Replacing a full page can reuse its layer without moving any other texture.
            var handle = atlas.Texture;
            var previous = Map(first);
            var unchanged = Map(second);
            atlas.InvalidateRoom(room);
            Assert.IsTrue(atlas.TryIncludeRooms([room]));
            Assert.AreEqual(handle, atlas.Texture);
            Assert.AreEqual(initialLayers + 2, atlas.LayerCount);
            Assert.AreEqual(previous.Layer, Map(replacement).Layer);
            Assert.AreEqual(unchanged.Layer, Map(second).Layer);
            Check(atlas, replacement, 135);
            Check(atlas, second, 180);

            // The new page remains in use by a room outside the current view.
            var other = new Room(level, 10, 10, Vector3.One);
            level.Rooms[1] = other;
            other.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor));
            other.BuildGeometry();
            var latest = Paint(3, size, 225);
            room.BuildGeometry();
            atlas.InvalidateRoom(room);
            Assert.IsTrue(atlas.TryIncludeRooms([room]));
            Assert.AreEqual(initialLayers + 3, atlas.LayerCount);
            Check(atlas, replacement, 135);
            Check(atlas, latest, 225);

            // Restoring an evicted texture must upload its pixels again.
            handle = atlas.Texture;
            room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, firstArea);
            room.BuildGeometry();
            atlas.InvalidateRoom(room);
            Assert.IsTrue(atlas.TryIncludeRooms([room]));
            Assert.AreEqual(handle, atlas.Texture);
            Check(atlas, first, 90);
            Check(atlas, replacement, 135);
            Check(atlas, second, 180);
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void SparseAtlasPreservesOddWidthRowsAndClearsUnusedPixels()
    {
        const int size = 1024;
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var image = ImageC.CreateNew(809, 731);
        var end = new Vector2(image.Width, image.Height);
        image.SetPixel(0, 0, 255, 0, 0);
        image.SetPixel(image.Width - 1, image.Height - 1, 0, 255, 0);
        var texture = new WadTexture(image);
        room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
        {
            Texture = texture,
            TexCoord1 = new Vector2(end.X, 0),
            TexCoord2 = end,
            TexCoord3 = new Vector2(0, end.Y)
        });
        room.BuildGeometry();

        using var device = CreateDevice();
        using var atlas = new TextureAtlas(device, level, size);
        var mapping = atlas.MapFace(texture, Vector2.Zero, end);
        var pixels = new byte[size * size * 4];
        device.ReadTextureLayer(atlas.Texture, mapping.Layer, pixels);
        var origin = mapping.Map(Vector2.Zero) * size;
        uint Pixel(int x, int y) => BitConverter.ToUInt32(pixels, (y * size + x) * 4);

        Assert.AreEqual(0xFFFF0000u, Pixel((int)origin.X - 1, (int)origin.Y - 1));
        Assert.AreEqual(0xFF00FF00u, Pixel((int)origin.X + image.Width, (int)origin.Y + image.Height));
        Assert.AreEqual(0u, Pixel(size - 1, size - 1));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void ExportReadsTheLatestPaintedRegionAndItsGutter()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var device = CreateDevice();
        var directory = Directory.CreateTempSubdirectory();

        try
        {
            using var lifetime = device;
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
            var layer = ImageC.FromFile(Path.Combine(directory.FullName, $"LevelAtlas{mapped.Layer}.png"));
            var expected = new ColorC(23, 150, 77);
            Assert.AreEqual(expected, layer.GetPixel((int)origin.X + 32, (int)origin.Y + 32));
            Assert.AreEqual(expected, layer.GetPixel((int)origin.X - 1, (int)origin.Y - 1));
            Assert.AreEqual(atlas.LayerCount, directory.GetFiles("*.png").Length);
        }
        finally
        {
            directory.Delete(recursive: true);
        }

        AssertNoValidationErrors(device);
    }
}
