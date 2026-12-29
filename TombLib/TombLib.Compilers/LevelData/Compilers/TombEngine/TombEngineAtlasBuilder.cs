#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TombEngine;

/// <summary>Gives texture areas a place on the atlases of a TombEngine level and draws them there: the colors, and the maps of their materials on pictures of the same size.</summary>
internal sealed class TombEngineAtlasBuilder
{
    // The first atlas that is tried for an animation, and by how much it grows, in pixels.
    private const int AnimationAtlasStep = 256;

    private static readonly ColorC s_flatNormal = new(128, 128, 255);

    // No occlusion, fully rough and not specular.
    private static readonly ColorC s_plainSurface = new(255, 255, 0);

    private readonly TombEngineMaterials _materials;
    private readonly IProgressReporter _reporter;
    private readonly int _borderSize;
    private readonly Dictionary<Texture, TombEngineMaterialMaps> _maps = [];

    private TombEngineAtlasBuilder(TombEngineMaterials materials, IProgressReporter reporter, int borderSize)
    {
        _materials = materials;
        _reporter = reporter;
        _borderSize = borderSize;
    }

    /// <summary>Puts areas onto as many atlases of one size as they need.</summary>
    /// <param name="areas">The areas in the order in which they take their places.</param>
    /// <param name="atlasSize">The width and height of an atlas, in pixels.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="materials">Gives the maps of the materials.</param>
    /// <param name="reporter">Takes the warnings about the maps of materials.</param>
    public static List<TombEngineAtlas> BuildAtlases(IReadOnlyList<ParentTextureArea> areas, int atlasSize, LevelSettings settings, TombEngineMaterials materials, IProgressReporter reporter)
    {
        var size = new VectorInt2(atlasSize, atlasSize);
        var packer = new PagePacker(size);
        int borderSize = GetBorderSize(settings);

        foreach (ParentTextureArea area in areas)
        {
            area.Padding = PagePadding.Fit(area.Size, borderSize, atlasSize);
            (area.Page, area.PositionInPage) = packer.Add(area.Padding.Around(area.Size));
        }

        return new TombEngineAtlasBuilder(materials, reporter, borderSize).Draw(areas, packer.PageCount, size);
    }

    /// <summary>Puts the frames of an animation onto an atlas of their own, which starts small and grows until they fit.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="maxTileSize">The largest side of a frame with its border, in pixels.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="materials">Gives the maps of the materials.</param>
    /// <param name="reporter">Takes the warnings about the maps of materials.</param>
    public static TombEngineAtlas BuildAnimationAtlas(TextureAnimation animation, int maxTileSize, LevelSettings settings, TombEngineMaterials materials, IProgressReporter reporter)
    {
        // The engine scrolls over the whole atlas, so a border would show.
        bool fillsAtlas = animation.Origin.AnimationType == AnimatedTextureAnimationType.UVRotate;

        IReadOnlyList<ParentTextureArea> areas = animation.Areas.Parents;
        int borderSize = fillsAtlas ? 0 : GetBorderSize(settings);

        foreach (ParentTextureArea area in areas)
            area.Padding = PagePadding.Fit(area.Size, borderSize, maxTileSize);

        VectorInt2 startSize = fillsAtlas ? areas[0].Size : new VectorInt2(AnimationAtlasStep, AnimationAtlasStep);
        (VectorInt2 size, VectorInt2[] positions) = GrowingAtlas.Pack([.. areas.Select(static area => area.Padding.Around(area.Size))], startSize, AnimationAtlasStep);

        for (int i = 0; i < areas.Count; i++)
            areas[i].PositionInPage = positions[i];

        // In a level without borders, the frames have one pixel of room around them too, but it stays empty.
        var builder = new TombEngineAtlasBuilder(materials, reporter, fillsAtlas ? 0 : settings.TexturePadding);

        return builder.Draw(areas, 1, size)[0];
    }

    private static int GetBorderSize(LevelSettings settings)
        => settings.TexturePadding == 0 ? 1 : settings.TexturePadding;

    private List<TombEngineAtlas> Draw(IReadOnlyList<ParentTextureArea> areas, int count, VectorInt2 size)
    {
        List<TombEngineAtlas> atlases = [.. Enumerable.Range(0, count).Select(_ => new TombEngineAtlas { ColorMap = ImageC.CreateNew(size.X, size.Y) })];

        foreach (ParentTextureArea area in areas)
        {
            TombEngineAtlas atlas = atlases[area.Page];

            CopyArea(area.Texture.Image, atlas.ColorMap, area);
            EdgePadding.Extend(area.Texture.Image, (int)area.Area.X0, (int)area.Area.Y0, area.Size.X, area.Size.Y, atlas.ColorMap, area.PositionInPage, area.Padding, _borderSize);

            DrawMaterialMaps(atlas, area);
        }

        return atlases;
    }

    private void DrawMaterialMaps(TombEngineAtlas atlas, ParentTextureArea area)
    {
        // Equal textures of a group have the maps of the first one. The warnings about its maps come once for each group.
        if (!_maps.TryGetValue(area.Texture, out TombEngineMaterialMaps? maps))
        {
            maps = _materials.GetMaps(area.Texture);
            _maps.Add(area.Texture, maps);

            foreach (string warning in maps.Warnings)
                _reporter.ReportWarn(warning);
        }

        if (maps.Normal is { } normal)
            CopyArea(normal, Require(ref atlas.NormalMap, atlas, s_flatNormal), area);
        else if (area.Texture is LevelTexture texture)
            DrawNormalMap(Require(ref atlas.NormalMap, atlas, s_flatNormal), area, texture);

        DrawChannel(maps.AmbientOcclusion, ImageChannel.R);
        DrawChannel(maps.Roughness, ImageChannel.G);

        if (maps.Specular is null && maps.IsReflective)
            FillSpecularChannel(Require(ref atlas.ORSHMap, atlas, s_plainSurface), area);
        else
            DrawChannel(maps.Specular, ImageChannel.B);

        DrawChannel(maps.Height, ImageChannel.A);

        if (maps.Emissive is { } emissive)
            CopyArea(emissive, Require(ref atlas.EmissiveMap, atlas, new ColorC(0, 0, 0, 255)), area);

        DrawBorder(atlas.NormalMap, area);
        DrawBorder(atlas.ORSHMap, area);

        if (maps.Emissive is not null)
            DrawBorder(atlas.EmissiveMap, area);

        void DrawChannel(ImageC? map, ImageChannel channel)
        {
            if (map is { } source)
            {
                Require(ref atlas.ORSHMap, atlas, s_plainSurface)
                    .CopySingleChannelFrom(area.PicturePosition.X, area.PicturePosition.Y, source, (int)area.Area.X0, (int)area.Area.Y0, area.Size.X, area.Size.Y, channel);
            }
        }
    }

    // A level texture without a normal map gets one from its colors, where the level gives the place a bump map.
    private static void DrawNormalMap(ImageC normalMap, ParentTextureArea area, LevelTexture texture)
    {
        BumpMappingLevel? bumpLevel = texture.GetBumpMappingLevelFromTexCoord(area.Area.GetMid());

        if (bumpLevel == BumpMappingLevel.None)
            return;

        // A place for which the texture has no entry goes through the filter too, with an effect that is too weak to see.
        (float level, float strength) = bumpLevel switch
        {
            BumpMappingLevel.Level1 => (0.004f, 0.003f),
            BumpMappingLevel.Level2 => (0.007f, 0.004f),
            BumpMappingLevel.Level3 => (0.009f, 0.008f),
            _ => (0.0f, 0.0f)
        };

        VectorInt2 size = area.Size;
        ImageC picture = ImageC.CreateNew(size.X, size.Y);

        picture.CopyFrom(0, 0, texture.Image, (int)area.Area.X0, (int)area.Area.Y0, size.X, size.Y);
        picture = ImageC.GrayScaleFilter(picture, true, 0, 0, size.X, size.Y);
        picture = ImageC.SobelFilter(picture, strength, level, SobelFilterType.Sobel, 0, 0, size.X, size.Y);

        normalMap.CopyFrom(area.PicturePosition.X, area.PicturePosition.Y, picture, 0, 0, size.X, size.Y);
    }

    // A material that reflects has to be specular, also without a specular map.
    private static void FillSpecularChannel(ImageC surfaceMap, ParentTextureArea area)
    {
        ImageC gray = ImageC.CreateNew(area.Size.X, area.Size.Y);
        gray.Fill(new ColorC(128, 128, 128));

        surfaceMap.CopySingleChannelFrom(area.PicturePosition.X, area.PicturePosition.Y, gray, 0, 0, area.Size.X, area.Size.Y, ImageChannel.B);
    }

    private static void CopyArea(ImageC source, ImageC target, ParentTextureArea area)
        => target.CopyFrom(area.PicturePosition.X, area.PicturePosition.Y, source, (int)area.Area.X0, (int)area.Area.Y0, area.Size.X, area.Size.Y);

    // Repeats the edges of what is drawn at the place of the area.
    private void DrawBorder(ImageC? map, ParentTextureArea area)
    {
        if (map is { } image)
            EdgePadding.Extend(image, area.PicturePosition.X, area.PicturePosition.Y, area.Size.X, area.Size.Y, image, area.PositionInPage, area.Padding, _borderSize);
    }

    // Gets a map of an atlas, which only exists when something is drawn on it.
    private static ImageC Require(ref ImageC? map, TombEngineAtlas atlas, ColorC color)
    {
        if (map is null)
        {
            map = ImageC.CreateNew(atlas.ColorMap.Width, atlas.ColorMap.Height);
            map.Value.Fill(color);
        }

        return map.Value;
    }
}
