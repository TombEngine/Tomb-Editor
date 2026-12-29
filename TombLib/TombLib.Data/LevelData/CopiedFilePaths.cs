#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData;

/// <summary>
/// Rewrites the paths of the models and the textures of a copy, such as pasted objects or rooms, so that they mean the same files in the level that gets it. The paths are stored relative to the
/// folder of a level, so the same text can mean another file there, or none.
/// </summary>
public static class CopiedFilePaths
{
    /// <summary>Rewrites the paths that mean something else in the other level. Nothing is loaded again: the models and the textures in memory are the same files as before.</summary>
    /// <param name="copy">The settings of the copy, with the level file that it comes from.</param>
    /// <param name="target">The settings of the level that gets the copy.</param>
    public static void KeepFiles(LevelSettings copy, LevelSettings target)
    {
        foreach (ImportedGeometry geometry in copy.ImportedGeometries)
            geometry.Info = geometry.Info with { Path = Keep(geometry.Info.Path, target.ImportedGeometries.Select(static known => known.Info.Path)) };

        foreach (LevelTexture texture in copy.Textures)
        {
            texture.Path = Keep(texture.Path, target.Textures.Select(static known => known.Path));
            texture.BumpPath = Keep(texture.BumpPath, target.Textures.Select(static known => known.BumpPath));
        }

        string? Keep(string? path, IEnumerable<string?> known)
        {
            string? file = copy.MakeAbsolute(path);

            // Also when the path is empty, or when it is relative to a folder that both have.
            if (IsFile(path, file))
                return path;

            // The text of the target, so that it finds out that it has the file already.
            return known.FirstOrDefault(other => IsFile(other, file)) ?? target.MakeRelative(file, VariableType.LevelDirectory);
        }

        bool IsFile(string? path, string? file)
            => string.Equals(target.MakeAbsolute(path), file, StringComparison.OrdinalIgnoreCase);
    }
}
