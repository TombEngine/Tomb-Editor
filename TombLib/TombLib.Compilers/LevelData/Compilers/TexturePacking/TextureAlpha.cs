#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Gives the opaque texture areas of a parent area the blend mode its pixels need. The whole parent area is scanned once, so a child whose own pixels
/// are opaque still gets alpha testing when another part of its parent has transparent pixels.
/// </summary>
internal static class TextureAlpha
{
    /// <summary>Sets the blend mode of the opaque children of each parent area to the one its pixels need, when that is not the normal one.</summary>
    /// <param name="areas">The parent areas.</param>
    /// <param name="hasAlphaBlending">Whether a texture can be half transparent in the engine (<see cref="TextureRules.HasAlphaBlending"/>).</param>
    public static void Resolve(IReadOnlyList<ParentTextureArea> areas, bool hasAlphaBlending)
        => Parallel.For(0, areas.Count, i => Resolve(areas[i], hasAlphaBlending));

    private static void Resolve(ParentTextureArea parent, bool hasAlphaBlending)
    {
        ChildTextureArea[] opaqueChildren = [.. parent.Children.Where(static child => child.BlendMode < BlendMode.Additive)];

        if (opaqueChildren.Length == 0)
            return;

        BlendMode realBlendMode = parent.Texture.Image.HasAlpha(hasAlphaBlending, (int)parent.Area.X0, (int)parent.Area.Y0, parent.Size.X, parent.Size.Y);

        if (realBlendMode == BlendMode.Normal)
            return;

        foreach (ChildTextureArea child in opaqueChildren)
            child.BlendMode = realBlendMode;
    }
}
