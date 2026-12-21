#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Compilers.Util;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// How an engine lays out its sprite pages, the point where the sprite packing of the compilers differs; <see cref="SpriteAllocator"/> holds what
/// they share. The classic engines read sprites from texture pages of a fixed size, unpadded; TombEngine reads them from one atlas with padding.
/// </summary>
internal abstract class SpritePackingRules
{
    private protected SpritePackingRules() { }

    /// <summary>Gets the largest width and height of a sprite, in pixels; a larger sprite is not packed.</summary>
    public abstract int MaxSpriteSize { get; }

    /// <summary>Packs sprites into pages and says where each one is.</summary>
    /// <param name="sprites">The sprites, by id.</param>
    /// <param name="packingOrder">The ids in the order the sprites are placed.</param>
    /// <param name="placements">Receives where each sprite is placed, by id.</param>
    /// <returns>The pages.</returns>
    public abstract List<ImageC> Pack(IReadOnlyList<SpriteAllocator.TextureView> sprites, int[] packingOrder, SpriteAllocator.Result[] placements);
}
