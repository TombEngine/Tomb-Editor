using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The new content of a texture file for a change by an extension.
/// </summary>
[TestClass]
public sealed class TextureFilePatchTests
{
    private static readonly ColorC s_magenta = new(255, 0, 255, 255);
    private static readonly ColorC s_red = new(200, 10, 20, 255);
    private static readonly ColorC s_clear = new(0, 0, 0, 0);

    private readonly LevelSettings _settings = new();

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("textures").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    [DataRow("page.png", 256, false)]
    [DataRow("page.bmp", 256, false)]
    [DataRow("page.png", 512, true)]
    [DataRow("page.dib", 512, true)]
    public void OnlyTheChangedPixelsAreOthers_InTheFileAndInTheLevel(string name, int width, bool isSplit)
    {
        string path = Write(name, width, 192, static (x, y) => x == y ? s_magenta : new ColorC((byte)x, (byte)y, 7, 255));
        var texture = new LevelTexture(_settings, path, isSplit);

        // Two rows of a wide page are below each other in the level.
        var change = Change(texture, path, 10, 60, 8, 8, static (x, y, color) => x == 12 ? s_red : y == 65 ? s_clear : color);

        Assert.IsNull(TextureFilePatch.TryCreate(path, texture, change, out TextureFilePatch? patch));
        Assert.AreEqual(15, patch!.ChangedPixels);

        ImageC before = ImageC.FromFile(path);
        Assert.IsTrue(patch.Write());
        ImageC after = ImageC.FromFile(path);

        for (int y = 0; y < before.Height; y++)
        {
            for (int x = 0; x < before.Width; x++)
            {
                ColorC expected = before.GetPixel(x, y);

                // The upper half of the part is at the left of the first row of the wide page, the lower half at its right.
                (int shownX, int shownY) = !isSplit ? (x, y) : x < 256 ? (x, (y / 64 * 128) + (y % 64)) : (x - 256, (y / 64 * 128) + 64 + (y % 64));

                if (shownX is >= 10 and < 18 && shownY is >= 60 and < 68)
                    expected = shownX == 12 ? s_red : shownY == 65 ? name.EndsWith("png", StringComparison.Ordinal) ? s_clear : s_magenta : expected;

                Assert.IsTrue(expected == after.GetPixel(x, y), $"{x}, {y}");
            }
        }

        texture.Reload(_settings);
        Assert.AreEqual(change.After, WadModelReader.ReadPicture(texture.Image, 10, 60, 8, 8));
    }

    [TestMethod]
    public void WhatTheFileCannotHold_IsNoChange()
    {
        string bmp = Write("page.bmp", 64, 64, static (_, _) => s_red);
        string png = Write("page.png", 64, 64, static (_, _) => s_red);
        string jpg = Path.ChangeExtension(png, "jpg");

        File.Copy(png, jpg);

        AssertProblem(TextureFileProblem.Pixels, bmp, new ColorC(1, 2, 3, 100));
        AssertProblem(TextureFileProblem.Format, jpg, s_clear);
        AssertProblem(TextureFileProblem.Pixels, png, s_magenta);
        AssertProblem(null, png, new ColorC(1, 2, 3, 100));

        // Without the transparent color, a BMP file has no place for a pixel that is gone, and magenta is a color.
        AssertProblem(TextureFileProblem.Pixels, bmp, s_clear, false);
        AssertProblem(null, png, s_magenta, false);

        File.SetAttributes(png, FileAttributes.ReadOnly);
        AssertProblem(TextureFileProblem.ReadOnly, png, s_clear);
        File.SetAttributes(png, FileAttributes.Normal);
    }

    [TestMethod]
    [DataRow(16, 2, true)]
    [DataRow(16, 6, true)]
    [DataRow(16, 0, true)]
    [DataRow(8, 2, false)]
    [DataRow(8, 6, false)]
    [DataRow(8, 0, false)]
    [DataRow(4, 0, false)]
    [DataRow(1, 0, false)]
    public void APngFileWithFinerColorsThanTheEditorWrites_IsNotChanged(int depth, int colorType, bool isRefused)
        => AssertOtherPixelsStay(isRefused, "fine.png", CreatePng(depth, colorType));

    [TestMethod]
    [DataRow(16, 0u, 0u, 0u, false)]
    [DataRow(16, 0xF800u, 0x07E0u, 0x001Fu, false)]
    [DataRow(32, 0x00FF0000u, 0x0000FF00u, 0x000000FFu, false)]
    [DataRow(32, 0x3FF00000u, 0x000FFC00u, 0x000003FFu, true)]
    public void ABmpFileWithFinerColorsThanTheEditorWrites_IsNotChanged(int depth, uint red, uint green, uint blue, bool isRefused)
        => AssertOtherPixelsStay(isRefused, "fine.bmp", CreateBmp(depth, [red, green, blue], 0));

    [TestMethod]
    [DataRow((byte)0, false)]
    [DataRow((byte)255, false)]
    [DataRow((byte)90, true)]
    public void ABmpFileWithTransparencyThatTheLevelDoesNotShow_IsNotChanged(byte fourth, bool isRefused)
        => AssertOtherPixelsStay(isRefused, "page.bmp", CreateBmp(32, [], fourth));

    // Windows gives the pixels with the gamma applied, so writing them would change all of them.
    [TestMethod]
    public void APngFileWithAGammaThatChangesItsValues_IsNotChanged()
    {
        byte[] content = CreatePng(8, 2, statesGamma: true);
        bool isChanged = !ImageC.FromStream(new MemoryStream(content)).ToByteArray().AsSpan().SequenceEqual(ImageC.DecodeTexture(new MemoryStream(content)).ToByteArray());

        AssertOtherPixelsStay(isChanged, "gamma.png", content);
    }

    [TestMethod]
    public void AFileOfAnotherFormatThanItsName_IsNotChanged()
        => AssertOtherPixelsStay(true, "page.png", [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 0, 8, 0, 24, 0, .. Enumerable.Range(0, 8 * 8 * 3).Select(static i => (byte)i)]);

    [TestMethod]
    public void AFileOrAPictureThatIsAnotherOne_IsLeftAlone()
    {
        string path = Write("page.png", 64, 64, static (_, _) => s_red);
        var texture = new LevelTexture(_settings, path);
        TextureChange change = Change(texture, path, 0, 0, 4, 4, static (_, _, _) => s_clear);

        Assert.IsNull(TextureFilePatch.TryCreate(path, texture, change with { After = change.Before }, out TextureFilePatch? same));
        Assert.AreEqual(0, same!.ChangedPixels);
        Assert.AreEqual(TextureFileProblem.OtherPicture, TextureFilePatch.TryCreate(path, texture, change with { Before = change.After }, out _));
        Assert.AreEqual(TextureFileProblem.OtherPicture, TextureFilePatch.TryCreate(path, texture, change with { X = 61 }, out _));
        Assert.AreEqual(TextureFileProblem.OtherPicture, TextureFilePatch.TryCreate(path, texture, change with { Y = -1 }, out _));

        Assert.IsNull(TextureFilePatch.TryCreate(path, texture, change, out TextureFilePatch? patch));

        Write("page.png", 64, 64, static (x, _) => x == 60 ? s_clear : s_red);
        byte[] other = File.ReadAllBytes(path);

        Assert.IsFalse(patch!.Write());
        Assert.AreEqual(TextureFileProblem.OtherFile, TextureFilePatch.TryCreate(path, texture, change, out _));
        CollectionAssert.AreEqual(other, File.ReadAllBytes(path));
    }

    // One pixel of a file is changed. It is refused, or all others are as before.
    private void AssertOtherPixelsStay(bool isRefused, string name, byte[] content)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, content);

        var texture = new LevelTexture(_settings, path);
        Assert.IsNull(texture.LoadException);

        ImageC before = ImageC.FromFile(path);
        TextureFileProblem? problem = TextureFilePatch.TryCreate(path, texture, Change(texture, path, 3, 3, 1, 1, static (_, _, _) => s_red), out TextureFilePatch? patch);

        Assert.AreEqual(isRefused ? TextureFileProblem.Format : null, problem);

        if (patch is null)
            return;

        Assert.IsTrue(patch.Write());

        ImageC after = ImageC.FromFile(path);

        for (int i = 0; i < before.Width * before.Height; i++)
        {
            (int x, int y) = (i % before.Width, i / before.Width);

            Assert.IsTrue(((x, y) == (3, 3) ? s_red : before.GetPixel(x, y)) == after.GetPixel(x, y), $"{x}, {y}");
        }
    }

    // A picture of 8 by 8 pixels.
    private static byte[] CreatePng(int depth, int colorType, bool statesGamma = false)
    {
        int channels = colorType switch { 0 => 1, 2 => 3, _ => 4 };
        int rowBytes = 8 * channels * depth / 8;
        using var packed = new MemoryStream();

        using (var zip = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true))
        {
            for (int y = 0; y < 8; y++)
                zip.Write([0, .. Enumerable.Range(0, rowBytes).Select(x => (byte)((x * 37) + (y * 11)))]);
        }

        // A gamma of 1.
        byte[] gamma = statesGamma ? Chunk("gAMA", [0, 1, 0x86, 0xA0]) : [];

        return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Chunk("IHDR", [0, 0, 0, 8, 0, 0, 0, 8, (byte)depth, (byte)colorType, 0, 0, 0]), .. gamma, .. Chunk("IDAT", packed.ToArray()), .. Chunk("IEND", [])];

        static byte[] Chunk(string type, byte[] body)
        {
            byte[] typeAndBody = [.. Encoding.ASCII.GetBytes(type), .. body];
            uint checksum = uint.MaxValue;

            foreach (byte value in typeAndBody)
            {
                checksum ^= value;

                for (int bit = 0; bit < 8; bit++)
                    checksum = (checksum >> 1) ^ ((checksum & 1) * 0xEDB88320u);
            }

            byte[] numbers = new byte[8];
            BinaryPrimitives.WriteInt32BigEndian(numbers, body.Length);
            BinaryPrimitives.WriteUInt32BigEndian(numbers.AsSpan(4), ~checksum);

            return [.. numbers[..4], .. typeAndBody, .. numbers[4..]];
        }
    }

    // A picture of 8 by 8 pixels. Masks of 0 are none, and the fourth byte is that of each pixel of 32 bits.
    private static byte[] CreateBmp(int depth, uint[] masks, byte fourth)
    {
        bool hasMasks = masks.Any(static mask => mask != 0);
        int start = hasMasks ? 66 : 54;
        byte[] pixels = [.. Enumerable.Range(0, 8 * 8 * depth / 8).Select(i => depth == 32 && i % 4 == 3 ? fourth : (byte)(i * 37))];

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        writer.Write("BM"u8);
        writer.Write(start + pixels.Length);
        writer.Write(0);
        writer.Write(start);
        writer.Write(40);
        writer.Write(8);
        writer.Write(8);
        writer.Write((short)1);
        writer.Write((short)depth);
        writer.Write(hasMasks ? 3 : 0);
        writer.Write(pixels.Length);
        writer.Write(new byte[16]);

        if (hasMasks)
            Array.ForEach(masks, writer.Write);

        writer.Write(pixels);

        return stream.ToArray();
    }

    private void AssertProblem(TextureFileProblem? problem, string path, ColorC color, bool hasTransparentColor = true)
    {
        var texture = new LevelTexture(_settings, path, replaceWithTransparency: hasTransparentColor);
        byte[] before = File.ReadAllBytes(path);

        Assert.AreEqual(problem, TextureFilePatch.TryCreate(path, texture, Change(texture, path, 3, 3, 2, 2, (_, _, _) => color), out TextureFilePatch? patch), path);
        Assert.AreEqual(problem is null, patch is not null);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
    }

    private string Write(string name, int width, int height, Func<int, int, ColorC> paint)
    {
        ImageC image = ImageC.CreateNew(width, height);
        string path = Path.Combine(_folder, name);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                image.SetPixel(x, y, paint(x, y));
        }

        image.SaveToFile(path);

        return path;
    }

    private static TextureChange Change(LevelTexture texture, string path, int x, int y, int width, int height, Func<int, int, ColorC, ColorC> paint)
    {
        ExtensionPicture before = WadModelReader.ReadPicture(texture.Image, x, y, width, height);
        byte[] pixels = before.Pixels.ToArray();

        for (int i = 0; i < pixels.Length; i += 4)
        {
            ColorC color = paint(x + (i / 4 % width), y + (i / 4 / width), new ColorC(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]));

            (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (color.R, color.G, color.B, color.A);
        }

        return new TextureChange(path, x, y, before, new ExtensionPicture(width, height, pixels));
    }
}
