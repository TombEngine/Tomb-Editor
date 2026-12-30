#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.Extensions.GameData;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Makes the sprites of extensions as the sprite editor does.
/// </summary>
internal static class SpriteChanges
{
    /// <summary>Makes sprites.</summary>
    /// <param name="images">The pictures and their places.</param>
    /// <param name="old">The sprites of the sequence before, whose textures are kept where the picture is the same.</param>
    /// <returns>The sprites.</returns>
    /// <exception cref="UnfitValueException">An edge is too far away.</exception>
    public static IReadOnlyList<WadSprite> Create(IReadOnlyList<SpriteImage> images, IReadOnlyList<WadSprite> old)
    {
        Dictionary<Hash, WadTexture> known = old.Select(static sprite => sprite.Texture).DistinctBy(static texture => texture.Hash).ToDictionary(static texture => texture.Hash);

        return [.. images.Select(image => Create(image, known))];
    }

    private static WadSprite Create(SpriteImage image, Dictionary<Hash, WadTexture> known)
    {
        WadSprite sprite = WadSpriteEdits.Create(WadMeshWriter.CreateImage(image.Picture), SpriteAlignment.New);

        if (known.TryGetValue(sprite.Texture.Hash, out WadTexture? texture))
            sprite.Texture = texture;

        if (image.Edges is { } edges)
            sprite.Alignment = new RectangleInt2(Require(edges.Left, nameof(edges.Left)), Require(edges.Top, nameof(edges.Top)), Require(edges.Right, nameof(edges.Right)), Require(edges.Bottom, nameof(edges.Bottom)));

        return sprite;
    }

    private static int Require(int edge, string name)
        => WadValues.Require(edge, short.MinValue, short.MaxValue, name);
}
