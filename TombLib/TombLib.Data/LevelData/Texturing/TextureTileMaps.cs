#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// The footstep sounds and the bump mapping levels of a level texture, which it keeps per square of 64 pixels, with the rules of the Texture sounds and Bump maps windows: which game versions
/// use them and which sounds a version has, and how squares are read and set.
/// </summary>
public static class TextureTileMaps
{
    /// <summary>Tells whether the textures of a game version have footstep sounds: from TR3 on, as the texture panel offers its Texture sounds window.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the footstep sounds count.</returns>
    public static bool HasFootStepSounds(TRVersion.Game version)
        => version.Native() >= TRVersion.Game.TR3;

    /// <summary>Tells whether the textures of a game version have bump maps: TR4 (TRNG included) and Tomb Engine, as the texture panel offers its Bump maps window.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the bump mapping levels count.</returns>
    public static bool HasBumpMaps(TRVersion.Game version)
        => version.Native() == TRVersion.Game.TR4 || version == TRVersion.Game.TombEngine;

    /// <summary>Gets the footstep sounds of a game version in the order of their numbers: Tomb Engine has every one, the other versions the first sixteen (up to <c>Custom2</c>).</summary>
    /// <param name="version">The game version.</param>
    /// <returns>The sounds.</returns>
    public static IReadOnlyList<TextureFootStep.Type> FootStepSounds(TRVersion.Game version)
    {
        TextureFootStep.Type last = version == TRVersion.Game.TombEngine ? TextureFootStep.Type.Custom8 : TextureFootStep.Type.Custom2;

        return [.. Enumerable.Range(0, (int)last + 1).Select(static value => (TextureFootStep.Type)value)];
    }

    /// <summary>Reads the footstep sounds of the squares of a texture, row by row from the top.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="tiles">The squares, in units of <see cref="LevelTexture.FootStepSoundGranularity"/> pixels.</param>
    /// <returns>A row for each row of squares, with the sound of each square from the left.</returns>
    public static IReadOnlyList<IReadOnlyList<TextureFootStep.Type>> GetFootStepSounds(LevelTexture texture, TextureTileRange tiles)
        => Read(tiles, texture.GetFootStepSound);

    /// <summary>Reads the bump mapping levels of the squares of a texture, row by row from the top.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="tiles">The squares, in units of <see cref="LevelTexture.BumpMappingGranularity"/> pixels.</param>
    /// <returns>A row for each row of squares, with the level of each square from the left.</returns>
    public static IReadOnlyList<IReadOnlyList<BumpMappingLevel>> GetBumpMappingLevels(LevelTexture texture, TextureTileRange tiles)
        => Read(tiles, texture.GetBumpMapLevel);

    /// <summary>Gives the squares of a texture one footstep sound, as Assign of the Texture sounds window does.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="tiles">The squares, in units of <see cref="LevelTexture.FootStepSoundGranularity"/> pixels.</param>
    /// <param name="sound">The sound.</param>
    /// <returns>The number of squares whose sound changed.</returns>
    public static int SetFootStepSounds(LevelTexture texture, TextureTileRange tiles, TextureFootStep.Type sound)
    {
        int changed = 0;

        for (int y = tiles.YMin; y < tiles.YMax; y++)
        {
            for (int x = tiles.XMin; x < tiles.XMax; x++)
            {
                if (texture.GetFootStepSound(x, y) != sound)
                    changed++;

                texture.SetFootStepSound(x, y, sound);
            }
        }

        return changed;
    }

    /// <summary>Gives the squares of a texture one bump mapping level, as Assign of the Bump maps window does.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="tiles">The squares, in units of <see cref="LevelTexture.BumpMappingGranularity"/> pixels.</param>
    /// <param name="level">The level.</param>
    /// <returns>The number of squares whose level changed.</returns>
    public static int SetBumpMappingLevels(LevelTexture texture, TextureTileRange tiles, BumpMappingLevel level)
    {
        int changed = 0;

        for (int y = tiles.YMin; y < tiles.YMax; y++)
        {
            for (int x = tiles.XMin; x < tiles.XMax; x++)
            {
                if (texture.GetBumpMapLevel(x, y) != level)
                    changed++;

                texture.SetBumpMappingLevel(x, y, level);
            }
        }

        return changed;
    }

    private static IReadOnlyList<IReadOnlyList<T>> Read<T>(TextureTileRange tiles, Func<int, int, T> get)
        => [.. Enumerable.Range(tiles.YMin, tiles.YMax - tiles.YMin).Select(y => (IReadOnlyList<T>)[.. Enumerable.Range(tiles.XMin, tiles.XMax - tiles.XMin).Select(x => get(x, y))])];
}
