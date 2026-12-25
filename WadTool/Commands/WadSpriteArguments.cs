#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.Wad;

namespace WadTool.Commands;

/// <summary>The arguments of <c>sprite.add</c>.</summary>
/// <param name="Id">The sprite sequence of the destination wad.</param>
/// <param name="Paths">The image files.</param>
/// <param name="Fingerprint">The fingerprint of the sprites of the sequence.</param>
/// <param name="Horizontal">The horizontal alignment of the new sprites.</param>
/// <param name="Vertical">The vertical alignment of the new sprites.</param>
/// <param name="Scale">The world units of one pixel of the new sprites.</param>
public sealed record AddSpritesArguments(
    [property: Description("The sprite sequence of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The full paths of the image files (.png, .tga, .bmp and the other formats of the sprite editor), one sprite each, added at the end in this order. An image that cannot be read refuses the whole command.")] IReadOnlyList<string> Paths,
    [property: Description("The fingerprint that sprites.list answered for the sequence. With it the command is refused when the sprites changed since.")] string? Fingerprint = null,
    [property: Description(SpriteAlignmentText.Horizontal + " Left out: center, as the sprite editor adds a sprite.")] WadSprite.HorizontalAlignment? Horizontal = null,
    [property: Description(SpriteAlignmentText.Vertical + " Left out: bottom, as the sprite editor adds a sprite.")] WadSprite.VerticalAlignment? Vertical = null,
    [property: Description(SpriteAlignmentText.Scale + " Left out: 5, as the sprite editor adds a sprite.")] float? Scale = null);

/// <summary>The arguments of <c>sprite.replace</c>.</summary>
/// <param name="Id">The sprite sequence of the destination wad.</param>
/// <param name="Index">The index of the sprite.</param>
/// <param name="Path">The image file.</param>
/// <param name="Fingerprint">The fingerprint of the sprites of the sequence.</param>
/// <param name="Horizontal">The horizontal alignment of the new sprite.</param>
/// <param name="Vertical">The vertical alignment of the new sprite.</param>
/// <param name="Scale">The world units of one pixel of the new sprite.</param>
public sealed record ReplaceSpriteArguments(
    [property: Description("The sprite sequence of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the sprite, as sprites.list gave it.")] int Index,
    [property: Description("The full path of the image file of the new sprite.")] string Path,
    [property: Description("The fingerprint that sprites.list answered for the sequence. With it the command is refused when the sprites changed since, because the index may name another sprite.")] string? Fingerprint = null,
    [property: Description(SpriteAlignmentText.Horizontal + " Left out: center, as the sprite editor replaces a sprite.")] WadSprite.HorizontalAlignment? Horizontal = null,
    [property: Description(SpriteAlignmentText.Vertical + " Left out: bottom, as the sprite editor replaces a sprite.")] WadSprite.VerticalAlignment? Vertical = null,
    [property: Description(SpriteAlignmentText.Scale + " Left out: 5, as the sprite editor replaces a sprite.")] float? Scale = null);

/// <summary>The arguments of <c>sprite.align</c>.</summary>
/// <param name="Id">The sprite sequence of the destination wad.</param>
/// <param name="Indices">The indices of the sprites.</param>
/// <param name="Scale">The world units of one pixel.</param>
/// <param name="Horizontal">The horizontal alignment.</param>
/// <param name="Vertical">The vertical alignment.</param>
/// <param name="Fingerprint">The fingerprint of the sprites of the sequence.</param>
public sealed record AlignSpritesArguments(
    [property: Description("The sprite sequence of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The indices of the sprites to align, as sprites.list gave them.")] IReadOnlyList<int> Indices,
    [property: Description(SpriteAlignmentText.Scale + " The Scale box of the sprite editor starts at 1; a sprite that the editor adds has 5.")] float Scale,
    [property: Description(SpriteAlignmentText.Horizontal + " Left out: center, the first choice of the sprite editor.")] WadSprite.HorizontalAlignment? Horizontal = null,
    [property: Description(SpriteAlignmentText.Vertical + " Left out: bottom, the first choice of the sprite editor.")] WadSprite.VerticalAlignment? Vertical = null,
    [property: Description("The fingerprint that sprites.list answered for the sequence. With it the command is refused when the sprites changed since, because the indices may name other sprites.")] string? Fingerprint = null);

/// <summary>The descriptions of the alignment arguments, which the sprite commands share.</summary>
internal static class SpriteAlignmentText
{
    public const string Horizontal = "Which side of the image sits on the point of the sprite: left (the image extends to the right of the point), center or right.";
    public const string Vertical = "Which edge of the image sits on the point of the sprite: top (the image hangs below the point), center or bottom (it stands on the point).";
    public const string Scale = "The size of one pixel of the image in world units (one sector is 1024 units), from 0.1 to 100, so a 64 pixel image at 5 is 320 units wide.";
}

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
    [property: Description("The fingerprint of the sprites, which the sprite commands take to check that the indices still name the same sprites. It covers the images and their order, not their alignment.")] string Fingerprint,
    [property: Description("The sprites, in the order of their indices.")] IReadOnlyList<SpriteSummary> Sprites) : WadEditAnswer;
