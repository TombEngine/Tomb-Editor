#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Util;

/// <summary>The texture pages of one group of areas in a classic level, such as those of the rooms.</summary>
internal sealed class ClassicTexturePages
{
    private const int PageSize = 256;

    private readonly int _borderSize;
    private readonly CustomBumpMaps _customBumpMaps;

    private ClassicTexturePages(int count, ImageC image, int borderSize, CustomBumpMaps customBumpMaps)
    {
        Count = count;
        Image = image;
        _borderSize = borderSize;
        _customBumpMaps = customBumpMaps;
    }

    /// <summary>Gets the number of pages, without those of the bump maps.</summary>
    public int Count { get; }

    /// <summary>Gets the picture of all pages, one below the other. The pages with the bump maps follow in the same order.</summary>
    public ImageC Image { get; }

    /// <summary>Gives each area a place on a page and draws its picture there with a border around it.</summary>
    /// <param name="areas">The areas in the order in which they take their places.</param>
    /// <param name="maxTileSize">The largest side of an area with its border, in pixels.</param>
    /// <param name="borderSize">The size of the border, in pixels.</param>
    /// <param name="hasBumpMaps">Whether each page gets a second one with the bump maps.</param>
    /// <param name="settings">The settings of the level, for the paths of the bump maps.</param>
    /// <param name="reporter">Takes the warnings about bump maps.</param>
    public static ClassicTexturePages Build(IReadOnlyList<ParentTextureArea> areas, int maxTileSize, int borderSize, bool hasBumpMaps, LevelSettings settings, IProgressReporter reporter)
    {
        var packer = new PagePacker(new VectorInt2(PageSize, PageSize));

        foreach (ParentTextureArea area in areas)
        {
            area.Padding = PagePadding.Fit(area.Size, borderSize, maxTileSize, area.TopmostAndUnpadded || borderSize == 0);
            (area.Page, area.PositionInPage) = packer.Add(area.Padding.Around(area.Size));
        }

        ImageC image = ImageC.CreateNew(PageSize, packer.PageCount * PageSize * (hasBumpMaps ? 2 : 1));
        var pages = new ClassicTexturePages(packer.PageCount, image, borderSize, new CustomBumpMaps(settings, reporter));

        foreach (ParentTextureArea area in areas)
        {
            pages.DrawPicture(area);

            if (area.Texture is LevelTexture texture)
                pages.DrawBumpMap(area, texture);
        }

        return pages;
    }

    private void DrawPicture(ParentTextureArea area)
    {
        ImageC source = area.Texture.Image;
        var sourcePosition = new VectorInt2((int)area.Area.X0, (int)area.Area.Y0);

        if (area.IsScrolled)
        {
            source = ScrollingPicture.Repeat(source, sourcePosition, area.Size);
            sourcePosition = VectorInt2.Zero;
        }

        Copy(source, sourcePosition, area, 0);
        DrawBorder(source, sourcePosition, area, 0);
    }

    // Where the group has no pages for the bump maps, they lie outside of the picture and are not drawn.
    private void DrawBumpMap(ParentTextureArea area, LevelTexture texture)
    {
        if (!string.IsNullOrEmpty(texture.BumpPath))
        {
            Copy(_customBumpMaps.Get(texture), new VectorInt2((int)area.Area.X0, (int)area.Area.Y0), area, Count);
        }
        else
        {
            (int weight, int size) = texture.GetBumpMappingLevelFromTexCoord(area.Area.GetMid()) switch
            {
                BumpMappingLevel.Level1 => (-2, 2),
                BumpMappingLevel.Level2 => (-2, 3),
                BumpMappingLevel.Level3 => (-1, 2),
                _ => (0, 0)
            };

            if (size == 0)
                return;

            VectorInt2 picture = GetPosition(area, 0);
            ImageC bumpMap = ImageC.CreateNew(area.Size.X, area.Size.Y);

            bumpMap.CopyFrom(0, 0, Image, picture.X, picture.Y, area.Size.X, area.Size.Y);
            bumpMap.Emboss(0, 0, bumpMap.Width, bumpMap.Height, weight, size);
            Copy(bumpMap, VectorInt2.Zero, area, Count);
        }

        DrawBorder(Image, GetPosition(area, Count), area, Count);
    }

    // Copies a picture to the place of an area, on its page or as many pages further on as the offset says.
    private void Copy(ImageC source, VectorInt2 sourcePosition, ParentTextureArea area, int pageOffset)
    {
        VectorInt2 position = GetPosition(area, pageOffset);
        Image.CopyFrom(position.X, position.Y, source, sourcePosition.X, sourcePosition.Y, area.Size.X, area.Size.Y);
    }

    // Repeats the edges of a picture around the place of an area.
    private void DrawBorder(ImageC source, VectorInt2 sourcePosition, ParentTextureArea area, int pageOffset)
    {
        var block = new VectorInt2(area.PositionInPage.X, (area.Page + pageOffset) * PageSize + area.PositionInPage.Y);
        EdgePadding.Extend(source, sourcePosition.X, sourcePosition.Y, area.Size.X, area.Size.Y, Image, block, area.Padding, _borderSize);
    }

    private static VectorInt2 GetPosition(ParentTextureArea area, int pageOffset)
        => new(area.PicturePosition.X, (area.Page + pageOffset) * PageSize + area.PicturePosition.Y);
}
