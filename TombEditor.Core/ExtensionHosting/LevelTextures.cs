using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Turns the textures of the faces of a level into those that extensions see, and back. It remembers the files that it met, so make a new one for each reading and each edit.
/// </summary>
/// <param name="settings">The settings of the level, whose textures count.</param>
public sealed class LevelTextures(LevelSettings settings)
{
    private readonly Dictionary<Texture, string?> _files = [];
    private readonly Dictionary<string, LevelTexture?> _textures = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets whether a file of a level is the one that an extension names.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="path">The path as the level stores it.</param>
    /// <param name="file">The full path that the extension names.</param>
    /// <returns><see langword="true"/> when they are the same.</returns>
    public static bool IsFile(LevelSettings settings, string? path, string file)
        => !string.IsNullOrEmpty(path) && string.Equals(settings.MakeAbsolute(path), file, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the texture that extensions see.
    /// </summary>
    /// <param name="area">The texture of a face, or the one that is picked.</param>
    /// <returns>The texture, or <see langword="null"/> for none.</returns>
    public PickedTexture? Create(TextureArea area)
    {
        if (area.Texture is null)
            return null;

        if (area.TextureIsInvisible)
            return new PickedTexture((string?)null);

        if (!_files.TryGetValue(area.Texture, out string? file))
        {
            file = area.Texture is LevelTexture texture ? settings.MakeAbsolute(texture.Path) : area.Texture.AbsolutePath;
            _files.Add(area.Texture, file);
        }

        return new PickedTexture(file)
        {
            Corner1 = area.TexCoord0,
            Corner2 = area.TexCoord1,
            Corner3 = area.TexCoord2,
            Corner4 = area.TexCoord3,
            Blend = area.BlendMode.ToString(),
            IsDoubleSided = area.DoubleSided
        };
    }

    /// <summary>
    /// Finds the texture of the level that an extension means.
    /// </summary>
    /// <param name="texture">The texture of the extension, or <see langword="null"/> for none.</param>
    /// <returns>The texture.</returns>
    /// <exception cref="ArgumentException">No such blend mode exists, or the level has not loaded the file.</exception>
    public TextureArea Find(PickedTexture? texture)
    {
        if (texture is null)
            return TextureArea.None;

        if (texture.File is null)
            return TextureArea.Invisible;

        if (!TryGetBlend(texture.Blend, out BlendMode blend))
            throw new ArgumentException($"There is no blend mode \"{texture.Blend}\".", nameof(texture));

        LevelTexture found = FindFile(texture.File) ?? throw new ArgumentException($"The level has no texture \"{texture.File}\" that is loaded.", nameof(texture));

        return new TextureArea
        {
            Texture = found,
            TexCoord0 = texture.Corner1,
            TexCoord1 = texture.Corner2,
            TexCoord2 = texture.Corner3,
            TexCoord3 = texture.Corner4,
            BlendMode = blend,
            DoubleSided = texture.IsDoubleSided
        };
    }

    /// <summary>
    /// Finds a texture that the level has loaded.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <returns>The texture, or <see langword="null"/> when there is none.</returns>
    public LevelTexture? FindFile(string file)
    {
        if (!_textures.TryGetValue(file, out LevelTexture? texture))
        {
            texture = settings.Textures.FirstOrDefault(candidate => candidate.IsAvailable && IsFile(settings, candidate.Path, file));
            _textures.Add(file, texture);
        }

        return texture;
    }

    /// <summary>
    /// Gets the blend mode of a name.
    /// </summary>
    /// <param name="name">The name, alone and as it is written. Numbers and lists of names, which an enumeration reads too, are none.</param>
    /// <param name="blend">The blend mode.</param>
    /// <returns><see langword="false"/> when there is none with this name.</returns>
    public static bool TryGetBlend(string name, out BlendMode blend)
        => Enum.TryParse(name, out blend) && Enum.GetName(blend) == name;
}
