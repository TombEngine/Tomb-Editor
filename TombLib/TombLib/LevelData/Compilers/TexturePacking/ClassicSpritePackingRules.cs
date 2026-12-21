#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Compilers.Util;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The sprite pages of the classic engines: square texture pages of a fixed size, each sprite unpadded on the first page where it fits.
/// </summary>
/// <param name="pageSize">The edge of a page, in pixels.</param>
internal sealed class ClassicSpritePackingRules(int pageSize = 256) : SpritePackingRules
{
    public override int MaxSpriteSize
        => pageSize;

    public override List<ImageC> Pack(IReadOnlyList<SpriteAllocator.TextureView> sprites, int[] packingOrder, SpriteAllocator.Result[] placements)
    {
        var pages = new List<ImageC>();
        var packer = new PagePacker(new VectorInt2(pageSize));

        foreach (int id in packingOrder)
        {
            SpriteAllocator.TextureView sprite = sprites[id];
            (int page, VectorInt2 position) = packer.Add(sprite.Area.Size);

            if (page == pages.Count)
                pages.Add(ImageC.CreateNew(pageSize, pageSize));

            pages[page].CopyFrom(position.X, position.Y, sprite.Texture.Image, sprite.Area.X0, sprite.Area.Y0, sprite.Area.Width, sprite.Area.Height);
            placements[id] = new SpriteAllocator.Result { OutputTextureID = (ushort)page, Pos = position };
        }

        return pages;
    }
}
