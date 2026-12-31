#nullable enable

using System;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>Makes the sprites that the sprite editor adds to a sprite sequence.</summary>
internal static class WadSpriteEdits
{
    /// <summary>Makes a sprite of an image file as the sprite editor adds or replaces one, with black under its transparent pixels.</summary>
    /// <param name="path">The image file.</param>
    /// <param name="alignment">The alignment of the sprite; the editor gives <see cref="SpriteAlignment.New"/>.</param>
    /// <returns>The sprite.</returns>
    /// <exception cref="Exception">The file could not be read as an image (the exception of <see cref="ImageC.FromFile"/>).</exception>
    public static WadSprite Load(string path, SpriteAlignment alignment)
        => Create(ImageC.FromFile(path), alignment);

    /// <summary>Makes a sprite of an image, with black under its transparent pixels.</summary>
    /// <param name="image">The image, which belongs to the sprite from now on.</param>
    /// <param name="alignment">The alignment of the sprite.</param>
    /// <returns>The sprite.</returns>
    public static WadSprite Create(ImageC image, SpriteAlignment alignment)
    {
        var sprite = new WadSprite { Texture = new WadTexture(image) };

        alignment.Apply(ref sprite);
        sprite.Texture.Image.SetColorDataForTransparentPixels(new ColorC(0, 0, 0));

        return sprite;
    }
}
