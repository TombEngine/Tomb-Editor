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
