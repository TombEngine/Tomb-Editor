using System;
using System.IO;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.IO;
using TombLib.Imaging;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Why a picture with textures cannot be changed in its file.
/// </summary>
public enum TextureFileProblem
{
    /// <summary>The level does not show what the change was made for.</summary>
    OtherPicture,

    /// <summary>The file holds something else than the level shows.</summary>
    OtherFile,

    /// <summary>The user or the system has protected the file.</summary>
    ReadOnly,

    /// <summary>Files of this format are not written, or not without a loss (<see cref="TextureFileFormat"/>).</summary>
    Format,

    /// <summary>The level would not show the new pixels as they should be, such as a half transparent one of a BMP file.</summary>
    Pixels
}

/// <summary>
/// The new content of a texture file with some pixels changed. All but <see cref="Write"/> only reads, and nothing here needs the UI thread.
/// </summary>
public sealed class TextureFilePatch
{
    // What is a row of 64 lines in a page of 512 pixels are two below each other in the level.
    private const int RowHeight = 64;
    private const int NarrowWidth = 256;

    private readonly string _path;
    private readonly byte[] _old;
    private readonly byte[] _new;

    private TextureFilePatch(string path, byte[] old, byte[] @new, int count)
    {
        (_path, _old, _new) = (path, old, @new);
        ChangedPixels = count;
    }

    /// <summary>Gets the number of pixels that change, or 0 when the file stays as it is.</summary>
    public int ChangedPixels { get; }

    /// <summary>
    /// Makes the new content of a file.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <param name="texture">A copy of the texture of the level, with the picture that it shows.</param>
    /// <param name="change">The change.</param>
    /// <param name="patch">The new content, or <see langword="null"/> when there is a problem.</param>
    /// <returns>What stands against the change, or <see langword="null"/>.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    /// <exception cref="UnauthorizedAccessException">The rights to read the file are missing.</exception>
    public static TextureFileProblem? TryCreate(string path, LevelTexture texture, TextureChange change, out TextureFilePatch? patch)
    {
        patch = null;

        (ExtensionPicture before, ExtensionPicture after) = (change.Before, change.After);
        ImageC shown = texture.Image;

        if (!Holds(shown, change.X, change.Y, before.Width, before.Height) || !WadModelReader.ReadPicture(shown, change.X, change.Y, before.Width, before.Height).Equals(before))
            return TextureFileProblem.OtherPicture;

        if (before.Equals(after))
        {
            patch = new TextureFilePatch(path, [], [], 0);
            return null;
        }

        string extension = Path.GetExtension(path).ToLowerInvariant();
        bool isPng = extension is ".png";

        if (!isPng && extension is not (".bmp" or ".dib"))
            return TextureFileProblem.Format;

        if (new FileInfo(path) is { Exists: true, IsReadOnly: true })
            return TextureFileProblem.ReadOnly;

        byte[] old = File.ReadAllBytes(path);

        if (!HaveSamePixels(Show(old, texture), shown))
            return TextureFileProblem.OtherFile;

        ImageC image = ImageC.FromStream(new MemoryStream(old));

        if (!TextureFileFormat.KeepsPixels(old, image))
            return TextureFileProblem.Format;

        // A picture of the program is a value around an array that is shared, so the new one gets an array of its own.
        ImageC wanted = ImageC.FromByteArray((byte[])shown.ToByteArray().Clone(), shown.Width, shown.Height);
        bool isSplit = texture.Convert512PixelsToDoubleRows && image.Width == 2 * NarrowWidth;
        int count = 0;

        ReadOnlySpan<byte> from = before.Pixels.Span;
        ReadOnlySpan<byte> to = after.Pixels.Span;

        for (int i = 0; i < to.Length; i += ImageC.PixelSize)
        {
            if (from.Slice(i, ImageC.PixelSize).SequenceEqual(to.Slice(i, ImageC.PixelSize)))
                continue;

            int x = change.X + (i / ImageC.PixelSize % after.Width);
            int y = change.Y + (i / ImageC.PixelSize / after.Width);
            var color = new ColorC(to[i], to[i + 1], to[i + 2], to[i + 3]);

            // A level that turns magenta transparent shows it as black without opacity.
            if (color.A == 0 && !isPng && texture.ReplaceMagentaWithTransparency)
            {
                color = new ColorC(255, 0, 255, 255);
                wanted.SetPixel(x, y, 0, 0, 0, 0);
            }
            else
                wanted.SetPixel(x, y, color);

            (int fileX, int fileY) = isSplit ? FindInWidePage(x, y) : (x, y);

            image.SetPixel(fileX, fileY, color);
            count++;
        }

        byte[] content = ImageEncoders.Encode(image, extension);

        // Whatever the format cannot hold shows here, and so does what the level reads in another way.
        if (!HaveSamePixels(Show(content, texture), wanted))
            return TextureFileProblem.Pixels;

        patch = new TextureFilePatch(path, old, content, count);

        return null;
    }

    /// <summary>
    /// Writes the file. The old one stays whole until the new one is there.
    /// </summary>
    /// <returns><see langword="false"/> when the file has changed since the new content was made. Then it is left alone.</returns>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is read-only, or the rights to write it are missing.</exception>
    public bool Write()
    {
        if (!File.ReadAllBytes(_path).AsSpan().SequenceEqual(_old))
            return false;

        SafeFileWriter.Write(_path, stream => stream.Write(_new));

        return true;
    }

    /// <summary>
    /// Gets whether a picture has all of a part.
    /// </summary>
    /// <param name="image">The picture.</param>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width, at least 1.</param>
    /// <param name="height">The height, at least 1.</param>
    /// <returns><see langword="false"/> when some of it is outside.</returns>
    public static bool Holds(ImageC image, int x, int y, int width, int height)
        => x >= 0 && y >= 0 && width <= image.Width && height <= image.Height && x <= image.Width - width && y <= image.Height - height;

    private static ImageC Show(byte[] content, LevelTexture texture)
        => LevelTexture.Convert(ImageC.FromStream(new MemoryStream(content)), texture.Convert512PixelsToDoubleRows, texture.ReplaceMagentaWithTransparency);

    private static (int X, int Y) FindInWidePage(int x, int y)
    {
        int row = y / RowHeight;

        return (x + (row % 2 * NarrowWidth), (row / 2 * RowHeight) + (y % RowHeight));
    }

    private static bool HaveSamePixels(ImageC first, ImageC second)
        => first.Width == second.Width && first.Height == second.Height && first.ToByteArray().AsSpan().SequenceEqual(second.ToByteArray());
}
