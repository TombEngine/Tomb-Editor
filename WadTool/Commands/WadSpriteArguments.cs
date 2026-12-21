#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace WadTool.Commands;

/// <summary>The arguments of <c>sprite.add</c>.</summary>
/// <param name="Id">The sprite sequence of the destination wad.</param>
/// <param name="Paths">The image files.</param>
/// <param name="Fingerprint">The fingerprint of the sprites of the sequence.</param>
public sealed record AddSpritesArguments(
    [property: Description("The sprite sequence of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The full paths of the image files (.png, .tga, .bmp and the other formats of the sprite editor), one sprite each, added at the end in this order. Each sprite is aligned to the center and the bottom at the default scale, as the sprite editor adds it. An image that cannot be read refuses the whole command.")] IReadOnlyList<string> Paths,
    [property: Description("The fingerprint that sprites.list answered for the sequence. With it the command is refused when the sprites changed since.")] string? Fingerprint = null);

/// <summary>The arguments of <c>sprite.replace</c>.</summary>
/// <param name="Id">The sprite sequence of the destination wad.</param>
/// <param name="Index">The index of the sprite.</param>
/// <param name="Path">The image file.</param>
/// <param name="Fingerprint">The fingerprint of the sprites of the sequence.</param>
public sealed record ReplaceSpriteArguments(
    [property: Description("The sprite sequence of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the sprite, as sprites.list gave it.")] int Index,
    [property: Description("The full path of the image file of the new sprite; it is aligned to the center and the bottom at the default scale, as the sprite editor replaces one.")] string Path,
    [property: Description("The fingerprint that sprites.list answered for the sequence. With it the command is refused when the sprites changed since, because the index may name another sprite.")] string? Fingerprint = null);

/// <summary>The arguments of <c>sprite.remove</c>.</summary>
/// <param name="Id">The sprite sequence of the destination wad.</param>
/// <param name="Indices">The indices of the sprites.</param>
/// <param name="Fingerprint">The fingerprint of the sprites of the sequence.</param>
public sealed record RemoveSpritesArguments(
    [property: Description("The sprite sequence of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The indices of the sprites to remove, as sprites.list gave them; the sprites after them move down.")] IReadOnlyList<int> Indices,
    [property: Description("The fingerprint that sprites.list answered for the sequence. With it the command is refused when the sprites changed since, because the indices may name other sprites.")] string? Fingerprint = null);

/// <summary>What <c>sprites.list</c> and the sprite commands answer.</summary>
/// <param name="Area">The wad of the sequence.</param>
/// <param name="Id">The sequence.</param>
/// <param name="Fingerprint">The fingerprint of the sprites.</param>
/// <param name="Sprites">The sprites.</param>
public sealed record SpriteList(
    [property: Description("The wad of the sequence: destination or source.")] string Area,
    [property: Description("The sprite sequence.")] WadObjectIdArgument Id,
    [property: Description("The fingerprint of the sprites, which the sprite commands take to check that the indices still name the same sprites.")] string Fingerprint,
    [property: Description("The sprites, in the order of their indices.")] IReadOnlyList<SpriteSummary> Sprites);
