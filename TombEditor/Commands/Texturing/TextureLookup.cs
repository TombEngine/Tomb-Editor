#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombEditor.Commands.Texturing;

/// <summary>
/// Finds the level textures and the rectangles of them that the texturing commands name, and makes the texture areas that they apply, with the checks and the words for an agent.
/// </summary>
internal static class TextureLookup
{
    /// <summary>
    /// Gets a level texture by its index.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="index">The index in <see cref="LevelSettings.Textures"/>.</param>
    /// <returns>The texture, loaded or not.</returns>
    /// <exception cref="CommandInvalidArgumentsException">No texture has the index.</exception>
    public static LevelTexture Get(LevelSettings settings, int index)
    {
        if (index < 0 || index >= settings.Textures.Count)
        {
            throw new CommandInvalidArgumentsException(settings.Textures.Count == 0
                ? $"The level has no texture {index}: it has no textures. Load one with textures.load."
                : $"The level has no texture {index}. Pass an index of textures.list, from 0 to {settings.Textures.Count - 1}.");
        }

        return settings.Textures[index];
    }

    /// <summary>
    /// Gets a level texture by its index and checks that its image is loaded.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="index">The index in <see cref="LevelSettings.Textures"/>.</param>
    /// <returns>The texture.</returns>
    /// <exception cref="CommandInvalidArgumentsException">No texture has the index.</exception>
    /// <exception cref="CommandRefusedException">The image of the texture is not loaded.</exception>
    public static LevelTexture GetLoaded(LevelSettings settings, int index)
    {
        LevelTexture texture = Get(settings, index);

        if (!texture.IsAvailable)
        {
            string reason = texture.LoadException?.Message ?? "no file is set";

            throw new CommandRefusedException($"Texture {index} ({NameOf(texture)}) is not loaded: {reason}.", PopupType.Warning);
        }

        return texture;
    }

    /// <summary>
    /// Gets the name of a texture as <c>textures.list</c> gives it.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <returns>The file name without the extension, or an empty text.</returns>
    public static string NameOf(LevelTexture texture)
        => string.IsNullOrEmpty(texture.Path) ? string.Empty : Path.GetFileNameWithoutExtension(texture.Path);

    /// <summary>
    /// Gets the rectangle of a loaded texture that a tile or an area names.
    /// </summary>
    /// <param name="texture">The texture, loaded.</param>
    /// <param name="index">The index of the texture, for the messages.</param>
    /// <param name="tile">The index of a tile, or <see langword="null"/>.</param>
    /// <param name="tileSize">The edge of a tile, in pixels.</param>
    /// <param name="area">A rectangle in pixels, or <see langword="null"/>.</param>
    /// <returns>The rectangle, in pixels.</returns>
    /// <exception cref="CommandInvalidArgumentsException">Neither or both are given, or the tile or the rectangle is not inside the texture.</exception>
    public static Rectangle2 GetPixels(LevelTexture texture, int index, int? tile, int tileSize, TextureRect? area)
    {
        int width = texture.Image.Width;
        int height = texture.Image.Height;

        if (tile is not null == area is not null)
            throw new CommandInvalidArgumentsException("Give the tile or the area of the texture, not both and not neither.");

        if (area is { } rectangle)
        {
            if (rectangle.X0 < 0.0f || rectangle.Y0 < 0.0f || rectangle.X1 > width || rectangle.Y1 > height || rectangle.X1 <= rectangle.X0 || rectangle.Y1 <= rectangle.Y0)
            {
                throw new CommandInvalidArgumentsException(
                    $"The area ({rectangle.X0}, {rectangle.Y0})-({rectangle.X1}, {rectangle.Y1}) is empty or not inside texture {index}, which has {width} by {height} pixels.");
            }

            return new Rectangle2(rectangle.X0, rectangle.Y0, rectangle.X1, rectangle.Y1);
        }

        TextureTileGrid grid = GetGrid(texture, tileSize);
        int number = tile ?? 0;

        if (!grid.Contains(number))
        {
            throw new CommandInvalidArgumentsException(
                $"Texture {index} has no tile {number} of {tileSize} pixels: it has {grid.Count} ({grid.Columns} columns by {grid.Rows} rows), numbered from 0.");
        }

        RectangleInt2 pixels = grid.GetPixels(number);

        return new Rectangle2(pixels.X0, pixels.Y0, pixels.X1, pixels.Y1);
    }

    /// <summary>
    /// Gets the tile grid of a loaded texture.
    /// </summary>
    /// <param name="texture">The texture, loaded.</param>
    /// <param name="tileSize">The edge of a tile, in pixels.</param>
    /// <returns>The grid.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The tile size is outside its range.</exception>
    public static TextureTileGrid GetGrid(LevelTexture texture, int tileSize)
    {
        if (tileSize is < TextureTileGrid.MinTileSize or > TextureTileGrid.MaxTileSize)
            throw new CommandInvalidArgumentsException($"The tile size {tileSize} is not from {TextureTileGrid.MinTileSize} to {TextureTileGrid.MaxTileSize} pixels.");

        return new TextureTileGrid(texture.Image.Width, texture.Image.Height, tileSize);
    }

    /// <summary>
    /// Makes the texture area that a choice names.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="choice">The choice.</param>
    /// <returns>The texture area, or the invisible texture.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The choice names nothing, or something that does not exist.</exception>
    /// <exception cref="CommandRefusedException">The texture is not loaded, or the engine of the level has no such blending mode.</exception>
    public static TextureArea Resolve(LevelSettings settings, TextureChoice choice)
    {
        if (choice.Invisible)
        {
            if (choice.Texture is not null || choice.Tile is not null || choice.Area is not null)
                throw new CommandInvalidArgumentsException("Give invisible: true alone, without a texture, a tile or an area.");

            return TextureArea.Invisible;
        }

        if (choice.Texture is not { } index)
            throw new CommandInvalidArgumentsException("Give the texture (an index of textures.list) with a tile or an area, or invisible: true.");

        if (choice.QuarterTurns is < 0 or > 3)
            throw new CommandInvalidArgumentsException($"The quarter turns {choice.QuarterTurns} are not from 0 to 3.");

        CheckBlendMode(settings, choice.BlendMode);

        LevelTexture texture = GetLoaded(settings, index);
        Rectangle2 pixels = GetPixels(texture, index, choice.Tile, choice.TileSize, choice.Area);

        return TextureAreas.FromRectangle(texture, pixels, choice.QuarterTurns, choice.Mirror, choice.BlendMode, choice.DoubleSided);
    }

    /// <summary>
    /// Gets the index of a level texture, for the messages that name it.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="texture">A texture.</param>
    /// <returns>The index, or <c>-1</c>.</returns>
    public static int IndexOf(LevelSettings settings, Texture? texture)
        => texture is LevelTexture levelTexture ? settings.Textures.FindIndex(candidate => ReferenceEquals(candidate, levelTexture)) : -1;

    private static void CheckBlendMode(LevelSettings settings, BlendMode blendMode)
    {
        BlendMode[] supported = [.. Enumerable.Range(0, TextureExtensions.BlendModeUserNames(settings).Count).Select(TextureExtensions.ToBlendMode)];

        if (!supported.Contains(blendMode))
        {
            throw new CommandRefusedException(
                $"The engine of the level ({settings.GameVersion}) has no blending mode {blendMode}; it has {string.Join(", ", supported.Select(static mode => mode.ToString()))}.",
                PopupType.Warning);
        }
    }
}
