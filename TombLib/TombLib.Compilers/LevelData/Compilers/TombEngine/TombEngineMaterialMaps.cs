#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NLog;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TombEngine;

/// <summary>The pictures that belong to a texture beside its colors: the maps of its material, or a bump map in a file of its own instead of the normal map. Each has the size of the texture.</summary>
internal sealed class TombEngineMaterialMaps
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private TombEngineMaterialMaps() { }

    /// <summary>Gets a warning for each map that cannot be used.</summary>
    public IReadOnlyList<string> Warnings { get; private init; } = [];

    /// <summary>Gets a value that says whether the material reflects its surroundings.</summary>
    public bool IsReflective { get; private init; }

    /// <summary>Gets the normal map.</summary>
    public ImageC? Normal { get; private init; }

    /// <summary>Gets the height map, with the height also in the alpha channel.</summary>
    public ImageC? Height { get; private init; }

    /// <summary>Gets the specular map.</summary>
    public ImageC? Specular { get; private init; }

    /// <summary>Gets the ambient occlusion map.</summary>
    public ImageC? AmbientOcclusion { get; private init; }

    /// <summary>Gets the roughness map.</summary>
    public ImageC? Roughness { get; private init; }

    /// <summary>Gets the emissive map.</summary>
    public ImageC? Emissive { get; private init; }

    /// <summary>Loads the maps of a texture.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="settings">The settings of the level, for the path of the bump map.</param>
    public static TombEngineMaterialMaps Load(Texture texture, LevelSettings settings)
    {
        string? path = texture is LevelTexture ? texture.Image.FileName : texture.AbsolutePath;

        if (string.IsNullOrEmpty(path))
            return new TombEngineMaterialMaps();

        List<string> warnings = [];
        MaterialData material = MaterialData.TryLoadForTexture(texture, path);
        ImageC? normal = LoadMap("Normal map", material.NormalMap, material.IsNormalMapFound);

        if (normal is null && texture is LevelTexture levelTexture)
        {
            string bumpPath = settings.MakeAbsolute(levelTexture.BumpPath);
            normal = LoadMap("Custom bump map", bumpPath, File.Exists(bumpPath));
        }

        // The order is that of the warnings.
        return new TombEngineMaterialMaps
        {
            Warnings = warnings,
            IsReflective = MaterialCatalog.IsReflectiveType(material.Type),
            Normal = normal,
            Height = LoadMap("Height map", material.HeightMap, material.IsHeightMapFound) is { } height ? CopyRedToAlpha(height) : null,
            Specular = LoadMap("Specular map", material.SpecularMap, material.IsSpecularMapFound),
            AmbientOcclusion = LoadMap("Ambient occlusion map", material.AmbientOcclusionMap, material.IsAmbientOcclusionMapFound),
            Roughness = LoadMap("Roughness map", material.RoughnessMap, material.IsRoughnessMapFound),
            Emissive = LoadMap("Emissive map", material.EmissiveMap, material.IsEmissiveMapFound)
        };

        ImageC? LoadMap(string name, string mapPath, bool isFound)
        {
            if (string.IsNullOrEmpty(mapPath))
                return null;

            if (!isFound)
            {
                warnings.Add($"{name} not found: {mapPath}");
                return null;
            }

            try
            {
                ImageC image = ImageC.FromFile(mapPath);

                if (image.Size != texture.Image.Size)
                {
                    warnings.Add($"Texture file '{texture}' has a {name.ToLower()} with a different size and was ignored.");
                    return null;
                }

                s_logger.Info($"{name} found: {mapPath}");
                return image;
            }
            catch (Exception)
            {
                warnings.Add($"Error while loading {name.ToLower()}: {mapPath}");
                return null;
            }
        }
    }

    private static ImageC CopyRedToAlpha(ImageC image)
    {
        Parallel.For(0, image.Height, y =>
        {
            for (int x = 0; x < image.Width; x++)
            {
                ColorC pixel = image.GetPixel(x, y);
                pixel.A = pixel.R;
                image.SetPixel(x, y, pixel);
            }
        });

        return image;
    }
}
