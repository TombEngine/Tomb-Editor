#nullable enable

using System;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;

namespace WadTool.Operations;

/// <summary>Makes textures of a wad from image files without a dialog, as the mesh editor makes them.</summary>
internal static class WadTextureFiles
{
    /// <summary>Reads an image file.</summary>
    /// <param name="path">The full path of the file.</param>
    /// <param name="fullPath">The path that was read.</param>
    /// <returns>The image.</returns>
    /// <exception cref="ArgumentException">The path is not valid.</exception>
    /// <exception cref="InvalidOperationException">The image could not be read.</exception>
    public static ImageC Read(string? path, out string fullPath)
    {
        fullPath = AgentFilePaths.RequireExistingFile(path, "image");

        try
        {
            return ImageC.FromFile(fullPath);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException("The image could not be read: " + exception.Message, exception);
        }
    }

    /// <summary>Checks that an image is not larger than a texture of a wad can be.</summary>
    /// <param name="image">The image.</param>
    /// <exception cref="ArgumentException">The image is too large.</exception>
    public static void RequireSize(ImageC image)
    {
        if (image.Width > WadObjectEdits.MaxTextureSize || image.Height > WadObjectEdits.MaxTextureSize)
            throw new ArgumentException("The image is " + image.Width + " by " + image.Height + " pixels; a texture is at most " + WadObjectEdits.MaxTextureSize + " by " + WadObjectEdits.MaxTextureSize + ".");
    }

    /// <summary>Makes a texture from an image: magenta becomes transparent, and an embedded texture forgets the file it came from.</summary>
    /// <param name="image">The image, which the texture owns.</param>
    /// <param name="externalPath">The file that an external texture keeps, or <see langword="null"/> for an embedded one.</param>
    /// <returns>The texture.</returns>
    public static WadTexture Create(ImageC image, string? externalPath)
    {
        image.ReplaceColor(new ColorC(255, 0, 255, 255), new ColorC(0, 0, 0, 0));

        if (externalPath is null)
            image.FileName = string.Empty;

        return new WadTexture(image) { AbsolutePath = externalPath };
    }
}
