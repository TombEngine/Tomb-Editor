#nullable enable

using System;
using TombLib.Utils;

namespace TombLib.Rendering;

public enum ServiceObjectTexture
{
    camera,
    flyby_camera,
    imp_geo,
    sink,
    sound_source,
    sprite,
    ghost_block,
    volume,
    memo,
    light_effect,
    light_fog,
    light_point,
    light_shadow,
    light_spot,
    light_sun,
    unknown
}

/// <summary>Embedded marker icons used by the level viewport.</summary>
public static class ServiceObjectTextures
{
    public static ImageC Load(ServiceObjectTexture icon)
    {
        var name = $"TombLib.Rendering.ServiceObjectTextures.{icon}.png";
        using var stream = typeof(ServiceObjectTextures).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing service marker {name}.");
        return ImageC.FromStream(stream);
    }
}
