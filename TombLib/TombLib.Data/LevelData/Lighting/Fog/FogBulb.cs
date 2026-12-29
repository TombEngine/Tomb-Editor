#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>A fog bulb as the game gets it from a compiled level.</summary>
/// <param name="Center">The center in the world.</param>
/// <param name="Radius">The radius in world units.</param>
/// <param name="Color">The color, where 1.0 is full. For a bulb without a color of its own, the fog color of the script.</param>
/// <param name="Strength">How thick the fog is, where 1.0 hides everything: in the middle of the bulb for TR4, and per world unit in the bulb for TR5 and Tomb Engine.</param>
public readonly record struct FogBulb(Vector3 Center, float Radius, Vector3 Color, float Strength)
{
    /// <summary>Gives the bulb that a light becomes in the game.</summary>
    /// <param name="light">The light.</param>
    /// <param name="engine">The engine of the level.</param>
    /// <param name="scriptColor">The fog color of the script of the game, for an engine whose bulbs have no color.</param>
    /// <returns>The bulb, or <see langword="null"/> when the light is no fog bulb, or one that shows nothing in the game.</returns>
    public static FogBulb? FromLight(LightInstance light, EngineSpec engine, Vector3 scriptColor)
    {
        // The compilers leave out a light that is off, one that is not for the moveables, and one without light.
        if (light.Type != LightType.FogBulb || !light.Enabled || !light.IsDynamicallyUsed)
            return null;

        float radius = light.OuterRange * Level.SectorSizeUnit;
        float intensity = light.Intensity;

        if (radius <= 0.0f)
            return null;

        FogBulb bulb = engine.Fog.BulbFormula switch
        {
            // The level file has the intensity in place of the color, as a byte.
            FogBulbFormula.FadesAroundLineOfSight => new(light.WorldPosition, radius, scriptColor, ToByte(Math.Clamp(intensity, 0.0f, 2.0f)) / 255.0f),

            FogBulbFormula.AddsAlongLineOfSight => new(light.WorldPosition, radius, ToBytes(light.Color) / 255.0f, 1.0f / (GetTr5Divisor(intensity) * 255.0f)),

            // The game doubles the color that the compiler halves.
            FogBulbFormula.AddsAlongLineOfSightByBrightness => new(light.WorldPosition, radius, light.Color, intensity * ClickSize / radius / 255.0f),

            _ => default
        };

        bool hasColor = !engine.Lights.HasFogBulbColor || bulb.Color != Vector3.Zero;
        return bulb.Strength > 0.0f && hasColor ? bulb : null;
    }

    // A click in world units, which Tomb Engine counts the density of a bulb by.
    private const float ClickSize = 256.0f;

    // What TR5 divides the length of the line of sight in the bulb by. The level file has the intensity times 65535, and a lower number is thicker fog.
    private static float GetTr5Divisor(float intensity)
        => Math.Max(((90.0f - (intensity * 65535.0f / 1024.0f)) * 0.8f) + 0.2f, 14.0f);

    // The compiler writes a light of 1.0 as 128.
    private static float ToByte(float value)
        => MathF.Floor(Math.Clamp((value * 128.0f) + 0.5f, 0.0f, 255.0f));

    private static Vector3 ToBytes(Vector3 color)
        => new(ToByte(color.X), ToByte(color.Y), ToByte(color.Z));
}
