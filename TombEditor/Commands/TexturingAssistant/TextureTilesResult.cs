#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.Texturing;

namespace TombEditor.Commands.TexturingAssistant;

/// <summary>A tile that joins another one seamlessly when it is laid next to it.</summary>
/// <param name="Tile">The index of the tile that is laid next to the other one.</param>
/// <param name="Side">Where it lies.</param>
/// <param name="QuarterTurns">How it is turned.</param>
/// <param name="Mirror">Whether it is mirrored.</param>
/// <param name="Difference">The color jump across the join.</param>
/// <param name="Typical">The color step next to the join.</param>
public sealed record TileJoinInfo(
    [property: Description("The index of the tile that is laid next to the tile of the entry; for a join with itself, the index of the tile again.")] int Tile,
    [property: Description("Where it lies, with the tile of the entry laid as it is in the texture: right (its left edge meets the right edge of the tile of the entry) or below (its top edge meets the bottom edge).")] TileNeighbor Side,
    [property: Description("The clockwise quarter turns of the tile that is laid next to it, from 0 to 3, applied after the mirror: the quarterTurns of textures.apply for a face that shows the texture upright.")] int QuarterTurns,
    [property: Description("Whether that tile is mirrored from left to right first: the mirror of textures.apply.")] bool Mirror,
    [property: Description("The mean color jump between the facing edge pixels, from 0 to 255 (the mean of the red, green and blue differences); lower joins better.")] double Difference,
    [property: Description("The mean color step between the edge pixels and the pixels one step inside, in both tiles: how much the texture changes from pixel to pixel there. A join is seamless when the difference is at most 1.5 times this plus 6.")] double Typical);

/// <summary>A tile of a texture with its joins.</summary>
/// <param name="Index">The index of the tile.</param>
/// <param name="Column">The column of the tile.</param>
/// <param name="Row">The row of the tile.</param>
/// <param name="Area">The rectangle of the tile.</param>
/// <param name="Blank">Whether the tile shows nothing.</param>
/// <param name="RepeatsAcross">Whether copies side by side join seamlessly.</param>
/// <param name="RepeatsDown">Whether copies one below the other join seamlessly.</param>
/// <param name="SelfJoins">The orientations in which a copy joins it.</param>
/// <param name="Joins">The other tiles that join it.</param>
/// <param name="MoreJoins">The joins that are not listed.</param>
public sealed record TileInfo(
    [property: Description("The index of the tile, as textures.sheet writes it and textures.apply takes it with the same tileSize.")] int Index,
    [property: Description("The column of the tile in the texture, from 0 at the left.")] int Column,
    [property: Description("The row of the tile in the texture, from 0 at the top.")] int Row,
    [property: Description("The rectangle of the tile in the texture, in pixels.")] TextureRect Area,
    [property: Description("Whether the tile shows nothing: one color, or no opaque pixel. A blank tile is left out of every join.")] bool Blank,
    [property: Description("Whether copies of the tile laid side by side, as they are, join seamlessly, so the tile repeats along a row of faces without a seam.")] bool RepeatsAcross,
    [property: Description("Whether copies of the tile laid one below the other, as they are, join seamlessly, so the tile repeats up a wall without a seam.")] bool RepeatsDown,
    [property: Description("The orientations in which a copy of the tile laid to its right or below it joins seamlessly, best first. A copy mirrored from left to right always joins on the right, and a copy flipped upside down (mirror with two quarter turns) always joins below, because the same pixels meet; those are not listed.")] IReadOnlyList<TileJoinInfo> SelfJoins,
    [property: Description("The other tiles that join this tile seamlessly when laid to its right or below it, in the orientation given, best first; null when joins were not asked for. A tile can appear more than once, with another side or orientation.")] IReadOnlyList<TileJoinInfo>? Joins,
    [property: Description("The number of joins with other tiles that are not listed (beyond maxJoins).")] int MoreJoins);

/// <summary>What <c>textures.tiles</c> answers.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Name">The name of the texture.</param>
/// <param name="Width">The width of the texture.</param>
/// <param name="Height">The height of the texture.</param>
/// <param name="TileSize">The edge of a tile.</param>
/// <param name="TileSizeSource">How the tile size was found.</param>
/// <param name="Contrast">How strongly the grid stands out.</param>
/// <param name="Columns">The tiles in a row.</param>
/// <param name="Rows">The tiles in a column.</param>
/// <param name="TileCount">The number of tiles.</param>
/// <param name="BlankTiles">The number of blank tiles.</param>
/// <param name="Total">The number of tiles, on every page.</param>
/// <param name="Offset">The number of tiles skipped before the answered ones.</param>
/// <param name="Tiles">The tiles answered.</param>
/// <param name="Remaining">The tiles after the answered ones.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record TextureTilesResult(
    [property: Description("The index of the level texture.")] int Texture,
    [property: Description("The name of the texture: its file name without the extension.")] string Name,
    [property: Description("The width of the texture, in pixels.")] int Width,
    [property: Description("The height of the texture, in pixels.")] int Height,
    [property: Description("The edge of a tile, in pixels: pass it as tileSize to textures.apply, textures.preview and textures.sheet with the tile indexes of this answer.")] int TileSize,
    [property: Description("How the tile size was found: given (asked for), detected (found in the picture), wholeImage (no grid was found and the texture is square, so it is one tile) or assumed (no grid was found; the classic 64 pixels, or the shorter edge of a smaller texture).")] TileSizeSource TileSizeSource,
    [property: Description("How many times more the color changes across the lines between the tiles than inside them, for the size found; a grid counts as found from 2. 0 when the size was given.")] double Contrast,
    [property: Description("The number of whole tiles in a row of the texture.")] int Columns,
    [property: Description("The number of whole tiles in a column of the texture.")] int Rows,
    [property: Description("The number of tiles of the texture.")] int TileCount,
    [property: Description("The number of blank tiles of the texture.")] int BlankTiles,
    [property: Description("The number of tiles of the texture, on every page: the same as tileCount.")] int Total,
    [property: Description("The number of tiles skipped before this page: the offset that was asked for. 0 with a list of tiles.")] int Offset,
    [property: Description("The tiles that were asked for, in the order asked.")] IReadOnlyList<TileInfo> Tiles,
    [property: Description("The number of tiles after the last answered one, when paging with offset and limit; pass offset plus the listed count to read them. 0 with a list of tiles.")] int Remaining,
    [property: Description("The fingerprint that textures.list answers now, for the texture indexes this answer was read with.")] string Fingerprint);
