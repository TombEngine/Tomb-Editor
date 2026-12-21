#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Compilers.Util;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The sprite atlas of TombEngine: one atlas that starts at 256 pixels and grows by 256 on both axes until every sprite fits, each sprite padded with
/// its edge pixels. The padding is fitted to the largest sprite size, but a sprite is always copied at the full padding from the corner of its block,
/// and its whole picture is repeated into the padding.
/// </summary>
/// <param name="maxSpriteSize">The largest width and height of a sprite, in pixels.</param>
/// <param name="padding">The padding around each sprite, in pixels.</param>
internal sealed class TombEngineSpritePackingRules(int maxSpriteSize, int padding) : SpritePackingRules
{
    private const int AtlasStep = 256;

    public override int MaxSpriteSize
        => maxSpriteSize;

    public override List<ImageC> Pack(IReadOnlyList<SpriteAllocator.TextureView> sprites, int[] packingOrder, SpriteAllocator.Result[] placements)
    {
        VectorInt2[] paddedSizes = [.. packingOrder.Select(id => PagePadding.Fit(sprites[id].Area.Size, padding, maxSpriteSize).Around(sprites[id].Area.Size))];
        (VectorInt2 atlasSize, VectorInt2[] packedPositions) = GrowingAtlas.Pack(paddedSizes, new VectorInt2(AtlasStep, AtlasStep), AtlasStep);

        var positions = new VectorInt2[sprites.Count];

        for (int i = 0; i < packingOrder.Length; i++)
            positions[packingOrder[i]] = packedPositions[i];

        ImageC atlas = ImageC.CreateNew(atlasSize.X, atlasSize.Y);

        for (int id = 0; id < sprites.Count; id++)
        {
            SpriteAllocator.TextureView sprite = sprites[id];
            ImageC picture = sprite.Texture.Image;

            atlas.CopyFrom(positions[id].X + padding, positions[id].Y + padding, picture, sprite.Area.X0, sprite.Area.Y0, sprite.Area.Width, sprite.Area.Height);
            placements[id] = new SpriteAllocator.Result { OutputTextureID = 0, Pos = positions[id] };
            EdgePadding.Extend(picture, 0, 0, picture.Width, picture.Height, atlas, positions[id], PagePadding.All(padding), padding);
        }

        return [atlas];
    }
}
