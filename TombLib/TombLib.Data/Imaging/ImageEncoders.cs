#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombLib.Utils;

namespace TombLib.Imaging;

/// <summary>The encoders that image files are written with, by the extension of the file name.</summary>
/// <remarks>
/// PNG and BMP are written in managed code. JPEG needs a native library, so its encoder comes from the image layer in the TombLib assembly, which adds it
/// with <see cref="Add"/> before any of its code runs; a program that uses this library alone does not write JPEG files.
/// </remarks>
public static class ImageEncoders
{
    // The formats that the dialogs for opening images do not list, although image files of these names exist and most of them can be read.
    private static readonly string[] s_unlistedFormats = ["dds", "pcx", "tif", "tiff", "webp"];

    private static readonly object s_addLock = new();

    private static IImageEncoder[] s_all = [BmpEncoder.Instance];

    /// <summary>Adds an encoder for a format that the built-in encoders do not write. Adding an encoder twice adds it once.</summary>
    /// <param name="encoder">The encoder.</param>
    public static void Add(IImageEncoder encoder)
    {
        lock (s_addLock)
        {
            if (Array.IndexOf(s_all, encoder) < 0)
                Volatile.Write(ref s_all, [.. s_all, encoder]);
        }
    }

    /// <summary>
    /// Encodes an image in the format that a file extension names. An extension that names no known image format gives a PNG file.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="extension">The extension with its period, as <see cref="System.IO.Path.GetExtension(string)"/> gives it.</param>
    /// <returns>The complete content of the file.</returns>
    /// <exception cref="NotSupportedException">The extension names an image format that is not written, such as GIF.</exception>
    public static byte[] Encode(ImageC image, string extension)
    {
        string name = extension.TrimStart('.').ToLowerInvariant();

        if (Volatile.Read(ref s_all).FirstOrDefault(encoder => encoder.Extensions.Contains(name)) is { } encoder)
            return encoder.Encode(image);

        // A PNG file under the name of another format would pass for a file of that format.
        if (name != "png" && (s_unlistedFormats.Contains(name) || ImageC.FileExtensions.Any(format => format.Extensions.Contains(name))))
            throw new NotSupportedException($"Images cannot be saved as {extension} files. Save the image as a PNG, BMP or JPEG file instead.");

        return image.EncodePngFast();
    }
}
