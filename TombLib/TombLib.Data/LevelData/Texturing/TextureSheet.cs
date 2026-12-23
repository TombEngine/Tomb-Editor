#nullable enable

using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// A contact sheet of a texture: one page of its tiles drawn side by side in the layout they have in the texture, each with its index written above it.
/// </summary>
/// <param name="Image">The picture of the page.</param>
/// <param name="Page">The page, from 0.</param>
/// <param name="PageCount">The number of pages that the tiles of the texture fill.</param>
/// <param name="Columns">The number of columns of tiles on the page.</param>
/// <param name="Rows">The number of rows of tiles on the page.</param>
/// <param name="Tiles">The tiles on the page, row by row.</param>
public sealed record TextureSheet(ImageC Image, int Page, int PageCount, int Columns, int Rows, IReadOnlyList<TextureSheetTile> Tiles);

/// <summary>A tile on a contact sheet.</summary>
/// <param name="Index">The index of the tile in its texture (<see cref="TextureTileGrid"/>).</param>
/// <param name="Column">The column of the tile on the sheet, from 0 at the left.</param>
/// <param name="Row">The row of the tile on the sheet, from 0 at the top.</param>
/// <param name="Pixels">The pixels of the tile in its texture.</param>
/// <param name="Blank">Whether every pixel of the tile has the same color, so it shows nothing (an empty or a fully transparent tile).</param>
public sealed record TextureSheetTile(int Index, int Column, int Row, RectangleInt2 Pixels, bool Blank);
