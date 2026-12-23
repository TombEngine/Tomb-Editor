#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Gives the opaque texture areas of a parent area the blend mode its pixels need. The whole parent area is scanned once, so a child whose own pixels
/// are opaque still gets alpha testing when another part of its parent has transparent pixels.
/// </summary>
internal static class TextureAlpha
{
    /// <summary>Sets the blend mode of the opaque children of a parent area to the one its pixels need, when that is not the normal one.</summary>
    /// <param name="texture">The texture of the parent area.</param>
    /// <param name="area">The parent area in the texture.</param>
    /// <param name="children">The children of the parent area.</param>
    /// <param name="hasAlphaBlending">Whether a texture can be half transparent in the engine (<see cref="TextureRules.HasAlphaBlending"/>).</param>
    public static void Resolve(Texture texture, Rectangle2 area, IEnumerable<ChildTextureArea> children, bool hasAlphaBlending)
    {
        var opaqueChildren = children.Where(child => child.BlendMode < BlendMode.Additive);

        if (!opaqueChildren.Any())
            return;

        BlendMode realBlendMode = texture.Image.HasAlpha(hasAlphaBlending, (int)area.X0, (int)area.Y0, (int)area.Width, (int)area.Height);

        if (realBlendMode == BlendMode.Normal)
            return;

        foreach (ChildTextureArea child in opaqueChildren)
            child.BlendMode = realBlendMode;
    }
}
