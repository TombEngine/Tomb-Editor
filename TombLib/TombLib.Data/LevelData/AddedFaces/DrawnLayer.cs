#nullable enable

using System;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// The layers in which the 3D view draws the faces of a room, one after the other. Where two faces lie at one place, the one of the later layer is seen, and in one layer the later face.
/// </summary>
public enum DrawnLayer
{
    /// <summary>Faces without a visible texture, which show the grid.</summary>
    Untextured,

    /// <summary>Faces whose texture has only solid pixels.</summary>
    Solid,

    /// <summary>Faces with holes or other pixels that are not solid.</summary>
    SeeThrough,

    /// <summary>Faces that are blended with what is behind them.</summary>
    Blended
}

/// <summary>Finds the layer of a face.</summary>
public static class DrawnLayers
{
    /// <summary>Gets the layer that a face is drawn in.</summary>
    /// <param name="texture">The texture of the face.</param>
    /// <param name="area">The part of the picture that decides whether the face has holes.</param>
    /// <returns>The layer.</returns>
    public static DrawnLayer Of(in TextureArea texture, Rectangle2 area)
    {
        if (texture.TextureIsInvisible)
            return DrawnLayer.Untextured;

        if (texture.BlendMode >= BlendMode.Additive)
            return DrawnLayer.Blended;

        return HasHoles(texture, area) ? DrawnLayer.SeeThrough : DrawnLayer.Solid;
    }

    private static bool HasHoles(in TextureArea texture, Rectangle2 area)
    {
        if (texture.TextureIsUnavailable)
            return false;

        ImageC image = texture.Texture.Image;
        (int left, int right) = GetPixels(area.X0, area.X1, image.Width);
        (int top, int bottom) = GetPixels(area.Y0, area.Y1, image.Height);

        return image.HasAlpha(false, left, top, right - left, bottom - top) != BlendMode.Normal;
    }

    // All pixels that a part touches, and at least one.
    private static (int Start, int End) GetPixels(float start, float end, int size)
    {
        int first = Math.Clamp((int)MathF.Floor(start), 0, size - 1);

        return (first, Math.Clamp((int)MathF.Ceiling(end), first + 1, size));
    }
}
