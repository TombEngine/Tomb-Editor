#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace TombEditor.Commands.Texturing;

/// <summary>The arguments of <c>textures.preview</c>.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Tile">The index of a tile.</param>
/// <param name="TileSize">The edge of a tile, in pixels.</param>
/// <param name="Area">A rectangle of the texture, in pixels.</param>
/// <param name="Size">The longer edge of the picture, in pixels.</param>
public sealed record TexturePreviewArguments(
    [property: Description("The index of the level texture, as textures.list gives it.")] int Texture,
    [property: Description("The tile to show: tiles are squares of tileSize pixels numbered row by row from the top left, as textures.sheet shows them. Give tile or area, not both.")] int? Tile = null,
    [property: Description("The edge of a tile in pixels, for tile: 64 by default, from 8 to 1024.")] int TileSize = 64,
    [property: Description("A rectangle of the texture in pixels instead of a tile, for example the area of a face from sectors.get: x0 and y0 are the left and top edges, x1 and y1 the right and bottom edges; partial pixels are widened to whole ones.")] TextureRect? Area = null,
    [property: Description("The longer edge of the picture in pixels, from 16 to 512; 256 by default. The pixels are enlarged without smoothing.")] int Size = 256);

/// <summary>What <c>textures.preview</c> answers, besides the picture.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Name">The name of the texture.</param>
/// <param name="Tile">The index of the tile.</param>
/// <param name="Area">The rectangle that the picture shows.</param>
/// <param name="Width">The width of the picture.</param>
/// <param name="Height">The height of the picture.</param>
/// <param name="Blank">Whether the area has one color.</param>
/// <param name="Image">The name of the attached picture.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record TexturePreviewResult(
    [property: Description("The index of the level texture.")] int Texture,
    [property: Description("The name of the texture: its file name without the extension.")] string Name,
    [property: Description("The index of the tile that was asked for, or null for an area.")] int? Tile,
    [property: Description("The rectangle of the texture that the picture shows, in pixels.")] TextureRect Area,
    [property: Description("The width of the picture, in pixels.")] int Width,
    [property: Description("The height of the picture, in pixels.")] int Height,
    [property: Description("Whether every pixel of the area has the same color, so it shows nothing (an empty or a fully transparent part of the texture).")] bool Blank,
    [property: Description("The name of the PNG picture attached to this answer. Transparent pixels are drawn over a gray checkerboard.")] string Image,
    [property: Description("The fingerprint that textures.list answers now, for the texture indexes this answer was read with; pass it to textures.remove or an animatedSets command, which refuse when the textures changed since.")] string Fingerprint);

/// <summary>The arguments of <c>textures.sheet</c>.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="TileSize">The edge of a tile, in pixels.</param>
/// <param name="Page">The page of the contact sheet.</param>
/// <param name="CellSize">The edge of a tile on the sheet, in pixels.</param>
public sealed record TextureSheetArguments(
    [property: Description("The index of the level texture, as textures.list gives it.")] int Texture,
    [property: Description("The edge of a tile in pixels: 64 by default (the tile of the classic texture pages), from 8 to 1024. Use 128 or 256 for textures made of larger tiles.")] int TileSize = 64,
    [property: Description("The page of the sheet, from 0. A page shows at most 64 tiles (8 columns, 16 rows) in the layout they have in the texture; the answer says how many pages there are.")] int Page = 0,
    [property: Description("The edge of a tile on the sheet in pixels, from 16 to 128; 64 by default. Smaller cells fit the sheet in less space, larger ones show more detail.")] int CellSize = 64);

/// <summary>A tile on a contact sheet.</summary>
/// <param name="Index">The index of the tile.</param>
/// <param name="Column">The column on the sheet.</param>
/// <param name="Row">The row on the sheet.</param>
/// <param name="Area">The rectangle of the tile in the texture.</param>
/// <param name="Blank">Whether the tile has one color.</param>
public sealed record SheetTileInfo(
    [property: Description("The index of the tile, the number written above it on the sheet: pass it as tile to textures.apply, textures.preview or an animated frame, with the same tileSize.")] int Index,
    [property: Description("The column of the tile on the sheet, from 0 at the left.")] int Column,
    [property: Description("The row of the tile on the sheet, from 0 at the top.")] int Row,
    [property: Description("The rectangle of the tile in the texture, in pixels.")] TextureRect Area,
    [property: Description("Whether every pixel of the tile has the same color, so it shows nothing (an empty or a fully transparent tile).")] bool Blank);

/// <summary>What <c>textures.sheet</c> answers, besides the picture.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Name">The name of the texture.</param>
/// <param name="TileSize">The edge of a tile.</param>
/// <param name="TextureColumns">The tiles in a row of the texture.</param>
/// <param name="TextureRows">The tiles in a column of the texture.</param>
/// <param name="Page">The page.</param>
/// <param name="PageCount">The number of pages.</param>
/// <param name="Columns">The columns of tiles on the page.</param>
/// <param name="Rows">The rows of tiles on the page.</param>
/// <param name="Tiles">The tiles on the page.</param>
/// <param name="Image">The name of the attached picture.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record TextureSheetResult(
    [property: Description("The index of the level texture.")] int Texture,
    [property: Description("The name of the texture: its file name without the extension.")] string Name,
    [property: Description("The edge of a tile, in pixels.")] int TileSize,
    [property: Description("The number of whole tiles in a row of the texture; a strip at the right edge that is narrower than a tile has no tile.")] int TextureColumns,
    [property: Description("The number of whole tiles in a column of the texture.")] int TextureRows,
    [property: Description("The page that the picture shows, from 0.")] int Page,
    [property: Description("The number of pages of the sheet; ask for the next page to see more tiles.")] int PageCount,
    [property: Description("The number of columns of tiles on this page.")] int Columns,
    [property: Description("The number of rows of tiles on this page.")] int Rows,
    [property: Description("The tiles on this page, row by row.")] IReadOnlyList<SheetTileInfo> Tiles,
    [property: Description("The name of the PNG picture attached to this answer: the tiles in the layout they have in the texture, each with its index written above it in white on dark gray. Transparent pixels are drawn over a gray checkerboard.")] string Image,
    [property: Description("The fingerprint that textures.list answers now, for the texture indexes this answer was read with; pass it to textures.remove or an animatedSets command, which refuse when the textures changed since.")] string Fingerprint);

/// <summary>A query answer together with the picture that goes with it.</summary>
/// <typeparam name="TResult">The answer.</typeparam>
/// <param name="Result">The answer.</param>
/// <param name="Name">The name of the picture.</param>
/// <param name="Png">The picture, as a PNG file.</param>
public sealed record TexturePicture<TResult>(TResult Result, string Name, ReadOnlyMemory<byte> Png);
