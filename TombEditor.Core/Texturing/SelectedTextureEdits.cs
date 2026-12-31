using TombLib.Utils;

namespace TombEditor.Texturing;

/// <summary>
/// The edits that the keys and the menu make to the texture that the user paints with (the selected texture): its blend mode, its double-sided flag, a quarter turn and a mirror of its
/// texture coordinates. Each takes the texture by value and returns the edited copy; the caller selects it.
/// </summary>
public static class SelectedTextureEdits
{
    /// <summary>
    /// Gets the blend mode that follows a mode in the cycle of the Switch blending mode key: Normal, Add, Subtract, Exclude, Screen, Lighten and Normal again. A mode outside the cycle stays.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The next mode.</returns>
    public static BlendMode NextBlendMode(BlendMode mode)
        => mode switch
        {
            BlendMode.Normal => BlendMode.Additive,
            BlendMode.Additive => BlendMode.Subtract,
            BlendMode.Subtract => BlendMode.Exclude,
            BlendMode.Exclude => BlendMode.Screen,
            BlendMode.Screen => BlendMode.Lighten,
            BlendMode.Lighten => BlendMode.Normal,
            _ => mode
        };

    /// <summary>Sets the blend mode of a texture.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="mode">The mode.</param>
    /// <returns>The texture with the mode.</returns>
    public static TextureArea WithBlendMode(TextureArea texture, BlendMode mode)
    {
        texture.BlendMode = mode;

        return texture;
    }

    /// <summary>Turns the double-sided flag of a texture on or off.</summary>
    /// <param name="texture">The texture.</param>
    /// <returns>The texture with the other value of the flag.</returns>
    public static TextureArea ToggleDoubleSided(TextureArea texture)
    {
        texture.DoubleSided = !texture.DoubleSided;

        return texture;
    }

    /// <summary>Turns the texture coordinates by one corner, a triangle within its triangle.</summary>
    /// <param name="texture">The texture.</param>
    /// <returns>The turned texture.</returns>
    public static TextureArea Rotate(TextureArea texture)
    {
        texture.Rotate(1, texture.TextureIsTriangle);

        return texture;
    }

    /// <summary>Mirrors the texture coordinates: the first corner trades places with the fourth and the second with the third.</summary>
    /// <param name="texture">The texture.</param>
    /// <returns>The mirrored texture.</returns>
    public static TextureArea Mirror(TextureArea texture)
    {
        Swap.Do(ref texture.TexCoord0, ref texture.TexCoord3);
        Swap.Do(ref texture.TexCoord1, ref texture.TexCoord2);

        return texture;
    }
}
