#nullable enable

using System;
using System.IO;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// The white tile that a new level of a project starts with. It is the default texture of the level (<see cref="LevelSettings.DefaultTexture"/>), so every face that the geometry gets has it until
/// somebody textures the face.
/// </summary>
public static class PlaceholderTexture
{
    /// <summary>The name of the picture file in the assets of a project.</summary>
    public const string FileName = "default.png";

    /// <summary>Tells whether a face still shows the placeholder.</summary>
    /// <param name="area">The texture of the face.</param>
    /// <returns><see langword="true"/> when its picture is the placeholder.</returns>
    public static bool IsIn(TextureArea area)
    {
        return area.Texture is LevelTexture { Path: { } path }
            && string.Equals(Path.GetFileName(path.Replace('\\', '/')), FileName, StringComparison.OrdinalIgnoreCase);
    }
}
