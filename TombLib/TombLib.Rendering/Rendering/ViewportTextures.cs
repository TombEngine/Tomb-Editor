#nullable enable

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System;
using TombLib.Utils;

namespace TombLib.Rendering;

/// <summary>Decodes the embedded viewport PNGs directly into the BGRA layout used by the atlases.</summary>
public static class ViewportTextures
{
    public static ImageC Load(SectorTexture texture) => Decode($"TombLib.Rendering.SectorTextures.{texture}.png");

    public static ImageC Load(ServiceObjectTexture icon) => Decode($"TombLib.Rendering.ServiceObjectTextures.{icon}.png");

    private static ImageC Decode(string resource)
    {
        using var stream = typeof(ViewportTextures).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing viewport texture {resource}.");
        using var image = Image.Load<Bgra32>(stream);
        var result = ImageC.CreateNew(image.Width, image.Height);
        image.CopyPixelDataTo(result.ToByteArray());
        return result;
    }
}
