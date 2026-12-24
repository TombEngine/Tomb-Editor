#nullable enable

using System.Collections.Generic;
using System.IO;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Util;

/// <summary>Loads the bump maps that level textures have in a file of their own, each one once.</summary>
/// <param name="settings">The settings of the level, for the paths.</param>
/// <param name="reporter">Takes a warning for each bump map that cannot be used.</param>
internal sealed class CustomBumpMaps(LevelSettings settings, IProgressReporter reporter)
{
    private readonly Dictionary<string, ImageC> _images = [];

    /// <summary>Gets the bump map of a texture. When the file is missing or has another size than the texture, the result is a single pixel, of which nothing is drawn.</summary>
    /// <param name="texture">A texture with a path to a bump map.</param>
    public ImageC Get(LevelTexture texture)
    {
        if (!_images.TryGetValue(texture.BumpPath, out ImageC image))
        {
            image = Load(texture);
            _images.Add(texture.BumpPath, image);
        }

        return image;
    }

    private ImageC Load(LevelTexture texture)
    {
        string path = settings.MakeAbsolute(texture.BumpPath);

        if (!File.Exists(path))
        {
            reporter.ReportWarn("External bumpmap file " + path + " was not found!");
            return ImageC.Black;
        }

        ImageC image = ImageC.FromFile(path);

        if (image.Size != texture.Image.Size)
        {
            reporter.ReportWarn("Texture file '" + texture + "' has external bumpmap assigned which has different size and was ignored.");
            return ImageC.Black;
        }

        return image;
    }
}
