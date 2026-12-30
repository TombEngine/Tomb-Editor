using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// What the user has picked for the next work in the open level: the texture to paint with, and the items to place. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>The events are raised on the UI thread, shortly after the change. Several changes in a row can be one notice, and another level brings its own picks.</remarks>
public interface ILevelPicks
{
    /// <summary>Raised after another texture was picked.</summary>
    event Func<LevelPicksNotice, Task> TextureChanged;

    /// <summary>Raised after other items were picked.</summary>
    event Func<LevelPicksNotice, Task> ItemsChanged;

    /// <summary>Gets the picked texture, or <see langword="null"/> for none.</summary>
    PickedTexture? Texture { get; }

    /// <summary>Gets the items that are picked in the browsers, or none.</summary>
    IReadOnlyList<PickedItem> Items { get; }

    /// <summary>
    /// Picks a texture, as if the user had marked it in the texture panel. The level does not change.
    /// </summary>
    /// <param name="texture">The texture, or <see langword="null"/> for none.</param>
    /// <exception cref="ArgumentException">The level does not use the file, or the file could not be loaded, or no such blend mode exists.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    void PickTexture(PickedTexture? texture);

    /// <summary>
    /// Picks items, as if the user had chosen them in the browsers. The level does not change.
    /// </summary>
    /// <param name="items">The items, or an empty list for none.</param>
    /// <exception cref="ArgumentException">No wad of the level has one of the objects, or the level does not use the file of a geometry.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    void PickItems(IReadOnlyList<PickedItem> items);
}

/// <summary>
/// Tells that the user picked something else. The picks have it by then.
/// </summary>
public sealed record LevelPicksNotice;

/// <summary>
/// A part of a texture file, as faces get it.
/// </summary>
/// <param name="File">
/// The full path of the file, or <see langword="null"/> for the texture that makes a face invisible, whose other values count for nothing. A later version can have textures that are no file here, so an extension that reads
/// the file itself allows for one that is not there.
/// </param>
public sealed record PickedTexture(string? File)
{
    /// <summary>Gets the first corner in pixels. The corners go around the part.</summary>
    public Vector2 Corner1 { get; init; }

    /// <summary>Gets the second corner in pixels.</summary>
    public Vector2 Corner2 { get; init; }

    /// <summary>Gets the third corner in pixels.</summary>
    public Vector2 Corner3 { get; init; }

    /// <summary>Gets the fourth corner in pixels. A triangle has the third one here again.</summary>
    public Vector2 Corner4 { get; init; }

    /// <summary>Gets the name of the blend mode, such as <c>Normal</c>, <c>AlphaTest</c>, <c>Additive</c> or <c>AlphaBlend</c>.</summary>
    public string Blend { get; init; } = "Normal";

    /// <summary>Gets whether a face shows the texture on its back too.</summary>
    public bool IsDoubleSided { get; init; }

    /// <summary>
    /// Makes an upright texture from a rectangle of a file, with its corners in the order in which the texture panel has them: bottom left, top left, top right and bottom right.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="x">The left edge in pixels.</param>
    /// <param name="y">The top edge in pixels.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The texture.</returns>
    public static PickedTexture FromRectangle(string file, float x, float y, float width, float height) => new(file)
    {
        Corner1 = new Vector2(x, y + height),
        Corner2 = new Vector2(x, y),
        Corner3 = new Vector2(x + width, y),
        Corner4 = new Vector2(x + width, y + height)
    };
}

/// <summary>
/// An item to place: an object of a wad, or an imported geometry.
/// </summary>
public sealed record PickedItem
{
    /// <summary>Gets the slot of the object, or <see langword="null"/> for an imported geometry.</summary>
    public WadSlot? Slot { get; init; }

    /// <summary>Gets the full path of the file of an imported geometry, or <see langword="null"/> for an object of a wad.</summary>
    public string? GeometryFile { get; init; }

    /// <summary>
    /// Gets the name of the item, which counts for a pick only when a level uses the same file for several imported geometries.
    /// </summary>
    public string Name { get; init; } = string.Empty;
}
