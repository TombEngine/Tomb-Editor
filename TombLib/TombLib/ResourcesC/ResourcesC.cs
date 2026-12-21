#nullable enable

using System;
using System.IO;
using TombLib.Utils;

namespace TombLib.ResourcesC;

/// <summary>
/// Loads the editor's embedded reference textures and binary resources.
/// </summary>
/// <remarks>
/// The texture pages are decoded by the managed image decoders, so they have the same pixels on every platform and need no System.Drawing.
/// </remarks>
public static class ResourcesC
{
    private static readonly Lazy<byte[]> SpriteFont = new(() => LoadBytes("font.bin"));
    private static readonly Lazy<byte[]> Palette = new(() => LoadBytes("palette.bin"));

    /// <summary>Gets the legacy renderer sprite font data.</summary>
    public static byte[] font => SpriteFont.Value;
    /// <summary>Gets the editor's default palette data.</summary>
    public static byte[] palette => Palette.Value;

    /// <summary>Decodes the default font texture page.</summary>
    /// <returns>A new image of its own, which the caller may change.</returns>
    public static ImageC LoadFontPage()
        => LoadImage("Font.pc.png");

    /// <summary>Decodes the default sky texture page.</summary>
    /// <returns>A new image of its own, which the caller may change.</returns>
    public static ImageC LoadSkyPage()
        => LoadImage("pcsky.raw.png");

    /// <summary>Decodes the default TR5 extra texture page.</summary>
    /// <returns>A new image of its own, which the caller may change.</returns>
    public static ImageC LoadTr5ExtraPage()
        => LoadImage("Extra.Tr5.pc.png");

    private static Stream Open(string name)
        => typeof(ResourcesC).Assembly.GetManifestResourceStream($"TombLib.ResourcesC.{name}")
            ?? throw new InvalidOperationException($"The embedded resource '{name}' is missing.");

    private static byte[] LoadBytes(string name)
    {
        using var source = Open(name);
        using var destination = new MemoryStream();
        source.CopyTo(destination);
        return destination.ToArray();
    }

    private static ImageC LoadImage(string name)
    {
        using var source = Open(name);
        return ImageC.DecodeTexture(source);
    }
}
