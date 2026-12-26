#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.Texturing;

namespace TombEditor.Commands.TexturingAssistant;

/// <summary>The arguments of <c>textures.tiles</c>.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="TileSize">The edge of a tile, in pixels, or <see langword="null"/> to find it.</param>
/// <param name="Tiles">The tiles to answer.</param>
/// <param name="Offset">How many tiles to skip when no list is given.</param>
/// <param name="Limit">The most tiles to answer when no list is given.</param>
/// <param name="Joins">Whether to answer the joins with the other tiles.</param>
/// <param name="MaxJoins">The most joins with other tiles to answer per tile.</param>
public sealed record TextureTilesArguments(
    [property: Description("The index of the level texture, as textures.list gives it.")] int Texture,
    [property: Description("The edge of a tile in pixels, from 8 to 1024. Leave it out to find it in the picture: the lines between unrelated tiles change color much more than the inside of the tiles, which finds 64, 128 and odd sizes such as 48; the answer says how the size was found.")] int? TileSize = null,
    [property: Description("The tiles to answer, at most 64, by the indexes that textures.sheet writes on them. Leave it out to page through the tiles with offset and limit.")] IReadOnlyList<int>? Tiles = null,
    [property: Description("How many tiles to skip when tiles is left out, from 0: the index of the first tile to answer. For the next page, pass the offset of the previous answer plus the number of its tiles.")] int Offset = 0,
    [property: Description("The most tiles to answer when tiles is left out, from 1 to 64; 16 by default.")] int Limit = TexturingAssistantServices.DefaultTiles,
    [property: Description("Whether to answer, for each tile, the other tiles that join it seamlessly (true by default). Reading the joins compares the tile with every other tile of the texture in all eight orientations; the result is kept until the texture is reloaded.")] bool Joins = true,
    [property: Description("The most joins with other tiles to answer per tile, the best first, from 1 to 32; 8 by default.")] int MaxJoins = 8);

/// <summary>The arguments of <c>textures.check</c>.</summary>
/// <param name="Rooms">The slots of the rooms to check.</param>
/// <param name="Area">The sectors to check, with one room.</param>
/// <param name="Kinds">What to look for.</param>
/// <param name="StretchRatio">How stretched a face must be to be found.</param>
/// <param name="ScaleRatio">How much larger or smaller a texture must be to be found.</param>
/// <param name="Offset">How many findings to skip.</param>
/// <param name="Limit">The most findings to answer.</param>
/// <param name="Room">The slot of the one room to check, instead of the list.</param>
public sealed record TextureCheckArguments(
    [property: Description("The slots of the rooms to check; every room of the level when left out. One check takes at most 16000 textured faces: a larger level is refused with the first rooms that fit, so check it in groups of rooms. Edges between two checked rooms are checked too (through portals); edges to a room that is not checked are left out. A room and its flip room are never compared.")] IReadOnlyList<int>? Rooms = null,
    [property: Description("The sectors to check, in the coordinates of the room, with room (or rooms with exactly one room); the whole room when left out.")] SectorRect? Area = null,
    [property: Description("What to look for, all of them when left out: stretched (a face squeezes its texture: one direction shows many more pixels per world unit than the other), scale (a face shows its texture much larger or smaller than most faces with the same texture), turned (a texture breaks at an edge and runs on when the texture of one face is turned or mirrored) and misaligned (a texture breaks at an edge and runs on when one face shows it shifted to continue its neighbor).")] IReadOnlyList<TextureFindingKind>? Kinds = null,
    [property: Description("How many times denser one direction of a face must show its texture than the other to count as stretched, from 1.1 to 100; 1.5 by default.")] float StretchRatio = 1.5f,
    [property: Description("How many times larger or smaller than the middle value of the faces with the same texture a face must show it to count, from 1.1 to 100; 2 by default. Needs at least 4 checked faces with that texture.")] float ScaleRatio = 2.0f,
    [property: Description("How many findings to skip, from 0; the findings are in the order of the rooms, then the sectors and faces, with the floors and ceilings that only their slope stretches at the end. For the next page, pass the offset of the previous answer plus the number of its findings.")] int Offset = 0,
    [property: Description("The most findings to answer, from 1 to 100; 32 by default.")] int Limit = TexturingAssistantServices.DefaultFindings,
    [property: Description("The slot of the one room to check; the same as rooms with one slot. Give room or rooms, not both.")] int? Room = null);
