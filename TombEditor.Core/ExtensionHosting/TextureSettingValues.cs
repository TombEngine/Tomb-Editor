#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads the settings of a texture file that an extension sees.
/// </summary>
public static class TextureSettingValues
{
    /// <summary>Reads the settings.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The copy.</returns>
    public static TextureSettings Read(LevelTexture texture, LevelSettings settings)
    {
        TextureRules rules = settings.Engine.Textures;

        return new TextureSettings
        {
            Tiles = [.. ReadTiles(texture, rules)],
            BumpFile = rules.HasBumpMaps ? settings.MakeAbsolute(texture.BumpPath) ?? string.Empty : null,
            IsMagentaTransparent = texture.ReplaceMagentaWithTransparency,
            SplitsWidePages = texture.Convert512PixelsToDoubleRows
        };
    }

    /// <summary>Finds a sound of footsteps by its name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="rules">What the textures of the engine can have.</param>
    /// <returns>The sound, or <see langword="null"/> when the engine has none with this name.</returns>
    public static TextureFootStep.Type? FindFootsteps(string name, TextureRules rules)
        => rules.FootStepSounds.Cast<TextureFootStep.Type?>().FirstOrDefault(sound => sound.ToString() == name);

    // Both grids cover the picture, and one that is larger than the other has squares that the picture had before.
    private static IEnumerable<TextureTile> ReadTiles(LevelTexture texture, TextureRules rules)
    {
        int width = Math.Min(texture.FootStepSoundWidth, texture.BumpMappingWidth);
        int height = Math.Min(texture.FootStepSoundHeight, texture.BumpMappingHeight);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                yield return new TextureTile(x, y)
                {
                    Footsteps = rules.HasFootStepSounds ? texture.GetFootStepSound(x, y).ToString() : null,
                    Bump = rules.HasBumpMaps ? (int)texture.GetBumpMapLevel(x, y) : null
                };
            }
        }
    }
}
